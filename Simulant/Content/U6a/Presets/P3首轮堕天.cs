using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Options;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(3.1)]
    internal sealed class P3首轮堕天 : P3练习
    {
        public override string Name => "P3 堕天龙炎冲（首轮放塔与接塔）";
        protected override string MoogleDescription => DiveInstructions + "首轮三号接塔后，向外引分身，武神枪锁向后躲开。";
        public override string Description => "练第一轮一号起跳、北侧分摊、钢铁月环和三号接塔。按西、南、东预分位；一号有箭头时，前后跳都朝西。三号踩塔后向外引分身，武神枪锁向后躲开。";
        public override Type SimLogicType => typeof(P3首轮堕天逻辑);
        public P3首轮堕天()
        {
            Options.Add(new ComboBoxOption<int>(nameof(P3首轮堕天逻辑.MyNumber), "本人顺位", 0,
                new Map<int> { [0] = "随机", [1] = "一号放塔", [2] = "二号北侧分摊", [3] = "三号接塔" }));
            Options.Add(new ComboBoxOption<int>(nameof(P3首轮堕天逻辑.Arrows), "一号方向", 0,
                new Map<int> { [0] = "随机", [1] = "有前后跳", [2] = "全员原地跳" }));
        }
    }

    internal sealed class P3首轮堕天逻辑 : P3练习逻辑
    {
        private static readonly string[] Directions = { "西", "南", "东" };
        // West/south/east for 1s, north pair for 2s, then west/south/east for 3s.
        private int[] _slots;
        private bool _arrows, _outFirst;
        private readonly Vector2[] _towers = new Vector2[3];
        [SimOption] public int MyNumber { get; set; }
        [SimOption] public int Arrows { get; set; }

        public P3首轮堕天逻辑(PluginHost host, SimPresetBase preset) : base(host, preset, 3) { }

        protected override void Arrange(SimTimeline timeline)
        {
            _arrows = Arrows == 1 || (Arrows == 0 && Random.Next(2) == 0);
            _outFirst = Random.Next(2) == 0;
            _slots = P3分工.AssignJumpSlots(Random, PlayerSlot - 1, MyNumber);
            var mine = Array.IndexOf(_slots, PlayerSlot - 1);

            for (int i = 0; i < 8; i++)
            {
                Vector2 start = Center + P3分工.StartPosition(i);
                Party[_slots[i]].Pos = start;
                MoveBot(_slots[i], start, 0.5, 5.2);
            }
            timeline.At(0, () => Boss.Cast(26381, target: Boss, castTime: 5), "堕天龙炎冲读条");
            timeline.At(5, () =>
            {
                BlindCue(P3分工.BlindNumber(mine)+(mine>=3?"":!_arrows || mine==1?" · 原地":mine==0?" · 后跳":" · 前跳"));
                string position = mine < 3 ? Directions[mine] + "放塔" :
                    mine < 5 ? "北侧分摊" : Directions[mine - 5] + "接塔";
                Guide(UseMoogleGuide ? "［莫古力］你是" + P3分工.Number(mine) + "号，" + position + "。一号和三号 B 上 D 下，圆圈在 C，箭头朝西处理。":
                    "首轮练习：" + P3分工.Number(mine) + "号，" + position + "。一号有箭头时朝西。");
                for (int i = 0; i < 8; i++)
                {
                    var actor = Party[_slots[i]];
                    actor.ActorControl(ActorControlCategory.TargetIcon, (uint)(318 + P3分工.Number(i)), actor.Id);
                    actor.SetStatus((ushort)(3003 + P3分工.Number(i)), 18, 0, Boss);
                    if (i < 3)
                    {
                        // 西侧后跳、东侧前跳朝西。两侧落塔位置因此互换。
                        ushort status = (ushort)(_arrows && i != 1 ? (i == 0 ? 2757 : 2756) : 2755);
                        actor.SetStatus(status, 10, 0, Boss);
                    }
                    Vector2 point = UseMoogleGuide ? P3分工.MooglePreposition(i) : P3分工.JumpPosition(i);
                    MoveBot(_slots[i], Center + point, UseMoogleGuide ? 7.0 : 13.7, P3分工.FirstMove + 0.1);
                }
            }, "分配个人顺位与放塔方向");
            if (UseMoogleGuide)
                timeline.At(7.1, () =>
                {
                    for (int i = 0; i < 8; i++)
                        MoveBot(_slots[i], Center + P3分工.JumpPosition(i), 13.7, P3分工.FirstMove + 0.1);
                }, "莫古力一号放塔，二三号回北分摊");
            timeline.At(7.1, () => {
                Boss.Cast(_outFirst ? 26386u : 26387u, target: Boss, castTime: 7.6f);
                BlindCue(_outFirst ? "［尼德霍格］钢铁起手" : "［尼德霍格］月环起手");
            }, "龙牙龙爪读条");
            timeline.At(14.7, ResolveJumps, "一号跳跃与暴君之瞳");
            timeline.At(P3分工.FirstMove, () => MoveForWheel(_outFirst, P3分工.FirstWheel - 0.2, P3分工.FirstWheel + 0.2), "第一次内外走位");
            timeline.At(P3分工.FirstWheel, () => ResolveWheel(_outFirst), "第一次钢铁或月环");
            timeline.At(18.5, () =>
            {
                MoveForWheel(!_outFirst, 21.0, 21.9);
                for (int i = 0; i < 3; i++)
                {
                    ShowTower(Divers[i],_towers[i],1,2.7f,true);
                    if (UseMoogleGuide && mine == 5 + (_arrows ? 2-i : i))
                        Guide("［莫古力］首轮接塔，去" + P3分工.TowerBearing(_towers[i] - Center) + "。");
                }
            }, "首轮接塔读条与第二次走位");
            timeline.At(21.2, ResolveTowers, "首轮三塔结算");
            timeline.At(21.5, () => ResolveWheel(!_outFirst), "第二次钢铁或月环");
            // 短练也保留踩塔后的引导，用三轮练习的锁向、直线和队友走位。
            double lockAt = P3ThreeDivePlan.Beams[0], fireAt = lockAt + 4.5;
            timeline.At(21.58, () =>
            {
                if (mine >= 5) Guide("三号向外引导分身，武神枪锁向后躲开。");
                MoveForBait(P3DivePose.Bait1Drop2, lockAt);
            }, "三号引导分身");
            timeline.At(lockAt, () => LockBeams(_towers, 0, 3), "首轮锁定最近人");
            timeline.At(lockAt + .1, () => MoveForBait(P3DivePose.Dodge1, fireAt), "躲开首轮武神枪");
            timeline.At(fireAt, () => ResolveBeams(_towers, 0, 3, "首轮龙炮"), "首轮龙炮结算");
            End(timeline, fireAt + 1.3);
        }

        private void MoveForBait(P3DivePose pose, double until)
        {
            for (int i = 0; i < 8; ++i)
                MoveBot(_slots[i], Center + P3ThreeDivePlan.Position(pose, i, _outFirst, false),
                    P3ThreeDivePlan.Arrivals[(int)pose], until + .1);
        }

        private void ResolveJumps()
        {
            var snapshot = PartySnapshot.Capture(Party);
            var mechanics = new List<SimMechanic>();
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var slot = _slots[i];
                var actor = Party[slot];
                // 模拟队员按该解法转向。玩家的坐标与朝向在跳跃结算时读取。
                int offset = P3分工.JumpOffset(i, _arrows);
                var jumpPosition = snapshot.Get(slot).Position;
                float jumpHeading = actor.JudgementHeading;
                if (offset != 0 && slot != PlayerSlot - 1 && !actor.IsRemoteParticipant)
                {
                    jumpHeading = -(float)Math.PI/2;
                    actor.FaceNetwork(jumpHeading);
                }
                _towers[i] = P3分工.Landing(jumpPosition, jumpHeading, offset);
                uint action = offset < 0 ? 26384u : offset > 0 ? 26383u : 26382u;
                JumpAt(Divers[i], jumpPosition, jumpHeading);
                mechanics.Add(new AreaMechanic("一号跳跃：" + Directions[i], ActionArea.Circle(5), jumpPosition)
                {
                    FailureSeverity = MechanicFailureSeverity.Warning, Failed = PracticeAreaFailure("一号跳跃", slot),
                    LockedSnapshot = snapshot, RequiredPlayers = 1,
                    Visual = result => Divers[index].ExecuteActionEffect(action, actor, hitTargets: result.HitActors)
                });
                actor.RemoveStatus(3004, Boss);
                actor.RemoveStatus((ushort)(offset < 0 ? 2757 : offset > 0 ? 2756 : 2755), Boss);
            }
            // 北侧分摊选二、三号中的一个队员。同一快照检验整个五人组。
            var stackTarget = _slots[Random.Next(3, 8)];
            mechanics.Add(new AreaMechanic("暴君之瞳", ActionArea.Circle(6), stackTarget)
            {
                FailureSeverity = MechanicFailureSeverity.Warning, Failed = PracticeAreaFailure("暴君之瞳", _slots.Skip(3).ToArray()),
                    LockedSnapshot = snapshot, RequiredPlayers = 5,
                Check = hit => AreaMechanic.CheckPartyAssignment(hit, _slots.Skip(3)),
                Visual = result => Boss.ExecuteActionEffect(26388, Party[stackTarget], hitTargets: result.HitActors)
            });
            EntityManager.RunMechanic(new MechanicGroup(mechanics) { Name = "堕天龙炎冲首跳" });
        }

        private void MoveForWheel(bool moveOut, double arrive, double hold)
        {
            for (int i = 0; i < 8; i++)
                MoveBot(_slots[i], Center + P3分工.WheelPosition(i, moveOut), arrive, hold);
        }

        private void ResolveWheel(bool moveOut)
        {
            var danger = moveOut ? ActionArea.Circle(8) : ActionArea.Donut(8, 40);
            EntityManager.RunMechanic(new AreaMechanic(moveOut ? "钢铁（远离）" : "月环（靠近）", danger, Center)
            {
                FailureSeverity = MechanicFailureSeverity.Warning, Failed = PracticeAreaFailure("钢铁/月环"),
                    MaxPlayers = 0,
                Visual = result => Boss.ExecuteActionEffect(moveOut ? 26389u : 26390u, Boss, hitTargets: result.HitActors)
            });
        }

        private void ResolveTowers()
        {
            ClearTowers();
            EntityManager.RunMechanic(new MechanicGroup(Enumerable.Range(0, 3).Select(i =>
                new AreaMechanic("首轮接塔", ActionArea.Circle(TowerRadius), _towers[i])
                {
                    FailureSeverity = MechanicFailureSeverity.Warning, Failed = PracticeAreaFailure("首轮接塔", _slots[5 + (_arrows ? 2-i : i)]),
                    RequiredPlayers = 1,
                    Check = hit => hit.Any(member => Array.IndexOf(_slots, member.Slot) < 5) ? "本练习由三号接首轮塔。" : null,
                    Visual = result => Divers[i].ExecuteActionEffect(result.Success ? 26385u : 26395u, Divers[i],
                        hitTargets: result.Success ? result.HitActors : Party)
                })) { Name = "首轮接塔" });
        }
    }
}
