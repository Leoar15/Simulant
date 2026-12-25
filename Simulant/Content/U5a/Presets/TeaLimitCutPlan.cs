using System;
using System.Collections.Generic;
using System.Numerics;
using Simulant.Simulation.Geometry;

namespace Simulant.Content.U5a.Presets
{
    /// <summary>绝亚第一次转场 1256。时刻从训练开场计，首轮鹰式破坏炮落在第 4 秒。</summary>
    internal sealed class TeaLimitCutPlan
    {
        internal static readonly Vector2 Center = new Vector2(100, 100);
        internal const float ArenaRadius = 20f;
        internal const float BlastOffset = 14f;
        internal const float BlastRadius = 10f;
        internal const float WarpBehind = 2f;
        internal static readonly double[] BlastTimes = { 4, 6.2, 8.4, 10.6, 12.8, 15, 17.2, 19.5, 21.7, 23.9 };
        internal static readonly double[] SwordTimes = { 11.4, 16.1, 20.8, 25.4 };
        internal static readonly double[] ChargeTimes = { 12.9, 17.6, 22.3, 26.9 };
        private static readonly ActionArea Hawk = ActionArea.Circle(BlastRadius);
        private static readonly ActionArea Sword = ActionArea.Cone(30, 90);
        private static readonly ActionArea Charge = ActionArea.Rectangle(55, 10);
        private static readonly float[] SwordBearing = { 84, 132, 220, 268 };

        // 每列为一个地火/编号技能的快照，或奇数准备转身的时刻，全部相对首炮。
        // 每行分别是一至八号。角度相对于本组负责的首炮，从北顺时针。
        // 半径单位为米。七名模拟队友用防击退并按普通跑速前往下一站。
        private static readonly double[] SampleTimes = { -4, 0, 2.2, 4.4, 6.18, 6.6, 7.4, 8.8, 8.9, 10.88, 11, 12.1, 13.2, 13.6, 15.5, 15.58, 16.8, 17.7, 18.3, 19.9, 20.18, 21.4, 22.9, 25.95 };
        private static readonly float[,] Bearings =
        {
            { 0f, 350f, 0f, 45f, 84f, 84f, 84f, 115f, 115f, 140f, 140f, 155f, 175f, 180f, 215f, 215f, 230f, 240f, 245f, 270f, 270f, 300f, 335f, 0f },
            { 0f, 345f, 0f, 35f, 54.945f, 54.945f, 54.945f, 54.945f, 54.945f, 100f, 100f, 125f, 150f, 155f, 190f, 190f, 210f, 220f, 225f, 250f, 250f, 280f, 315f, 0f },
            { 0f, 350f, 0f, 45f, 75f, 80f, 95f, 115f, 115f, 132f, 132f, 132f, 155f, 160f, 210f, 210f, 240f, 255f, 265f, 290f, 290f, 275f, 300f, 0f },
            { 0f, 340f, 355f, 40f, 70f, 75f, 85f, 105f, 105f, 102.945f, 102.945f, 102.945f, 102.945f, 102.945f, 145f, 145f, 175f, 195f, 205f, 230f, 230f, 250f, 275f, 0f },
            { 0f, 350f, 0f, 45f, 75f, 75f, 85f, 105f, 105f, 135f, 135f, 155f, 175f, 180f, 220f, 220f, 220f, 235f, 245f, 285f, 285f, 315f, 340f, 0f },
            { 0f, 345f, 0f, 45f, 75f, 75f, 85f, 105f, 105f, 135f, 135f, 155f, 175f, 180f, 190.945f, 190.945f, 190.945f, 190.945f, 190.945f, 225f, 225f, 255f, 290f, 0f },
            { 0f, 350f, 0f, 45f, 80f, 80f, 90f, 115f, 115f, 145f, 145f, 140f, 155f, 155f, 190f, 190f, 220f, 240f, 250f, 268f, 268f, 268f, 300f, 0f },
            { 0f, 345f, 0f, 45f, 75f, 75f, 85f, 110f, 110f, 140f, 140f, 140f, 155f, 155f, 190f, 190f, 220f, 240f, 250f, 240f, 238.945f, 238.945f, 238.945f, 0f }
        };
        private static readonly float[,] Radii =
        {
            { 0f, 3f, 13f, 13f, 12.6f, 12.6f, 12.6f, 13f, 13f, 16f, 16f, 13f, 11.5f, 11.5f, 16.6f, 16.6f, 19f, 17.5f, 16.6f, 11.5f, 11.5f, 11.5f, 13f, 0f },
            { 0f, 3f, 13f, 13f, 14.414f, 14.414f, 14.414f, 14.414f, 14.414f, 11.5f, 11.5f, 11.5f, 11.5f, 11.5f, 16.6f, 16.6f, 16.6f, 16.6f, 16.6f, 11.5f, 11.5f, 11.5f, 13f, 0f },
            { 0f, 3f, 13f, 13f, 13f, 13f, 13f, 13f, 13f, 12.6f, 12.6f, 12.6f, 11.5f, 11.5f, 11.5f, 11.5f, 11.5f, 13f, 13f, 16.6f, 16.6f, 17.5f, 16.6f, 0f },
            { 0f, 3f, 11.5f, 11.5f, 13f, 13f, 13f, 13f, 13f, 14.414f, 14.414f, 14.414f, 14.414f, 14.414f, 11.5f, 11.5f, 11.5f, 11.5f, 11.5f, 16.6f, 16.6f, 16.6f, 16.6f, 0f },
            { 0f, 3f, 14.5f, 16f, 17.5f, 17.5f, 17.5f, 16.6f, 16.6f, 13f, 13f, 11.5f, 11.5f, 11.5f, 12.6f, 12.6f, 12.6f, 11.5f, 11.5f, 11.5f, 11.5f, 11.5f, 11.5f, 0f },
            { 0f, 3f, 14.5f, 16f, 17.5f, 17.5f, 17.5f, 16.6f, 16.6f, 13f, 13f, 11.5f, 11.5f, 11.5f, 14.414f, 14.414f, 14.414f, 14.414f, 14.414f, 11.5f, 11.5f, 11.5f, 11.5f, 0f },
            { 0f, 3f, 14.5f, 13f, 16f, 16.6f, 16f, 16f, 16f, 19f, 19f, 17.5f, 16.6f, 16.6f, 11.5f, 11.5f, 11.5f, 11.5f, 11.5f, 12.6f, 12.6f, 12.6f, 11.5f, 0f },
            { 0f, 3f, 14.5f, 16f, 17.5f, 17.5f, 16f, 16f, 16f, 17.5f, 17.5f, 17.5f, 16.6f, 16.6f, 11.5f, 11.5f, 11.5f, 11.5f, 11.5f, 14.5f, 14.414f, 14.414f, 14.414f, 0f }
        };

        private readonly int startOctant;
        private readonly int firstGroupOctant;
        private readonly double[][] moveTimes = new double[8][];
        private readonly double[][] moveDeadlines = new double[8][];
        private readonly Vector2[][] movePoints = new Vector2[8][];

        internal TeaLimitCutPlan(int startOctant)
        {
            if (startOctant < 0 || startOctant > 7)
                throw new ArgumentOutOfRangeException(nameof(startOctant));

            this.startOctant = startOctant;
            int axis = startOctant % 4;
            firstGroupOctant = axis < 2 ? axis : axis + 4;
            for (int number = 1; number <= 8; number++)
                BuildRoute(number);
        }

        internal Vector2[] BlastCenters(int wave)
        {
            if (wave < 0 || wave >= BlastTimes.Length)
                throw new ArgumentOutOfRangeException(nameof(wave));

            int index = wave % 5;
            if (index == 4)
                return new[] { Center };

            float bearing = (startOctant + index) * 45;
            return new[] { Polar(bearing, BlastOffset), Polar(bearing + 180, BlastOffset) };
        }

        internal Vector2 StartPosition(int number)
        {
            CheckNumber(number);
            return Polar((number - 1) * 45, .55f);
        }

        internal double[] MoveTimes(int number)
        {
            CheckNumber(number);
            return (double[])moveTimes[number - 1].Clone();
        }

        internal Vector2 MovePoint(int number, int move)
        {
            CheckNumber(number);
            return movePoints[number - 1][move];
        }

        internal double MoveDeadline(int number, int move)
        {
            CheckNumber(number);
            return moveDeadlines[number - 1][move];
        }

        internal float BotHeading(int number, int pair)
        {
            CheckNumber(number);
            if (pair < 0 || pair >= 4)
                throw new ArgumentOutOfRangeException(nameof(pair));

            // 奇数朝顺时针切线；偶数在巡航驱逐者后方，面朝机体时方向相同。
            float radialBearing = GroupBearing(number) + SwordBearing[pair];
            return (float)Math.Atan2(Math.Cos(radialBearing * Math.PI / 180), Math.Sin(radialBearing * Math.PI / 180));
        }

        internal static bool InBlast(Vector2 point, Vector2 origin) => Hawk.Contains(point, origin, 0);
        internal static bool InSword(Vector2 point, Vector2 boss, float heading) => Sword.Contains(point, boss, heading);
        internal static bool InArena(Vector2 point) => Vector2.DistanceSquared(point, Center) <= ArenaRadius * ArenaRadius;

        internal static bool InCharge(Vector2 point, Vector2 boss, Vector2 target)
        {
            Vector2 direction = target - boss;
            if (direction.LengthSquared() < .000001f) return false;
            return Charge.Contains(point, boss, (float)Math.Atan2(direction.X, direction.Y));
        }

        internal static Vector2 Behind(Vector2 target, float heading)
        {
            return target - WarpBehind * new Vector2((float)Math.Sin(heading), (float)Math.Cos(heading));
        }

        private void BuildRoute(int number)
        {
            var commands = new List<double>();
            var deadlines = new List<double>();
            var points = new List<Vector2>();
            int pair = (number - 1) / 2;
            double face = number % 2 == 1 ? SwordTimes[pair] - 1.16 : ChargeTimes[pair] - .35;
            Vector2 previous = StartPosition(number);
            for (int i = 1; i < SampleTimes.Length; i++)
            {
                Vector2 next = Polar(GroupBearing(number) + Bearings[number - 1, i], Radii[number - 1, i]);
                if (Vector2.DistanceSquared(next, previous) < .0001f) continue;

                double depart = i == 1 ? 2.15 : 4 + SampleTimes[i - 1] + .03;
                commands.Add(depart);
                // 路线省略了静止点。必须在本次快照前就位，转身也会中止正在进行的移动。
                double snapshot = 4 + SampleTimes[i];
                deadlines.Add(depart < face ? Math.Min(snapshot, face) : snapshot);
                points.Add(next);
                previous = next;
            }
            moveTimes[number - 1] = commands.ToArray();
            moveDeadlines[number - 1] = deadlines.ToArray();
            movePoints[number - 1] = points.ToArray();
        }

        private int GroupBearing(int number)
        {
            bool first = number == 1 || number == 2 || number == 5 || number == 6;
            return 45 * firstGroupOctant + (first ? 0 : 180);
        }

        private static Vector2 Polar(float degrees, float radius)
        {
            double angle = degrees * Math.PI / 180;
            return Center + radius * new Vector2((float)Math.Sin(angle), -(float)Math.Cos(angle));
        }

        private static void CheckNumber(int number)
        {
            if (number < 1 || number > 8) throw new ArgumentOutOfRangeException(nameof(number));
        }
    }
}
