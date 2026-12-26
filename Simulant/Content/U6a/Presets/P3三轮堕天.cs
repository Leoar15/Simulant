using Simulant.Core;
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
    [PhaseSelectionOrder(3.15)]
    internal sealed class P3三轮堕天 : P3练习
    {
        public override string Name => "P3 堕天龙炎冲（三轮连续）";
        protected override string MoogleDescription => DiveInstructions;
        public override string Description => "Westhogg。练完整三轮 3/2/3 人放塔、接塔、五人分摊、两组钢铁月环与三轮最近人龙炮。有箭头时朝西，二号西北和东北放塔。本人岗位与顺位可选。末轮龙炮结束即收场。";
        public override Type SimLogicType => typeof(P3三轮堕天逻辑);
        public P3三轮堕天()
        {
            Options.Add(new ComboBoxOption<int>(nameof(P3三轮堕天逻辑.MyNumber), "本人顺位", 0,
                new Map<int> {[0]="随机",[1]="一号",[2]="二号",[3]="三号"}));
            Options.Add(new ComboBoxOption<int>(nameof(P3三轮堕天逻辑.ArrowMask), "有方向箭头的组", 0,
                new Map<int> {[0]="随机",[1]="一号",[2]="二号",[4]="三号",[3]="一、二号",[5]="一、三号",[6]="二、三号"}));
        }
    }

    internal sealed class P3三轮堕天逻辑 : P3练习逻辑
    {
        [SimOption] public int MyNumber { get; set; }
        [SimOption] public int ArrowMask { get; set; }
        public P3三轮堕天逻辑(PluginHost host, SimPresetBase preset) : base(host, preset, 8) {}
        protected override void Arrange(SimTimeline timeline)
        {
            for (int i = 0; i < 8; i++) Party[i].Pos = Center + P3分工.StartPosition(i);
            new P3ThreeDiveSequence(this, Boss, Divers, PlayerSlot - 1, MyNumber, ArrowMask).AddTo(timeline, 0);
            End(timeline, P3ThreeDiveSequence.Duration + 0.5);
        }
    }

    // The caller owns the party, boss, divers and finish. An independent diver is used per jump
    // so the previous tower's Geirskogul can overlap with the next tower cast.
    internal sealed class P3ThreeDiveSequence
    {
        internal const double Duration = P3ThreeDivePlan.Duration;
        private static readonly Vector2 Center = new Vector2(100,100);
        private static readonly string[] Lanes = {"西","南","东"};
        private static readonly int[] DiverStart = {0,3,5};
        private readonly P3练习逻辑 _owner;
        private readonly bool _moogle;
        private readonly SimActor _boss;
        private readonly SimActor[] _divers;
        private readonly int _self, _mask;
        private readonly int[] _slots;
        private readonly bool _firstOut, _secondOut;
        private readonly Vector2[] _centers = new Vector2[8];
        private List<SimActor> Party => _owner.EntityManager.Party;
        private double _origin;

        internal P3ThreeDiveSequence(P3练习逻辑 owner, SimActor boss, SimActor[] divers, int selfSlot, int myNumber = 0, int arrowMask = 0)
        {
            if (selfSlot < 0 || selfSlot >= 8 || myNumber < 0 || myNumber > 3 || arrowMask < 0 || arrowMask > 6)
                throw new ArgumentOutOfRangeException("Invalid Dragonsong dive assignment.");
            if (divers == null || divers.Length < 8 || divers.Take(8).Any(h => h == null))
                throw new ArgumentException("三轮堕天需要八个已就绪的分身。", nameof(divers));
            _owner = owner; _boss = boss; _divers = divers; _self = selfSlot;
            _moogle = owner.UseMoogleGuide;
            _slots = P3分工.AssignJumpSlots(owner.Random, selfSlot, myNumber);
            _mask = arrowMask > 0 ? arrowMask : owner.Random.Next(1,7);
            _firstOut = owner.Random.Next(2) == 0;
            _secondOut = owner.Random.Next(2) == 0;
        }

        internal void AddTo(SimTimeline timeline, double offset)
        {
            var t = new SimTimeline();
            t.At(0, () =>
            {
                _origin = _owner.Scheduler.ElapsedSeconds;
                _boss.Cast(26381, target:_boss, castTime:5);
            }, "三轮堕天开始");
            for (int k = 0; k < P3ThreeDivePlan.Moves.Length; k++)
            {
                int pose = k;
                t.At(P3ThreeDivePlan.Moves[k], () => Move(pose), "堕天队友走位 " + (k+1));
            }
            t.At(5, () => Mark(false), "显示三组顺位");
            t.At(7.1, () => Mark(true), "显示跳跃方向");
            if (_moogle)
                t.At(7.1, () => Move((int)P3DivePose.Drop1, true), "莫古力麻将按箭头归位");
            t.At(7.1, () => _boss.Cast(_firstOut ? 26386u : 26387u, target:_boss, castTime:7.6f), "第一组龙牙龙爪");
            t.At(28.6, () => {
                _boss.Cast(_secondOut ? 26386u : 26387u, target:_boss, castTime:7.6f);
                _owner.BlindCue(_secondOut ? "［尼德霍格］钢铁起手" : "［尼德霍格］月环起手");
            }, "第二组龙牙龙爪");
            t.At(P3ThreeDivePlan.Stacks[0], () => Stack(0), "第1轮暴君之瞳");
            t.At(P3ThreeDivePlan.Stacks[2], () => Stack(2), "第3轮暴君之瞳");
            for (int w = 0; w < 3; w++)
            {
                int wave = w;
                t.At(P3ThreeDivePlan.Jumps[w], () => Jump(wave), "第" + (w+1) + "轮放塔");
                t.At(P3ThreeDivePlan.Towers[w]-2.5, () => ShowTowers(wave), "第" + (w+1) + "轮塔读条");
                t.At(P3ThreeDivePlan.Towers[w], () => Soak(wave), "第" + (w+1) + "轮接塔");
                t.At(P3ThreeDivePlan.Beams[w], () => Aim(wave), "第" + (w+1) + "轮锁定最近人");
                t.At(P3ThreeDivePlan.Beams[w]+4.5, () => Fire(wave), "第" + (w+1) + "轮龙炮结算");
            }
            for (int j = 0; j < 4; j++)
            {
                bool moveOut = j == 0 ? _firstOut : j == 1 ? !_firstOut : j == 2 ? _secondOut : !_secondOut;
                t.At(P3ThreeDivePlan.Wheels[j], () => Wheel(moveOut), "第" + (j+1) + "次内外");
            }
            timeline.At(offset,t);
        }

        private void Move(int pose, bool afterArrows = false)
        {
            bool reset = _moogle && _owner is P3阶段末段逻辑 && pose == (int)P3DivePose.Dodge3;
            if (reset) _owner.GuideEcho("［莫古力］第三轮龙炮已锁向，MT 回北，其他人收进场中两侧避直线普攻。");
            for (int i=0; i<8; i++)
            {
                int slot = _slots[i];
                if (slot == _self) continue;
                bool lineup = _moogle && pose == (int)P3DivePose.Drop1 && !afterArrows;
                var point = Center + (lineup ? P3分工.MooglePreposition(i) : P3ThreeDivePlan.Position((P3DivePose)pose, i, _firstOut, _secondOut));
                if (reset) point = P3LatePlan.AfterThirdBait(slot);
                double hold = pose+1 < P3ThreeDivePlan.Moves.Length ? P3ThreeDivePlan.Moves[pose+1]+0.25 : Duration+0.1;
                double arrival = reset ? 47.07 : lineup ? 7.0 : P3ThreeDivePlan.Arrivals[pose];
                Party[slot].MoveForMechanic(SimPosition.Ellipse(point,0.08f), _origin+arrival, _origin+(reset ? 51.6 : hold), urgent:true);
            }
        }

        private void Mark(bool arrows)
        {
            for (int i=0; i<8; i++)
            {
                var actor = Party[_slots[i]];
                int w = P3ThreeDivePlan.Wave(i), amount = P3ThreeDivePlan.JumpOffset(i, _mask);
                if (!arrows)
                {
                    actor.ActorControl(ActorControlCategory.TargetIcon, (uint)(319+w), actor.Id);
                    actor.SetStatus((ushort)(3004+w), (float)(P3ThreeDivePlan.Jumps[w]-5+0.4), 0, _boss);
                }
                else
                    actor.SetStatus((ushort)(amount == 0 ? 2755 : amount > 0 ? 2756 : 2757), (float)(P3ThreeDivePlan.Jumps[w]-7.1+0.4), 0, _boss);

                if (_slots[i] == _self)
                {
                    string jump = amount==0 ? "原地" : amount>0 ? "前跳" : "后跳";
                    _owner.BlindCue(arrows ? "［堕天］"+(w+1)+" 号 · "+jump+(_firstOut?" · 钢铁起手":" · 月环起手")
                                             : P3分工.BlindNumber(i));
                }
                if (_moogle && _slots[i] == _self && !arrows)
                    _owner.GuideEcho("［莫古力］你是" + (w+1) + "号。一号站目标圈两侧与南，二号站北侧左右，三号在圈内排一行。");
                if (arrows == _moogle && _slots[i] == _self)
                {
                    string lane = _moogle ? P3分工.MoogleLane(i) :
                        w == 1 ? i == 3 ? "西北" : "东北" : Lanes[P3ThreeDivePlan.Lane(i)];
                    string duty = w == 0 ? (i == 1 ? "接第三轮南塔" : "接第二轮同侧塔") :
                                  w == 1 ? "接第三轮同侧塔" : "接第一轮同侧塔";
                    string guide = _moogle ? "一三号 B 上 D 下，二号 1 上 4 下。放箭头时朝西。" : "有箭头朝西。";
                    _owner.GuideEcho("［三轮堕天］你是" + (w+1) + "号，" + lane + "放塔，" + duty + "。踩塔后向外引龙炮，读条后躲开。" + guide);
                }
            }
        }

        private void Jump(int w)
        {
            var snapshot = PartySnapshot.Capture(Party);
            var rules = new List<SimMechanic>();
            var droppers = P3ThreeDivePlan.Droppers[w];
            for (int i=0; i<droppers.Length; i++)
            {
                int task = droppers[i], slot = _slots[task], id = DiverStart[w]+i;
                int delta = P3ThreeDivePlan.JumpOffset(task,_mask);
                var actor = Party[slot]; var diver = _divers[id];
                Vector2 point = snapshot.Get(slot).Position;
                float face = actor.JudgementHeading;
                if (delta != 0 && slot != _self && !actor.IsRemoteParticipant)
                {
                    face = -(float)Math.PI/2;
                    actor.FaceNetwork(face);
                }
                _centers[id] = P3分工.Landing(point,face,delta);
                _owner.JumpAt(diver,point,face);
                uint action = delta == 0 ? 26382u : delta > 0 ? 26383u : 26384u;
                rules.Add(new AreaMechanic("第"+(w+1)+"轮跳跃重叠", ActionArea.Circle(5),point)
                {
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=_owner.PracticeAreaFailure("第"+(w+1)+"轮跳跃重叠",slot),
                    LockedSnapshot=snapshot, RequiredPlayers=1,
                    Visual=r => diver.ExecuteActionEffect(action,actor,hitTargets:r.HitActors)
                });
                actor.RemoveStatus((ushort)(3004+w),_boss);
                actor.RemoveStatus((ushort)(delta == 0 ? 2755 : delta > 0 ? 2756 : 2757),_boss);
            }
            _owner.EntityManager.RunMechanic(new MechanicGroup(rules) {Name="第"+(w+1)+"轮跳跃"});
        }

        private void Stack(int w)
        {
            // Eye of the Tyrant snapshots after the jump and uses the player's position at its own node.
            var snapshot = PartySnapshot.Capture(Party);
            var stack = P3ThreeDivePlan.Stackers[w].Select(i => _slots[i]).ToArray();
            int target = stack[_owner.Random.Next(stack.Length)];
            _owner.EntityManager.RunMechanic(new AreaMechanic("第"+(w+1)+"轮暴君之瞳",ActionArea.Circle(6),target)
            {
                FailureSeverity=MechanicFailureSeverity.Warning, Failed=_owner.PracticeAreaFailure("第"+(w+1)+"轮暴君之瞳",stack),
                    LockedSnapshot=snapshot, RequiredPlayers=5, Check=hit => AreaMechanic.CheckPartyAssignment(hit,stack),
                Visual=r => _boss.ExecuteActionEffect(26388,Party[target],hitTargets:r.HitActors)
            });
        }

        private void ShowTowers(int w)
        {
            for (int i=0; i<P3ThreeDivePlan.Droppers[w].Length; i++)
            {
                int id = DiverStart[w]+i; var h = _divers[id];
                _owner.ShowTower(h,_centers[id],1,2.5f,true);
                if (_moogle && _slots[P3ThreeDivePlan.Soaker(w,i,_mask)] == _self)
                    _owner.GuideEcho("［莫古力］第" + (w+1) + "轮接塔，去" + P3分工.TowerBearing(_centers[id] - Center) + "。踩塔后向外引龙炮。");
            }
        }

        private void Soak(int w)
        {
            _owner.ClearTowers();
            var rules = new List<SimMechanic>();
            for (int i=0; i<P3ThreeDivePlan.Droppers[w].Length; i++)
            {
                int id = DiverStart[w]+i; var h = _divers[id];
                var expected = _slots[P3ThreeDivePlan.Soaker(w,i,_mask)];
                rules.Add(new AreaMechanic("第"+(w+1)+"轮单人塔",ActionArea.Circle(P3练习逻辑.TowerRadius),_centers[id])
                {
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=_owner.PracticeAreaFailure("第"+(w+1)+"轮单人塔",expected),
                    RequiredPlayers=1, Check=hit => AreaMechanic.CheckPartyAssignment(hit,new[]{expected}),
                    Visual=r => h.ExecuteActionEffect(r.Success ? 26385u : 26395u,h,hitTargets:r.Success ? r.HitActors : Party)
                });
            }
            _owner.EntityManager.RunMechanic(new MechanicGroup(rules) {Name="第"+(w+1)+"轮接塔"});
        }

        private void Aim(int w) =>
            _owner.LockBeams(_centers, DiverStart[w], P3ThreeDivePlan.Droppers[w].Length);

        private void Fire(int w) =>
            _owner.ResolveBeams(_centers, DiverStart[w], P3ThreeDivePlan.Droppers[w].Length, "第"+(w+1)+"轮龙炮");

        private void Wheel(bool moveOut)
        {
            _owner.EntityManager.RunMechanic(new AreaMechanic(moveOut ? "钢铁（远离）" : "月环（靠近）",
                moveOut ? ActionArea.Circle(8) : ActionArea.Donut(8,40),Center)
            {
                FailureSeverity=MechanicFailureSeverity.Warning, Failed=_owner.PracticeAreaFailure("钢铁/月环"),
                    MaxPlayers=0, Visual=r => _boss.ExecuteActionEffect(moveOut ? 26389u : 26390u,_boss,hitTargets:r.HitActors)
            });
        }
    }
}
