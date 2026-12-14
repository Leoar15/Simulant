using Simulant.Simulation.Geometry;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // 莫古力 P6 两套站位与消冰火 https://docs.qq.com/doc/DUnhlTUhLSG9qU2h1
    // 时间、扇形半角、线长、落地距离参考 AsuMech DsrP6DoubleDragonsScenario。
    // 线长只切换线色。扇形半角 6°/15°、月环内径半径 20m、落地危险半径 10m 为练习近似值。
    internal sealed class P6BreathPlan
    {
        internal const int Both = 0, FireGlow = 1, IceGlow = 2;
        internal static readonly Vector2 Center = new Vector2(100, 100);
        internal static readonly Vector2 FireDragon = new Vector2(78, 100), IceDragon = new Vector2(122, 100);
        internal static readonly Vector2[] Landings = { Center, new Vector2(100, 125) };
        internal static readonly int[] Slots = Enumerable.Range(0, 8).ToArray();
        internal static readonly int[] Tethered = Enumerable.Range(2, 6).ToArray();
        internal static readonly int[] FireMasks = Enumerable.Range(0, 64)
            .Where(mask => Tethered.Count(slot => IsFire(mask, slot)) == 3).ToArray();
        private static readonly ActionArea Breath = ActionArea.Cone(100, 12);
        private static readonly ActionArea Glow = ActionArea.Cone(50, 30);
        private static readonly ActionArea Lane = ActionArea.Rectangle(80, 22);
        private static readonly Vector2[] SecondStations =
        {
            new Vector2(-14.6f, -11.6f), new Vector2(14.6f, 11.6f),
            new Vector2(0, -19.3f), new Vector2(0, 19.3f),
            new Vector2(2.6f, -9.25f), new Vector2(-2.6f, 9.25f),
            new Vector2(7.7f, -17.7f), new Vector2(-7.7f, 17.7f)
        };

        internal readonly bool Second, FireLeft;
        internal readonly int Mask, Glowing;
        internal readonly Vector2[] Stations = new Vector2[8];
        internal readonly int[] Partners = Enumerable.Repeat(-1, 8).ToArray();

        internal P6BreathPlan(bool second, int mask, int glowing, bool fireLeft)
        {
            if (!FireMasks.Contains(mask) || glowing < Both || glowing > IceGlow)
                throw new ArgumentOutOfRangeException(nameof(mask));
            Second = second;
            Mask = mask;
            Glowing = glowing;
            FireLeft = fireLeft;
            if (second)
                foreach (int slot in Slots)
                    Stations[slot] = Center + SecondStations[slot];
            else
                PairFirstBreaths();
            if (glowing == Both)
            {
                Stations[0] = Center + new Vector2(-.4f, 0);
                Stations[1] = Center + new Vector2(.4f, 0);
            }
        }

        private void PairFirstBreaths()
        {
            Stations[0] = Center + new Vector2(-11, -13.5f);
            Stations[1] = Center + new Vector2(11, -13.5f);
            // H1/D3 西南、H2/D4 东南、D1/D2 在 2 与 3 之间。同色组仅交换后者。
            int[] anchors = { 2, 3, 4 };
            int[] flex = { 6, 7, 5 };
            var points = new[] { new Vector2(-5.5f, 18.1f), new Vector2(5.5f, 18.1f), new Vector2(0, 9.33f) };
            var mismatch = Enumerable.Range(0,3).Where(i => Fire(anchors[i]) == Fire(flex[i])).ToArray();
            if (mismatch.Length == 2)
            {
                int a = mismatch[0], b = mismatch[1];
                int swap = flex[a];
                flex[a] = flex[b];
                flex[b] = swap;
            }
            for (int pair = 0; pair < 3; pair++)
            {
                int anchor = anchors[pair], mover = flex[pair];
                var offset = new Vector2(Fire(anchor) ? .16f : -.16f, 0);
                Partners[anchor] = mover;
                Partners[mover] = anchor;
                Stations[anchor] = Center + points[pair] + offset;
                Stations[mover] = Center + points[pair] - offset;
            }
        }

        private static bool IsFire(int mask, int slot) => (mask & (1 << (slot - 2))) != 0;
        internal bool Fire(int slot) => slot >= 2 && IsFire(Mask, slot);
        internal Vector2 Source(int slot) => Fire(slot) ? FireDragon : IceDragon;
        internal uint Line(int slot, Vector2 point)
            => Vector2.DistanceSquared(point, Source(slot)) < 21 * 21 ? 0xC4u : Fire(slot) ? 0xC2u : 0xC3u;
        internal static float Face(Vector2 source, Vector2 point)
            => (float)Math.Atan2(point.X - source.X, point.Y - source.Y);
        internal static bool InBlizzard(Vector2 point) => Vector2.DistanceSquared(point, Center) >= 400;
        internal static bool Outside(Vector2 point)
            => Math.Abs(point.X - Center.X) > 21 || Math.Abs(point.Y - Center.Y) > 21;
        internal static bool NearLanding(Vector2 point, int index) => Vector2.DistanceSquared(point, Landings[index]) <= 100;

        internal static Vector2 NorthWall(int slot)
        {
            if (slot == 4 || slot == 5) return Center + new Vector2(slot == 4 ? -.4f : .4f, -19.5f);
            return Center + new Vector2((slot % 2 == 0 ? -9 : 9) + (slot / 2) * .14f, -19);
        }

        internal int[][] BreathHits(Vector2[] positions)
        {
            var hits = new int[8][];
            foreach (int slot in Tethered)
            {
                var source = Source(slot);
                float heading = Face(source, positions[slot]);
                hits[slot] = Slots.Where(other => Breath.Contains(positions[other], source, heading)).ToArray();
            }
            return hits;
        }

        internal void CountBreaths(int[][] hits, out int[] fire, out int[] ice)
        {
            fire = new int[8];
            ice = new int[8];
            foreach (int slot in Tethered)
            {
                var counts = Fire(slot) ? fire : ice;
                foreach (int other in hits[slot]) counts[other]++;
            }
        }

        internal int[] TankHits(Vector2[] positions, int dragon)
        {
            if (Glowing == Both)
                return Slots.Where(s => Vector2.DistanceSquared(positions[dragon], positions[s]) <= 36).ToArray();
            if (Glowing == dragon + 1)
            {
                var source = dragon == 0 ? FireDragon : IceDragon;
                return Slots.Where(s => Glow.Contains(positions[s], source, Face(source, Center))).ToArray();
            }
            return Slots.Where(s => Vector2.DistanceSquared(positions[dragon], positions[s]) <= 225).ToArray();
        }

        internal int[] Offenders(Vector2[] positions, bool tankAttack)
        {
            var errors = Violations(positions, tankAttack);
            if (errors.Length == 0) return Array.Empty<int>();
            // 引导者站错会把扇形带进整组。逐个恢复其约定站位，比较命中名单差异。
            var test = (Vector2[])positions.Clone();
            var responsible = new List<int>();
            foreach (int slot in Slots)
            {
                test[slot] = Stations[slot];
                if (Violations(test, tankAttack).Length < errors.Length) responsible.Add(slot);
                test[slot] = positions[slot];
            }
            return responsible.Count == 0 ? errors.Distinct().ToArray() : responsible.ToArray();
        }

        private int[] Violations(Vector2[] positions, bool tankAttack)
        {
            var errors = new List<int>();
            if (tankAttack)
            {
                for (int dragon = 0; dragon < 2; dragon++)
                {
                    var expected = Glowing == Both ? new[] { 0, 1 } :
                        Glowing == dragon + 1 ? Array.Empty<int>() : new[] { dragon };
                    var wrong = new HashSet<int>(expected);
                    wrong.SymmetricExceptWith(TankHits(positions, dragon));
                    errors.AddRange(wrong);
                }
            }
            else
            {
                CountBreaths(BreathHits(positions), out var fire, out var ice);
                foreach (int slot in Slots)
                {
                    if (fire[slot] != (slot >= 2 && (!Second || Fire(slot)) ? 1 : 0)) errors.Add(slot);
                    if (ice[slot] != (slot >= 2 && (!Second || !Fire(slot)) ? 1 : 0)) errors.Add(slot);
                }
            }
            return errors.ToArray();
        }

        internal Vector2 DiveOrigin(int lane) => Center + new Vector2(lane == 0 ? -11 : 11, -34);
        internal bool IsFireLane(int lane) => (lane == 0) == FireLeft;
        internal int AssignedLane(int slot) => slot < 2 ? slot : Fire(slot) == FireLeft ? 1 : 0;
        internal Vector2 DiveStation(int slot)
        {
            float side = AssignedLane(slot) == 0 ? -1 : 1;
            if (slot < 2) return Center + new Vector2(10.5f * side, -19.5f);
            return Center + new Vector2((6.5f + (slot - 4.5f) * .4f) * side, -10f);
        }

        internal int[] DiveHits(Vector2[] positions, int lane)
        {
            var origin = DiveOrigin(lane);
            return Slots.Where(slot => Lane.Contains(positions[slot], origin, 0))
                .OrderBy(slot => Vector2.DistanceSquared(positions[slot], origin)).ToArray();
        }

        // 承受首击的人和站错的人不一定相同。坦克漏挡时，正常站在后排的队员不应被标叉。
        internal int? DiveBaitError(Vector2[] positions, int lane, int[] hits)
        {
            if (!hits.Contains(lane)) return lane;
            int first = hits[0];
            if (first == lane) return null;
            if (AssignedLane(first) != lane) return first;
            var origin = DiveOrigin(lane);
            float tankBehind = Vector2.Distance(positions[lane], origin) - Vector2.Distance(DiveStation(lane), origin);
            float steppedAhead = Vector2.Distance(DiveStation(first), origin) - Vector2.Distance(positions[first], origin);
            return tankBehind > steppedAhead ? lane : first;
        }
    }
}
