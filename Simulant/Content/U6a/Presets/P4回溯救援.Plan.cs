using Simulant.Simulation.Geometry;
using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // FF Logs phase 5, zero at the first prison action.
    // https://github.com/OverlayPlugin/cactbot/blob/main/ui/raidboss/data/06-ew/ultimate/dragonsongs_reprise_ultimate.txt
    // https://github.com/awgil/ffxiv_bossmod/blob/master/BossMod.Ultimate/Endwalker/Ultimate/DSW1/PureOfHeart.cs
    // https://ffxiv.tuufless.com/elemental/dsr/04_eyes/
    // Prison and NPC placements checked against AsuMech/Scenarios/Dsr/P1Knights; the 15-degree
    // cone half-angle is BossMod's estimate. No simulation of healer throughput or spear HP.
    internal static class P4RewindPlan
    {
        internal static readonly Vector2 Prison=new Vector2(89,100), Caster=new Vector2(89,105);
        internal static readonly Vector2 Guard=new Vector2(102,100), Spear=new Vector2(103,100);
        internal const double Start=0.534, Appear=7.134, Impact=9.977, Pulses=11.805, Raidwide=35.998, Targetable=38.0, Pierce=40.676, End=51.676;
        internal static readonly double[] Wings={15.855,20.889,25.928,30.960}, Marks={23.832,28.864,33.904,38.939};
        internal static readonly int[][] Pairs={new[]{2,3},new[]{4,5},new[]{6,7},new[]{0,1}};
        internal static Vector2 Wait(int slot)=>Prison+new Vector2((slot%4-1.5f)*0.25f,-2.6f+0.25f*(slot/4));
        internal static Vector2 Bait(int index)=>Prison+new Vector2(index==0?-1.6f:1.6f,7);
        internal static Vector2 Drop(int wave,int index)=>Prison+new Vector2(index==0?-6:6,wave%2==0?-2:3);
        internal static bool Inside(Vector2 p)=>Vector2.DistanceSquared(p,Prison)<81;
        internal static bool TargetSeen(bool prior,IntPtr expected,IntPtr hard,IntPtr soft)=>prior||(expected!=IntPtr.Zero&&(expected==hard||expected==soft));
        internal static bool Covered(double firstSeen,bool active)=>active&&firstSeen>=Appear&&firstSeen<=Impact;
        internal static bool OwnLimitBreak(bool moogle,int slot,bool isTank)=>isTank && (!moogle || slot==0);
        internal static int PulseCount(bool moogle)=>moogle ? 26 : 23;
        internal static int[] Nearest(Vector2[] positions)=>Enumerable.Range(0,positions.Length).OrderBy(i=>Vector2.DistanceSquared(positions[i],Caster)).Take(2).ToArray();
        internal static int[] WingHits(Vector2[] p,int target)
        {
            var dir=p[target]-Caster; float heading=(float)Math.Atan2(dir.X,dir.Y);
            var cone=ActionArea.Cone(18,30);
            return Enumerable.Range(0,p.Length).Where(i=>i==target||cone.Contains(p[i],Caster,heading)).ToArray();
        }
        internal static int[] MarkHits(Vector2[] p,Vector2 drop)
            =>Enumerable.Range(0,p.Length).Where(i=>Vector2.DistanceSquared(p[i],drop)<=9).ToArray();
    }
}
