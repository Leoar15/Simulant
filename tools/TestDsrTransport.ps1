#requires -Version 5.1
# The test compiles only Transport.cs and uses ephemeral loopback sockets.
# Run with Windows PowerShell to exercise the .NET Framework implementation.
[CmdletBinding()]param([ValidateRange(1,300)][int]$Seconds = 3)
$ErrorActionPreference = 'Stop'
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot '../Simulant/Multiplayer/Transport.cs'))
$test = @'
namespace Simulant.Multiplayer
{
    public static class DsrTransportTest
    {
        private static int assertions;
        private static readonly IPAddress Address = IPAddress.Loopback;
        private static readonly string Config = new string('A',64);

        private static void Expect(bool value, string message)
        {
            if (!value) throw new Exception(message);
            assertions++;
        }

        private static void Wait(Func<bool> condition, string label)
        {
            var deadline = Stopwatch.StartNew();
            while (!condition())
            {
                if (deadline.ElapsedMilliseconds > 4000) throw new TimeoutException(label);
                Thread.Sleep(5);
            }
            assertions++;
        }

        private static void Reject(Func<DsrTransport> action, string label)
        {
            try { using (action()) { } }
            catch (IOException) { assertions++; return; }
            catch (InvalidDataException) { assertions++; return; }
            throw new Exception("Unexpected acceptance: " + label);
        }

        private static string Next(DsrTransport room, string prefix)
        {
            string text = null;
            Wait(() => room.TryRead(out text), "Missing " + prefix + " " + room.Error);
            Expect(text.StartsWith(prefix, StringComparison.Ordinal), "Expected " + prefix + ", got " + text);
            return text;
        }

        private static void Quiet(DsrTransport room)
        {
            string ignored;
            Expect(!room.TryRead(out ignored) && room.Error == null, "Unexpected event: " + ignored + room.Error);
        }

        private static void Start(List<DsrTransport> team, int round, int slots)
        {
            team[0].Begin();
            string expected = null;
            foreach (var p in team)
            {
                string message = Next(p, "PREPARE " + round + " ");
                if (expected == null) expected = message;
                Expect(expected == message && int.Parse(message.Split(' ')[3]) == slots, "Different preparation");
                Expect(int.Parse(message.Split(' ')[2]) > 0, "Bad random seed");
                for (int slot = 1; slot <= 8; slot++) Expect(p.Pose(slot) == null, "Previous round carried over");
            }
            for (int i = 0; i < team.Count-1; i++) team[i].Ready(round);
            team[0].Ready(round);
            team[team.Count-1].Ready(round+1);
            Thread.Sleep(50);
            foreach (var p in team) Quiet(p);
            team[team.Count-1].Ready(round);
            foreach (var p in team) Next(p, "GO " + round);
        }

        public static int Exercise(int seconds)
        {
            assertions = 0;
            string key = DsrTransport.NewCode();
            Expect(key.Length == 32 && key != DsrTransport.NewCode(), "Room secret");
            Reject(() => DsrTransport.Host(IPAddress.Any,0,key,1,Config), "wildcard");
            Reject(() => DsrTransport.Host(IPAddress.IPv6Loopback,0,key,1,Config), "IPv6");
            Reject(() => DsrTransport.Host(Address,0,"123",1,Config), "short key");
            Reject(() => DsrTransport.Host(Address,0,key,9,Config), "bad slot");
            Reject(() => DsrTransport.Join(IPAddress.Parse("100.128.0.1"),1,key,1,Config), "outside tailnet range");
            var team = new List<DsrTransport>();
            try
            {
                var host = DsrTransport.Host(Address,0,key,1,Config);
                team.Add(host);
                host.Begin();
                Next(host, "INFO ");
                int port = host.Port;
                Reject(() => DsrTransport.Join(Address,port,key,1,Config), "host slot");
                Reject(() => DsrTransport.Join(Address,port,key,2,"other"), "incompatible options");
                Reject(() => DsrTransport.Join(Address,port,DsrTransport.NewCode(),2,Config), "wrong code");
                var other = DsrTransport.Join(Address,port,key.ToLowerInvariant(),8,Config);
                team.Add(other);
                Reject(() => DsrTransport.Join(Address,port,key,8,Config), "guest slot");
                other.Begin();
                Quiet(host);
                Start(team,1,258);
                Reject(() => DsrTransport.Join(Address,port,key,3,Config), "join while playing");
                Reject(() => DsrTransport.Join(Address,port,key,8,Config), "duplicate while playing");
                other.Finish(1,"not allowed");
                other.SendPose(1,float.NaN,0,0,0);
                other.SendPose(1,1,1,1,float.PositiveInfinity);
                Thread.Sleep(80);
                Quiet(host);
                Expect(host.Pose(8) == null, "Bad position accepted");
                host.SendPose(1,101,2,99,-1.5f);
                other.SendPose(1,102,3,100,0.5f);
                Wait(() => host.Pose(8) != null && other.Pose(1) != null, "Bidirectional poses");
                Expect(host.Pose(8).Heading == 0.5f && other.Pose(1).X == 101, "Pose values wrong");
                other.Abort(1);
                foreach (var p in team) Next(p,"END 1 ");
                for (int i = 2; i < 8; i++) team.Add(DsrTransport.Join(Address,port,key,i,Config));
                foreach (var p in team) Wait(() => p.Mask == 510, "Roster not delivered");
                Start(team,2,510);
                CheckChapter(team, 2, 0, 2);
                CheckChapter(team, 2, 2, 3);
                var watch = Stopwatch.StartNew();
                int frame = 0;
                while (watch.ElapsedMilliseconds < seconds*1000)
                {
                    ++frame;
                    for (int i=0; i<8; i++)
                    {
                        int slot = i == 0 ? 1 : i == 1 ? 8 : i;
                        team[i].SendPose(2,slot,frame % 1000,-slot,slot/10f);
                        Quiet(team[i]);
                    }
                    Thread.Sleep(40);
                }
                for (int i=0; i<8; ++i)
                {
                    int me = i == 0 ? 1 : i == 1 ? 8 : i;
                    var peer = team[i];
                    Expect(peer.Pose(me) == null, "Own slot looped back");
                    for (int j=1; j<=8; j++)
                    {
                        if (j == me) continue;
                        Wait(() => peer.Pose(j) != null && peer.Pose(j).Y == frame % 1000, "Missing final pose");
                        var pos = peer.Pose(j);
                        Expect(pos.X == j && pos.Z == -j && pos.Round == 2 && pos.Heading == j/10f &&
                            pos.At <= Stopwatch.GetTimestamp(), "Pose ownership or values differ");
                    }
                }
                host.Finish(2,"finish 3 \u7ec3\u4e60");
                foreach (var p in team) Next(p,"END 2 finish 3 \u7ec3\u4e60");
                Start(team,3,510);
                host.Abort(2);
                Quiet(host);
                other.Dispose();
                team.Remove(other);
                foreach (var p in team)
                {
                    Next(p,"END 3 ");
                    Wait(() => p.Mask == 254, "Drop roster");
                }
                Start(team,4,254);
                host.Abort(4);
                foreach (var p in team) Next(p,"END 4 ");
                host.Begin();
                foreach (var p in team) Next(p,"PREPARE 5 ");
                team[2].Abort(5);
                foreach (var p in team) Next(p,"END 5 ");
                Start(team,6,254);
                team[0].ChapterReady(6,2);
                team[1].ChapterReady(6,3);
                foreach (var p in team) Next(p,"END 6 ");
                host.Dispose();
                for (int i=1; i<team.Count; i++) Wait(() => team[i].Error != null, "Host disconnect");
            }
            finally { foreach (var p in team) p.Dispose(); }
            return assertions;
        }

        private static void CheckChapter(List<DsrTransport> team, int sequence, int previous, int chapter)
        {
            for (int i=1;i<team.Count;i++) team[i].ChapterReady(sequence,chapter);
            Thread.Sleep(60);
            foreach (var p in team) Expect(p.ReleasedChapter == previous, "Early chapter transition");
            team[0].ChapterReady(sequence,chapter);
            foreach (var p in team) Wait(() => p.ReleasedChapter == chapter, "Chapter not released");
        }
    }
}
'@
Add-Type -TypeDefinition ($source + [Environment]::NewLine + $test)
$checks = [Simulant.Multiplayer.DsrTransportTest]::Exercise($Seconds)
"PASS $checks checks. Loopback TCP, 2 and 8 players, $Seconds seconds at 25 Hz, 6 rounds including chapter barriers."
