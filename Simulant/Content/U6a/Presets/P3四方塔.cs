using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Game;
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
    internal abstract class P3练习 : DsrPracticePreset
    {
        public override PhaseData Phase => U6a.P3;
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            GuideOption(),
            new ComboBoxOption<int>(nameof(P3练习逻辑.PlayerSlot), "本人位置", 1, new Map<int>
            {
                [1] = "MT", [2] = "ST", [3] = "H1", [4] = "H2",
                [5] = "D1", [6] = "D2", [7] = "D3", [8] = "D4"
            })
        };
    }

    internal abstract class P3练习逻辑 : DsrGuideLogic
    {
        protected static readonly Vector2 Center = new Vector2(100, 100);
        protected SimActor Boss;
        protected readonly SimActor[] Divers;
        protected SimActor LanceHelper;
        private readonly float[] _beamHeadings;
        protected double Origin;
        [SimOption] public int PlayerSlot { get; set; }

        protected P3练习逻辑(PluginHost host, SimPresetBase preset, int divers) : base(host, preset)
        {
            Divers = new SimActor[divers];
            _beamHeadings = new float[divers];
        }

        private static readonly Vector3 Waiting = new Vector3(100, 200, 0);
        internal static NetworkNpcSpawnSpec DiverSpec() => new NetworkNpcSpawnSpec
        {
            BNpcBaseId = 12606, BNpcNameId = 3458, Level = 90, MaxHealthPoints = 1000000,
            Pos = Waiting, Targetable = false, EnemyListVisibility = false
        };

        protected sealed override void BuildTimeline(SimTimeline timeline)
        {
            timeline.At(0, () => GeneratePartyMembers(PlayerSlot, () =>
            {
                bool late = this is P3阶段末段逻辑;
                var ready = WhenAllActorsReady(Divers.Length + (late ? 2 : 1), () =>
                {
                    double warmup=EntityManager.SupportRun==null?0:5;
                    Origin = Scheduler.ElapsedSeconds+warmup;
                    EntityManager.SetCombatTarget(Boss);
                    var exercise = new SimTimeline();
                    Arrange(exercise);
                    if(warmup>0){
                        var intro=new SimTimeline();
                        EntityManager.SupportRun.Append(intro,8,9,Boss,this,shift:warmup);
                        Play(intro);
                    }
                    Scheduler.PlayAt(exercise, Origin, Origin);
                });
                EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
                {
                    BNpcBaseId = 12605, BNpcNameId = 3458, Level = 90, MaxHealthPoints = 10000000, Targetable = true,
                    Pos = new Vector3(Center, 0), Heading = (float)Math.PI
                }, actor => { Boss = actor; ready(); });
                // 不可见的辅助实体只负责本体的灭绝之诗和腾龙枪。每个落点单独预加载一个分身。
                if (late) Dummy(new Vector3(Center, 0), 0, actor => { LanceHelper = actor; ready(); }, 3458);
                for (int i = 0; i < Divers.Length; i++)
                {
                    int index = i;
                    EntityManager.SpawnNetworkBNpc(DiverSpec(), actor => { Divers[index] = actor; ready(); });
                }
            }), "准备尼德霍格与小队");
        }

        protected abstract void Arrange(SimTimeline timeline);

        internal static void Present(SimActor actor, Vector2 position, float heading)
        {
            actor.ActorSetPos(new Vector3(position, 0), heading);
            actor.EnableDraw();
            actor.SetReadyToDraw();
        }

        internal static void Park(SimActor actor) => actor.ActorSetPos(Waiting, 0);

        internal void JumpAt(SimActor actor, Vector2 position, float heading)
        {
            Present(actor, position, heading);
            Scheduler.ScheduleAfter(.6, () => Park(actor), "分身起跳离场");
        }

        internal static void AimAt(SimActor actor, Vector2 point, float heading)
        {
            Present(actor, point, heading);
            actor.Cast(26378u, target:actor, omenDelay:0, omenPosition:new Vector3(point,0),
                omenHeading:heading, castTime:4.5f, executeOnFinish:false);
        }

        internal void LockBeams(Vector2[] towers, int start, int count)
        {
            var snapshot = PartySnapshot.Capture(Party);
            for (int i = start; i < start + count; ++i)
            {
                var nearest = snapshot.Nearest(towers[i]).Value;
                Vector2 d = nearest.Position - towers[i];
                float face = d.LengthSquared() < .0001f ? nearest.Actor.JudgementHeading : (float)Math.Atan2(d.X,d.Y);
                _beamHeadings[i] = face;
                AimAt(Divers[i], towers[i], face);
            }
        }

        internal void ResolveBeams(Vector2[] towers, int start, int count, string label)
        {
            var beams = new List<SimMechanic>();
            for (int i = start; i < start + count; ++i)
            {
                var diver = Divers[i];
                float face = _beamHeadings[i];
                beams.Add(new AreaMechanic("龙炮直线", ActionArea.Rectangle(62,8), towers[i])
                {
                    FailureSeverity = MechanicFailureSeverity.Warning, Failed = PracticeAreaFailure("龙炮直线"),
                    Heading = face, MaxPlayers = 0,
                    Visual = result => diver.ExecuteActionEffect(26378u, diver, face, hitTargets:result.HitActors)
                });
                Scheduler.ScheduleAfter(1.2, () => Park(diver), "龙炮分身离场");
            }
            EntityManager.RunMechanic(new MechanicGroup(beams) { Name = label });
        }

        // 塔读条用分身本身。另绘制与判定等大的独立地圈，不依赖技能预兆的显示设置。
        private readonly object _towerEffects = new object();
        internal const string TowerCircle = "s5p5_general_blue_01e1";
        internal const float TowerRadius = 5;
        internal static uint TowerAction(int count, bool dive) => dive ? 26385u : (uint)(26390 + count);
        internal void ShowTower(SimActor caster, Vector2 center, int count, float seconds, bool dive)
        {
            var point = new Vector3(center,0);
            float heading = (float)Math.Atan2(Center.X - center.X, Center.Y - center.Y);
            Present(caster, center, heading);
            float cast = dive ? 2.5f : 5f;
            void StartCast() => caster.Cast(TowerAction(count,dive), omenDelay:0, omenPosition:point,
                omenHeading:heading, castTime:cast, executeOnFinish:false);
            if (seconds > cast) Scheduler.ScheduleAfter(seconds-cast,StartCast,"地面塔读条");
            else StartCast();
            try
            {
                VfxManager.ShowOmen(TowerCircle, point, 0, new Vector3(TowerRadius,TowerRadius,1), seconds, _towerEffects);
            }
            catch (Exception e)
            {
                _host.LogWarning("P3 独立塔圈显示失败，保留技能原生预兆。" + e.Message);
            }
        }
        internal void ClearTowers()
        {
            try { VfxManager.Remove(_towerEffects); }
            catch (Exception e) { _host.LogWarning("P3 独立塔圈清理失败。" + e.Message); }
        }
        protected override void OnStop() => ClearTowers();
        internal override bool HasPendingCleanup => VfxManager.HasEffect(_towerEffects);

        protected void MoveBot(int slot, Vector2 point, double arrive, double hold)
        {
            if (slot != PlayerSlot - 1)
                Party[slot].MoveForMechanic(SimPosition.Ellipse(point, 0.12f), Origin + arrive, Origin + hold, urgent: true);
        }

        protected void Guide(string message)
        {
            if (!EntityManager.BlindPractice) Speak(message);
        }

        protected void Speak(string message)
        {
            _host.LogSim(message);
            GameChat.SendEcho(message);
        }

        protected void End(SimTimeline timeline, double at)
        {
            timeline.At(at, () =>
            {
                if (!IsStage && Session.TrySetResult(SimSessionResult.Cleared))
                    Speak(PracticeCompletion("通过：" + _preset.Name));
            }, "练习通过");
            timeline.At(at + 2, FinishTimeline, "结束练习");
        }
    }

    [PhaseSelectionOrder(3.2)]
    internal sealed class P3四方塔 : P3练习
    {
        public override string Name => "P3 四方塔（人数换位）";
        protected override string MoogleDescription => TowerInstructions;
        public override string Description => "从四方塔预站位开始，按塔的提示人数补位。西北 MT/H1，东北 ST/H2，东南 D2/D4，西南 D1/D3。奶妈与远程留塔，坦克和近战顺时针、逆时针、对面依次补缺。练习到四塔结算。";
        public override Type SimLogicType => typeof(P3四方塔逻辑);
    }

    internal sealed class P3四方塔逻辑 : P3练习逻辑
    {
        // 顺时针，自西北起。这里采用练习场布局；塔判定半径均为 5 米。
        private static readonly int[] OriginalAnchor = { 2, 3, 7, 6 };
        private int[] Anchor => UseMoogleGuide ? P3分工.MoogleAnchors : OriginalAnchor;
        private static readonly int[] Flex = { 0, 1, 5, 4 };
        private static readonly string[] Labels = { "西北", "东北", "东南", "西南" };
        private Vector2 Tower(int i) => UseMoogleGuide ? P3LatePlan.Towers[i] : Center + P3分工.TowerOffsets[i];
        private Vector2 Stand(int i,bool fixedRole) => UseMoogleGuide ? P3LatePlan.MoogleTowerPoint(i,fixedRole) :
            Tower(i) + new Vector2(0,fixedRole ? -.6f : .6f);

        public P3四方塔逻辑(PluginHost host, SimPresetBase preset) : base(host, preset, 4) { }

        protected override void Arrange(SimTimeline timeline)
        {
            // 随机轮换实战中需要补位的人数组合。
            var patterns = new[] { new[] { 1, 1, 2, 4 }, new[] { 1, 1, 3, 3 }, new[] { 1, 2, 2, 3 } };
            var need = UseMoogleGuide ? P3LatePlan.Counts(Random) :
                patterns[Random.Next(patterns.Length)].OrderBy(_ => Random.Next()).ToArray();
            var destination = P3分工.AssignTowers(need);
            if (UseMoogleGuide)
                Guide("［莫古力］西北 MT/D3，东北 ST/D4，西南 H1/D1，东南 H2/D2。奶远站数字标，坦近贴塔内缘。单人塔面向场中看左、右、对角补位。");
            for (var i = 0; i < 4; i++)
            {
                Party[Anchor[i]].Pos = Stand(i,true);
                Party[Flex[i]].Pos = Stand(i,false);
                MoveBot(Anchor[i], Stand(i,true), 0.5, P3分工.TowerHit + 0.5);
                MoveBot(Flex[i], Stand(i,false), 0.5, P3分工.TowerReveal + 0.1);
            }

            timeline.At(P3分工.TowerReveal, () =>
            {
                Speak("四方塔：" + string.Join("，", Enumerable.Range(0, 4).Select(i => Labels[i] + need[i] + "人")));
                for (var i = 0; i < 4; i++)
                {
                    ShowTower(Divers[i],Tower(i),need[i],
                        (float)(P3分工.TowerHit - P3分工.TowerReveal),false);
                    MoveBot(Flex[i], UseMoogleGuide ? Stand(destination[i],false) :
                        Tower(destination[i]) + new Vector2(0, 0.8f), P3分工.TowerHit - 0.3, P3分工.TowerHit + 0.5);
                }
            }, "四塔人数显现");
            timeline.At(P3分工.TowerHit, ClearTowers, "收回四塔预兆");
            timeline.At(P3分工.TowerHit, () => EntityManager.RunMechanic(new MechanicGroup(Enumerable.Range(0, 4).Select(i =>
                new AreaMechanic(Labels[i] + "塔", ActionArea.Circle(TowerRadius), Tower(i))
                {
                    RequiredPlayers = need[i], FailureSeverity = MechanicFailureSeverity.Warning,
                    Failed = PracticeAreaFailure(Labels[i] + "塔", new[] { Anchor[i] }.Concat(Flex.Where((slot, group) => destination[group] == i)).ToArray()),
                    Visual = result => Divers[i].ExecuteActionEffect(result.Success ? TowerAction(need[i],false) : 26395u,
                        Divers[i], hitTargets: result.Success ? result.HitActors : Party)
                })) { Name = "暗天龙炎冲四方塔" }), "同时结算四塔");
            End(timeline, P3分工.TowerHit + 1.3);
        }
    }
}
