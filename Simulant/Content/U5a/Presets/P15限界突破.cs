using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;

using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U5a.Presets
{
    [PhaseSelectionOrder(1.5)]
    internal sealed class P15限界突破 : SimPresetBase
    {
        public override int TerritoryId => 887;
        public override int Level => 80;
        public override string Name => "P1.5 一运麻将（限制器减档，1256 分组）";
        public override string Author => "本地练习";
        public override DateTime LastUpdated => new DateTime(2026, 12, 11);
        public override PhaseData Phase => U5a.P1转场;
        public override WaymarkLayout Waymarks => U5a.Waymarks;
        public override bool RestartOnWipe => true;
        public override Type SimLogicType => typeof(P15限界突破逻辑);
        public override string Description =>
            "1256 与 3478 分处两侧，随鹰式破坏炮顺时针移动。奇数引导阿尔法之剑，偶数承受超级摧毁者冲击。" +
            "每次剑与冲锋各由一人单独承受。可指定自己的号码和首炮轴，练习防击退与面向。失误时头顶显示叉号，练习会继续到正义飞踢。";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            new ComboBoxOption<int>(nameof(P15限界突破逻辑.PlayerSlot), "本人岗位", 1,
                new Map<int>{[1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"}),
            new ComboBoxOption<int>(nameof(P15限界突破逻辑.MyNumber), "本人号码", 0,
                new Map<int>{[0]="随机",[1]="1",[2]="2",[3]="3",[4]="4",[5]="5",[6]="6",[7]="7",[8]="8"}),
            new ComboBoxOption<int>(nameof(P15限界突破逻辑.StartAxis), "第一对鹰式破坏炮", 0,
                new Map<int>{[0]="随机",[1]="南北",[2]="东北／西南",[3]="东西",[4]="东南／西北"}),
            new ComboBoxOption<int>(nameof(P15限界突破逻辑.Guidance), "走位提示", 1,
                new Map<int>{[0]="仅显示原生号码",[1]="提示本人分组、出剑和冲锋"})
        };
    }

    internal sealed class P15限界突破逻辑 : SimLogicBase
    {
        [SimOption] public int PlayerSlot { get; set; }
        [SimOption] public int MyNumber { get; set; }
        [SimOption] public int StartAxis { get; set; }
        [SimOption] public int Guidance { get; set; }

        private const uint HawkBlaster = 0x4830;
        private const uint AlphaSword = 0x4834;
        private const uint BlasstyCharge = 0x4B4F;
        private const uint JusticeKick = 0x4854;
        internal const double MarkTime = 1.9, KickTime = 30.1, EndTime = 30.65;
        private static readonly Vector2 Park = new Vector2(156, 156);
        private static readonly string[] Compass = { "北","东北","东","东南","南","西南","西","西北" };
        private static readonly string[] Roles = { "MT","ST","H1","H2","D1","D2","D3","D4" };

        private TeaLimitCutPlan _plan;
        private int[] _numbers;
        private SimActor _chaser, _justice;
        private readonly SimActor[] _cannons = new SimActor[2];
        private Vector2 _swordOrigin;
        private float _swordHeading, _chargeHeading;
        private Vector2 _chargeEndpoint;
        private double _origin;
        private int _groupMistakes, _personalMistakes;
        internal int GroupMistakes => _groupMistakes;
        internal int PersonalMistakes => _personalMistakes;
        private int[] _outsideArena = Array.Empty<int>();
        private int MySlot => PlayerSlot - 1;
        private int MyMark => _numbers[MySlot];

        public P15限界突破逻辑(PluginHost host, SimPresetBase preset) : base(host, preset) { }

        protected override void BuildTimeline(SimTimeline timeline)
            => timeline.At(0, () => GeneratePartyMembers(PlayerSlot, PrepareActors), "准备限界突破小队");

        internal static int[] DrawNumbers(Random random, int self, int forced)
        {
            if (self < 0 || self >= 8 || forced < 0 || forced > 8) throw new ArgumentOutOfRangeException();
            var numbers = Enumerable.Range(1, 8).ToArray();
            for (int i = 7; i > 0; i--)
            {
                int other = random.Next(i + 1);
                int swap = numbers[i]; numbers[i] = numbers[other]; numbers[other] = swap;
            }
            if (forced != 0)
            {
                int other = Array.IndexOf(numbers, forced);
                numbers[other] = numbers[self]; numbers[self] = forced;
            }
            return numbers;
        }

        private void PrepareActors()
        {
            _groupMistakes = 0;
            _personalMistakes = 0;
            _outsideArena = Array.Empty<int>();
            _numbers = DrawNumbers(Random, MySlot, MyNumber);
            int octant = StartAxis == 0 ? Random.Next(4) : StartAxis - 1;
            _plan = new TeaLimitCutPlan(octant);
            var ready = WhenAllActorsReady(4, () => Scheduler.ScheduleAfter(.25, Begin, "限界突破就绪"));
            Spawn(0x2C4E, 9218, a =>
            {
                _chaser = a;
                HideChaser();
            }, ready);
            Spawn(0x2C4C, 9216, a => _justice = a, ready);
            SpawnHelpers(_cannons, new Vector3(Park, 0), ready, 9218);
        }

        private void Spawn(uint baseId, uint nameId, Action<SimActor> bind, Action ready)
        {
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
            {
                BNpcBaseId = baseId, BNpcNameId = nameId, Level = 80,
                Pos = new Vector3(Park, 0), Targetable = false, MaxHealthPoints = 1000000
            }, actor => { bind(actor); ready(); });
        }

        private void Begin()
        {
            _origin = Scheduler.ElapsedSeconds;
            for (int slot = 0; slot < 8; slot++)
            {
                var start = _plan.StartPosition(_numbers[slot]);
                Party[slot].Pos = start;
                if (slot != MySlot)
                    Party[slot].StopMoving();
            }
            var timeline = new SimTimeline();
            AddMechanics(timeline);
            for (int slot = 0; slot < 8; slot++)
                if (slot != MySlot) AddMovement(timeline, slot);
            Scheduler.PlayAt(timeline, _origin, _origin);
        }

        // The time origin is four seconds before the first Hawk Blaster in cactbot.
        // The odd player's position and heading at teleport determine CC's position.
        // Each individual skill resolves against a fresh eight-player snapshot.
        internal void AddMechanics(SimTimeline timeline)
        {
            timeline.At(MarkTime, MarkParty, "限界突破一至八号");
            for (int i = 0; i < TeaLimitCutPlan.BlastTimes.Length; i++)
            {
                int wave = i;
                timeline.At(TeaLimitCutPlan.BlastTimes[i], () => ResolveBlast(wave), "鹰式破坏炮" + (wave + 1));
            }
            for (int i = 0; i < TeaLimitCutPlan.SwordTimes.Length; i++)
            {
                int pair = i;
                double sword = TeaLimitCutPlan.SwordTimes[pair], charge = TeaLimitCutPlan.ChargeTimes[pair];
                timeline.At(sword - 2.0, () => PreparePair(pair), "第" + (pair + 1) + "组准备");
                timeline.At(sword - 1.16, () => FaceOdd(pair), "奇数面向" + (pair + 1));
                timeline.At(sword - 1.1, () => Warp(pair), "巡航驱逐者转到奇数背后" + (pair + 1));
                // 先同步位置，稍后播放显形动画，避免传送打断动画。
                timeline.At(sword - 1.0, ShowChaser, "巡航驱逐者显形" + (pair + 1));
                timeline.At(sword - .13, () => AimSword(pair), "阿尔法之剑锁定" + (pair + 1));
                timeline.At(sword, () => ResolveSword(pair), "阿尔法之剑" + (pair + 1));
                timeline.At(charge - .35, () => FaceEven(pair), "偶数面向" + (pair + 1));
                timeline.At(charge - .13, () => AimCharge(pair), "超级突进锁定" + (pair + 1));
                timeline.At(charge, () => ResolveCharge(pair), "超级突进" + (pair + 1));
                timeline.At(charge + .65, HideChaser, "巡航驱逐者退场" + (pair + 1));
            }
            timeline.Repeat(.45, .10, 295, _ => CheckArena(), "场地电网");
            timeline.At(KickTime - .12, () =>
            {
                var east = TeaLimitCutPlan.Center + new Vector2(4, 0);
                PositionHiddenChaser(east, Face(east, TeaLimitCutPlan.Center));
                _chaser.ActorControl(ActorControlCategory.SetAnimationState, 1, 0);
            }, "巡航驱逐者回到场心东侧");
            timeline.At(KickTime, () =>
            {
                ShowChaser();
                Place(_justice, TeaLimitCutPlan.Center, 0);
                _justice.ExecuteActionEffect(JusticeKick, _justice, 0, Party, 8, 0, false);
            }, "正义飞踢");
            timeline.At(EndTime, Complete, "限界突破结束");
        }

        private void Complete()
        {
            if (Session.Result.HasValue) return;
            if (!IsStage) Session.TrySetResult(SimSessionResult.Cleared);
            Speak(_groupMistakes == 0 ? "十轮鹰式破坏炮和八个号码全部通过。" :
                $"本轮练习结束。全队有 {_groupMistakes} 次机制失误，其中本人 {_personalMistakes} 次。");
            FinishTimeline();
        }

        private void AddMovement(SimTimeline timeline, int slot)
        {
            int number = _numbers[slot];
            double[] times = _plan.MoveTimes(number);
            for (int i = 0; i < times.Length; i++)
            {
                int move = i;
                // Hawk and the numbered attacks overlap. Use ordinary 6 m/s throughout;
                // an automatically triggered sprint could enter the next blast too soon.
                // 为地火与剑冲交错时的锁向和转身额外留出 0.16 秒。
                timeline.At(times[i], () => Party[slot].MoveNetworkForMechanic(_plan.MovePoint(number, move), 60,
                    _origin + _plan.MoveDeadline(number, move) - .16),
                    "队友" + number + "号移动" + (i + 1));
            }
        }

        private void MarkParty()
        {
            _chaser.ActorControl(ActorControlCategory.SetAnimationState, 1, 1);
            for (int slot = 0; slot < 8; slot++)
                Party[slot].ActorControl(ActorControlCategory.TargetIcon, (uint)(78 + _numbers[slot]), Party[slot].Id);
            if (Guidance == 1 || EntityManager.BlindPractice)
            {
                int n = MyMark;
                string group = n == 1 || n == 2 || n == 5 || n == 6 ? "1256" : "3478";
                if (EntityManager.BlindPractice)
                {
                    Speak("限界突破　你是 " + n + " 号，" + group + " 组。");
                    return;
                }
                Speak("你是 " + n + " 号，跟随 " + group + " 组。先等" + CompassDirection(_plan.MovePoint(n, 0) - TeaLimitCutPlan.Center) + "侧第一炮炸过，再顺时针追地火。");
            }
        }

        private void PreparePair(int pair)
        {
            int odd = 2 * pair + 1;
            foreach (int number in new[] { odd, odd + 1 })
            {
                int slot = Array.IndexOf(_numbers, number);
                if (slot == MySlot)
                {
                    if (Guidance == 1 && !EntityManager.BlindPractice) Speak(number % 2 == 1
                        ? number + " 号准备，在内侧朝" + CompassDirection(new Vector2((float)Math.Sin(_plan.BotHeading(number, pair)), (float)Math.Cos(_plan.BotHeading(number, pair)))) + "引剑，可用防击退。"
                        : number + " 号准备，冲锋前看向巡航驱逐者，或用防击退。");
                }
                else
                {
                    ushort status = (ushort)(slot == 2 || slot == 3 || slot == 7 ? 160 : 1209);
                    Party[slot].SetStatus(status, 5.5f, source:Party[slot]);
                }
            }
        }

        private void FaceOdd(int pair)
        {
            int number = 2 * pair + 1, slot = Array.IndexOf(_numbers, number);
            if (slot != MySlot) Party[slot].FaceNetwork(_plan.BotHeading(number, pair));
        }

        private void FaceEven(int pair)
        {
            int slot = Array.IndexOf(_numbers, 2 * pair + 2);
            if (slot != MySlot)
                Party[slot].FaceNetwork(Face(Party[slot].JudgementPosition, _swordOrigin));
        }

        private void AimCharge(int pair)
        {
            int slot = Array.IndexOf(_numbers, 2 * pair + 2);
            _chargeEndpoint = Party[slot].JudgementPosition;
            _chargeHeading = Face(_swordOrigin, _chargeEndpoint);
            _chaser.FaceNetwork(_chargeHeading);
        }

        private void Warp(int pair)
        {
            int number = 2 * pair + 1, slot = Array.IndexOf(_numbers, number);
            var target = Party[slot];

            _swordOrigin = TeaLimitCutPlan.Behind(target.JudgementPosition, target.JudgementHeading);
            _swordHeading = Face(_swordOrigin, target.JudgementPosition);
            PositionHiddenChaser(_swordOrigin, _swordHeading);
        }

        private void PositionHiddenChaser(Vector2 position, float heading)
        {
            _chaser.Pos = position;
            _chaser.Heading = heading;
            Place(_chaser, position, heading);
        }

        private void ShowChaser()
        {
            _chaser.EnableDraw();
            _chaser.SetReadyToDraw();
            _chaser.ActorControl(ActorControlCategory.PlayActionTimeline, 0x1E43);
        }

        private void HideChaser() => _chaser.Entity.DisableDraw();

        private void AimSword(int pair)
        {
            var target = Party[Array.IndexOf(_numbers, 2 * pair + 1)];
            _swordHeading = Face(_swordOrigin, target.JudgementPosition);
            _chaser.FaceNetwork(_swordHeading);
        }

        private void ResolveBlast(int wave)
        {
            var positions = Party.Select(a => a.JudgementPosition).ToArray();
            var centers = _plan.BlastCenters(wave);
            var failed = new List<int>();
            for (int i = 0; i < centers.Length; i++)
            {
                Vector2 at = centers[i];
                var hits = Enumerable.Range(0, 8).Where(s => TeaLimitCutPlan.InBlast(positions[s], at)).ToArray();
                Place(_cannons[i], at, 0);
                _cannons[i].ExecuteActionEffectAt(HawkBlaster, new Vector3(at, 0), 0,
                    hitTargets:hits.Select(s => Party[s]), packetTargetCapacity:8, damageHits:false);
                failed.AddRange(hits);
            }
            if (failed.Count == 0) return;
            var offenders = failed.Distinct().ToArray();
            ReportMistake("鹰式破坏炮", Names(offenders) + "踩中第 " + (wave + 1) + " 轮。", offenders);
        }

        private void ResolveSword(int pair)
        {
            int slot = Array.IndexOf(_numbers, 2 * pair + 1);
            var hits = Enumerable.Range(0, 8).Where(s =>
                TeaLimitCutPlan.InSword(Party[s].JudgementPosition, _swordOrigin, _swordHeading)).ToArray();
            _chaser.ExecuteActionEffect(AlphaSword, Party[slot], _swordHeading, hits.Select(s => Party[s]), 8, 0, false);
            CheckSingle("阿尔法之剑", slot, hits);
            ApplyHitEffects(hits, _swordOrigin, false);
        }

        private void ResolveCharge(int pair)
        {
            int slot = Array.IndexOf(_numbers, 2 * pair + 2);
            var target = _chargeEndpoint;
            float heading = _chargeHeading;
            var hits = Enumerable.Range(0, 8).Where(s =>
                TeaLimitCutPlan.InCharge(Party[s].JudgementPosition, _swordOrigin, target)).ToArray();
            _chaser.ExecuteActionEffect(BlasstyCharge, Party[slot], heading, hits.Select(s => Party[s]), 8, 0, false);
            CheckSingle("超级摧毁者冲击", slot, hits);
            ApplyHitEffects(hits, _swordOrigin, true);
            Place(_chaser, target, heading);
        }

        internal static bool FacesAttacker(Vector2 at, float heading, Vector2 source)
        {
            var direction = new Vector2((float)Math.Sin(heading), (float)Math.Cos(heading));
            var toSource = source - at;
            // The 45-degree half-angle follows the public reference; the measured edge is approximate.
            return toSource.LengthSquared() < .000001f || Vector2.Dot(direction, Vector2.Normalize(toSource)) >= .70710678f;
        }

        internal static ushort KnockbackRow(bool charge, bool facing, bool immune)
        {
            if (immune || (charge && facing)) return 0;
            return charge ? (ushort)3 : (ushort)2;
        }

        private void ApplyHitEffects(IEnumerable<int> slots, Vector2 source, bool charge)
        {
            foreach (int slot in slots)
            {
                SimActor actor = Party[slot];
                actor.SetStatus((ushort)1138, 10f, source:_chaser);
                actor.SetStatus((ushort)695, 17f, source:_chaser);
                bool facing = FacesAttacker(actor.JudgementPosition, actor.JudgementHeading, source);
                ushort row = KnockbackRow(charge, facing, actor.IsKnockbackImmune);
                if (row == 0) continue;
                SimKnockback.Resolve(Scheduler, new[] { actor }, KnockbackEffect.RadialFromRow(source, row));
            }
        }

        private void CheckSingle(string name, int required, int[] hits)
        {
            var offenders = SingleHitOffenders(required, hits, MySlot);
            if (offenders.Length == 0) return;
            ReportMistake(name, Roles[required] + "（" + _numbers[required] + "号）需单独承受，实际命中" + Names(hits) + "。", offenders);
        }

        internal static int[] SingleHitOffenders(int required, int[] hits, int self)
        {
            var offenders = new List<int>(hits.Where(slot => slot != required));
            // 自己引导的剑或冲锋若扫中队友，也要给自己反馈。
            if (!hits.Contains(required) || (required == self && offenders.Count > 0))
                offenders.Add(required);
            return offenders.ToArray();
        }

        private void CheckArena()
        {
            var outside = Enumerable.Range(0, 8).Where(s => !TeaLimitCutPlan.InArena(Party[s].JudgementPosition)).ToArray();
            var entered = NewBoundaryEntries(outside);
            if (entered.Length > 0) ReportMistake("场地电网", Names(entered) + "越过场边。", entered);
        }

        internal int[] NewBoundaryEntries(int[] outside)
        {
            var entered = outside.Except(_outsideArena).ToArray();
            _outsideArena = outside;
            return entered;
        }

        private void ReportMistake(string mechanic, string message, IEnumerable<int> offenders)
        {
            _groupMistakes++;
            foreach (int slot in offenders)
            {
                if (slot == MySlot) _personalMistakes++;
                ShowMistakeMarker(slot);
            }
            var text = mechanic + "：" + message;
            _host.LogWarning("［限界突破］" + text);
            Speak(text);
        }

        private void ShowMistakeMarker(int slot)
        {
            try
            {
                if (!EntityManager.HidePartyCue(Party[slot].Id))
                    VfxManager.ShowLockOn(Party[slot].Address, "m0489trg_b0c");
            }
            catch (Exception error)
            {
                _host.LogWarning("［限界突破］叉号显示失败：" + error.Message);
            }
        }

        private string Names(IEnumerable<int> slots)
        {
            string names = string.Join("、", slots.Select(s => Roles[s] + "（" + _numbers[s] + "号）"));
            return names.Length > 0 ? names : "无人";
        }

        private static string CompassDirection(Vector2 direction)
        {
            int octant = (int)Math.Round(Math.Atan2(direction.X, -direction.Y) * 4 / Math.PI);
            return Compass[(octant + 8) % 8];
        }

        private static void Place(SimActor actor, Vector2 at, float face) => actor.ActorSetPos(new Vector3(at, 0), face);
        private static float Face(Vector2 from, Vector2 to) => (float)Math.Atan2(to.X - from.X, to.Y - from.Y);
        private void Speak(string message)
        {
            try
            {
                GameChat.SendEcho("［限界突破］" + message);
            }
            catch (Exception error)
            {
                _host.LogWarning("［限界突破］默语提示发送失败：" + error.Message);
            }
        }
    }
}
