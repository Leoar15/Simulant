using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // 0..7 为 MT、ST、H1、H2、D1、D2、D3、D4。首次是随机 DPS，最后两棒固定近战。
    internal sealed class P6VowPlan
    {
        internal static readonly Vector2 Center = new Vector2(100, 100);
        internal static readonly Vector2 North = new Vector2(100, 80.5f);
        internal readonly int[] Holders;
        internal int SecondSide { get; set; }
        private const float VowRadius = 5, StackRadius = 4;

        internal P6VowPlan(int first)
        {
            if (first < 4 || first > 7) throw new ArgumentOutOfRangeException(nameof(first));
            int third = first == 4 ? 5 : 4;
            Holders = new[] { first, 0, 1, third, third ^ 1 };
        }

        internal static Vector2 Spread(int slot) => Center + (slot < 4
            ? new Vector2(slot % 2 == 0 ? -.6f : .6f, slot < 2 ? -.5f : .5f)
            : new Vector2((slot - 5.5f) * 8, slot < 6 ? 8 : 12));

        internal static Vector2 Stack(int slot) => Center +
            new Vector2((slot / 2 - 1) * .5f, (slot % 2 == 0 ? -1 : 1) * 5.5f);

        internal Vector2 Meet(int pass, int slot)
        {
            if (pass == 4 && (slot == 4 || slot == 5)) return North + new Vector2(slot == 4 ? -.4f : .4f, 0);
            if (slot == Holders[pass - 1] || slot == Holders[pass])
                return Center + new Vector2(slot == Holders[pass] ? .4f : -.4f, 0);
            // 二传距散摊只有约 3.85 秒。未接毒的六人留在同侧，不横穿两坦的交接点。
            if (pass == 2 && SecondSide != 0)
                return Center + new Vector2((slot-4.5f)*.6f, SecondSide*9);
            return Center + new Vector2((slot / 2 - 1.5f) * .6f, pass == 4 ? 11 : slot % 2 == 0 ? -9 : 9);
        }

        internal static int[] Around(Vector2[] pos, int source, float radius) =>
            Enumerable.Range(0, 8).Where(i => Vector2.DistanceSquared(pos[i], pos[source]) <= radius * radius).ToArray();

        internal static int[] VowHits(Vector2[] pos, int source) => Around(pos, source, VowRadius);
        internal static int[] StackHits(Vector2[] pos, int healer) => Around(pos, healer, StackRadius);

        // 圆心跟随持有人。若持有人偏离，不能把原本在正确地点等候的六名队员都判错。
        internal int[] VowErrors(Vector2[] pos, int pass)
        {
            var bad = new HashSet<int>();
            int source = Holders[Math.Max(0, pass - 1)];
            if (pass == 0)
            {
                for (int slot = 0; slot < 8; ++slot)
                {
                    float r = Vector2.Distance(Center, pos[slot]);
                    if (slot < 4 ? r > 5 : r <= 5) bad.Add(slot);
                    if (slot < 4) continue;
                    foreach (int i in VowHits(pos, slot).Where(i => i != slot))
                        Attribute(bad, pos, Spread, slot, i);
                }
            }
            else
            {
                int take = Holders[pass];
                Vector2 site = pass == 4 ? North : Center;
                foreach (var slot in new[] { source, take })
                    if (Vector2.Distance(pos[slot], site) > 4) bad.Add(slot);
                var hit = VowHits(pos, source);
                foreach (int slot in hit.Where(i => i != source && i != take))
                    Attribute(bad, pos, i => Meet(pass, i), source, slot);
                if (!hit.Contains(take))
                    Attribute(bad, pos, i => Meet(pass, i), source, take);
            }
            return bad.OrderBy(i => i).ToArray();
        }

        internal static int[] StackErrors(Vector2[] pos)
        {
            var bad = new HashSet<int>();
            for (int healer = 2; healer <= 3; ++healer)
            {
                if (healer == 2 ? pos[healer].Y >= 100 : pos[healer].Y <= 100) bad.Add(healer);
                var hit = StackHits(pos, healer);
                for (int slot = 0; slot < 8; ++slot)
                    if (hit.Contains(slot) != (slot % 2 == healer % 2))
                        Attribute(bad, pos, Stack, healer, slot);
            }
            return bad.OrderBy(i => i).ToArray();
        }

        private static void Attribute(HashSet<int> bad, Vector2[] pos, Func<int,Vector2> goal, int a, int b)
        {
            float da = Vector2.Distance(goal(a), pos[a]), db = Vector2.Distance(goal(b), pos[b]);
            if (da >= db - .2f) bad.Add(a);
            if (db >= da - .2f) bad.Add(b);
        }
    }
}
