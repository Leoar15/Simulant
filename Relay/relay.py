"""Simulant room relay. TLS, little-endian frames, one asyncio event loop."""
import asyncio
import os
import secrets
import ssl
import struct
import time
from collections import Counter, deque
from contextlib import suppress

import sys
import sqlite3
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hostauth

rooms = {}
db = None
clients = Counter()
attempts = {}
now = time.monotonic
MAX_ROOMS = 8
MAX_PLAYERS = 24


def frame(data):
    return struct.pack('<H', len(data)) + data


def msg(kind, *values):
    return struct.pack('<B' + 'i' * len(values), kind, *values)


def check(condition):
    if not condition:
        raise ValueError('invalid message')


async def read(reader):
    size, = struct.unpack('<H', await reader.readexactly(2))
    check(1 <= size <= 640)
    return await reader.readexactly(size)


def send(writer, raw):
    if writer.transport.get_write_buffer_size() > 32768:
        writer.transport.abort()
    elif not writer.is_closing():
        writer.write(raw)


class Room:
    def __init__(self, owner, config):
        self.grant = None
        self.owner = owner
        self.config = config
        self.members = {}
        self.sequence = self.round = 0
        self.poses = {}
        self.last = now()

    @property
    def mask(self):
        return sum(1 << i for i in self.members)

    def broadcast(self, data):
        packet = frame(data)
        for w in self.members.values():
            send(w, packet)

    def end(self, reason):
        if self.round:
            body = reason.encode()
            check(len(body) < 128)
            self.broadcast(msg(9, self.round) + bytes([len(body)]) + body)
            self.round = 0
            self.poses.clear()
            self.last = now()

    def handle(self, slot, packet):
        kind = packet[0]
        if packet == b'\x0a':
            return
        if kind == 13:
            check(slot == self.owner and len(packet) == 2 and packet[1] <= 1)
            if self.round:
                return
            if len(self.members) < 2:
                send(self.members[slot], frame(msg(14, 1)))
                return
            self.sequence += 1
            self.round = self.sequence
            self.testing = bool(packet[1])
            self.ready = self.acks = self.chapter = self.arrived = self.pending = 0
            self.playing = False
            self.plan_parts = 0
            self.last = now()
            self.deadline = now() + 45
            seed = 0 if self.testing else secrets.randbelow(2**30) + 1
            self.broadcast(msg(4, self.round, seed, self.mask))
            return
        number, = struct.unpack_from('<i', packet, 1)
        if not self.round or number != self.round:
            return
        if kind == 8:
            self.end('队员停止了本轮。')
        elif kind == 5 and not self.playing:
            self.ready |= 1 << slot
            if self.ready == self.mask:
                self.playing = True
                self.deadline = now() + (15 if self.testing else 7200)
                self.broadcast(msg(6, number))
        elif kind in (15, 16, 17, 18) and not self.testing:
            check(7 <= len(packet) <= 606 and packet[5] == slot)
            check((kind == 15) != self.playing)
            check((kind == 16) == (slot != self.owner))
            if kind == 15:
                self.plan_parts += 1
                check(self.plan_parts <= 24)
            elif kind in (16, 17):
                check(len(packet) == 24)
            else:
                check(len(packet) <= 64)
            data = frame(packet)
            if kind == 16:
                send(self.members[self.owner], data)
            else:
                for seat, writer in self.members.items():
                    if seat != slot:
                        send(writer, data)
        elif kind == 7 and self.playing:
            who, x, y, z, h = struct.unpack('<Bffff', packet[5:])
            check(who == slot and abs(x-100) <= 48 and abs(y-100) <= 48 and abs(z) <= 12 and abs(h) <= 6.4)
            self.poses[slot] = frame(packet)
        elif kind == 11 and self.playing and self.testing:
            self.acks |= 1 << slot
            if self.acks == self.mask:
                self.end('走位测试通过，全员已收到其他人的测试坐标。')
        elif kind == 12 and self.playing and not self.testing:
            chapter, = struct.unpack('<i', packet[5:])
            if not self.chapter < chapter <= 64 or self.pending not in (0, chapter):
                self.end('连练进度不一致。')
                return
            self.pending = chapter
            self.arrived |= 1 << slot
            if self.arrived == self.mask:
                self.chapter = chapter
                self.arrived = self.pending = 0
                self.broadcast(msg(12, number, chapter))
        elif kind == 9 and slot == self.owner and self.playing and not self.testing:
            check(6 < len(packet) <= 126 and packet[5] == len(packet)-6)
            reason = packet[6:].decode()
            check(reason.isprintable() and reason.startswith('房主判定'))
            self.end(reason)
        else:
            raise ValueError('unexpected operation')


async def pump():
    pulse = now()
    while True:
        await asyncio.sleep(.04)
        tick = now()
        heartbeat = tick - pulse >= 1
        if heartbeat:
            pulse = tick
            try:
                lines = ['房主授权ID 人数 状态']
                for r in rooms.values():
                    if r.grant and not hostauth.valid(db, r.grant):
                        r.members[r.owner].close()
                    lines.append(f"{r.grant or 'legacy'} {len(r.members)} {'进行中' if r.round else '等待'}")
                with open(hostauth.STATUS + '.new', 'w') as status:
                    print(*lines, sep='\n', file=status)
                os.replace(hostauth.STATUS + '.new', hostauth.STATUS)
            except (sqlite3.Error, OSError):
                pass
        for room in list(rooms.values()):
            if room.round and tick > room.deadline:
                room.end('房间等待超时。')
            if not room.round and tick - room.last > 1800:
                room.members[room.owner].close()
                continue
            if room.poses or heartbeat:
                for seat, writer in room.members.items():
                    data = b''.join(p for i, p in room.poses.items() if i != seat)
                    if data or heartbeat:
                        send(writer, data or frame(b'\x0a'))
                room.poses.clear()
        if heartbeat:
            for ip, history in list(attempts.items()):
                if tick - history[-1] > 60:
                    del attempts[ip]


async def client(reader, writer):
    ip = writer.get_extra_info('peername')[0]
    room = None
    clients[ip] += 1
    try:
        check(clients[ip] <= 12 and sum(clients.values()) <= 48)
        history = attempts.setdefault(ip, deque())
        while history and now() - history[0] > 60:
            history.popleft()
        check(len(history) < 24)
        history.append(now())
        intro = await asyncio.wait_for(read(reader), 6)
        magic, seat, code, config = struct.unpack('<4sBi32s', intro[:41])
        check(1 <= seat <= 8)
        grant = None
        if magic == b'SMR2':
            check(code == 0 and len(intro) in (106, 122))
            challenge = secrets.token_bytes(32)
            writer.write(frame(b'\x13' + challenge))
            await writer.drain()
            proof = await asyncio.wait_for(read(reader), 6)
            grant = hostauth.authorize(db, intro, challenge, proof)
            if not grant or any(r.grant == grant for r in rooms.values()):
                writer.write(frame(msg(2, 7 if grant else 6)))
                await writer.drain()
                return
        else:
            check(magic == b'SMR1' and len(intro) == 41)
            if code == 0 and not hostauth.legacy(db):
                writer.write(frame(msg(2, 8)))
                await writer.drain()
                return
        candidate = rooms.get(code)
        error = 0
        if sum(len(r.members) for r in rooms.values()) >= MAX_PLAYERS:
            error = 1
        elif code == 0:
            if len(rooms) >= MAX_ROOMS:
                error = 1
            else:
                while code == 0 or code in rooms:
                    code = secrets.randbelow(900000) + 100000
                candidate = rooms[code] = Room(seat, config)
                candidate.grant = grant
        elif not candidate:
            error = 2
        elif candidate.round:
            error = 3
        elif candidate.config != config:
            error = 4
        elif seat in candidate.members:
            error = 5
        if error:
            writer.write(frame(msg(2, error)))
            await writer.drain()
            return
        room = candidate
        room.members[seat] = writer
        room.last = now()
        writer.write(frame(msg(1, code)))
        room.broadcast(msg(3, room.mask))
        start = now()
        count = 0
        while not writer.is_closing():
            packet = await asyncio.wait_for(read(reader), 12)
            if now() - start >= 1:
                count, start = 0, now()
            count += 1
            check(count <= 90)
            room.handle(seat, packet)
    except (ValueError, OSError, EOFError, struct.error, sqlite3.Error):
        pass
    finally:
        clients[ip] -= 1
        if not clients[ip]:
            del clients[ip]
        if room:
            del room.members[seat]
            if seat == room.owner:
                rooms.pop(code, None)
                for peer in room.members.values():
                    peer.close()
            elif rooms.get(code) is room:
                room.end('队友离开，本轮取消。')
                room.broadcast(msg(3, room.mask))
        writer.close()
        with suppress(OSError, TimeoutError):
            await asyncio.wait_for(writer.wait_closed(), 2)


async def main():
    global db
    db = hostauth.connect(True)
    ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    ctx.minimum_version = ssl.TLSVersion.TLSv1_2
    path = os.environ['CREDENTIALS_DIRECTORY']
    ctx.load_cert_chain(path + '/server.pem', path + '/key.pem')
    server = await asyncio.start_server(client, '0.0.0.0', 443, ssl=ctx, limit=4096,
                                        ssl_handshake_timeout=6, ssl_shutdown_timeout=2)
    async with server:
        await asyncio.gather(server.serve_forever(), pump())


if __name__ == '__main__':
    asyncio.run(main())
