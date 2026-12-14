using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(6.1)]
    internal sealed class P6神圣之翼 : DsrPracticePreset
    {
        public override PhaseData Phase => U6a.P6;
        public override string Name => "P6 神圣之翼（双龙）";
        protected override string MoogleDescription => "两轮神圣之翼均由 MT 走中线，ST 按圣翼和远近选择位置。";
        public override string Description => "练习圣龙左右翼、双坦远近引导和邪龙的俯冲或翼尾。两轮可分别开始，也可压缩间隔连练。";
        public override Type SimLogicType => typeof(P6神圣之翼Logic);
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            GuideOption(),
            new ComboBoxOption<int>(nameof(P6神圣之翼Logic.PlayerSlot), "自身位置", 1, new Map<int>
            {
                [1] = "MT", [2] = "ST", [3] = "H1", [4] = "H2",
                [5] = "D1", [6] = "D2", [7] = "D3", [8] = "D4"
            }),
            new ComboBoxOption<int>(nameof(P6神圣之翼Logic.Rounds), "练习段落", 0, new Map<int>
            {
                [0] = "连续两轮", [1] = "第一轮：圣翼与邪龙俯冲", [2] = "第二轮：圣翼与龙翼或龙尾"
            })
        };
    }

    internal sealed class P6神圣之翼Logic : P6DragonLogic
    {
        private static readonly Vector2 Center = new Vector2(100, 100);
        private static readonly Vector2 WhitePosition = new Vector2(122, 100);
        private static readonly string[] Slots = { "MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4" };
        private const float ArenaHalf = 21f;
        private const float HotWingLane = 14.5f;
        private const float HotWingHalfWidth = 10.5f;
        private const float East = (float)(Math.PI / 2);
        private SimActor _white, _dark;
        private readonly SimActor[] _helpers = new SimActor[3];
        private int _passed;

        [SimOption] public int PlayerSlot { get; set; }
        [SimOption] public int Rounds { get; set; }

        public P6神圣之翼Logic(PluginHost host, SimPresetBase preset) : base(host, preset) { }

        protected override void ClearDragonEffects() => P6WingCue.ClearHalves(this);
        protected override bool HasDragonEffects => VfxManager.HasEffect(this);
        private static Vector2 HolyOrigin(bool left) => new Vector2(122, left ? 111 : 89);

        protected override void BuildTimeline(SimTimeline timeline)
            => timeline.At(0, () => PrepareDragonParty(PlayerSlot, PrepareDragons), "准备双龙小队");

        private void PrepareDragons()
        {
            var ready = WhenAllActorsReady(2 + _helpers.Length, () => Scheduler.ScheduleAfter(1, BeginExercise, "双龙与小队就位"));
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
            {
                BNpcBaseId = 12613, BNpcNameId = 4954, Level = 90, MaxHealthPoints = 10000000,
                Pos = new Vector3(WhitePosition, 0), Heading = -East
            }, actor => { _white = actor; ready(); });
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
            {
                BNpcBaseId = 12612, BNpcNameId = 3458, Level = 90, MaxHealthPoints = 10000000,
                Pos = new Vector3(78, 100, 0), Heading = East
            }, actor => { _dark = actor; ready(); });
            SpawnHelpers(_helpers, new Vector3(Center, 0), ready);
        }

        private void BeginExercise()
        {
            P6WingCue.ShowPair(_dark,_white);
            for (var i = 0; i < Party.Count; ++i)
                Party[i].Pos = Center + new Vector2((i % 4 - 1.5f) * 0.7f, i < 4 ? -0.8f : 0.8f);
            var timeline = new SimTimeline();
            if (Rounds != 2) AddRound(timeline, 2, true);
            if (Rounds != 1) AddRound(timeline, Rounds == 0 ? 18 : 2, false);
            var finish = Rounds == 0 ? 29 : 13;
            timeline.At(finish, () =>
            {
                var total = Rounds == 0 ? 2 : 1;
                var score = $"通过 {_passed}/{total} 轮。";
                if (!IsStage) Session.TrySetResult(SimSessionResult.Cleared);
                GameChat.SendEcho(PracticeCompletion("［双龙圣翼］" + score));
            });
            timeline.At(finish + 2, FinishTimeline, "清理双龙练习");
            Play(timeline);
        }

        internal void Attach(SimActor white, SimActor dark, SimActor[] helpers)
        {
            _white = white;
            _dark = dark;
            Array.Copy(helpers, _helpers, _helpers.Length);
        }

        internal void AddRound(SimTimeline timeline, double start, bool first)
        {
            // 圣龙固定在东侧向西，左翼向南。邪龙第一轮从南北场外穿过半场，第二轮从西向东。
            var left = Random.Next(2) == 0;
            var near = Random.Next(2) == 0;
            var darkSide = Random.Next(2) == 0 ? -1 : 1;
            var approach = Random.Next(2) == 0 ? -1 : 1;
            var hotWing = !first && darkSide > 0;
            uint wingCast = left ? (near ? 27939u : 27940u) : (near ? 27942u : 27943u);
            uint darkCast = first ? 27966u : hotWing ? 27947u : 27949u;
            var darkPosition = first ? Center + new Vector2(11 * darkSide, 34 * approach) : P6WingCue.WestHome;
            float darkHeading = first ? (approach < 0 ? 0 : (float)Math.PI) : East;
            var name = first ? "圣翼一" : "圣翼二";
            var tankHint = near ? "双坦靠近圣龙" : "双坦远离圣龙";
            var safeSide = left ? "北" : "南";
            timeline.At(start, () =>
            {
                P6WingCue.ShowAt(_dark,darkPosition,darkHeading);
                P6WingCue.ShowAt(_white,WhitePosition,-East);
                _white.Cast(wingCast, target: _white, omenHeading: -East, castTime: 7.5f);
                P6WingCue.ShowHalf(this, HolyOrigin(left), -East, 50, 8.3);
                P6WingCue.Announce(this, $"圣龙{(left ? "左翼打南" : "右翼打北")}，{(near ? "低头" : "抬头")}　{tankHint}");
                if (UseMoogleGuide)
                    GameChat.SendEcho("［莫古力］MT 靠中线，ST 去外侧，人群与双坦远近相反。");
                var now = Scheduler.ElapsedSeconds;
                for (int i = 0; i < Party.Count; i++)
                {
                    if (i == PlayerSlot - 1) continue;
                    var point = GuideDestination(i, first, left, near, darkSide, hotWing);
                    Party[i].MoveForMechanic(SimPosition.Ellipse(point, 0.2f), now + 7, now + 8.8, urgent: true);
                }
            }, name + "圣龙读条");
            timeline.At(start + (first ? 3.2 : 2.0), () =>
            {
                if (first)
                {
                    _dark.Cast(darkCast,target:_dark,omenHeading:darkHeading,castTime:5f,executeOnFinish:false);
                    P6WingCue.ShowHalf(this, darkPosition, darkHeading, 80, 5.1);
                    var dive = darkSide < 0 ? "邪龙俯冲打西　躲东" : "邪龙俯冲打东　躲西";
                    P6WingCue.Announce(this, dive + safeSide + "　" + tankHint);
                    return;
                }
                P6WingCue.CastWingTail(_dark,hotWing,true);
                P6WingCue.CastLanes(_helpers, 1, hotWing, 6.2f);
                var safeLane = hotWing ? "站中线偏" + safeSide : "站" + safeSide + "侧靠边";
                P6WingCue.Announce(this, $"{P6WingCue.Attack(hotWing)}　{safeLane}　{tankHint}");
            }, name + "邪龙读条");
            timeline.At(start + 8.3, () =>
            {
                try { Resolve(name, first, left, near, darkSide, hotWing, darkCast); }
                finally { P6WingCue.ClearHalves(this); }
            }, name + "结算");
            if (first)
            {
                // 两轮单练和双龙全程共用这次归位。等俯冲隐藏完成，在下一次普攻前恢复。
                timeline.At(start+8.32,()=>_dark.SetTargetable(false),"邪龙俯冲飞离");
                timeline.At(start+11.8,()=>P6WingCue.ShowAt(_dark,P6WingCue.WestHome,East),"邪龙俯冲归位");
                timeline.At(start+11.9,()=>P6WingCue.Land(_dark),"邪龙俯冲后显形");
            }
        }

        // 莫古力原文两轮均为 MT 靠中线，ST 取外侧。沿用原安全区的几何与距离判定。
        private Vector2 GuideDestination(int slot, bool first, bool left, bool near, int darkSide, bool hotWing)
            => Destination(UseMoogleGuide && slot < 2 ? 1 - slot : slot, first, left, near, darkSide, hotWing);

        private static Vector2 Destination(int slot, bool first, bool left, bool near, int darkSide, bool hotWing)
        {
            var tank = slot < 2;
            var towardWhite = tank == near;
            var safeZ = left ? -1 : 1;
            if (first)
            {
                var x = -darkSide * 10.5f + (towardWhite ? 7.5f : -7.5f);
                var z = tank ? (slot == 0 ? 17 : 3) : 9;
                return Center + new Vector2(x, z * safeZ);
            }
            var lineX = slot == 1 ? 0 : towardWhite ? 18 : -18;
            return Center + new Vector2(lineX, (hotWing ? 2f : 15f) * safeZ);
        }

        private void Resolve(string name, bool first, bool left, bool near, int darkSide, bool hotWing, uint darkCast)
        {
            var pos = Party.Select(p => p.JudgementPosition).ToArray();
            var order = Enumerable.Range(0, pos.Length).OrderBy(i => Vector2.DistanceSquared(WhitePosition, pos[i])).ToArray();
            var baits = near ? order.Take(2).ToArray() : order.Reverse().Take(2).ToArray();
            var errors = new List<string>();
            var offenders=new HashSet<int>();
            var wingHits = new List<SimActor>();
            var darkHits = new List<SimActor>();
            for (var i = 0; i < pos.Length; i++)
            {
                var v = pos[i] - Center;
                if (Math.Abs(v.X) > ArenaHalf || Math.Abs(v.Y) > ArenaHalf) { errors.Add(Slots[i] + " 越出练习场地"); offenders.Add(i); }
                if (left ? v.Y >= 0 : v.Y <= 0) wingHits.Add(Party[i]);
                if (first ? darkSide * v.X >= 0 : hotWing ? Math.Abs(v.Y) >= HotWingLane - HotWingHalfWidth : Math.Abs(v.Y) <= 8f)
                    darkHits.Add(Party[i]);
            }
            if (wingHits.Count != 0) errors.Add("撞圣翼：" + RoleNames(wingHits));
            if (darkHits.Count != 0) errors.Add("撞邪龙技能：" + RoleNames(darkHits));
            offenders.UnionWith(wingHits.Concat(darkHits).Select(actor=>Party.IndexOf(actor)));
            var wing = _helpers[0];
            wing.ActorSetPos(new Vector3(HolyOrigin(left), 0), -East);
            wing.ExecuteActionEffect(left ? 27941u : 27944u, wing, -East, wingHits, 8, 0, false);
            if (first)
                _dark.ExecuteActionEffect(darkCast, _dark, _dark.Heading, darkHits, 8, 0, false);
            else
            {
                var helperCount = hotWing ? 2 : 1;
                for (int i = 0; i < helperCount; i++)
                {
                    var helper = _helpers[i + 1];
                    var origin = P6WingCue.LaneOrigin(hotWing, i);
                    helper.ActorSetPos(new Vector3(origin, 0), East);
                    var hits = hotWing ? darkHits.Where(p => (pos[Party.IndexOf(p)].Y - 100) * (origin.Y - 100) > 0) : darkHits;
                    helper.ExecuteActionEffect(hotWing ? 27948u : 27950u, helper, East, hits, 8, 0, false);
                }
            }
            foreach (var idx in baits)
            {
                var hits = Enumerable.Range(0, pos.Length).Where(j => Vector2.DistanceSquared(pos[idx], pos[j]) <= 100)
                    .Select(j => Party[j]).ToArray();
                _white.ExecuteActionEffect(27945u, Party[idx], -East, hits, 8, 0, false);
                if (idx > 1) {
                    errors.Add(Slots[idx] + " 抢到坦克引导");
                    foreach(int tank in Enumerable.Range(0,2).Except(baits)) BlamePair(idx,tank);
                }
                foreach(var actor in hits.Where(p=>p!=Party[idx]))BlamePair(idx,Party.IndexOf(actor));
                if (hits.Length > 1) errors.Add(Slots[idx] + " 的羽击波及 " + RoleNames(hits.Where(p => p != Party[idx])));
            }
            if (errors.Count == 0) _passed++;
            var message = $"［{name}］" + (errors.Count == 0 ? "通过" : string.Join("；", errors));
            _host.LogSim(message);
            if(errors.Count>0)ReportPracticeMistake(offenders,message); else GameChat.SendEcho(message);
            void BlamePair(int a,int b)
            {
                float da=Vector2.Distance(pos[a],GuideDestination(a,first,left,near,darkSide,hotWing));
                float db=Vector2.Distance(pos[b],GuideDestination(b,first,left,near,darkSide,hotWing));
                if(da>=db-.25f)offenders.Add(a);
                if(db>=da-.25f)offenders.Add(b);
            }
        }

        private string RoleNames(IEnumerable<SimActor> members)
            => string.Join("、", members.Select(p => Slots[Party.IndexOf(p)]));
    }
}
