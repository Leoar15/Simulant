using Simulant.Simulation.Timeline;
using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // Local map coordinates; (100,100) is the arena center and -Y is north.
    internal static class P3LatePlan
    {
        internal static readonly Vector2 Center = new Vector2(100,100);
        internal static readonly Vector2[] Towers = {new Vector2(92,92), new Vector2(108,92), new Vector2(108,108), new Vector2(92,108)};
        internal static readonly int[] Anchors = {2,3,7,6}, Flex = {0,1,5,4};
        internal const double Dive = 15.5, Lance = 67.243, Cone = 70.765, TowersOpen = 72.271, TowersHit = 77.271;
        internal const double Bait = 79.853, SoulsHit = 84.353, SouthLance = 105.199, SouthCone = 108.725;
        internal const double Enrage = 109.9, End = 120.9;
        // 离开第三轮龙炮的出射点，MT 给北侧直线普攻留出空档。
        internal static Vector2 AfterThirdBait(int slot) => Center + (slot==0 ? new Vector2(0,-2.7f)
            : new Vector2(slot%2==0 ? 3.6f : -3.6f,.15f*slot));
        internal static int[] Counts(Random rng)
        {
            var groups = new[] { new[]{1,1,3,3},new[]{1,2,2,3},new[]{1,1,2,4},new[]{2,2,2,2} };
            var group=(int[])groups[rng.Next(groups.Length)].Clone();
            for (int i=group.Length-1;i>0;i--) { int j=rng.Next(i+1); int v=group[j]; group[j]=group[i]; group[i]=v; }
            return group;
        }

        // Run the identical named nodes for the standalone tail and the continuous phase. The full
        // timeline also gets the shared P3ThreeDiveSequence attached at Dive (start of cast).
        internal static void ScheduleWhole(SimTimeline tl, P3ThreeDiveSequence dives, Action<string> handle)
        {
            Schedule(tl,true,handle);
            dives.AddTo(tl,Dive);
        }
        internal static void Schedule(SimTimeline tl, bool full, Action<string> handle)
        {
            double shift=full ? 0 : 2-Lance;
            void At(double t,string name) => tl.At(t+shift,()=>handle(name),name);
            if (full)
            {
                At(0,"Arrival"); At(2.318,"Chorus"); At(6.9,"OpeningAuto"); At(10.05,"OpeningAuto"); At(13.2,"OpeningAuto");
                At(62.7,"MidAuto"); At(65.82,"MidAuto");
            }
            At(full ? 60 : Lance-2,"PrepareFour");
            At(Lance,"LanceCast"); At(70.143,"LanceVisual"); At(Cone,"LanceHit");
            At(TowersOpen,"TowersOpen"); At(TowersHit,"FourTowers"); At(TowersHit+0.02,"StartTethers");
            At(Bait,"LockThreeLines"); At(SoulsHit,"SoulsAndLines"); At(SoulsHit+1.4,"RetireFour");
            foreach(double t in new double[]{89.5,92.62,95.74,98.86,101.98}) At(t,"FinalAuto");
            At(SouthLance,"SouthLance"); At(108.099,"SouthVisual"); At(SouthCone,"SouthHit");
            At(Enrage,"EnrageCast"); At(End,"PracticeComplete");
            tl.Repeat(TowersHit+0.08+shift,0.08,87, i=>handle("TetherPickup"),"TetherPickup");
        }
        internal static Vector2 DodgeLance(Vector2 position, float heading)
        {
            if (!Simulant.Simulation.Geometry.ActionArea.Cone(13,90).Contains(position,Center,heading)) return position;
            var side=new Vector2(-(float)Math.Cos(heading),(float)Math.Sin(heading));
            return Center+side*(Vector2.Dot(position-Center,side)>=0 ? 5 : -5);
        }
        internal static float Bearing(Vector2 dir) => (float)Math.Atan2(dir.X,dir.Y);
        internal static Vector2 Outward(int corner,float distance) => Towers[corner]+Vector2.Normalize(Towers[corner]-Center)*distance;
        // 奶远站在数字标，坦近靠塔内缘，避免抢走最近人引导。
        internal static Vector2 MoogleTowerPoint(int corner,bool fixedRole) => Outward(corner,fixedRole ? 1.88f : -3.8f);
        internal static Vector2 MoogleAfterBait(int slot) => Center +
            (slot==6 ? new Vector2(-8,0) : slot==7 ? new Vector2(8,0) : new Vector2((slot-3.5f)*.4f,8));
        // The drill accepts a tank touching the source or the segment between source and holder.
        internal static bool TouchesTether(Vector2 tank,Vector2 source,Vector2 holder)
        {
            var d=holder-source; float n=d.LengthSquared();
            float t=n>0 ? Math.Max(0,Math.Min(1,Vector2.Dot(tank-source,d)/n)) : 0;
            return Vector2.DistanceSquared(tank,source+t*d)<=1.4f*1.4f;
        }
        internal static int Baiter(Vector2 source,Vector2[] positions)
            => Enumerable.Range(0,positions.Length).OrderBy(i=>Vector2.DistanceSquared(source,positions[i])).First();
        internal static int[] BlastHits(Vector2[] positions,int holder)
            => Enumerable.Range(0,positions.Length).Where(i=>Vector2.DistanceSquared(positions[i],positions[holder])<=25).ToArray();
        internal static bool SafeSoulPair(Vector2[] positions,int first,int second)
            => first>=0 && first<2 && second>=0 && second<2 && first!=second && BlastHits(positions,first).Length==1 && BlastHits(positions,second).Length==1;
    }
}
