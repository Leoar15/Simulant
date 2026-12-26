using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // 可独立测试的预设分工。坐标均为相对场心的 ACT 平面坐标。
    internal static class P3分工
    {
        internal const double TowerReveal = 2, TowerHit = 9;
        internal const double FirstMove = 14.78, FirstWheel = 18.4;
        internal static readonly Vector2[] TowerOffsets =
        {
            new Vector2(-9, -9), new Vector2(9, -9), new Vector2(9, 9), new Vector2(-9, 9)
        };
        private static readonly Vector2 North = new Vector2(0, -1);
        private static readonly Vector2[] Radials = { new Vector2(-1, 0), new Vector2(0, 1), new Vector2(1, 0) };

        // 莫古力攻略按 C 为 12 点报左右。地图 B 在东、D 在西，1 在东北、4 在西北。
        // https://docs.qq.com/doc/DSkpLTVNTT2doT2Rz
        internal static readonly int[] MoogleAnchors = { 6, 7, 3, 2 };
        private static readonly Vector2[] MoogleLineup =
        {
            new Vector2(-5, 0), new Vector2(0, 5), new Vector2(5, 0),
            new Vector2(-2.5f, -5), new Vector2(2.5f, -5),
            new Vector2(-2, -1.5f), new Vector2(0, -1.5f), new Vector2(2, -1.5f)
        };
        internal static Vector2 MooglePreposition(int task) => MoogleLineup[task];
        private static readonly string[] Directions = { "A 方向（北）", "1 方向（东北）", "B 方向（东）", "2 方向（东南）",
            "C 方向（南）", "3 方向（西南）", "D 方向（西）", "4 方向（西北）" };
        internal static string TowerBearing(Vector2 fromCenter)
        {
            if (fromCenter.LengthSquared() < 1) return "场中";
            int eighths = (int)Math.Round(Math.Atan2(fromCenter.X,-fromCenter.Y) * 4 / Math.PI);
            return Directions[(eighths+8)%8];
        }
        internal static string MoogleLane(int task)
        {
            if (task == 3 || task == 4) return task == 3 ? "4 点（西北）" : "1 点（东北）";
            return new[] { "D 点（西）", "C 点（南）", "B 点（东）" }[task < 3 ? task : task - 5];
        }

        internal static int[] AssignTowers(int[] need)
        {
            var remaining = need.Select(n => Math.Max(0, n - 2)).ToArray();
            var destination = new[] { 0, 1, 2, 3 };
            for (int i = 0; i < 4; i++)
            {
                if (need[i] != 1)
                    continue;
                foreach (int step in new[] { 1, 3, 2 })
                {
                    int next = (i + step) % 4;
                    if (remaining[next] == 0)
                        continue;
                    destination[i] = next;
                    remaining[next]--;
                    break;
                }
            }
            return destination;
        }

        internal static int Number(int index) => index < 3 ? 1 : index < 5 ? 2 : 3;
        internal static string BlindNumber(int index)
        {
            int number = Number(index);
            int rank = index - P3ThreeDivePlan.Droppers[number - 1][0] + 1;
            return "［堕天］"+number+" 号 · 组内第 "+rank+" 人";
        }

        internal static int[] AssignJumpSlots(Random random, int selfSlot, int number)
        {
            int[] slots = Enumerable.Range(0, 8).ToArray();
            for (int i = 7; i > 0; --i)
            {
                int j = random.Next(i + 1), temp = slots[i];
                slots[i] = slots[j];
                slots[j] = temp;
            }
            int mine = Array.IndexOf(slots, selfSlot);
            if (number > 0 && Number(mine) != number)
            {
                var group = Enumerable.Range(0, 8).Where(i => Number(i) == number).ToArray();
                int target = group[random.Next(group.Length)];
                slots[mine] = slots[target];
                slots[target] = selfSlot;
            }
            return slots;
        }

        internal static int JumpOffset(int i, bool arrows) => !arrows ? 0 : i == 0 ? -14 : i == 2 ? 14 : 0;
        internal static Vector2 Landing(Vector2 point, float heading, int offset) =>
            point + new Vector2((float)Math.Sin(heading), (float)Math.Cos(heading)) * offset;
        internal static Vector2 StartPosition(int i) => new Vector2(i % 4 - 1.5f, -3 + i / 4);
        internal static Vector2 JumpPosition(int i) => (i < 3 ? Radials[i] : North) * 7;
        internal static Vector2 WheelPosition(int i, bool moveOut) => (i < 5 ? North : Radials[i - 5]) * (moveOut ? 10 : 6);
    }
}
