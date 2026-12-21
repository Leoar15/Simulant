using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Reflection;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace Simulant.Multiplayer
{
    internal sealed class DsrPose
    {
        internal readonly int Round;
        internal readonly float X, Y, Z, Heading;
        internal readonly long At;

        internal DsrPose(int round, float x, float y, float z, float heading)
        {
            Round = round;
            X = x;
            Y = y;
            Z = z;
            Heading = heading;
            At = Stopwatch.GetTimestamp();
        }
    }

    // The host is a local participant. Only remote players get a TCP connection.
    // The state lock protects round transitions. No network I/O occurs under it.
    internal sealed class DsrTransport : IDisposable
    {
        private enum Op : byte { Join = 1, Denied, Roster, Prepare, Ready, Go, Pose, Cancel, End, Pulse, ProbeAck, Chapter }
        private const int AllSlots = 0x1fe;
        private const int ReadyTimeout = 45;
        private readonly object gate = new object();
        private readonly Dictionary<int, Wire> guests = new Dictionary<int, Wire>();
        private readonly HashSet<Wire> sockets = new HashSet<Wire>();
        private readonly ConcurrentQueue<string> events = new ConcurrentQueue<string>();
        private readonly DsrPose[] positions = new DsrPose[9];
        private readonly int local;
        private readonly bool owner;
        private readonly bool cloud;
        internal string RoomCode { get; private set; }
        private static string BuildSetting(string key)
        {
            foreach (var item in typeof(DsrTransport).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>())
                if (item.Key == key) return item.Value;
            return null;
        }

        private static string RelayAddress = BuildSetting("Simulant.RelayAddress");
        private static string Certificate = BuildSetting("Simulant.RelaySha256")?.ToUpperInvariant();
        private static readonly object RelayLock = new object();
        internal static bool HasRelay => LoadRelay(null);

        // Resolve once per ACT session so a file change cannot switch a live TLS connection.
        internal static bool LoadRelay(string pluginFile)
        {
            lock (RelayLock)
            {
                if (!string.IsNullOrEmpty(RelayAddress)) return Certificate?.Length == 64;
                try
                {
                    var path = string.IsNullOrEmpty(pluginFile) ? typeof(DsrTransport).Assembly.Location : pluginFile;
                    if (string.IsNullOrEmpty(path) || !Path.IsPathRooted(path)) return false;
                    var file = new FileInfo(Path.Combine(Path.GetDirectoryName(path), "Simulant.Relay.txt"));
                    if (!file.Exists || file.Length > 512) return false;
                    var lines = File.ReadAllLines(file.FullName, Encoding.UTF8);
                    if (lines.Length != 2 || !IPAddress.TryParse(lines[0], out var address) ||
                        address.AddressFamily != AddressFamily.InterNetwork || address.ToString() != lines[0] ||
                        lines[1].Length != 64 || !Array.TrueForAll(lines[1].ToCharArray(), Uri.IsHexDigit))
                        return false;
                    Certificate = lines[1].ToUpperInvariant();
                    RelayAddress = lines[0];
                    return true;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                    ex is ArgumentException || ex is NotSupportedException || ex is System.Security.SecurityException)
                {
                    return false;
                }
            }
        }
        private readonly byte[] secret, settings;
        private readonly TcpListener listener;
        private readonly Timer deadline;
        private Wire uplink;
        private volatile string error;
        private volatile bool closed;
        private volatile int mask;
        private int sequence, current, ready;
        private long preparingAt, lastPoseAt;
        private bool playing, probe;
        private int acknowledgements;
        private int nextChapter, arrivals;
        private volatile int releasedChapter;
        internal int ReleasedChapter { get { return releasedChapter; } }

        internal string Error { get { return error; } }
        internal int Mask { get { return mask; } }
        internal int Port { get; private set; }
        internal bool TryRead(out string message) { return events.TryDequeue(out message); }
        internal DsrPose Pose(int slot) { return slot > 0 && slot <= 8 ? Volatile.Read(ref positions[slot]) : null; }

        internal static string NewCode()
        {
            return BitConverter.ToString(RandomBytes(16)).Replace("-", "");
        }

        private static byte[] RandomBytes(int size)
        {
            var result = new byte[size];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(result);
            return result;
        }

        private static bool Allowed(IPAddress ip)
        {
            if (ip == null || ip.AddressFamily != AddressFamily.InterNetwork) return false;
            var bytes = ip.GetAddressBytes();
            return IPAddress.IsLoopback(ip) || (bytes[0] == 100 && (bytes[1] & 192) == 64);
        }

        private static void Check(bool valid, string message = "联机数据无效，请检查双方版本与房间码。")
        {
            if (!valid) throw new InvalidDataException(message);
        }

        private static void Worker(ThreadStart work)
        {
            new Thread(work) { IsBackground = true, Name = "Simulant DSR" }.Start();
        }

        internal static DsrTransport Host(IPAddress address, int port, string code, int slot, string config)
        {
            return new DsrTransport(true, address, port, code, slot, config);
        }

        internal static DsrTransport Join(IPAddress address, int port, string code, int slot, string config)
        {
            return JoinFrom(IPAddress.Loopback, address, port, code, slot, config);
        }

        internal static DsrTransport JoinFrom(IPAddress localAddress, IPAddress address, int port, string code, int slot, string config)
        {
            Check(Allowed(localAddress) && Allowed(address) && IPAddress.IsLoopback(localAddress) == IPAddress.IsLoopback(address),
                "请检查 Tailscale 网络和房主地址。");
            return new DsrTransport(false, address, port, code, slot, config, localAddress);
        }

        private DsrTransport(bool host, IPAddress address, int port, string code, int slot, string config, IPAddress localAddress = null)
        {
            Check(Allowed(address), "请选择 Tailscale IPv4 地址或本机回环地址。");
            Check(port >= (host ? 0 : 1) && port <= 65535, "端口无效。");
            Check(slot >= 1 && slot <= 8 && !string.IsNullOrEmpty(config), "请选择职能和练习。");
            code = (code ?? "").Trim().ToUpperInvariant();
            Check(code.Length == 32 && Array.TrueForAll(code.ToCharArray(), Uri.IsHexDigit), "请填写 32 位房间码。");
            secret = Encoding.ASCII.GetBytes(code);
            using (var sha = SHA256.Create()) settings = sha.ComputeHash(Encoding.UTF8.GetBytes(config));
            local = slot;
            owner = host;
            try
            {
                if (host)
                {
                    listener = new TcpListener(address, port);
                    listener.ExclusiveAddressUse = true;
                    listener.Start(10);
                    Port = ((IPEndPoint)listener.LocalEndpoint).Port;
                    mask = 1 << local;
                    deadline = new Timer(CheckPrepare, null, 1000, 1000);
                    Worker(Accept);
                    return;
                }
                Port = port;
                var client = new TcpClient(new IPEndPoint(localAddress, 0));
                uplink = new Wire(client);
                sockets.Add(uplink);
                var pending = client.BeginConnect(address, port, null, null);
                using (var wait = pending.AsyncWaitHandle)
                {
                    Check(wait.WaitOne(6000), "连接超时，请核对房主的 Tailscale 地址。");
                    client.EndConnect(pending);
                }
                uplink.Authenticate(secret, false);
                uplink.Write(Packet(Op.Join, w => { w.Write((byte)local); w.Write(settings); }));
                using (var message = uplink.Read())
                {
                    var kind = (Op)message.ReadByte();
                    if (kind == Op.Denied) throw new InvalidDataException(message.ReadString());
                    Check(kind == Op.Roster);
                    UpdateRoster(message.ReadInt32());
                    Consumed(message);
                }
                Worker(ReceiveFromHost);
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        internal static DsrTransport Cloud(bool host, string code, int slot, string config)
            => CloudWithGrant(host, code, slot, config, null);

        internal sealed class ActivationRequired : Exception
        {
            internal ActivationRequired() : base("房主授权未激活、已失效或激活码无效。") { }
        }

        internal static DsrTransport CloudWithGrant(bool host, string code, int slot, string config, string activation)
        {
            Check(HasRelay, "缺少或无法读取 Simulant.Relay.txt，请将管理员私发的配置放到 DLL 旁并重启 ACT。");
            int number = 0;
            if (!host)
                Check(code != null && code.Length == 6 && int.TryParse(code, out number) && number >= 100000,
                    "请输入房主提供的六位数字。");
            return new DsrTransport(host, number, slot, config, new IPEndPoint(IPAddress.Parse(RelayAddress), 443), activation);
        }

        private DsrTransport(bool host, int number, int slot, string config, IPEndPoint endpoint)
            : this(host, number, slot, config, endpoint, null) { }

        private static void ProveHost(Wire link, byte[] hello, string activation)
        {
            string keyName = "Simulant.RoomHost." + RelayAddress;
            using (var key = CngKey.Exists(keyName) ? CngKey.Open(keyName) :
                CngKey.Create(CngAlgorithm.ECDsaP256, keyName, new CngKeyCreationParameters {
                    ExportPolicy = CngExportPolicies.None, KeyUsage = CngKeyUsages.Signing }))
            using (var signer = new ECDsaCng(key))
            {
                byte[] point = key.Export(CngKeyBlobFormat.EccPublicBlob);
                Check(point.Length == 72);
                byte[] intro = new byte[activation == null ? 106 : 122];
                hello.CopyTo(intro, 0);
                intro[3] = (byte)'2';
                intro[41] = 4;
                Buffer.BlockCopy(point, 8, intro, 42, 64);
                if (activation != null)
                {
                    Check(activation.Length == 32, "请输入 32 位房主激活码。");
                    for (int i = 0; i < 16; i++)
                        intro[106+i] = Convert.ToByte(activation.Substring(i*2,2),16);
                }
                link.Write(intro);
                using (var challenge = link.Read())
                {
                    Check(challenge.ReadByte() == 19 && challenge.BaseStream.Length == 33, "中转未启用房主授权。");
                    byte[] payload = new byte[32 + intro.Length];
                    challenge.ReadBytes(32).CopyTo(payload, 0);
                    intro.CopyTo(payload, 32);
                    signer.HashAlgorithm = CngAlgorithm.Sha256;
                    link.Write(signer.SignData(payload));
                }
            }
        }

        private DsrTransport(bool host, int number, int slot, string config, IPEndPoint endpoint, string activation)
        {
            Check(slot >= 1 && slot <= 8 && !string.IsNullOrEmpty(config));
            cloud = true;
            owner = host;
            local = slot;
            Port = endpoint.Port;
            try
            {
                var client = new TcpClient(AddressFamily.InterNetwork);
                uplink = new Wire(client);
                sockets.Add(uplink);
                var pending = client.BeginConnect(endpoint.Address, Port, null, null);
                using (var wait = pending.AsyncWaitHandle)
                {
                    Check(wait.WaitOne(12000), "连接公网中转超时，请重试或切换 Tailscale。");
                    client.EndConnect(pending);
                }
                uplink.Secure();
                using (var sha = SHA256.Create()) settings = sha.ComputeHash(Encoding.UTF8.GetBytes(config));
                byte[] hello = new byte[41];
                Encoding.ASCII.GetBytes("SMR1").CopyTo(hello, 0);
                hello[4] = (byte)slot;
                BitConverter.GetBytes(number).CopyTo(hello, 5);
                settings.CopyTo(hello, 9);
                if (host) ProveHost(uplink, hello, activation);
                else uplink.Write(hello);
                using (var response = uplink.Read())
                {
                    int kind = response.ReadByte(), value = response.ReadInt32();
                    Consumed(response);
                    if (kind == 2)
                    {
                        if (value == 6) throw new ActivationRequired();
                        if (value == 7) throw new InvalidDataException("该授权已有房间，请先关闭原房间。");
                        if (value == 8) throw new InvalidDataException("请更新到支持房主授权的版本。");
                        var reasons = new[] { "连接失败", "服务器已满，请稍后再试。", "房间码无效或已过期。",
                            "正在练习，请等本轮结束。", "请检查 DLL 版本、预设和攻略是否相同。", "职能已被占用。" };
                        throw new InvalidDataException(reasons[value >= 1 && value <= 5 ? value : 0]);
                    }
                    Check(kind == 1 && value >= 100000 && value <= 999999 && (host || number == value));
                    RoomCode = value.ToString("D6");
                }
                using (var roster = uplink.Read()) HostMessage(roster);
                Check(mask != 0);
                Worker(ReceiveFromHost);
            }
            catch { Dispose(); throw; }
        }

        private void Accept()
        {
            try
            {
                while (!closed)
                {
                    var socket = listener.AcceptTcpClient();
                    var address = ((IPEndPoint)socket.Client.RemoteEndPoint).Address;
                    var wire = new Wire(socket);
                    bool keep;
                    lock (gate) keep = !closed && Allowed(address) && sockets.Count < 16 && sockets.Add(wire);
                    if (keep) Worker(() => ReceiveFromGuest(wire));
                    else wire.Close();
                }
            }
            catch (Exception ex) { Fail("监听已停止：" + ex.Message); }
        }

        private void ReceiveFromGuest(Wire wire)
        {
            int slot = 0;
            try
            {
                wire.Authenticate(secret, true);
                byte[] expected;
                using (var request = wire.Read())
                {
                    Check((Op)request.ReadByte() == Op.Join);
                    slot = request.ReadByte();
                    expected = request.ReadBytes(32);
                    Consumed(request);
                }
                string reject = null;
                lock (gate)
                {
                    Check(!closed && slot >= 1 && slot <= 8);
                    if (current != 0) reject = "房间正在练习，请等待本轮结束。";
                    else if ((mask & (1 << slot)) != 0) reject = "职能已被占用，请选择其他职能。";
                    else if (!Equal(settings, expected)) reject = "练习版本、预设或选项与房主不一致。";
                    else
                    {
                        guests.Add(slot, wire);
                        mask |= 1 << slot;
                        Broadcast(Packet(Op.Roster, w => w.Write(mask)));
                    }
                }
                if (reject != null)
                {
                    wire.Write(Packet(Op.Denied, w => w.Write(reject)));
                    return;
                }
                wire.Run(120, r => GuestMessage(slot, r));
            }
            catch (Exception) { /* A failed handshake must not disturb an active round. */ }
            finally
            {
                lock (gate)
                {
                    sockets.Remove(wire);
                    Wire registered;
                    if (!closed && guests.TryGetValue(slot, out registered) && wire == registered)
                    {
                        guests.Remove(slot);
                        mask &= ~(1 << slot);
                        if (current != 0) End("队友离开，本轮取消。");
                        Broadcast(Packet(Op.Roster, w => w.Write(mask)));
                    }
                }
                wire.Close();
            }
        }

        private void ReceiveFromHost()
        {
            try { uplink.Run(1000, HostMessage); }
            catch (Exception) { Fail("房主连接已断开，请重新加入房间。"); }
        }

        private void UpdateRoster(int slots)
        {
            Check(current == 0 && (slots & ~AllSlots) == 0 && (slots & (1 << local)) != 0);
            mask = slots;
        }

        private static void Consumed(BinaryReader reader)
        {
            Check(reader.BaseStream.Position == reader.BaseStream.Length);
        }

        private static byte[] Packet(Op op, Action<BinaryWriter> payload)
        {
            using (var stream = new MemoryStream())
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write((byte)op);
                if (payload != null) payload(writer);
                return stream.ToArray();
            }
        }

        private void Broadcast(byte[] frame, int skip = 0)
        {
            foreach (var member in guests)
                if (member.Key != skip) member.Value.Enqueue(frame);
        }

        // 15: host plan chunks, 16: human cast to host, 17: host replay, 18: verdict.
        private readonly ConcurrentQueue<byte[]> support = new ConcurrentQueue<byte[]>();
        internal bool IsOwner { get { return owner; } }
        internal byte[] TakeSupport(int round)
        {
            byte[] data;
            lock(gate) return current==round && support.TryDequeue(out data) ? data : null;
        }
        internal void SendSupport(int round, byte kind, byte[] payload)
        {
            lock(gate){
                if(current!=round || closed || probe)return;
                Check(kind>=15 && kind<=18 && (kind==16)!=owner && (kind==15)!=playing &&
                    payload.Length>0 && payload.Length<=600);
                byte[] packet=Packet((Op)kind,w=>{w.Write(round);w.Write((byte)local);w.Write(payload);});
                if(owner&&!cloud)Broadcast(packet);
                else uplink.Enqueue(packet);
            }
        }
        private void ReceiveSupport(int round,byte kind,int sender,BinaryReader reader)
        {
            byte slot=reader.ReadByte();
            var bytes=reader.ReadBytes(601);
            if(round!=current)return;
            Check(!probe && (kind==15)!=playing && (kind==16)==owner &&
                slot>=1 && slot<=8 && (mask&(1<<slot))!=0 && slot!=local &&
                (sender==0 || sender==slot) && bytes.Length>0 && bytes.Length<=600 && support.Count<256);
            support.Enqueue(Packet((Op)kind,w=>{w.Write(slot);w.Write(bytes);}));
        }

        private void GuestMessage(int slot, BinaryReader reader)
        {
            var kind = (Op)reader.ReadByte();
            int round = reader.ReadInt32();
            lock (gate)
            {
                Check(!closed && round > 0);
                if ((byte)kind==16) ReceiveSupport(round,16,slot,reader);
                else if (kind == Op.Pose) ReadPose(reader, round, slot);
                else if (kind == Op.Chapter)
                {
                    int chapter = reader.ReadInt32();
                    Consumed(reader);
                    if (round == current && playing && !probe) Arrive(slot, chapter);
                }
                else
                {
                    Consumed(reader);
                    Check(kind == Op.Ready || kind == Op.Cancel || kind == Op.ProbeAck);
                    if (round != current) return;
                    if (kind == Op.Ready) MarkReady(slot);
                    else if (kind == Op.ProbeAck) MarkProbe(slot);
                    else End("队友取消了练习。");
                }
            }
        }

        private void HostMessage(BinaryReader reader)
        {
            var kind = (Op)reader.ReadByte();
            int value = reader.ReadInt32();
            lock (gate)
            {
                Check(!closed && value > 0);
                switch (kind)
                {
                    case (Op)15: case (Op)16: case (Op)17: case (Op)18:
                        ReceiveSupport(value,(byte)kind,0,reader);
                        break;
                    case (Op)14:
                        Check(cloud);
                        Notify("INFO 请至少邀请一名队友。");
                        break;
                    case Op.Roster:
                        UpdateRoster(value);
                        break;
                    case Op.Prepare:
                        int seed = reader.ReadInt32();
                        Check(current == 0 && value > sequence && seed >= 0 && mask == reader.ReadInt32());
                        sequence = value;
                        Prepare(seed);
                        break;
                    case Op.Go:
                        Check(value == current && !playing);
                        Start();
                        break;
                    case Op.End:
                        Check(value == current);
                        End(reader.ReadString());
                        break;
                    case Op.Pose:
                        ReadPose(reader, value, 0);
                        break;
                    case Op.Chapter:
                        int chapter = reader.ReadInt32();
                        Check(value == current && playing && !probe && chapter > releasedChapter && chapter <= 64);
                        releasedChapter = chapter;
                        break;
                    default: throw new InvalidDataException();
                }
                Consumed(reader);
            }
        }

        private void Notify(string message)
        {
            if (events.Count < 128) events.Enqueue(message);
            else if (error == null) error = "联机消息积压，请重新进入房间。";
        }

        internal void Begin() { OpenRound(false); }
        internal void BeginProbe() { OpenRound(true); }

        private void OpenRound(bool testOnly)
        {
            lock (gate)
            {
                if (!owner || closed || current != 0) return;
                if (cloud) { uplink.Enqueue(new byte[] { 13, (byte)(testOnly ? 1 : 0) }); return; }
                if (guests.Count == 0) { Notify("INFO 请至少邀请一名队友。"); return; }
                // Seed zero reserves a connectivity test that never invokes the game.
                int seed = testOnly ? 0 : (BitConverter.ToInt32(RandomBytes(4), 0) & 0x3fffffff) + 1;
                sequence++;
                Prepare(seed);
                Broadcast(Packet(Op.Prepare, w => { w.Write(current); w.Write(seed); w.Write(mask); }));
            }
        }

        private void Prepare(int seed)
        {
            byte[] discarded;
            while(support.TryDequeue(out discarded)) {}
            current = sequence;
            probe = seed == 0;
            acknowledgements = 0;
            arrivals = nextChapter = releasedChapter = 0;
            ready = 0;
            preparingAt = Stopwatch.GetTimestamp();
            lastPoseAt = 0;
            Array.Clear(positions, 0, positions.Length);
            Notify("PREPARE " + current + " " + seed + " " + mask);
        }

        private void CheckPrepare(object state)
        {
            lock (gate)
            {
                if (!closed && current != 0 && !playing &&
                    Stopwatch.GetTimestamp() - preparingAt > ReadyTimeout * Stopwatch.Frequency)
                    End("等待队友就绪超时。");
                if (!closed && current != 0 && playing && probe &&
                    Stopwatch.GetTimestamp() - preparingAt > 12 * Stopwatch.Frequency)
                    End("走位测试超时，未收到全员确认。");
            }
        }

        internal void Ready(int round)
        {
            lock (gate)
            {
                if (closed || current == 0 || current != round || playing) return;
                if (owner && !cloud) MarkReady(local);
                else uplink.Enqueue(Packet(Op.Ready, w => w.Write(round)));
            }
        }

        private void MarkReady(int slot)
        {
            ready |= 1 << slot;
            if (ready != mask || playing) return;
            Broadcast(Packet(Op.Go, w => w.Write(current)));
            Start();
        }

        private void Start()
        {
            playing = true;
            preparingAt = Stopwatch.GetTimestamp();
            Notify("GO " + current);
        }

        internal void ConfirmProbe(int round)
        {
            lock (gate)
            {
                if (closed || current != round || !playing || !probe) return;
                if (owner && !cloud) MarkProbe(local);
                else uplink.Enqueue(Packet(Op.ProbeAck, w => w.Write(round)));
            }
        }

        // A route retires its old scene independently. Do not start the next countdown
        // until all peers have completed that same cleanup.
        internal void ChapterReady(int round, int chapter)
        {
            lock (gate)
            {
                if (closed || current != round || !playing || probe) return;
                if (owner && !cloud) Arrive(local, chapter);
                else uplink.Enqueue(Packet(Op.Chapter, w => { w.Write(round); w.Write(chapter); }));
            }
        }

        private void Arrive(int slot, int chapter)
        {
            if (chapter <= releasedChapter || chapter > 64 || (arrivals != 0 && nextChapter != chapter))
            {
                End("连练进度不一致，本轮已停止。");
                return;
            }
            nextChapter = chapter;
            arrivals |= 1 << slot;
            if (arrivals != mask) return;
            arrivals = 0;
            Broadcast(Packet(Op.Chapter, w => { w.Write(current); w.Write(chapter); }));
            releasedChapter = chapter;
        }

        private void MarkProbe(int slot)
        {
            if (!playing || !probe) return;
            acknowledgements |= 1 << slot;
            if (acknowledgements == mask) End("走位测试通过，全员均已收到其他人的测试坐标。");
        }

        internal void Abort(int round)
        {
            lock (gate)
            {
                if (closed || current == 0 || current != round) return;
                if (owner && !cloud) End("房主取消了练习。");
                else uplink.Enqueue(Packet(Op.Cancel, w => w.Write(round)));
            }
        }

        internal void Finish(int round, string result)
        {
            lock (gate)
            {
                if (closed || !owner || !playing || current != round) return;
                if (cloud) uplink.Enqueue(Packet(Op.End, w => { w.Write(round); w.Write(result); }));
                else End(result);
            }
        }

        private void End(string result)
        {
            if (string.IsNullOrWhiteSpace(result) || Encoding.UTF8.GetByteCount(result) > 512 ||
                result.IndexOfAny(new[] { '\n', '\r', '\0' }) >= 0) result = "练习结束。";
            if (owner) Broadcast(Packet(Op.End, w => { w.Write(current); w.Write(result); }));
            Notify("END " + current + " " + result);
            current = 0;
            playing = false;
        }

        private static bool Valid(float x, float y, float z, float heading)
        {
            return Math.Abs(x) <= 4096 && Math.Abs(y) <= 4096 && Math.Abs(z) <= 4096 && Math.Abs(heading) <= 16;
        }

        private static byte[] Position(int round, int slot, float x, float y, float z, float h)
        {
            return Packet(Op.Pose, w =>
            {
                w.Write(round); w.Write((byte)slot);
                w.Write(x); w.Write(y); w.Write(z); w.Write(h);
            });
        }

        internal void SendPose(int round, float x, float y, float z, float heading)
        {
            lock (gate)
            {
                if (closed || !playing || current != round || !Valid(x, y, z, heading)) return;
                long now = Stopwatch.GetTimestamp();
                if (now - lastPoseAt < Stopwatch.Frequency / 60) return;
                lastPoseAt = now;
                var packet = Position(round, local, x, y, z, heading);
                if (owner && !cloud) Broadcast(packet);
                else uplink.Enqueue(packet);
            }
        }

        private void ReadPose(BinaryReader r, int round, int sender)
        {
            int slot = r.ReadByte();
            float x = r.ReadSingle(), y = r.ReadSingle(), z = r.ReadSingle(), h = r.ReadSingle();
            Consumed(r);
            Check(slot >= 1 && slot <= 8 && slot != local && (mask & (1 << slot)) != 0 &&
                (sender == 0 || slot == sender) && Valid(x, y, z, h));
            if (round != current || !playing) return;
            Volatile.Write(ref positions[slot], new DsrPose(round, x, y, z, h));
            if (owner && !cloud) Broadcast(Position(round, slot, x, y, z, h), sender);
        }

        private void Fail(string message)
        {
            if (closed) return;
            error = message;
            Dispose();
        }

        public void Dispose()
        {
            Wire[] all;
            lock (gate)
            {
                if (closed) return;
                closed = true;
                mask = 0;
                all = new Wire[sockets.Count];
                sockets.CopyTo(all);
            }
            if (deadline != null) deadline.Dispose();
            if (listener != null) listener.Stop();
            foreach (var channel in all) channel.Close();
        }

        private static bool Equal(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }

        // Tailscale supplies encryption. Derive a separate MAC key in each
        // direction for each session, and authenticate a strictly ordered stream.
        private sealed class Wire
        {
            private readonly TcpClient socket;
            private readonly BlockingCollection<byte[]> output = new BlockingCollection<byte[]>(256);
            private Stream stream;
            private bool secure;

            internal void Secure()
            {
                socket.NoDelay = true;
                socket.SendTimeout = socket.ReceiveTimeout = 10000;
                var tls = new SslStream(socket.GetStream(), false, (sender, cert, chain, errors) =>
                {
                    if (cert == null) return false;
                    using (var hash = SHA256.Create())
                        return BitConverter.ToString(hash.ComputeHash(cert.GetRawCertData())).Replace("-", "") == Certificate;
                });
                tls.AuthenticateAsClient(RelayAddress, null, SslProtocols.Tls12, false);
                stream = tls;
                secure = true;
            }
            private byte[] signing, verifying;
            private long outgoing, incoming;
            private int stopped;
            private volatile bool overflow;

            internal Wire(TcpClient socket) { this.socket = socket; }

            internal void Authenticate(byte[] password, bool server)
            {
                socket.NoDelay = true;
                socket.SendTimeout = 3000;
                socket.ReceiveTimeout = 7000;
                stream = socket.GetStream();
                byte[] own = RandomBytes(24);
                stream.Write(own, 0, own.Length);
                byte[] remote = Receive(own.Length);
                byte[] context = new byte[50];
                context[0] = 1; // protocol revision
                Buffer.BlockCopy(server ? own : remote, 0, context, 2, own.Length);
                Buffer.BlockCopy(server ? remote : own, 0, context, 26, own.Length);
                using (var kdf = new HMACSHA256(password))
                {
                    context[1] = (byte)(server ? 1 : 0);
                    signing = kdf.ComputeHash(context);
                    context[1] ^= 1;
                    verifying = kdf.ComputeHash(context);
                }
            }

            private byte[] Receive(int count)
            {
                byte[] buffer = new byte[count];
                int have = 0;
                long start = Stopwatch.GetTimestamp();
                while (have < count)
                {
                    int n = stream.Read(buffer, have, count - have);
                    if (n == 0) throw new EndOfStreamException("房间连接已关闭，请核对地址、版本和房间码。");
                    have += n;
                    Check(Stopwatch.GetTimestamp() - start < 8 * Stopwatch.Frequency, "接收超时。");
                }
                return buffer;
            }

            internal void Write(byte[] data)
            {
                if (secure)
                {
                    var record = new byte[data.Length + 2];
                    BitConverter.GetBytes((ushort)data.Length).CopyTo(record, 0);
                    data.CopyTo(record, 2);
                    stream.Write(record, 0, record.Length);
                    return;
                }
                byte[] frame = new byte[10 + data.Length + 32];
                Buffer.BlockCopy(BitConverter.GetBytes((ushort)data.Length), 0, frame, 0, 2);
                Buffer.BlockCopy(BitConverter.GetBytes(++outgoing), 0, frame, 2, 8);
                Buffer.BlockCopy(data, 0, frame, 10, data.Length);
                using (var hmac = new HMACSHA256(signing))
                    Buffer.BlockCopy(hmac.ComputeHash(frame, 2, 8 + data.Length), 0, frame, 10 + data.Length, 32);
                stream.Write(frame, 0, frame.Length);
            }

            internal BinaryReader Read()
            {
                int size = BitConverter.ToUInt16(Receive(2), 0);
                Check(size > 0 && size <= 1024);
                if (secure) return new BinaryReader(new MemoryStream(Receive(size), false), new UTF8Encoding(false, true));
                byte[] content = Receive(8 + size);
                byte[] tag = Receive(32);
                using (var hmac = new HMACSHA256(verifying))
                    Check(Equal(tag, hmac.ComputeHash(content)) && BitConverter.ToInt64(content, 0) == ++incoming);
                return new BinaryReader(new MemoryStream(content, 8, size, false), new UTF8Encoding(false, true));
            }

            internal void Enqueue(byte[] payload)
            {
                if (!output.TryAdd(payload)) overflow = true;
            }

            internal void Run(int limit, Action<BinaryReader> onPacket)
            {
                Worker(WriteLoop);
                long since = Stopwatch.GetTimestamp();
                int count = 0;
                while (Volatile.Read(ref stopped) == 0)
                {
                    using (var r = Read())
                    {
                        long now = Stopwatch.GetTimestamp();
                        if (now - since >= Stopwatch.Frequency) { since = now; count = 0; }
                        Check(++count <= limit);
                        if (r.BaseStream.Length == 1) Check((Op)r.ReadByte() == Op.Pulse);
                        else onPacket(r);
                    }
                }
                throw new EndOfStreamException();
            }

            private void WriteLoop()
            {
                try
                {
                    var pulse = Packet(Op.Pulse, null);
                    while (Volatile.Read(ref stopped) == 0 && !overflow)
                    {
                        byte[] frame;
                        Write(output.TryTake(out frame, 1000) ? frame : pulse);
                    }
                }
                catch (Exception) { /* Closing the socket wakes the receive loop. */ }
                finally { Close(); }
            }

            internal void Close()
            {
                if (Interlocked.Exchange(ref stopped, 1) == 0) socket.Close();
            }
        }
    }
}
