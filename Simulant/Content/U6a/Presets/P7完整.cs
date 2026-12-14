using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using Simulant.Simulation;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Options;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(7.9)]
    internal sealed class P7完整 : P7Preset
    {
        public override string Name => "P7 完整阶段";
        protected override string MoogleDescription => TrinityInstructions + "死亡轮回三轮均按 3/3/2 分组。狂暴左、右、后塔首轮 H1、H2、MT，次轮 D3、D4、ST。";
        public override string Description => "从异史终结开始，连续练习百京核爆剑、死亡轮回剑、十亿核爆剑及八组三剑一体。可选练至无尽顿悟剑，按左、右、后顺序首轮 H1/H2/D1，次轮 D2/D3/D4，双坦留在塔外至狂暴。失误标记后继续。";
        public override Type SimLogicType => typeof(P7完整Logic);
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            GuideOption(),
            PlayerOption(),
            P71百京核爆剑.FireStrategyOption(),
            P72死亡轮回剑.TowerGroupsOption(),
            BaitOrderOption(),
            new CheckBoxOption(nameof(P7完整Logic.PlayEnrage), "直至无尽顿悟剑狂暴结算", false)
        };
    }

    internal sealed class P7完整Logic : P7ExerciseLogic
    {
        // 9 月 3 日过本回放的异史终结相对时间与本体血量。
        private static readonly SimHealthTrack Health = new SimHealthTrack(
            (0, BossMaxHp), (9.970, 12_175_509), (21.977, 11_321_577), (33.991, 10_623_101),
            (46.029, 10_061_470), (58.155, 9_390_511), (70.181, 8_935_917), (82.256, 7_953_291),
            (94.281, 6_728_817), (106.391, 6_166_753), (118.752, 5_671_416), (130.877, 5_101_518),
            (143.000, 4_522_207), (155.104, 3_954_732), (167.116, 3_351_555), (179.289, 2_715_641),
            (191.332, 2_191_144), (203.357, 1_213_326), (215.450, 373_061), (222.554, 8_005));
        private int _world;
        private bool _openingMusic;

        [SimOption] public ExaflareStrategy FireStrategy { get; set; }
        [SimOption] public AkhMornGroups TowerGroups { get; set; }
        [SimOption] public bool PlayEnrage { get; set; }

        protected override Vector2 InitialBossPosition => Center + new Vector2(0, -12);
        protected override bool InitialBossTargetable => false;

        public P7完整Logic(PluginHost host, SimPresetBase preset) : base(host, preset, 10)
        {
        }

        protected override SimTimeline BuildExercise()
        {
            var timeline = new SimTimeline();
            if (!PlayEnrage)
                timeline.At(0, () => Health.Play(Boss, Scheduler, Origin), "开始回放本体血量");

            // 零点取 8 月 29 日 P7 原生回放的异史终结结算。
            timeline.At(0, () =>
            {
                _world = _host.WorldGeneration;
                _openingMusic = true;
                _host.EnvironmentService.SetBgm(1);
                PointEffect(2, ActionId.异史终结, Center + new Vector2(0, -12), Party);
            }, "异史终结");
            timeline.At(4.939, () => Boss.ActorSetPos(new Vector3(Center, 0), 0), "龙威骑神托尔丹回中");
            timeline.At(8.992, () => Boss.SetTargetable(true), "龙威骑神托尔丹可选中");
            timeline.At(9.074, () => Boss.ActorControl(ActorControlCategory.PlayActionTimeline, 0x1E43), "阶段开场演出");
            timeline.At(12.059, RestoreOpeningMusic, "切换至 P7 战斗音乐");

            var starts = new[] { 13.275, 34.404, 58.966, 92.133, 113.388, 138.839, 172.075, 193.222 };
            var trinity = new[] { 28.461, 52.980, 86.118, 107.314, 132.849, 165.985, 187.217, 213.755 };
            for (var i = 0; i < starts.Length; i++)
            {
                var start = starts[i];
                var occurrence = i / 3 + 1;
                switch (i % 3)
                {
                    case 0:
                        timeline.At(start, () => Play(new ExaflareRound(this, start, occurrence, MainTankDirection, FireStrategy).Build()),
                            $"第 {occurrence} 轮百京核爆剑");
                        break;
                    case 1:
                        timeline.At(start, () => Play(new TowerRound(this, start, occurrence, MainTankDirection, TowerGroups).Build()),
                            $"第 {occurrence} 轮死亡轮回剑");
                        break;
                    case 2:
                        timeline.At(start, () => Play(new GigaflareRound(this, start, occurrence, MainTankDirection).Build()),
                            $"第 {occurrence} 轮十亿核爆剑");
                        break;
                }
                AddTrinity(timeline, i, trinity[i], i % 3 == 0 ? start + 12.64 : 0);
            }

            const double enrage = 219.828;
            timeline.At(enrage, () => Play(BuildEnrage(enrage, MainTankDirection)), "无尽顿悟剑");
            if (PlayEnrage)
            {
                Finish(timeline, enrage + 18.2);
                return timeline;
            }
            timeline.At(222.722, () =>
            {
                Boss.StopCasting();
                for (var i = 0; i < 3; i++)
                    Helpers[i].StopCasting();
                Boss.Entity.SetNetworkVitals(0);
                Boss.ActorControl(ActorControlCategory.DeathAnimation);
                Boss.ActorControl(ActorControlCategory.SetStatus, 2);
                Boss.SetTargetable(false);
                EntityManager.SetCombatTarget(null);
            }, "击败龙威骑神托尔丹");
            Finish(timeline, 224);
            return timeline;
        }

        private static readonly int[][] EnrageAssignments = { new[] { 2, 3, 4 }, new[] { 5, 6, 7 }, Array.Empty<int>() };
        private static readonly int[][] MoogleEnrageAssignments = { new[] { 2, 3, 0 }, new[] { 6, 7, 1 }, Array.Empty<int>() };
        private static readonly string[] TowerNames = { "左", "右", "后" };

        internal static MechanicError CheckEnrageTower(int wave, int tower, IEnumerable<int> occupants)
            => EvaluateEnrageTower(EnrageAssignments, wave, tower, occupants);

        internal static MechanicError EvaluateEnrageTower(int[][] assignments, int wave, int tower, IEnumerable<int> occupants)
        {
            // 已轮完的岗位不再有踩塔任务。失误不剥夺其余队员练习后续塔的机会。
            var assigned = assignments[wave];
            var expected = assigned.Length == 0 ? Array.Empty<int>() : new[] { assigned[tower] };
            var actual = occupants.Except(assignments.Take(wave).SelectMany(slots => slots));
            var error = MechanicError.Fixed($"无尽顿悟剑／第 {wave + 1} 轮{TowerNames[tower]}塔", expected, actual);
            return error.Missing.Count != 0 || error.Extra.Count != 0 ? error : null;
        }

        private SimTimeline BuildEnrage(double start, Vector2 front)
        {
            var timeline = new SimTimeline();
            var centers = TowerCenters(front);
            var actions = new[] { ActionId.无尽顿悟剑_左塔, ActionId.无尽顿悟剑_右塔, ActionId.无尽顿悟剑_后塔 };
            timeline.At(0, () =>
            {
                CastBoss(ActionId.无尽顿悟剑_读条, 9.7f, front);
                for (var i = 0; i < 3; i++)
                    CastAt(i, actions[i], centers[i], 0, 10.4f);
            }, "无尽顿悟剑读条");
            if (!PlayEnrage)
                return timeline;

            var assignments = UseMoogleGuide ? MoogleEnrageAssignments : EnrageAssignments;
            var firstSoakers = assignments[0];
            var secondSoakers = assignments[1];
            var spent = new HashSet<SimActor>();

            timeline.At(0.93, () =>
            {
                GameChat.SendEcho(UseMoogleGuide ?
                    "［莫古力·无尽顿悟剑］左、右、后塔首轮 H1/H2/MT，次轮 D3/D4/ST，D1、D2 留在塔外。" :
                    "［无尽顿悟剑］左、右、后塔依次为首轮 H1/H2/D1、次轮 D2/D3/D4。双坦留在塔外。");
                for (var i = 0; i < firstSoakers.Length; i++)
                    Move(firstSoakers[i], centers[i], start + 10.44, start + 10.90);
                foreach (var slot in Slots.Except(firstSoakers))
                    Move(slot, Center, start + 10.44, start + 13.92);
            }, "无尽顿悟剑安排三座单人塔");
            timeline.At(9.99, () => BossEffect(ActionId.无尽顿悟剑_读条, front), "无尽顿悟剑起手");
            timeline.At(10.69, () =>
            {
                var snapshot = PartySnapshot.Capture(Party);
                for (var i = 0; i < centers.Length; i++)
                    HitEnrageTower(snapshot, i, actions[i], 0);
            }, "无尽顿悟剑三塔结算");
            timeline.At(10.8, () =>
            {
                for (var i = 0; i < secondSoakers.Length; i++)
                    Move(secondSoakers[i], centers[i], start + 13.68, start + 13.98);
            }, "无尽顿悟剑安排后续踩塔");
            var pulses = new[] { (Swing: 13.11, Hit: 13.92, Blast: 14.99), (Swing: 16.16, Hit: 16.97, Blast: 18.05) };
            for (var pulse = 0; pulse < pulses.Length; pulse++)
            {
                var timing = pulses[pulse];
                var final = pulse == pulses.Length - 1;
                var empty = new List<int>();
                timeline.At(timing.Swing, () => BossEffect(ActionId.无尽顿悟剑_挥剑, front), "无尽顿悟剑挥剑");
                timeline.At(timing.Hit, () =>
                {
                    var snapshot = PartySnapshot.Capture(Party);
                    for (var i = 0; i < centers.Length; i++)
                        if (!HitEnrageTower(snapshot, i, ActionId.无尽顿悟剑_塔内攻击, final ? 2 : 1))
                            empty.Add(i);
                }, "无尽顿悟剑塔内攻击");
                timeline.At(timing.Blast, () =>
                {
                    var survivors = Party.Where(actor => !spent.Contains(actor)).ToArray();
                    foreach (var i in empty)
                        PointEffect(i, ActionId.无尽顿悟剑_狂暴, centers[i], survivors);
                }, "无尽顿悟剑漏塔结算");
            }
            return timeline;

            bool HitEnrageTower(PartySnapshot snapshot, int tower, ActionId action, int wave)
            {
                var occupants = snapshot.InArea(ActionArea.FromAction(action), centers[tower]).ToArray();
                var error = EvaluateEnrageTower(assignments, wave, tower, occupants.Select(member => member.Slot));
                if (error != null)
                    Report(error);
                var hits = occupants.Select(member => member.Actor).Where(actor => !spent.Contains(actor)).ToArray();
                PointEffect(tower, action, centers[tower], hits);
                spent.UnionWith(hits.Where(actor => !actor.JudgementInvulnerable));
                return hits.Length != 0;
            }
        }

        private void RestoreOpeningMusic()
        {
            if (_openingMusic && _world == _host.WorldGeneration &&
                Session.IsCurrentWorld && Session.Result != SimSessionResult.ZoneChanged)
                _host.EnvironmentService.SetBgm(U6a.P7.BGM);
            _openingMusic = false;
        }

        protected override void OnStop()
        {
            try { RestoreOpeningMusic(); }
            finally { base.OnStop(); }
        }
    }
}
