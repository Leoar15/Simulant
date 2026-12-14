using System;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal enum P3DivePose { Prepare, Drop1, Wheel1, Wheel2, Bait1Drop2, Dodge1, Towers2, Bait2, Drop3, Wheel3, Wheel4, Bait3, Dodge3 }

    internal static class P3ThreeDivePlan
    {
        internal const double Duration = 50;
        internal static readonly double[] Jumps = { 14.840, 24.8, 35.832 };
        // fight 3, measured relative to the start of 26381. Wave two has no Eye of the Tyrant.
        internal static readonly double[] Stacks = { 14.975, double.NaN, 36.500 };
        internal static readonly double[] Towers = { 21.3, 31.4, 42.4 };
        internal static readonly double[] Beams = { 24, 34.0, 44.9 };
        internal static readonly double[] Wheels = { 18.4, 21.5, 39.9, 43.0 };
        internal static readonly double[] Moves = { 0, 5, 15.01, 18.48, 21.58, 24.9, 28.6, 31.48, 34.06, 36.54, 40.0, 43.08, 45.0 };
        internal static readonly double[] Arrivals = { 4.6, 14.3, 18.33, 21.1, 23.82, 28.25, 31.20, 33.80, 35.65, 39.82, 42.20, 44.75, 49.18 };
        internal static readonly int[][] Droppers = { new[] {0,1,2}, new[] {3,4}, new[] {5,6,7} };
        internal static readonly int[][] Soakers = { new[] {5,6,7}, new[] {0,2}, new[] {3,1,4} };
        internal static readonly int[][] Stackers = { new[] {3,4,5,6,7}, new int[0], new[] {0,1,2,3,4} };
        private static readonly Vector2 North = new Vector2(0, -7);
        private static readonly Vector2[] Spokes = {new Vector2(-1,0),new Vector2(0,1),new Vector2(1,0)};

        internal static int Wave(int task) => task < 3 ? 0 : task < 5 ? 1 : 2;
        internal static int Lane(int task) => task < 3 ? task : task < 5 ? (task == 3 ? 0 : 2) : task - 5;
        internal static int JumpOffset(int task, int mask) => (mask & (1 << Wave(task))) != 0 ? (Lane(task) - 1) * 14 : 0;
        internal static int TowerLane(int wave, int i, int mask) => (mask & (1 << wave)) != 0 ? Droppers[wave].Length - 1 - i : i;
        internal static int Soaker(int wave, int i, int mask) => Soakers[wave][TowerLane(wave, i, mask)];
        internal static Vector2 Position(P3DivePose pose, int i, bool firstOut, bool secondOut)
        {
            switch (pose)
            {
                case P3DivePose.Prepare: return P3分工.StartPosition(i);
                case P3DivePose.Drop1: return P3分工.JumpPosition(i);
                case P3DivePose.Wheel1: return P3分工.WheelPosition(i, firstOut) * (firstOut ? 0.94f : 1);
                case P3DivePose.Wheel2: return P3分工.WheelPosition(i, !firstOut);
                case P3DivePose.Bait1Drop2:
                    if (i >= 5) return Spokes[i-5] * 9.3f;
                    if (i == 3 || i == 4) return new Vector2(i == 3 ? -7 : 7, -8);
                    return North;
                case P3DivePose.Dodge1:
                    if (i >= 5) return Vector2.Zero;
                    if (i == 0 || i == 2) return new Vector2(i == 0 ? -7 : 7, -8);
                    return North;
                case P3DivePose.Towers2:
                case P3DivePose.Bait2:
                    if (i >= 5) return Spokes[i-5] * 7;
                    if (i == 0 || i == 2) return new Vector2((i == 0 ? -1 : 1) * (pose == P3DivePose.Bait2 ? 8.7f : 7), -8);
                    return North;
                case P3DivePose.Drop3:
                    if (i >= 5) return Spokes[i-5] * 7;
                    return North + new Vector2(i == 0 ? -2.35f : i == 2 ? 2.35f : 0, 0);
                case P3DivePose.Wheel3:
                case P3DivePose.Wheel4:
                case P3DivePose.Bait3:
                    var direction = i == 3 ? Spokes[0] : i == 1 ? Spokes[1] : i == 4 ? Spokes[2] : new Vector2(0,-1);
                    if (pose == P3DivePose.Bait3)
                        return direction * (i == 3 || i == 1 || i == 4 ? 9.3f : 7);
                    return direction * ((pose == P3DivePose.Wheel3 ? secondOut : !secondOut) ? (pose == P3DivePose.Wheel3 ? 9.4f : 10) : 6);
                default: return North;
            }
        }
    }
}
