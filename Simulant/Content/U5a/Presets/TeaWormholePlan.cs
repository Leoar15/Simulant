using System;
using System.Numerics;

namespace Simulant.Content.U5a.Presets
{
    /// <summary>次元断绝阵列，Elemental 的 09STOP 解法；时间从阵列读条完成起算。</summary>
    internal sealed class TeaWormholePlan
    {
        internal static readonly Vector2 Center = new Vector2(100, 100);
        internal static readonly double[] SwordTimes = { 21.6, 25.9, 30.2, 34.3 };
        internal static readonly double[] ChargeTimes = { 23.1, 27.4, 31.5, 35.8 };
        internal static readonly double[] SoakTimes = { 26.3, 30.4, 34.7 };
        internal static readonly float[] SoakRadii = { 8f, 6f, 3f };

        private readonly bool justiceNorthWest;
        private readonly bool mirroredPuddles;

        internal TeaWormholePlan(bool justiceNorthWest, bool mirroredPuddles)
        {
            this.justiceNorthWest = justiceNorthWest;
            this.mirroredPuddles = mirroredPuddles;
        }

        internal Vector2 JusticeStart => Center + new Vector2(justiceNorthWest ? -15.2f : 15.2f, -15.2f);
        internal Vector2 ChaserStart => Center + new Vector2(justiceNorthWest ? 15.2f : -15.2f, -15.2f);
        internal Vector2 AlexanderStart => Center + new Vector2(0, 21.5f);
        internal int JumpNumber => justiceNorthWest ? 4 : 3;
        internal int RayNumber => justiceNorthWest ? 1 : 2;

        internal Vector2 ChakramSource(int index)
        {
            if (index == 0) return Center + new Vector2(0, -21.5f);
            if (index == 1) return Center + new Vector2(justiceNorthWest ? -21.5f : 21.5f, 0);
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        internal Vector2 SoakCenter(int index)
        {
            if (index < 0 || index > 1) throw new ArgumentOutOfRangeException(nameof(index));
            float x = index == 0 ? -11.09f : 11.09f;
            float z = index == 0 ? -4.59f : 4.59f;
            return Center + new Vector2(x, mirroredPuddles ? -z : z);
        }

        internal Vector2 StartPosition(int number)
        {
            CheckNumber(number);
            return Center + new Vector2(((number - 1) % 4 - 1.5f) * .09f, number <= 4 ? -.075f : .075f);
        }

        internal double[] MoveTimes(int number)
        {
            Step[] route = Route(number);
            var times = new double[route.Length];
            for (int i = 0; i < times.Length; i++) times[i] = route[i].Time;
            return times;
        }

        internal Vector2 MovePoint(int number, int move)
        {
            return Center + Route(number)[move].Offset;
        }

        internal float BotHeading(int number)
        {
            CheckNumber(number);
            // 奇数分别朝西北、西南引导，偶数面向左侧的巡航驱逐者。
            if (number % 2 == 0) return -(float)Math.PI / 2;
            return (number == 1 || number == 5) ? -3f * (float)Math.PI / 4f : -(float)Math.PI / 4f;
        }

        private Step[] Route(int number)
        {
            CheckNumber(number);
            int layout = (justiceNorthWest ? 2 : 0) + (mirroredPuddles ? 1 : 0);
            return Paths[layout * 8 + number - 1];
        }

        private static void CheckNumber(int number)
        {
            if (number < 1 || number > 8) throw new ArgumentOutOfRangeException(nameof(number));
        }

        private readonly struct Step
        {
            internal readonly double Time;
            internal readonly Vector2 Offset;

            internal Step(double time, float x, float z)
            {
                Time = time;
                Offset = new Vector2(x, z);
            }
        }

        // 各行是实际下发移动指令的时刻和目的地。按 6m/s 直线跑；七名模拟队友有防击退。
        // #3/4 先向南引跳，#1/2 留对角引射线；双井依次由 5/6、7/8、1/2 接。
        // 35.86 秒起由末段时间轴接管，八人回中分摊。井位、模型和招式几何参考公开
        // AsuMech P3AlexanderPrime 与 BossMod TEA；下列走位按本模拟器的移速与转向重新安排。
        private static readonly Step[][] Paths =
        {
            // 正义东北，西北西 / 东南东灵泉
            new[] { new Step(13.58, -13f, -13f), new Step(26.88, -18f, -3.5f), new Step(31.53, -13f, -4.5f) }, // 1号
            new[] { new Step(13.58, 13f, -13f), new Step(24.66, 17f, -6.5f), new Step(31.53, 12f, 2.5f) }, // 2号
            new[] { new Step(13.58, -12f, 12f), new Step(23.13, -14.15f, 12.85f), new Step(26.88, -16f, 8.5f) }, // 3号
            new[] { new Step(13.58, 14.15f, 12.85f), new Step(30.43, 16f, 5.5f) }, // 4号
            new[] { new Step(13.58, -15.4f, -7.1f), new Step(21.67, -15f, -5.5f), new Step(26.33, -12.65f, -12.4f) }, // 5号
            new[] { new Step(13.58, 15.4f, -7.1f), new Step(21.67, 14f, -0.5f), new Step(26.88, 12.65f, -12.4f) }, // 6号
            new[] { new Step(13.58, -17.4f, -5.9f), new Step(21.67, -12f, -4.5f), new Step(22.58, -18.2f, -0.5f), new Step(29.53, -12f, -2.5f), new Step(30.43, -12.2f, 10.5f) }, // 7号
            new[] { new Step(13.58, 17.4f, -5.9f), new Step(21.67, 12f, -4.5f), new Step(26.88, 15f, 1.5f), new Step(31.53, 12.2f, 10.5f) }, // 8号
            // 正义东北，西南西 / 东北东灵泉
            new[] { new Step(13.58, -13f, -13f), new Step(23.13, -15f, -9.5f), new Step(31.53, -12f, 2.5f) }, // 1号
            new[] { new Step(13.58, 13f, -13f), new Step(27.86, 19f, -2.5f), new Step(31.53, 13f, -4.5f) }, // 2号
            new[] { new Step(13.58, -12f, 12f), new Step(23.13, -14.15f, 12.85f), new Step(29.53, -17f, 7.5f) }, // 3号
            new[] { new Step(13.58, 14.15f, 12.85f), new Step(30.43, 16f, 4.5f) }, // 4号
            new[] { new Step(13.58, -15.4f, -7.1f), new Step(21.67, -14f, -0.5f), new Step(26.33, -12.65f, -12.4f) }, // 5号
            new[] { new Step(13.58, 15.4f, -7.1f), new Step(21.67, 12f, -4.5f), new Step(26.88, 12.65f, -12.4f) }, // 6号
            new[] { new Step(13.58, -17.4f, -5.9f), new Step(21.67, -15f, -5.5f), new Step(26.88, -15f, 1.5f), new Step(30.43, -12.2f, 10.5f) }, // 7号
            new[] { new Step(13.58, 17.4f, -5.9f), new Step(21.67, 12f, -4.5f), new Step(22.58, 18.2f, -0.5f), new Step(28.93, 12f, -2.5f), new Step(33.03, 12.2f, 10.5f) }, // 8号
            // 正义西北，西北西 / 东南东灵泉
            new[] { new Step(13.58, -13f, -13f), new Step(27.86, -19f, -2.5f), new Step(31.53, -13f, -4.5f) }, // 1号
            new[] { new Step(13.58, 13f, -13f), new Step(24.66, 17f, -5.5f), new Step(31.53, 12f, 2.5f) }, // 2号
            new[] { new Step(13.58, -14.15f, 12.85f), new Step(26.88, -16f, 8.5f) }, // 3号
            new[] { new Step(13.58, 12f, 12f), new Step(23.13, 14.15f, 12.85f), new Step(30.43, 16f, 5.5f) }, // 4号
            new[] { new Step(13.58, -15.4f, -7.1f), new Step(21.67, -12f, -4.5f), new Step(26.33, -12.65f, -12.4f) }, // 5号
            new[] { new Step(13.58, 15.4f, -7.1f), new Step(21.67, 14f, -0.5f), new Step(26.88, 12.65f, -12.4f) }, // 6号
            new[] { new Step(13.58, -17.4f, -5.9f), new Step(21.67, -12f, -4.5f), new Step(22.58, -18.2f, -0.5f), new Step(29.53, -12f, -2.5f), new Step(30.43, -12.2f, 10.5f) }, // 7号
            new[] { new Step(13.58, 17.4f, -5.9f), new Step(21.67, 15f, -5.5f), new Step(26.88, 15f, 1.5f), new Step(31.53, 12.2f, 10.5f) }, // 8号
            // 正义西北，西南西 / 东北东灵泉
            new[] { new Step(13.58, -13f, -13f), new Step(24.66, -17f, -6.5f), new Step(31.53, -12f, 2.5f) }, // 1号
            new[] { new Step(13.58, 13f, -13f), new Step(27.86, 19f, -2.5f), new Step(31.53, 13f, -4.5f) }, // 2号
            new[] { new Step(13.58, -14.15f, 12.85f), new Step(29.53, -17f, 7.5f) }, // 3号
            new[] { new Step(13.58, 12f, 12f), new Step(23.13, 14.15f, 12.85f), new Step(30.43, 16f, 4.5f) }, // 4号
            new[] { new Step(13.58, -15.4f, -7.1f), new Step(21.67, -14f, -0.5f), new Step(26.33, -12.65f, -12.4f) }, // 5号
            new[] { new Step(13.58, 15.4f, -7.1f), new Step(21.67, 15f, -5.5f), new Step(26.88, 12.65f, -12.4f) }, // 6号
            new[] { new Step(13.58, -17.4f, -5.9f), new Step(21.67, -12f, -4.5f), new Step(26.88, -15f, 1.5f), new Step(30.43, -12.2f, 10.5f) }, // 7号
            new[] { new Step(13.58, 17.4f, -5.9f), new Step(21.67, 12f, -4.5f), new Step(22.58, 18.2f, -0.5f), new Step(28.93, 12f, -2.5f), new Step(33.03, 12.2f, 10.5f) }, // 8号
        };
    }
}
