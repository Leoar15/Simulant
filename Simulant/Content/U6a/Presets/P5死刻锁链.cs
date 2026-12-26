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
    [PhaseSelectionOrder(5.2)]
    internal sealed class P5死刻锁链 : DsrPracticePreset
    {
        public override PhaseData Phase => U6a.P5;
        public override string Name => "P5 死刻后半（锁链、击退与白圈）";
        protected override string MoogleDescription => "从横排分组后的手柄标记开始。两名圆死宣分东西，叉在南北，方块和三角去斜角。击退时避开骑神与场边龙眼的双凝视。";
        public override string Description => "以地图北为相对北，从手柄标记出现前起练。采用死宣站定、无死宣调整：圆在东西，叉在南北，方与三角随有死宣的同标队友调整。击退时避开骑神与场边龙眼的双凝视，断链、分散，有死宣进白圈。白圈预置，省略前段引导和陨石。练习按超过 36 米断链、1 米内净化判定。";
        public override Type SimLogicType => typeof(P5死刻锁链逻辑);
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            GuideOption(),
            new ComboBoxOption<int>(nameof(P5死刻锁链逻辑.PlayerSlot), "自身岗位", 1, new Map<int> {
                [1]="MT", [2]="ST", [3]="H1", [4]="H2", [5]="D1", [6]="D2", [7]="D3", [8]="D4"
            }),
            new ComboBoxOption<int>(nameof(P5死刻锁链逻辑.MyMark), "自身分工", 0, new Map<int> {
                [0]="随机", [1]="死宣＋圆", [2]="死宣＋方", [3]="死宣＋三角",
                [4]="无死宣＋方", [5]="无死宣＋三角", [6]="无死宣＋叉"
            }),
            new ComboBoxOption<int>(nameof(P5死刻锁链逻辑.ShowDirection), "个人落点提示", 0, new Map<int> {
                [0]="关闭，自行读标", [1]="开启，聊天显示方向"
            })
        };
    }

    // Task numbers denote physical spots, independent of party ordering. North is map north.
    internal static class DothPlan
    {
        internal static readonly Vector2 Center = new Vector2(100, 100);
        internal const float Knockback = 16, Wall = 21.5f;
        private static readonly Vector2[] Axes = {
            new Vector2(-1,0), new Vector2(1,0), new Vector2(-1,-1), new Vector2(1,-1),
            new Vector2(1,1), new Vector2(-1,1), new Vector2(0,-1), new Vector2(0,1)
        };
        internal static Vector2 Spot(int task, float radius) => Center + Vector2.Normalize(Axes[task]) * radius;
        internal static Vector2 MoogleSpot(int task,float radius)
            => Spot(task>=2 && task<=5 ? 7-task : task,radius);
        internal static int Partner(int task)
        {
            switch (task) { case 2: return 4; case 3: return 5; case 4: return 2; case 5: return 3; default: return task ^ 1; }
        }
        internal static Vector2 DoomStart(int task) => Spot(task, 3.3f);
        internal static bool Doomed(int task) => task < 4;
        internal static uint Icon(int task, bool mirror)
        {
            if (task < 2) return 281;
            if (task > 5) return 284;
            return ((task == 2 || task == 4) != mirror) ? 282u : 283u;
        }
        internal static int Duty(int task, bool mirror)
        {
            var icon = Icon(task, mirror);
            if (icon == 281) return 1;
            if (icon == 284) return 6;
            return Doomed(task) ? (icon == 283 ? 2 : 3) : (icon == 283 ? 4 : 5);
        }
        internal static int[] Assign(Random random, int player, int duty, bool mirror)
        {
            var candidates = Enumerable.Range(0, 8).Where(t => duty == 0 || Duty(t, mirror) == duty).ToArray();
            int wanted = candidates[random.Next(candidates.Length)];
            var others = Enumerable.Range(0, 8).Where(slot => slot != player).ToArray();
            for (int i = others.Length - 1; i > 0; i--)
            {
                int j = random.Next(i+1), tmp = others[j]; others[j] = others[i]; others[i] = tmp;
            }
            var slots = new int[8];
            for (int i = 0, j = 0; i < 8; i++) slots[i] = i == wanted ? player : others[j++];
            if (slots[6] > slots[7]) { int tmp = slots[6]; slots[6] = slots[7]; slots[7] = tmp; }
            return slots;
        }
        internal static bool ChainBreaks(Vector2 a, Vector2 b) => Vector2.DistanceSquared(a, b) > 36*36;
        internal static bool InSpread(Vector2 a, Vector2 b) => Vector2.DistanceSquared(a, b) <= 10*10;
        internal static bool InPool(Vector2 a, Vector2 b) => Vector2.DistanceSquared(a, b) <= 1;
        internal static bool InArena(Vector2 a) => Vector2.DistanceSquared(a, Center) < Wall*Wall;
    }

    internal partial class P5死刻锁链逻辑 : DsrGuideLogic
    {
        [SimOption] public int PlayerSlot { get; set; }
        // 死刻全程按 MyDoom 抽取整排分工，只有单练锁链时才指定手柄标记。
        [SimOption(Optional = true)] public int MyMark { get; set; }
        [SimOption] public int ShowDirection { get; set; }
        private static readonly string[] Slots = { "MT","ST","H1","H2","D1","D2","D3","D4" };
        private static readonly string[] Compass = { "西", "东", "西北", "东北", "东南", "西南", "北", "南" };
        private static readonly string[] MoogleCompass = { "西", "东", "西南", "东南", "东北", "西北", "北", "南" };
        private readonly EventObject[] _pools = new EventObject[4];
        private readonly bool[] _cleansed = new bool[4], _spent = new bool[4], _broken = new bool[8];
        private int[] _slots;
        private bool _mirror, _chained;
        private SimActor _knight, _mage;

        public P5死刻锁链逻辑(PluginHost host, SimPresetBase preset) : base(host, preset) { }
        protected override void BuildTimeline(SimTimeline timeline)
            => timeline.At(0, () => GeneratePartyMembers(PlayerSlot, PrepareActors), "准备七名队友");

        private void PrepareActors()
        {
            if (!IsStage) SetDothScenery(DsrStageScenery.Wrath);
            if (Full) { PrepareFullActors(); return; }
            _mirror = UseMoogleGuide || Random.Next(2) == 0;
            // Assign places the selected player first, including on random draws.
            _slots = DothPlan.Assign(Random, Session.LinkedRound == null ? PlayerSlot - 1 : 0, MyMark, _mirror);
            ChooseGazeSources();
            var ready = WhenAllActorsReady(4, () => Scheduler.ScheduleAfter(0.4, Begin, "死刻实体就绪"));
            Spawn(12602, 3639, DothPlan.Center, a => _knight = a, ready);
            Spawn(12603, 3642, DothPlan.Spot(1,9), a => _mage = a, ready);
            Spawn(12611, 3632, SourceBoss, a => _thordan = a, ready);
            PrepareEyeSource(ready);
        }

        private void Spawn(uint baseId, uint nameId, Vector2 position, Action<SimActor> assign, Action ready)
        {
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec {
                BNpcBaseId = baseId, BNpcNameId = nameId, Level = 90, MaxHealthPoints = 1000000,
                Pos = new Vector3(position, 0), Heading = 0, Targetable = false
            }, a => { assign(a); ready(); });
        }

        private SimActor Actor(int task) => Party[_slots[task]];
        private void MoveBot(int task, Vector2 target, double arrive, double hold)
        {
            if (_slots[task] == PlayerSlot - 1) return;
            double now = Scheduler.ElapsedSeconds;
            Actor(task).MoveForMechanic(SimPosition.Ellipse(target, 0.05f), now + arrive, now + hold, urgent: true);
        }

        private void Begin()
        {
            PlaceFullNpc(_thordan, SourceBoss);
            // Earlier line-up and bait are pre-solved. The two outside Dooms already have the circle bait.
            var line = Enumerable.Range(4, 4).OrderBy(i => _slots[i]).ToArray();
            for (int t = 0; t < 8; t++)
            {
                Actor(t).Pos = DothPlan.Doomed(t) ? FinalSpot(t,3.3f) :
                    DothPlan.Center + new Vector2((Array.IndexOf(line, t) - 1.5f) * 1.1f, UseMoogleGuide ? -1.4f : 1.4f);
                if (DothPlan.Doomed(t)) Actor(t).SetStatus((ushort)2976, 10.57f, source: _knight);
            }
            GuideEcho(UseMoogleGuide ? "［莫古力死刻］圆标在东西。死宣方左下、三角右下，无死宣三角左上、方右上。叉标按原横排左北右南。" :
                "［死刻］地图北固定。死宣已在场心旁对准白圈，保持位置等击退。无死宣的方、三角找同标记正对面，两个叉依原队列左北右南。");
            StartTail();
        }

        private void StartTail()
        {
            var tl = new SimTimeline();
            if (!Full) AddDoubleGaze(tl);
            tl.At(2, Mark, "八人手柄标记");
            tl.At(2.09, () => _mage.Cast(25310u, target: _mage, castTime: 6.7f, executeOnFinish: false), "苍穹之火读条");
            tl.At(3.21, () => _knight.Cast(25308u, target: _knight, castTime: 3.7f, executeOnFinish: false), "信仰读条");
            tl.At(4.25, () => {
                for (int p=0;p<4;p++) _pools[p] = EntityManager.SpawnEObj((ushort)p, 0x1EB685u, new Vector3(Pool(p), 0));
            }, "白圈就绪");
            tl.At(4.9, () => { foreach (var p in _pools) p?.SetSharedTimelineState(1); }, "显示白圈");
            tl.At(6.01, () => {
                _chained = true;
                for (int t=0;t<8;t++)
                {
                    if (t < DothPlan.Partner(t)) Actor(t).TetherTo(Actor(DothPlan.Partner(t)),9);
                    Actor(t).SetStatus((ushort)0x301, 4, source: _mage);
                }
            }, "同图案锁链");
            tl.At(Full ? FullDothPlan.Push-FullDothPlan.Tail : 7.18, () => {
                _knight.ExecuteActionEffect(25308u, _knight, 0, Party, 8);
                SimKnockback.Resolve(Scheduler, Party, KnockbackEffect.RadialFromRow(DothPlan.Center,169), suspendFor: 0.85);
            }, "击退十六米");
            tl.At(8.07, () => {
                for (int t=0;t<8;t++) MoveBot(t, DothPlan.Doomed(t) ? Pool(t) : FinalSpot(t, 19.8f), 0.9, 3);
            }, "落地后补足断链距离与进圈");
            tl.Repeat(Full ? 4.28 : 4.95, 0.08, Full ? 79 : 71, _ => Observe(), "净化、断链和场边检测");
            tl.At(9.13, ResolveChain, "锁链惩罚");
            tl.At(Full ? FullDothPlan.Fire-FullDothPlan.Tail : 9.72, ResolveSpread, "八人苍穹之火");
            tl.At(10.55, ResolveDoom, "死宣终判");
            if(!Full || !UseMoogleGuide)
                tl.At(Full ? FullDothPlan.End-FullDothPlan.Tail : 11, () => { if (!IsStage) Session.TrySetResult(SimSessionResult.Cleared); GameChat.SendEcho(PracticeCompletion("［死刻］本次练习通过。")); FinishTimeline(); }, "结束死刻后半练习");
            Play(tl);
        }

        private void Mark()
        {
            if (Full && !FullDothPlan.CircleBait(Enumerable.Range(0,8).Select(t=>Actor(t).JudgementPosition).ToArray()))
                {
                    var misplaced=Enumerable.Range(0,8).Where(t=>Vector2.DistanceSquared(Actor(t).JudgementPosition,CircleBaitSpot(t))>1);
                    Report("圆标引导","请让东西两名外侧死宣相距最远，其余六人收进场心。",misplaced);
                }
            for (int t=0;t<8;t++)
            {
                Actor(t).ActorControl(ActorControlCategory.TargetIcon, DothPlan.Icon(t,_mirror), Actor(t).Id);
                MoveBot(t, FinalSpot(t,3.3f), 3.3, 5.4);
            }
            if (EntityManager.BlindPractice)
            {
                BlindCue(DsrBlindIdentity.Chain(_slots,PlayerSlot-1,_mirror));
                return;
            }
            if (ShowDirection == 0) return;
            int mine = Array.IndexOf(_slots, PlayerSlot - 1);
            GameChat.SendEcho("［死刻］" + (DothPlan.Doomed(mine) ? "你有死宣。 " : "你无死宣。 ") +
                "本次负责" + (UseMoogleGuide ? MoogleCompass : Compass)[mine] + "方（相对北）；靠场心对准落点。");
        }

        private Vector2 FinalSpot(int task,float radius) => Full ? FullDothPlan.Anchor(_quarter, task, _captured, radius) :
            UseMoogleGuide ? DothPlan.MoogleSpot(task,radius) : DothPlan.Spot(task,radius);
        private Vector2 Pool(int task) => Full ? _captured[task] : FinalSpot(task, task < 2 ? 20 : 19.5f);
        private void CheckDothBoundary() => ReportPracticeEntries("死刻·场边",Enumerable.Range(0,8).Where(t=>!DothPlan.InArena(Actor(t).Pos)).Select(t=>_slots[t]));
        private void Observe()
        {
            CheckDothBoundary();
            for (int t=0;t<8;t++)
            {
                var pos = Actor(t).Pos;
                int mate = DothPlan.Partner(t);
                if (_chained && !_broken[t] && t < mate && DothPlan.ChainBreaks(pos, Actor(mate).Pos))
                    ClearChain(t, mate);
                if (!DothPlan.Doomed(t) || _cleansed[t]) continue;
                for (int p=0;p<4;p++)
                {
                    if (_spent[p] || !DothPlan.InPool(pos, Pool(p))) continue;
                    _cleansed[t] = _spent[p] = true;
                    Actor(t).RemoveStatus((ushort)2976, _knight);
                    if (_pools[p] != null) { EntityManager.Delete(_pools[p]); _pools[p] = null; }
                    if (_slots[t] == PlayerSlot-1) GameChat.SendEcho("［死刻］已解除你的死亡宣告。");
                    break;
                }
            }
        }

        private void ClearChain(int t, int mate)
        {
            Actor(t).CancelTether(0,9);
            Actor(t).RemoveStatus((ushort)0x301, _mage);
            Actor(mate).RemoveStatus((ushort)0x301, _mage);
            _broken[t] = _broken[mate] = true;
        }

        private void ResolveChain()
        {
            Observe();
            var failed = new List<string>();
            var offenders = new HashSet<int>();
            for (int t=0;t<8;t++)
            {
                int mate = DothPlan.Partner(t);
                if (t>=mate || _broken[t]) continue;
                var pair = new [] { Actor(t), Actor(mate) };
                _mage.ExecuteActionEffect(25312u, Actor(t), 0, pair, 8);
                failed.Add(Slots[_slots[t]] + "和" + Slots[_slots[mate]]);
                var pairTasks=new[]{t,mate};
                var distances=pairTasks.Select(i=>Vector2.Distance(Actor(i).Pos, DothPlan.Doomed(i)?Pool(i):FinalSpot(i,19.8f))).ToArray();
                for(int j=0;j<2;j++) if(distances[j]>=distances[1-j]-.25f) offenders.Add(pairTasks[j]);
                ClearChain(t,mate);
            }
            if (failed.Count > 0) Report("断链",string.Join("、",failed) + "没有拉断锁链。",offenders);
        }

        private void ResolveSpread()
        {
            var pos = Enumerable.Range(0,8).Select(t => Actor(t).JudgementPosition).ToArray();
            var failed = new HashSet<string>();
            var offenders = new HashSet<int>();
            for (int t=0;t<8;t++)
            {
                var hit = Enumerable.Range(0,8).Where(i => DothPlan.InSpread(pos[t],pos[i])).ToArray();
                _mage.ExecuteActionEffect(25311u, Actor(t), 0, hit.Select(Actor), 8);
                foreach (int i in hit.Where(i=>i>t)) {
                    failed.Add(Slots[_slots[t]] + "和" + Slots[_slots[i]]);
                    double a=Vector2.Distance(pos[t],FinalSpot(t,19.8f)), b=Vector2.Distance(pos[i],FinalSpot(i,19.8f));
                    if(a>=b-.25)offenders.Add(t); if(b>=a-.25)offenders.Add(i);
                }
            }
            if (failed.Count>0) Report("分散",string.Join("、",failed) + "的苍穹之火重叠。",offenders);
        }

        private void ResolveDoom()
        {
            Observe();
            var failed = Enumerable.Range(0,4).Where(t => !_cleansed[t]).ToArray();
            if (failed.Length>0) Report("死亡宣告", string.Join("、",failed.Select(t=>Slots[_slots[t]])) + "未在时限内踩白圈。",failed);
        }

        private void Report(string mechanic, string message,IEnumerable<int> tasks)
            => ReportPracticeMistake(tasks.Select(t=>_slots[t]),"死刻·"+mechanic+"："+message);
    }
}
