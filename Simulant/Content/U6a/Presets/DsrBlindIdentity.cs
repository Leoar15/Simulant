using System;

namespace Simulant.Content.U6a.Presets
{
    // self 是实际职能下标，order / slots 按机制任务排列。只描述当前轮已经公布的身份。
    internal static class DsrBlindIdentity
    {
        internal static string Wrath(int[] order, int self)
        {
            int task = Array.IndexOf(order, self);
            if (task == 0) return "［风枪］枪线一 · 面对白龙时右侧骑士";
            if (task == 1) return "［风枪］枪线二 · 面对白龙时左侧骑士";
            return task == 2 ? "［风枪］蓝标" : $"［风枪］无标组第 {task - 2} 位";
        }

        internal static string Green(int[] order, int self, int greenTask)
        {
            int task = Array.IndexOf(order, self);
            if (task == greenTask) return "［双龙俯冲］绿标";
            if (task < 3) return null;
            return $"［风枪后半］无标组第 {task - 2 - (task > greenTask ? 1 : 0)} 位";
        }

        internal static string Doom(int[] slots, int self, bool moogle)
        {
            int task = Array.IndexOf(slots, self);
            int rank = moogle ? FullDothPlan.MoogleLane(slots, task) : FullDothPlan.Lane(slots, task);
            return $"［死刻］{DoomGroup(task)}组第 {rank + 1} 位";
        }

        internal static string DoomGroup(int task) => DothPlan.Doomed(task) ? "死宣" : "无死宣";

        internal static string Chain(int[] slots, int self, bool mirror)
        {
            int task = Array.IndexOf(slots, self);
            var shape = Shape(DothPlan.Icon(task, mirror));
            var partner = P2StrengthPlan.Roles[slots[DothPlan.Partner(task)]];
            return $"［死刻］{DoomGroup(task)} · {shape}标 · 同标 {partner}";
        }

        internal static string Shape(uint icon)
        {
            switch (icon)
            {
                case 281: return "圆";
                case 282: return "三角";
                case 283: return "方块";
                case 284: return "叉";
                default: throw new ArgumentOutOfRangeException(nameof(icon));
            }
        }
    }
}
