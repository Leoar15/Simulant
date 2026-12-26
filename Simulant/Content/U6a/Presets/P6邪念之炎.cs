using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Game.FFCS.Client.Game.UI;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Options;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(6.2)]
    internal sealed class P6邪念之炎 : DsrPracticePreset
    {
        public override PhaseData Phase => U6a.P6;
        public override string Name => "P6 邪念之炎（末段分散分摊）";
        protected override string MoogleDescription => FlameInstructions;
        public override string Description => "从火属性分工开始，练习龙翼或龙尾与随后的四散、两组双人分摊。约定西散东分；龙尾时队友去北侧。省略前段火球、连续分摊和俯冲。";
        public override Type SimLogicType => typeof(P6邪念之炎Logic);
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            GuideOption(),
            new ComboBoxOption<int>(nameof(P6邪念之炎Logic.PlayerSlot), "自身位置", 1, new Map<int>
            {
                [1] = "MT", [2] = "ST", [3] = "H1", [4] = "H2",
                [5] = "D1", [6] = "D2", [7] = "D3", [8] = "D4"
            }),
            new ComboBoxOption<int>(nameof(P6邪念之炎Logic.Duty), "自身分工", 0, new Map<int>
            {
                [0] = "随机", [1] = "分散", [2] = "分摊点名", [3] = "无标记，协助分摊"
            }),
            new ComboBoxOption<int>(nameof(P6邪念之炎Logic.WingTail), "翼尾变化", 0, new Map<int>
            {
                [0] = "随机", [1] = "龙翼（中间安全）", [2] = "龙尾（两侧安全）"
            })
        };
    }

    internal sealed class P6邪念之炎Logic : P6DragonLogic
    {
        private static readonly Vector2 Center = new Vector2(100, 100);
        private static readonly string[] Roles = { "MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4" };
        private const float East = (float)(Math.PI / 2);
        private readonly SimActor[] _helpers = new SimActor[2];
        private SimActor _dark, _white;
        private int[] _order;
        private bool _wing;
        private int _startZ;
        private readonly P6MoogleMarks _marks = new P6MoogleMarks();
        private Vector2 Station(int index)
            => UseMoogleGuide ? MoogleDestination(index, _wing, _startZ) : Destination(index, _wing);
        protected override void ClearDragonEffects() => _marks.Clear(EntityManager);
        protected override bool HasDragonEffects => _marks.HasPending;

        [SimOption] public int PlayerSlot { get; set; }
        [SimOption] public int Duty { get; set; }
        [SimOption] public int WingTail { get; set; }

        public P6邪念之炎Logic(PluginHost host, SimPresetBase preset) : base(host, preset) { }

        protected override void BuildTimeline(SimTimeline t)
            => t.At(0, () => PrepareDragonParty(PlayerSlot, PrepareDragons), "准备邪念之炎小队");

        private void PrepareDragons()
        {
            var ready = WhenAllActorsReady(4, () => Scheduler.ScheduleAfter(1, BeginExercise, "双龙就位"));
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
            {
                BNpcBaseId = 12612, BNpcNameId = 3458, Level = 90, MaxHealthPoints = 10000000,
                Pos = new Vector3(78, 100, 0), Heading = East
            }, actor => { _dark = actor; ready(); });
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
            {
                BNpcBaseId = 12613, BNpcNameId = 4954, Level = 90, MaxHealthPoints = 10000000,
                Pos = new Vector3(122, 100, 0), Heading = -East
            }, actor => { _white = actor; ready(); });
            SpawnHelpers(_helpers, new Vector3(Center, 0), ready);
        }

        // Packed in mechanic order: four spread carriers, two stack carriers, two unmarked partners.
        internal static int[] DrawSlots(Random random, int player, int duty)
        {
            var order = Enumerable.Range(0, 8).ToArray();
            for (int i = order.Length - 1; i > 0; i--)
            {
                var j = random.Next(i + 1);
                var swap = order[j]; order[j] = order[i]; order[i] = swap;
            }
            if (duty == 0) return order;
            var dest = duty == 1 ? random.Next(4) : duty == 2 ? random.Next(4, 6) : random.Next(6, 8);
            var src = Array.IndexOf(order, player);
            order[src] = order[dest]; order[dest] = player;
            return order;
        }

        internal static Vector2 Destination(int index, bool wing)
        {
            // Pick increasing west-east slots; partners pair with their corresponding stack marker.
            int x = index < 4 ? -19 + index * 6 : index % 2 == 0 ? 8 : 17;
            float z = wing ? 0f : -13f;
            if (index >= 6) z += 1f;
            return Center + new Vector2(x, z);
        }

        // 按从场边跑回中场时的视角排成一行。锁链、禁止均为 2 内 1 外。
        internal static Vector2 MoogleDestination(int index, bool wing, int startZ)
        {
            var position = Destination(index < 4 ? index : index ^ 1, wing);
            float depth = wing ? 1.5f : 13f;
            return Center + new Vector2((position.X - Center.X) * startZ, -startZ * (depth - (index >= 6 ? .7f : 0)));
        }

        private void BeginExercise()
        {
            P6WingCue.ShowPair(_dark,_white);
            _wing = WingTail == 0 ? Random.Next(2) == 0 : WingTail == 1;
            _order = DrawSlots(Random, PlayerSlot - 1, Duty);
            if (UseMoogleGuide) _startZ = Random.Next(2) == 0 ? -1 : 1;
            for (int i = 0; i < Party.Count; i++)
            {
                Party[i].Pos = Center + new Vector2(i % 4 - 1.5f, i < 4 ? -1 : 1);
                if (UseMoogleGuide) Party[i].Heading = _startZ < 0 ? 0 : (float)Math.PI;
            }
            var t = new SimTimeline();
            t.At(0, () =>
            {
                for (int i = 0; i < 6; i++) Party[_order[i]].SetStatus((ushort)(i < 4 ? 2758 : 2759), 10.4f, source: _dark);
                int index = Array.IndexOf(_order, PlayerSlot - 1);
                BlindCue(P6MoogleMarks.Identity(index, UseMoogleGuide));
                if (UseMoogleGuide)
                {
                    _marks.Apply(EntityManager, _order);
                    GuideEcho(P6MoogleMarks.Hint(index, _startZ));
                    return;
                }
                var role = index < 4 ? $"分散（西侧从西向东第 {index + 1} 点）" :
                    $"{(index < 6 ? "分摊点名" : "协助分摊")}（东侧{(index % 2 == 0 ? "靠中" : "靠边")}组）";
                GuideEcho("［邪念之炎］本轮分工：" + role);
            }, "分配四散两摊");
            t.At(3, () =>
            {
                P6WingCue.CastWingTail(_dark,_wing,true);
                BlindCue(P6WingCue.CastName(_wing));
                P6WingCue.PrepareLanes(_helpers, 0, _wing, 6.5f);
                var now = Scheduler.ElapsedSeconds;
                for (int i = 0; i < 8; i++)
                    if (_order[i] != PlayerSlot - 1)
                        Party[_order[i]].MoveForMechanic(SimPosition.Ellipse(Station(i), 0.15f),
                            now + 5.8, now + 8.3, urgent: true);
            }, "读翼尾并移动");
            t.At(9.5, ResolveLanes, "龙翼龙尾结算");
            t.At(10.4, ResolveFlames, "分散分摊结算");
            t.At(13, FinishTimeline, "回收邪念之炎练习");
            Play(t);
        }

        internal static bool HitLane(Vector2 pos, bool wing)
        {
            float z = Math.Abs(pos.Y - 100);
            return wing ? z >= 4f : z <= 8f;
        }

        private static bool Outside(Vector2 p) => Math.Abs(p.X - 100) > 21 || Math.Abs(p.Y - 100) > 21;

        private void ResolveLanes()
        {
            var pos = Party.Select(p => p.JudgementPosition).ToArray();
            var unsafeSlots = Enumerable.Range(0, 8).Where(s => HitLane(pos[s], _wing) || Outside(pos[s])).ToArray();
            if (unsafeSlots.Length != 0) ReportPracticeMistake(unsafeSlots,"翼尾·未躲开或出界："+Names(unsafeSlots));
            for (int i = 0; i < (_wing ? 2 : 1); i++)
            {
                var helper = _helpers[i];
                var indices = unsafeSlots.Where(s => HitLane(pos[s], _wing) && (!_wing || (pos[s].Y < 100) == (i == 0)));
                helper.ExecuteActionEffect(_wing ? 27948u : 27950u, helper, East, indices.Select(s => Party[s]), 8, 0, false);
            }
            P6WingCue.FlashLanes(this, _wing);
            P6WingCue.Announce(this, P6WingCue.Attack(_wing) + "　" + P6WingCue.Formation(_wing, _startZ));
        }

        // Evaluate circular groups against the same snapshot. Any unmarked partner may fill either stack.
        internal static int[][] FlameGroups(Vector2[] pos, int[] order)
        {
            var groups = new int[6][];
            for (int i = 0; i < groups.Length; i++)
            {
                var center = pos[order[i]];
                var radius = i < 4 ? 5 : 4;
                groups[i] = Enumerable.Range(0, 8).Where(s =>
                    Vector2.DistanceSquared(pos[s], center) <= radius * radius).ToArray();
            }
            return groups;
        }

        internal static bool ValidGroups(int[][] groups, int[] order)
            => groups.Take(4).All(g => g.Length == 1) &&
               groups.Skip(4).All(g => g.Length == 2 && g.Count(s => s == order[6] || s == order[7]) == 1) &&
               new[] { order[6], order[7] }.All(s => groups.Skip(4).Count(g => g.Contains(s)) == 1);

        // Select the nearer of both legal unmarked-partner assignments, then attribute
        // broken pair distances to the member(s) displaced from their practice station.
        internal static int[] FlameMistakes(int[][] groups,int[] order,Vector2[] positions,Func<int,Vector2> station)
        {
            if(ValidGroups(groups,order))return Array.Empty<int>();
            var rank=Enumerable.Range(0,8).ToArray();
            if(Vector2.DistanceSquared(positions[order[6]],station(7))+Vector2.DistanceSquared(positions[order[7]],station(6)) <
                Vector2.DistanceSquared(positions[order[6]],station(6))+Vector2.DistanceSquared(positions[order[7]],station(7)))
            {rank[6]=7;rank[7]=6;}
            var offenders=new HashSet<int>();
            for(int center=0;center<6;center++)
                for(int other=0;other<8;other++)
                {
                    if(other==center)continue;
                    bool expected=center>=4 && rank[other]==center+2;
                    if(groups[center].Contains(order[other])==expected)continue;
                    float a=Vector2.Distance(positions[order[center]],station(center));
                    float b=Vector2.Distance(positions[order[other]],station(rank[other]));
                    if(a>=b-.25f)offenders.Add(order[center]);
                    if(b>=a-.25f)offenders.Add(order[other]);
                }
            return offenders.ToArray();
        }

        private void ResolveFlames()
        {
            var pos = Party.Select(p => p.JudgementPosition).ToArray();
            var groups = FlameGroups(pos, _order);
            var outside = Enumerable.Range(0, 8).Where(i => Outside(pos[i])).ToArray();
            var errors = new List<string>();
            if (outside.Length > 0) errors.Add("出界：" + Names(outside));
            for (int i = 0; i < groups.Length; i++)
            {
                var slot = _order[i];
                var hits = groups[i].Select(s => Party[s]).ToArray();
                _helpers[0].ExecuteActionEffectAt(i < 4 ? 29739u : 29740u, new Vector3(pos[slot], 0), 0,
                    hitTargets: hits, packetTargetCapacity: 8, damageHits: false);
                Party[slot].RemoveStatus((ushort)(i < 4 ? 2758 : 2759), _dark);
                if (i < 4 && hits.Length > 1) errors.Add(Roles[slot] + " 的分散波及 " + Names(groups[i].Where(s => s != slot)));
                if (i >= 4 && (hits.Length != 2 || groups[i].Count(s => s == _order[6] || s == _order[7]) != 1))
                    errors.Add(Roles[slot] + " 分摊范围内：" + Names(groups[i]));
            }
            if (!ValidGroups(groups, _order) && errors.Count == 0) errors.Add("两个分摊点需要各有一名不同的无标记队员");
            if(errors.Count>0)ReportPracticeMistake(outside.Concat(FlameMistakes(groups,_order,pos,Station)),
                "邪念之炎末段："+string.Join("；",errors));
            if(!IsStage)Session.TrySetResult(SimSessionResult.Cleared);
            GameChat.SendEcho(PracticeCompletion("［邪念之炎末段］分散分摊通过。"));
        }

        private static string Names(IEnumerable<int> slots) => string.Join("、", slots.Select(slot => Roles[slot]));
    }

    // https://docs.qq.com/doc/DSkpLTVNTT2doT2Rz — 攻略的攻击、锁链、禁止标记按点名顺序分配。
    internal sealed class P6MoogleMarks
    {
        private static readonly MarkerType[] Markers = { MarkerType.Attack1, MarkerType.Attack2,
            MarkerType.Attack3, MarkerType.Attack4, MarkerType.Bind1, MarkerType.Bind2, MarkerType.Stop1, MarkerType.Stop2 };
        private readonly HashSet<MarkerType> _active = new HashSet<MarkerType>();
        internal bool HasPending => _active.Count != 0;

        internal void Apply(SimEntityManager manager, int[] order)
        {
            for (int index = 0; index < order.Length; index++)
            {
                _active.Add(Markers[index]);
                manager.Mark(Markers[index], manager.Party[order[index]].Id);
            }
        }

        internal void Clear(SimEntityManager manager)
        {
            foreach (var marker in _active.ToArray())
            {
                manager.Mark(marker, SimCombatLog.NoTarget);
                _active.Remove(marker);
            }
        }

        // 盲练只给本人点名和序号，不能从队友模型或站位提示反推分工。
        internal static string Identity(int index, bool marked)
        {
            var role = index < 4 ? "分散" : index < 6 ? "分摊点名" : "无点名";
            var number = index < 4 ? index + 1 : index % 2 + 1;
            var marker = index < 4 ? "攻击" : index < 6 ? "锁链" : "禁止";
            return $"［邪念之炎］本人{role}　{(marked ? marker : "序号")} {number}";
        }

        internal static string Hint(int index, int startZ)
        {
            var direction = startZ < 0 ? "南" : "北";
            var assignment = index < 4 ? $"攻击 {index + 1}，左侧从外往内第 {index + 1} 位" :
                (index < 6 ? "锁链" : "禁止") + (index % 2 == 0 ? " 1，右侧靠墙组" : " 2，右侧靠中组");
            return $"［莫古力·邪念］回中面向{direction}，左散右摊。你是{assignment}。";
        }
    }
}
