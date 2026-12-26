using Simulant.Game;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U5a.Presets
{
    internal static class WormholeFinishPlan
    {
        internal static readonly Vector2 Center = new Vector2(100, 100);
        internal const float HeatRadius = 5;
        internal const float CountRadius = 5;

        // North takes both tanks and the first marked DPS in D1-D4 order.
        // South takes both healers and the other marked DPS. Unmarked DPS wait on the sides.
        internal static Vector2 Destination(int slot, int first, int second)
        {
            if (slot < 0 || slot > 7 || first < 4 || first > 7 || second < 4 || second > 7 || first == second)
                throw new ArgumentOutOfRangeException();
            if (slot < 2 || slot == Math.Min(first, second))
                return Center + new Vector2(slot < 2 ? slot * 1.2f - .6f : 0, -8);
            if (slot < 4 || slot == Math.Max(first, second))
                return Center + new Vector2(slot < 4 ? (slot - 2) * 1.2f - .6f : 0, 8);
            int other = Enumerable.Range(4, 4).Single(s => s != first && s != second && s != slot);
            return Center + new Vector2(slot < other ? -8 : 8, 0);
        }

        internal static int[] Members(Vector2[] positions, int target, float radius)
        {
            return Enumerable.Range(0, positions.Length)
                .Where(index => Vector2.DistanceSquared(positions[target], positions[index]) <= radius * radius)
                .ToArray();
        }

        internal static bool CountsPass(Vector2[] positions, int first, int second)
            => CountDiscrepancy(positions,first,second)==0;

        private static int CountDiscrepancy(Vector2[] positions, int first, int second)
        {
            var groupA = Members(positions, first, CountRadius);
            var groupB = Members(positions, second, CountRadius);
            return Math.Abs(groupA.Length-3) + Math.Abs(groupB.Length-3) + groupA.Intersect(groupB).Count();
        }

        // A misplaced marker moves its whole circle. Compare each individual correction with the
        // observed result so players already waiting at the proper stack do not inherit its error.
        private static int[] ImprovedByReturning(Vector2[] positions, Func<int,Vector2> destination, Func<Vector2[],int> discrepancy)
        {
            int original = discrepancy(positions);
            var trial = (Vector2[])positions.Clone();
            return Enumerable.Range(0,positions.Length).Where(slot =>
            {
                trial[slot] = destination(slot);
                int corrected = discrepancy(trial);
                trial[slot] = positions[slot];
                return corrected < original;
            }).ToArray();
        }

        internal static int[] HeatOffenders(Vector2[] positions,int target)
            => ImprovedByReturning(positions,slot=>Center,sample=>8-Members(sample,target,HeatRadius).Length);

        internal static int[] CountOffenders(Vector2[] positions,int first,int second)
            => ImprovedByReturning(positions,slot=>Destination(slot,first,second),sample=>CountDiscrepancy(sample,first,second));
    }

    internal sealed partial class P32次元断绝阵列逻辑
    {
        private int _heatTarget, _firstCount, _secondCount;
        private void AddWormholeFinish(SimTimeline timeline)
        {
            timeline.At(35.7, () =>
            {
                _heatTarget = Random.Next(8);
                var target = Party[_heatTarget];
                target.ActorControl(ActorControlCategory.TargetIcon, 93, target.Id);
                _alex.Cast(19025u, target:target, castTime:5f, executeOnFinish:false);
            }, "净化射线读条");
            timeline.At(35.86, () =>
            {
                for (int slot = 0; slot < 8; slot++)
                    if (slot != MySlot)
                        Party[slot].MoveNetworkForMechanic(WormholeFinishPlan.Center + new Vector2((slot % 4 - 1.5f) * .35f, slot / 4 * .4f), 60, _origin + 40.7);
                if (ShowGuidance) Speak("八号冲锋已过，回中场八人分摊。");
            }, "分摊前回中");
            timeline.At(37.1, () =>
            {
                _firstCount = Random.Next(4, 8);
                _secondCount = Random.Next(4, 7);
                if (_secondCount >= _firstCount) _secondCount++;
                _justice.ExecuteActionEffect(18509u, _justice, 0, null, 8, 0, false);
                foreach (int slot in new[] { _firstCount, _secondCount })
                {
                    var actor = Party[slot];
                    actor.ActorControl(ActorControlCategory.TargetIcon, 65, actor.Id);
                }
                // 盲练时看不到另一个人的计数标，保留两名点名者供玩家自己判断顺位。
                if (EntityManager.BlindPractice)
                    Speak("计数点名　D"+(Math.Min(_firstCount,_secondCount)-3)+"、D"+(Math.Max(_firstCount,_secondCount)-3));
                else if (ShowGuidance)
                    Speak("先分摊。计数时双坦带低顺位标去北，双奶带高顺位标去南，无标 DPS 留在东西。点名 D" +
                        (Math.Min(_firstCount,_secondCount)-3) + "、D" + (Math.Max(_firstCount,_secondCount)-3) + "。");
            }, "导弹齐发");
            timeline.At(40.7, () =>
            {
                var positions = Party.Select(actor => actor.JudgementPosition).ToArray();
                int[] hits = WormholeFinishPlan.Members(positions, _heatTarget, WormholeFinishPlan.HeatRadius);
                _alex.ExecuteActionEffect(19025u, Party[_heatTarget], 0, hits.Select(slot => Party[slot]), 8, 0, false);
                if (hits.Length != 8)
                {
                    var missing = Enumerable.Range(0, 8).Except(hits);
                    ReportPracticeMistake(WormholeFinishPlan.HeatOffenders(positions,_heatTarget),
                        "净化射线：分摊到场 " + hits.Length + " 人，圈外 " + Names(missing) + "。");
                }
            }, "净化射线判定");
            timeline.At(40.76, () =>
            {
                for (int slot = 0; slot < 8; slot++)
                    if (slot != MySlot)
                        Party[slot].MoveNetworkForMechanic(WormholeFinishPlan.Destination(slot, _firstCount, _secondCount), 60, _origin + 45.3);
            }, "计数分队");
            timeline.At(44.9, () =>
            {
                Place(_alex, WormholeFinishPlan.Center, 0);
                _alex.SetTargetable(true);
            }, "至尊亚历山大归位");
            timeline.At(45.3, () =>
            {
                var positions = Party.Select(actor => actor.JudgementPosition).ToArray();
                bool passed = WormholeFinishPlan.CountsPass(positions, _firstCount, _secondCount);
                int[] targets = { _firstCount, _secondCount };
                for (int side = 0; side < targets.Length; side++)
                {
                    int marked = targets[side];
                    var point = positions[marked];
                    var helper = _soakCasters[side];
                    Place(helper, point, 0);
                    var inside = WormholeFinishPlan.Members(positions, marked, WormholeFinishPlan.CountRadius);
                    var affected = inside.Length == 3 ? Enumerable.Empty<SimActor>() : inside.Select(slot => Party[slot]);
                    helper.ExecuteActionEffectAt(18512u, new Vector3(point, 0), 0, hitTargets:affected, packetTargetCapacity:8, damageHits:false);
                }
                if (!passed)
                {
                    var counts = new[] { _firstCount, _secondCount }.Select(s =>
                    {
                        int[] hits = WormholeFinishPlan.Members(positions, s, WormholeFinishPlan.CountRadius);
                        return "D" + (s - 3) + " 圈 " + hits.Length + " 人（" + Names(hits) + "）";
                    });
                    ReportPracticeMistake(WormholeFinishPlan.CountOffenders(positions,_firstCount,_secondCount),
                        "计数："+string.Join("、", counts) + "。每圈要三人，两个圈不能共用队员。");
                }
            }, "计数判定");
            timeline.At(46.1, () =>
            {
                if (Session.Result.HasValue) return;
                if(!IsStage)Session.TrySetResult(SimSessionResult.Cleared);
                Speak("次元断绝阵列练习结束。全队 "+PracticeMistakes+" 次失误，其中本人 "+PracticePersonalMistakes+" 次。");
                FinishTimeline();
            }, "次元断绝结束");
        }
    }
}
