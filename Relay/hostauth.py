"""Host grants. Run administrative commands locally via sudo."""
import argparse
import hashlib
import os
import secrets
import sqlite3
import time
from datetime import datetime, timezone
from cryptography.exceptions import InvalidSignature
from cryptography.hazmat.primitives import hashes
from cryptography.hazmat.primitives.asymmetric import ec, utils

ROOT = '/var/lib/simulant-relay'
DB = ROOT + '/hosts.db'
STATUS = ROOT + '/rooms.txt'


def connect(initialize=False):
    db = sqlite3.connect('file:' + DB + ('?mode=rwc' if initialize else '?mode=rw'), uri=True, timeout=.5)
    if initialize:
        db.executescript("""
        CREATE TABLE IF NOT EXISTS grants(
            id INTEGER PRIMARY KEY AUTOINCREMENT, label TEXT NOT NULL,
            digest BLOB UNIQUE, device BLOB UNIQUE, expires INTEGER NOT NULL,
            revoked INTEGER DEFAULT 0, activated INTEGER);
        CREATE TABLE IF NOT EXISTS settings(name TEXT PRIMARY KEY, value INTEGER);
        INSERT OR IGNORE INTO settings VALUES('legacy',1);
        """)
    return db


def legacy(db):
    return db.execute("SELECT value FROM settings WHERE name='legacy'").fetchone()[0] == 1


def valid(db, gid):
    return db.execute('SELECT 1 FROM grants WHERE id=? AND revoked=0 AND device IS NOT NULL '
                      'AND (expires=0 OR expires>?)', (gid, int(time.time()))).fetchone() is not None


def authorize(db, hello, challenge, proof):
    # Uncompressed P-256 public point, optional 128-bit invitation.
    if len(hello) not in (106, 122) or len(proof) != 64 or hello[41] != 4:
        return None
    device = hello[41:106]
    try:
        pub = ec.EllipticCurvePublicKey.from_encoded_point(ec.SECP256R1(), device)
        der = utils.encode_dss_signature(int.from_bytes(proof[:32], 'big'), int.from_bytes(proof[32:], 'big'))
        pub.verify(der, challenge + hello, ec.ECDSA(hashes.SHA256()))
    except (ValueError, InvalidSignature):
        return None
    with db:
        row = db.execute('SELECT id FROM grants WHERE device=?', (device,)).fetchone()
        if row and valid(db, row[0]):
            return row[0]
        if len(hello) != 122:
            return None
        now = int(time.time())
        digest = hashlib.sha256(hello[106:]).digest()
        if row:
            db.execute('UPDATE grants SET device=NULL WHERE id=?', row)
        changed = db.execute('UPDATE grants SET digest=NULL, device=?, activated=? WHERE digest=? '
                             'AND revoked=0 AND device IS NULL AND (expires=0 OR expires>?)',
                             (device, now, digest, now))
        if changed.rowcount != 1:
            db.rollback()
            return None
        return db.execute('SELECT id FROM grants WHERE device=?', (device,)).fetchone()[0]


def admin():
    parser = argparse.ArgumentParser(description="Simulant 房主授权")
    cmds = parser.add_subparsers(dest='action', required=True)
    add = cmds.add_parser('issue')
    add.add_argument('label')
    add.add_argument('--days', type=int, default=0)
    cmds.add_parser('list')
    cmds.add_parser('rooms')
    cmds.add_parser('revoke').add_argument('id', type=int)
    cmds.add_parser('legacy').add_argument('mode', choices=['on','off','status'])
    args = parser.parse_args()
    with connect() as db:
        if args.action == 'issue':
            if not 0 <= args.days <= 36500 or not args.label.isprintable() or len(args.label)>48:
                parser.error('invalid label or days')
            token = secrets.token_bytes(16)
            end = int(time.time()) + args.days*86400 if args.days else 0
            gid = db.execute('INSERT INTO grants(label,digest,expires) VALUES(?,?,?)',
                             (args.label, hashlib.sha256(token).digest(), end)).lastrowid
            db.commit()
            print(gid, token.hex().upper())
        elif args.action == 'revoke':
            if not db.execute('UPDATE grants SET revoked=1,digest=NULL WHERE id=?', (args.id,)).rowcount:
                parser.error('unknown id')
            print('revoked', args.id)
        elif args.action == 'list':
            print('ID 备注 状态 到期时间(UTC)')
            for gid, label, active, end, revoked in db.execute('SELECT id,label,activated,expires,revoked FROM grants'):
                state = '吊销' if revoked else '过期' if end and end<=time.time() else '已激活' if active else '待激活'
                print(gid, label, state, datetime.fromtimestamp(end,timezone.utc).isoformat() if end else '永久')
        elif args.action == 'rooms':
            if not os.path.exists(STATUS) or time.time()-os.stat(STATUS).st_mtime>10:
                parser.error('service status unavailable')
            with open(STATUS) as status:
                print(status.read(), end='')
        else:
            if args.mode != 'status':
                db.execute("UPDATE settings SET value=? WHERE name='legacy'", (int(args.mode=='on'),))
            print('legacy', 'on' if legacy(db) else 'off')


if __name__ == '__main__':
    os.umask(0o077)
    admin()
