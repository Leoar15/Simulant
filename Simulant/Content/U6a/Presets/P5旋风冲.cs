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
    [PhaseSelectionOrder(5.1)]
    internal sealed class P5旋风冲 : DsrPracticePreset
    {
        public override PhaseData Phase => U6a.P5;
        public override string Name => "P5 一运旋风冲（双枪、蓝点与旋风）";
        protected override string MoogleDescription => "连续练习从圣徒化起，蓝标走左，右侧按坦克、输出、治疗分散。双雷面朝场外，一组左、二组右。斧骑月环后接古代爆震、天踵和三次顺劈。ST 在天踵读条期间挑衅。只练首轮可跳过开场。";
        public override string Description => "以旋风龙为相对北。两条枪线向各自骑士对面引导，蓝点往左侧远离人群，其余人往右。默认接练八人扇形、绿标双龙、四次圣坛核爆、五次苍天火液、无维空间与双雷，也可只练首轮。火液要求持续走动且不溅队友，地面持续伤害未模拟。旋风练习半径 1.5 米，扇形练习半角 7.5 度。止于最后一发地火，不含古代爆震与天踵。";
        public override Type SimLogicType => typeof(P5旋风冲Logic);
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            GuideOption(),
            new ComboBoxOption<int>(nameof(P5旋风冲Logic.PlayerSlot), "自身位置", 1, new Map<int>
            {
                [1] = "MT", [2] = "ST", [3] = "H1", [4] = "H2",
                [5] = "D1", [6] = "D2", [7] = "D3", [8] = "D4"
            }),
            new ComboBoxOption<int>(nameof(P5旋风冲Logic.Mark), "自身分工", 0, new Map<int>
            {
                [0] = "随机", [1] = "枪线", [2] = "蓝点", [3] = "首轮无标记",
                [4] = "后半绿标", [5] = "后半圣坛核爆", [6] = "后半苍天火液", [7] = "后半雷光链"
            }),
            new ComboBoxOption<int>(nameof(P5旋风冲Logic.FirstOnly), "练习长度", 0, new Map<int> {
                [0]="两段连续",[1]="只练首轮旋风"
            })
        };
    }

    internal sealed partial class P5旋风冲Logic : DsrGuideLogic
    {
        private static readonly Vector2 Center = new Vector2(100, 100);
        private static readonly string[] Slots = { "MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4" };
        private readonly SimActor[] _knights = new SimActor[2];
        private readonly EventObject[] _mines = new EventObject[8];
        private readonly bool[] _triggered = new bool[8];
        private SimActor _dragon, _jumper;
        private int[] _partyOrder;
        private Vector2[] _drops, _last;
        private int _rotation;
        private static readonly string[] MapSides = { "北", "东", "南", "西" };

        [SimOption] public int PlayerSlot { get; set; }
        [SimOption] public int Mark { get; set; }
        [SimOption] public int FirstOnly { get; set; }

        public P5旋风冲Logic(PluginHost host, SimPresetBase preset) : base(host, preset) { }

        protected override void BuildTimeline(SimTimeline timeline)
            => timeline.At(0, () => GeneratePartyMembers(PlayerSlot, PrepareActors), "准备七名队友");

        private void PrepareActors()
        {
            _rotation = Random.Next(4);
            _tail = new WrathTailPlan(Random);
            _partyOrder = Enumerable.Range(0, 8).OrderBy(i => Random.Next()).ToArray();
            if (Mark != 0)
            {
                int wanted = Mark == 1 ? Random.Next(2) : Mark == 2 ? 2 : Mark == 4 ? _tail.Green :
                    Mark == 5 ? _tail.Pyre : Mark == 6 ? _tail.LiquidTask : Mark == 7 ? _tail.ThunderA : Random.Next(3, 8);
                int current = Array.IndexOf(_partyOrder, PlayerSlot - 1);
                int swap = _partyOrder[wanted];
                _partyOrder[wanted] = _partyOrder[current];
                _partyOrder[current] = swap;
            }

            if (UseMoogleGuide) _tail = _tail.MoogleOrder(_partyOrder);
            var ready = WhenAllActorsReady(FirstOnly==0?9:4, () => Scheduler.ScheduleAfter(0.5, Begin, "实体就绪"));
            if(FirstOnly==0) PrepareTail(ready);
            Spawn(12646, 3984, new Vector2(0, -23), actor => _dragon = actor, ready);
            Spawn(12635, 3638, new Vector2(11.5f, -19.92f), actor => _knights[0] = actor, ready);
            Spawn(12633, 3636, new Vector2(-11.5f, -19.92f), actor => _knights[1] = actor, ready);
            Spawn(12634, 3637, new Vector2(0, 23), actor => _jumper = actor, ready);
        }

        private void Spawn(uint baseId, uint nameId, Vector2 local, Action<SimActor> bind, Action ready)
        {
            var pos = World(local);
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
            {
                BNpcBaseId = baseId, BNpcNameId = nameId, Level = 90, MaxHealthPoints = 1000000,
                Pos = new Vector3(pos, 0), Heading = Bearing(Center - pos), Targetable = false
            }, actor => { bind(actor); ready(); });
        }

        private Vector2 World(Vector2 local)
        {
            for (int i = 0; i < _rotation; i++)
                local = new Vector2(-local.Y, local.X);
            return Center + local;
        }

        internal static Vector2 BaitSpot(int task)
        {
            switch (task)
            {
                case 0: return new Vector2(-9.5f, 16.4f);
                case 1: return new Vector2(9.5f, 16.4f);
                case 2: return new Vector2(-16, -10);
                default: return new Vector2(16, 4 * (task - 5));
            }
        }

        private static float Bearing(Vector2 difference) => (float)Math.Atan2(difference.X, difference.Y);

        private void Begin()
        {
            if (UseMoogleGuide && FirstOnly==0) { BeginIncarnation(); return; }
            foreach (var actor in Party) actor.Pos = Center;
            BeginWrath();
        }

        private void BeginWrath()
        {
            var timeline = new SimTimeline();
            timeline.At(1, () =>
            {
                for (int i = 0; i < 2; i++) _knights[i].TetherTo(Party[_partyOrder[i]], 5);
                var blue = Party[_partyOrder[2]];
                blue.ActorControl(ActorControlCategory.TargetIcon, 0x0E, blue.Id);
                _dragon.Cast(27531u, target: _dragon, castTime: 5.7f, executeOnFinish: false);
                for (int i = 0; i < 8; i++)
                    MoveBot(i, World(BaitSpot(i)), 5.4, 6.1);
                var mine = Array.IndexOf(_partyOrder, PlayerSlot - 1);
                if (EntityManager.BlindPractice)
                    BlindCue(DsrBlindIdentity.Wrath(_partyOrder, PlayerSlot - 1) + " · 白龙在地图" + MapSides[_rotation] + "侧");
                if (UseMoogleGuide)
                    GuideEcho("［莫古力风枪］白龙为北，双枪交叉到南侧，蓝点去十点。右侧从北到南 " +
                        string.Join("、",_partyOrder.Skip(3).Select(s=>Slots[s])) + "。线消失后向内让开旋风。");
                else GuideEcho("［一运旋风冲］" + (mine < 2 ? "你有枪线，向连线骑士的对面引导。" :
                    mine == 2 ? "你是蓝点，去旋风龙的左侧远离全队。" : "你无点名，去旋风龙右侧。"));
            }, "双枪连线、蓝点与旋风冲读条");
            if(FirstOnly==0) AddTail(timeline);
            timeline.At(7, ResolveDive, "旋风冲、双枪与跳跃判定");
            timeline.At(7.65, () =>
            {
                for (int slot = 0; slot < 8; slot++)
                    _mines[slot] = EntityManager.SpawnEObj((ushort)slot, 0x1E8910u, new Vector3(_drops[slot], 0));
            }, "显示旋风");
            timeline.At(8.25, () =>
            {
                foreach (var mine in _mines) mine?.SetSharedTimelineState(1);
            }, "启动旋风物件动画");
            timeline.At(8.55, () => _last = Party.Select(p => p.Pos).ToArray(), "旋风开始检测");
            timeline.Repeat(8.55, 0.1, 39, _ => CheckMines(), "触碰旋风检测");
            timeline.At(12.55, () =>
            {
                if(FirstOnly==0){ClearFirstWinds();return;}
                if (IsStage || Session.TrySetResult(SimSessionResult.Cleared)) GameChat.SendEcho(PracticeCompletion("［一运旋风冲］全队通过。"));
                FinishTimeline();
            }, "回收场地物件和小队");
            EntityManager.SupportRun?.Append(timeline,13,35,_tailKing,this);
            Play(timeline);
        }

        private void MoveBot(int task, Vector2 pos, double arriveIn, double holdFor, double maxReaction = double.PositiveInfinity)
        {
            int slot = _partyOrder[task];
            if (slot != PlayerSlot - 1)
                Party[slot].MoveForMechanic(SimPosition.Ellipse(pos, 0.1f), Scheduler.ElapsedSeconds + arriveIn,
                    Scheduler.ElapsedSeconds + holdFor, urgent: true, maxReaction: maxReaction);
        }

        private void ResolveDive()
        {
            _drops = Party.Select(p => p.JudgementPosition).ToArray();
            CheckBoundary(_drops);
            var heading = Bearing(Center - _dragon.Pos);
            var dive = ActionArea.Rectangle(60, 10);
            var lineHits = Enumerable.Range(0, 8).Where(i => dive.Contains(_drops[i], _dragon.Pos, heading)).ToArray();
            _dragon.ExecuteActionEffect(27531u, _dragon, heading, lineHits.Select(i => Party[i]), 8);
            FailSlots(lineHits, "在旋风冲直线上");

            for (int k = 0; k < 2; k++)
            {
                var knight = _knights[k];
                int bait = _partyOrder[k];
                Vector2 to = _drops[bait] - knight.Pos;
                var angle = Bearing(to);
                var lane = ActionArea.Rectangle(Math.Max(0.1f, to.Length()), 16);
                var hits = Enumerable.Range(0, 8).Where(i => i == bait || lane.Contains(_drops[i], knight.Pos, angle)).ToArray();
                knight.CancelTether(0, 5);
                knight.ExecuteActionEffect(27530u, Party[bait], angle, hits.Select(i => Party[i]), 8);
                BlameOverlap(bait,hits,Slots[bait]+"的枪线波及队友");
            }

            int marked = _partyOrder[2];
            var splash = Enumerable.Range(0, 8).Where(i => Vector2.DistanceSquared(_drops[i], _drops[marked]) <= 24 * 24).ToArray();
            _jumper.ExecuteActionEffectAt(0x72A2u, new Vector3(_drops[marked], 0), 0, hitTargets: splash.Select(i => Party[i]), packetTargetCapacity: 8);
            BlameOverlap(marked,splash,"蓝点波及队友");

            for (int i = 0; i < 8; i++)
            {
                var local = BaitSpot(i);
                MoveBot(i, World(local - Vector2.Normalize(local) * 4), 1.4, 6);
            }
        }

        internal static bool CrossesTwister(Vector2 from, Vector2 to, Vector2 point)
        {
            var travel = to - from;
            float length = travel.LengthSquared();
            float t = length > 0 ? Math.Max(0, Math.Min(1, Vector2.Dot(point - from, travel) / length)) : 0;
            return Vector2.DistanceSquared(from + t * travel, point) <= 1.5f * 1.5f;
        }

        private void CheckMines()
        {
            var current = Party.Select(p => p.Pos).ToArray();
            CheckBoundary(current);
            for (int mine = 0; mine < 8; mine++)
            {
                if (_triggered[mine]) continue;
                var caught = Enumerable.Range(0, 8).Where(i => CrossesTwister(_last[i], current[i], _drops[mine])).ToArray();
                if (caught.Length == 0) continue;
                _dragon.ExecuteActionEffectAt(27532u, new Vector3(_drops[mine], 0), 0, hitTargets: caught.Select(i => Party[i]), packetTargetCapacity: 8);
                _triggered[mine] = true;
                if (_mines[mine] != null) EntityManager.Delete(_mines[mine]);
                _mines[mine] = null;
                FailSlots(caught, "踩入" + Slots[mine] + "的旋风");
            }
            _last = current;
        }

        // Thordan's circular arena in the 968 scenario (DsrConstants.Geometry.ThordanArenaRadius).
        internal static bool OutsideArena(Vector2 position) => Vector2.DistanceSquared(position, Center) > 21.5f * 21.5f;

        private void CheckBoundary(Vector2[] positions)
        {
            ReportPracticeEntries("一运旋风冲·场边",Enumerable.Range(0,positions.Length).Where(i=>OutsideArena(positions[i])));
        }

        private void BlameOverlap(int bait,int[] hits,string reason)
        {
            var offenders=new HashSet<int>();
            float BaitError(int slot)=>Vector2.Distance(_drops[slot],World(BaitSpot(Array.IndexOf(_partyOrder,slot))));
            float ownerError=BaitError(bait);
            foreach(int other in hits.Where(slot=>slot!=bait))
            {
                float otherError=BaitError(other);
                if(ownerError>=otherError-.25f)offenders.Add(bait);
                if(otherError>=ownerError-.25f)offenders.Add(other);
            }
            FailSlots(offenders,reason);
        }
        private void FailSlots(IEnumerable<int> slots,string reason)
        {
            var offenders=slots.Distinct().ToArray();
            if(offenders.Length>0)ReportPracticeMistake(offenders,"一运旋风冲·"+reason);
        }
        private void Fail(int slot, string reason)
        {
            ReportPracticeMistake(new[]{slot},"一运旋风冲·"+reason);
        }
    }
}
