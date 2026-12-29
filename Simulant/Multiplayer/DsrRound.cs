using Simulant.Content.U6a.Presets;
using Simulant.Core;
using Simulant.Simulation;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Simulant.Multiplayer
{
    internal sealed class DsrSettings
    {
        private static readonly string[] Roles = { "", "MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4" };
        private static readonly string[] Personal = {
            "Mark", "SecondMark", "MyDuty", "SwordDuty", "MyNumber", "MyMark", "MyDoom", "Duty", "InterruptTask"
        };

        internal static string Role(int slot) => Roles[slot];
        internal readonly int Slot;
        internal readonly string Config;
        internal readonly string Summary;
        internal static bool Supports(SimPresetBase preset) =>
            preset is DsrGuidePreset && preset.IsImplemented && preset.TerritoryId == 968;

        internal DsrSettings(SimPresetBase preset)
        {
            if (!Supports(preset)) throw new InvalidOperationException("请先选一个绝龙诗练习预设。");
            var options = preset.Options;
            bool moogle = options.Single(o => o.PropertyName == "UseMoogleGuide").GetValue<bool>();
            Slot = options.Single(o => o.PropertyName == "PlayerSlot").GetValue<int>();
            if (Slot < 1 || Slot > 8)
                throw new InvalidOperationException("请在「自身职能」中明确选 MT 到 D4 之一。");
            // Include the actual build as well as all shared options. No account or character identifiers.
            var key = new StringBuilder(typeof(DsrSettings).Module.ModuleVersionId.ToString("N"));
            key.Append('|').Append(preset.GetType().FullName);
            foreach (var opt in options)
            {
                string name = opt.PropertyName;
                if (string.IsNullOrEmpty(name) || name == "PlayerSlot") continue;
                if (preset is 骑神至龙威连练 && name == "RetryMode") continue;
                if(preset is 全程减伤奶轴 && (name=="StartPhase"||name=="PhaseCooldown"||name=="Scenery"))continue;
                if(preset is DsrSupportPreset && (name=="SupportPath" || name=="Coverage" || name.StartsWith("Job",StringComparison.Ordinal)))continue;
                if ((preset is P7Preset || preset is P7减伤奶轴) && moogle &&
                    (name == "BaitOrder" || name == "FireStrategy" || name == "TowerGroups")) continue;
                if (name == "Hints" || name == "Guidance" || name == "ShowDirection" || name == "ShowHints") continue;
                if (Personal.Contains(name) && opt.GetValue<int>() != 0)
                    throw new InvalidOperationException(name == "InterruptTask"
                        ? "联机时请将天火后打断设为默认的 D3 分工。"
                        : "联机时请将个人点名、顺位和分工设为随机。");
                string value = opt.SerializeValue() ?? "";
                key.Append('|').Append(name).Append('=').Append(value.Length).Append(':').Append(value);
            }
            using (var hash = SHA256.Create())
                Config = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(key.ToString()))).Replace("-", "");
            Summary = preset.Name + "   ·   " + Role(Slot) + "   ·   " +
                (moogle ? "莫古力" : "原版");
        }
    }

    // One instance per attempt. The transport exchanges data only. All actor reads and writes run
    // on the session scheduler, under its root scope so chapter retirement cannot stop the link.
    internal sealed class DsrRound
    {
        private readonly DsrTransport _wire;
        internal readonly int Number, Slot, Mask;
        internal volatile bool Go;
        internal volatile string Failure;
        internal volatile int Seen;
        internal int Mistakes => Volatile.Read(ref _mistakes);
        private int _mistakes;
        private long _started;
        private int _probeFrames;
        private bool _confirmed;
        private volatile DsrPose _lastLocal;
        internal volatile bool WaitingForChapter;
        internal volatile string CourseStatus;
        private readonly DsrPose[] _last = new DsrPose[9];
        internal void RecordMistake() => Interlocked.Increment(ref _mistakes);

        internal DsrRound(DsrTransport wire, int number, int slot, int mask)
        {
            if (slot < 1 || slot > 8 || number <= 0 || (mask & ~510) != 0 ||
                (mask & (1 << slot)) == 0 || mask == (1 << slot))
                throw new InvalidOperationException("联机队伍无效。");
            _wire = wire ?? throw new ArgumentNullException(nameof(wire));
            Number = number;
            Slot = slot;
            Mask = mask;
        }

        internal bool Owner=>_wire.IsOwner;
        internal AiMovementMode MovementMode { get; private set; }
        internal int? ChallengeStart { get; private set; }
        internal int HostSlot { get; private set; }
        internal byte[] Take()=>_wire.TakeSupport(Number);
        internal void Send(byte kind,byte[] payload)=>_wire.SendSupport(Number,kind,payload);
        internal bool IsRemote(int slot) => slot != Slot && slot >= 1 && slot <= 8 && (Mask & (1 << slot)) != 0;

        // 走位模式属于本轮房主设置。第一帧由房主通过准备通道发出，后续帧仍留给减奶表。
        // 0xFF 与表格分片编号不重叠。队员的本地设置只在单人或自己建房时生效。
        // 只有 P2–P7 连续挑战多一个段号。其他预设（含全程减奶）沿用原帧。
        internal async Task SyncMovementMode(AiMovementMode local, Func<bool> active, int? challengeStart)
        {
            const byte header = 0xFF;
            if (Owner)
            {
                if (!Enum.IsDefined(typeof(AiMovementMode), local))
                    throw new InvalidOperationException("AI 走位模式无效。");
                if (challengeStart.HasValue && DsrRoutePlan.ChallengeName(challengeStart.Value) == null)
                    throw new InvalidOperationException("连续挑战起始段无效。");
                HostSlot = Slot;
                MovementMode = local;
                ChallengeStart = challengeStart;
                Send(15, challengeStart.HasValue
                    ? new byte[] { header, (byte)local, (byte)challengeStart.Value }
                    : new byte[] { header, (byte)local });
                return;
            }

            var timer = Stopwatch.StartNew();
            while (active() && timer.Elapsed.TotalSeconds < 25)
            {
                var packet = Take();
                if (packet == null) { await Task.Delay(25); continue; }
                if (packet.Length != (challengeStart.HasValue ? 5 : 4) || packet[0] != 15 || !IsRemote(packet[1]) || packet[2] != header ||
                    !Enum.IsDefined(typeof(AiMovementMode), (AiMovementMode)packet[3]))
                    throw new InvalidOperationException("房主的联机设置无效，请检查插件版本。");
                if (challengeStart.HasValue)
                {
                    if (DsrRoutePlan.ChallengeName(packet[4]) == null)
                        throw new InvalidOperationException("房主的连续挑战起始段无效。");
                    ChallengeStart = packet[4];
                }
                HostSlot = packet[1];
                MovementMode = (AiMovementMode)packet[3];
                return;
            }
            throw new InvalidOperationException("未收到房主的 AI 走位设置。");
        }

        // 仅房主在 END 后、下一次 PREPARE 前读取。单机结算可能先于其他人，
        // 因此以全员通过的转场为准。测试走位、准备失败都不覆盖旧断点。
        internal int ChallengeCheckpoint(int previous)
        {
            if (!Owner || !Go || !ChallengeStart.HasValue) return previous;
            int released = _wire.ReleasedChapter;
            if (released == DsrRoutePlan.Final + 2) return 0;
            int chapter = released - 1;
            return chapter > ChallengeStart.Value && DsrRoutePlan.ChallengeName(chapter) != null
                ? chapter : ChallengeStart.Value;
        }

        internal void WaitForChapter(SimSession session, SimScheduler clock, int chapter, Action proceed)
        {
            long since = Stopwatch.GetTimestamp();
            WaitingForChapter = true;
            _wire.ChapterReady(Number, chapter);
            void Check()
            {
                if (!session.IsCurrentAttempt(clock) || session.Result.HasValue || Failure != null) return;
                if (_wire.ReleasedChapter == chapter)
                {
                    WaitingForChapter = false;
                    proceed();
                }
                else if (Age(since) > 30) Failure = "等待队友转场超时。";
                else clock.ScheduleAfter(.05, Check, "等待连练转场", false, clock.RootScope);
            }
            Check();
        }

        // A guest can finish before the host. Do not touch actors after local cleanup.
        internal void HoldFinalPose()
        {
            var pose = _lastLocal;
            if (pose != null) _wire.SendPose(Number, pose.X, pose.Y, pose.Z, pose.Heading);
        }

        // Exercise the same pose routing and validation as a real session, with synthetic positions only.
        internal void Probe()
        {
            if (!Go) return;
            ExchangePose(new Vector3(100 + Slot, 100 + (float)Math.Sin(_probeFrames * .1), 0), 0,
                (slot, sample) =>
                {
                    if (sample.X != 100 + slot || Math.Abs(sample.Y - 100) > 1.01 || sample.Z != 0 || sample.Heading != 0)
                        throw new InvalidOperationException("测试走位与职能不一致。");
                });
            if (Seen == Mask && ++_probeFrames >= 30 && !_confirmed)
            {
                _confirmed = true;
                _wire.ConfirmProbe(Number);
            }
        }

        internal void WaitForParty(PluginHost host, SimSession session, SimScheduler clock,
            SimEntityManager manager, int localSlot, Action proceed)
        {
            if (Slot != localSlot || manager.Party.Count != 8 || session.LinkedRound != this)
                throw new InvalidOperationException("预设职能与房间不一致。");
            VerifyParty(host, manager);
            _wire.Ready(Number);

            void Check()
            {
                if (!session.IsCurrentAttempt(clock) || session.Result.HasValue || Failure != null) return;
                if (!Go)
                {
                    clock.ScheduleAfter(.02, Check, "等待联机队伍", false, clock.RootScope);
                    return;
                }
                if (!InWorld(host)) { Failure = "模拟区域已变更"; return; }
                _started = Stopwatch.GetTimestamp();
                proceed();
                clock.ScheduleAfter(.04, Exchange, "联机走位", false, clock.RootScope);
            }
            void Exchange()
            {
                if (!session.IsCurrentAttempt(clock) || session.Result.HasValue || Failure != null) return;
                try
                {
                    if (!InWorld(host) || _wire.Error != null || _wire.Mask != Mask)
                        throw new InvalidOperationException("连接或模拟区域已变更。");
                    VerifyParty(host, manager);
                    manager.SupportRun?.Pump();
                    var local = manager.Party[Slot - 1];
                    ExchangePose(local.Pos3D, local.Heading, (slot, sample) =>
                    {
                        var remote = manager.Party[slot - 1];
                        remote.Pos3D = new Vector3(sample.X, sample.Y, sample.Z);
                        remote.Heading = sample.Heading;
                    });
                }
                catch (Exception ex) { Failure = ex.Message; return; }
                clock.ScheduleAfter(.04, Exchange, "联机走位", false, clock.RootScope);
            }
            Check();
        }

        internal void ExchangePose(Vector3 pos, float h, Action<int, DsrPose> apply)
        {
            if (_started == 0) _started = Stopwatch.GetTimestamp();
            if (InArena(pos.X, pos.Y, pos.Z, h))
            {
                _lastLocal = new DsrPose(Number, pos.X, pos.Y, pos.Z, h);
                _wire.SendPose(Number, pos.X, pos.Y, pos.Z, h);
            }
            else if (Age(_started) > 5)
                throw new InvalidOperationException("本人已离开练习场地。");

            int active = 1 << Slot;
            for (int slot = 1; slot <= 8; slot++)
            {
                if (!IsRemote(slot)) continue;
                var sample = _wire.Pose(slot);
                if (sample == null || sample.Round != Number)
                {
                    if (Age(_started) > 8)
                        throw new InvalidOperationException("未收到 " + DsrSettings.Role(slot) + " 的走位。");
                    continue;
                }
                if (Age(sample.At) > 2)
                    throw new InvalidOperationException(DsrSettings.Role(slot) + " 的位置更新中断。");
                if (!InArena(sample.X, sample.Y, sample.Z, sample.Heading))
                    throw new InvalidOperationException("队友坐标超出练习场地。");
                if (sample != _last[slot])
                {
                    apply(slot, sample);
                    _last[slot] = sample;
                }
                active |= 1 << slot;
            }
            Seen = active;
        }

        private void VerifyParty(PluginHost host, SimEntityManager manager)
        {
            var me = host.EntityProvider.GetMyself();
            if (me == null || manager.Party.Count != 8 ||
                manager.Party[Slot - 1].Entity.Identity != me.Identity || !manager.Party[Slot - 1].IsActive)
                throw new InvalidOperationException("本机职能与当前队伍不一致。");
            for (int i = 1; i <= 8; i++)
            {
                if (!IsRemote(i)) continue;
                var member = manager.Party[i - 1];
                if (!member.IsRemoteParticipant || member.Manager != manager || !member.IsActive ||
                    member.BehaviorController == null || member.Entity.Identity.Slot == 0 || member.Id == me.Id)
                    throw new InvalidOperationException("队友槽位已失效。");
            }
        }
        internal static bool InWorld(PluginHost host) => host != null && !host.Disposed && host.FirewallEnabled &&
            !host.IsSwitchingTerritory && host.ZoneService?.IsInSimulatedTerritory == true && host.CurrentTerritoryId == 968;
        internal static bool InArena(float x, float y, float z, float h) =>
            Math.Abs(x - 100) <= 48 && Math.Abs(y - 100) <= 48 && Math.Abs(z) <= 12 && Math.Abs(h) <= 6.4f;
        private static double Age(long then) => (Stopwatch.GetTimestamp() - then) / (double)Stopwatch.Frequency;
    }
}
