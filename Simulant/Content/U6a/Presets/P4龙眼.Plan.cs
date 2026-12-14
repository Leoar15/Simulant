using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // Facts checked against Tuufless (Elemental, DSR Eyes), BossMod DSW2Enums and AsuMech P4Eyes.
    // https://ffxiv.tuufless.com/elemental/dsr/04_eyes/
    // https://github.com/awgil/ffxiv_bossmod/blob/master/BossMod.Ultimate/Endwalker/Ultimate/DSW2/DSW2Enums.cs
    // https://github.com/Asunnya/AsuMech/tree/master/AsuMech/Scenarios/Dsr/P4Eyes
    // FF Logs phase 4, enemy cast events.
    // Time zero is the two-eye layout event; dive snapshots are offsets from FF Logs fight 3.
    internal static class P4EyePlan
    {
        internal static readonly Vector2 Center=new Vector2(100,100), West=new Vector2(90,100), East=new Vector2(110,100), Ally=new Vector2(100,110);
        internal const double Bind=18.617, Spawn=19.25, YellowRipe=5.8, BlueRipe=11.8, YellowBurst=9.39, BlueBurst=15.36;
        internal static readonly double[] Dives={45.478,50.590,55.706,60.827};
        // NW, SW, SE, NE around the west eye, in priority order CCW from north.
        private static readonly int[] RoleCorners={0,3,1,2,0,3,1,2};
        // 莫古力 KK 式：西黄 D1/D2，东黄 D3/D4，四颗蓝球由对应的坦奶接红。
        // 撞球与幻象冲的两名治疗优先级不同，后者从西北角顺时针数。
        private static readonly int[] MoogleOrbRoles={4,5,6,7,0,2,1,3};
        private static readonly int[] MoogleDiveCorners={0,3,2,1};
        internal static int OrbRole(int slot,bool moogle)=>moogle?MoogleOrbRoles[slot]:slot;
        internal static int OrbPlayer(int role,bool moogle)=>moogle?Array.IndexOf(MoogleOrbRoles,role):role;
        internal static int DiveCorner(int slot,bool moogle)=>moogle?MoogleDiveCorners[slot%4]:Corner(slot);
        internal static int DivePriority(int corner,bool moogle)=>moogle?(4-corner)%4:corner;
        internal static int[] MoogleReplacements(int wave,int[] first)=>wave==0?new[]{4,5}:wave==1?new[]{6,7}:first;
        internal static int Corner(int slot)=>RoleCorners[slot];
        internal static int SignX(int c)=>c<2?-1:1;
        internal static int SignY(int c)=>c==0||c==3?-1:1;
        internal static Vector2 Offset(int c,float x,float y)=>new Vector2(SignX(c)*x,SignY(c)*y);
        internal static Vector2 Gold(int side)=>Center+new Vector2(side==0?-17:17,0);
        internal static Vector2 Blue(int c)=>Center+Offset(c,10,7);
        internal static Vector2 Spread(int c)=>West+Offset(c,4.9f,4.9f);
        internal static Vector2 Starting(int slot)=>Center+Offset(Corner(slot),slot<4?4.7f:5.2f,slot<4?1.3f:4.5f);
        internal static Vector2 WaitGold(int c)=>Center+Offset(c,12.6f,1.8f);
        internal static Vector2 PopGold(int c)=>Center+Offset(c,16.7f,1.2f);
        internal static Vector2 WaitBlue(int c)=>Center+Offset(c,10,3.4f);
        internal static Vector2 Meet(int c)=>Center+Offset(c,13,2.5f);
        internal static Vector2 OrbDestination(int stage,int slot,bool red,bool traded,bool blueOpen)
        {
            int c=Corner(slot);
            if(stage==1)return red!=(slot<4)?Center:slot<4?WaitGold(c):WaitBlue(c);
            if(stage==2)return slot<4?PopGold(c):WaitBlue(c);
            if(!traded)return Meet(c);
            return slot<4?Center:blueOpen?Blue(c):WaitBlue(c);
        }
        internal static bool InRange(Vector2 a,Vector2 b,float r)=>Vector2.DistanceSquared(a,b)<=r*r;
        internal static float OrbScale(bool gold,double age)
        {
            double[] times=gold?GoldGrowth:BlueGrowth;
            return age<times[0]?0.5f:age<times[1]?1.025f:age<times[2]?1.5f:age<times[3]?1.525f:2;
        }
        private static readonly double[] GoldGrowth={2.7,4.7,YellowRipe,7.2}, BlueGrowth={5.8,7.9,BlueRipe,13.2};
        internal static bool Ripe(bool gold,double age)=>age>=(gold?YellowRipe:BlueRipe);
        internal static bool TouchOrb(bool gold,double age,Vector2 at,Vector2 position)=>InRange(at,position,OrbScale(gold,age)+1);
        internal static int[] Splash(Vector2[] pos,Vector2 point,float radius)=>Enumerable.Range(0,pos.Length).Where(i=>InRange(pos[i],point,radius)).ToArray();
        internal static bool ValidSoak(bool gold,int[] hits,bool[] red)=>hits.Length==(gold?2:1)&&hits.All(i=>red[i]);
        internal static int[] Replacements(int wave,int[] first)=>wave==0?new[]{2,3}:wave==1?new[]{0,1}:first.OrderBy(i=>i).ToArray();
    }

    internal sealed class P4EyeState
    {
        internal readonly bool[] Red=new bool[8];
        private readonly double[] _lock=new double[8], _pierce=new double[8],_fire=new double[8];
        internal P4EyeState(int initialMask)
        {
            for(int i=0;i<8;i++) Red[i]=(initialMask&(1<<i))!=0;
            if(Red.Count(r=>r)!=4) throw new ArgumentException("Four Clawbound required");
        }
        internal static int RandomMask(Random rng)
        {
            var a=Enumerable.Range(0,8).ToArray(); int mask=0;
            for(int i=0;i<4;i++){int j=rng.Next(i,8),v=a[i];a[i]=a[j];a[j]=v;mask|=1<<a[i];}
            return mask;
        }
        internal bool Trade(int a,int b,Vector2 pa,Vector2 pb,double now)
        {
            if(a==b||Red[a]==Red[b]||now<_lock[a]||now<_lock[b]||!P4EyePlan.InRange(pa,pb,1.5f)) return false;
            bool prev=Red[a];Red[a]=Red[b];Red[b]=prev;_lock[a]=_lock[b]=now+3;return true;
        }
        internal int[] Pick(int first,int second)
        {
            var red=Enumerable.Range(0,8).Where(i=>Red[i]).ToArray();
            return new[]{red[first],red[second]};
        }
        internal bool TakeDive(int slot,double now){bool ok=now>=_pierce[slot]; _pierce[slot]=now+13;return ok;}
        internal bool TakeOrb(int slot,double now){bool ok=now>=_fire[slot]; _fire[slot]=now+12;return ok;}
    }
}
