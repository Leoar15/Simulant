using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // Relative to 00:24.483 in the reference pull.
    // Actor and tower layout cross-checked against AsuMech's P2Thordan state at eba3767.
    // Circle/rectangle sizes: BossMod DSW2Enums / P2StrengthOfTheWard2.
    internal sealed class DsrStrengthSecond
    {
        internal const double Portal=32.726, Jump=32.816, Shield=33.129, Rage=33.174, Towers=36.471, Quaga=44.225;
        internal static readonly double[] Dance={36.160,36.605,37.049,37.537,37.98,38.42};
        internal readonly int North, StackTarget;
        internal readonly int[] Blue, White, Initial;
        internal readonly double[] JumpAngles={-100,180,100},WhiteTowers={-45,0,45},BlueTowers={-90,180,90};
        internal static readonly Vector2 Center=new Vector2(100,100);
        internal DsrStrengthSecond(int north,int mask,int perm)
        {
            if(north<0||north>7||perm<0||perm>5||mask<0||mask>63)throw new ArgumentOutOfRangeException();
            North=north;
            Blue=Enumerable.Range(2,6).Where(s=>(mask&(1<<(s-2)))!=0).ToArray();
            if(Blue.Length!=3)throw new ArgumentException("Blue mark count");
            White=Enumerable.Range(2,6).Except(Blue).ToArray();
            int a=perm/2,b=(a+1+perm%2)%3;
            Initial=new[]{White[a],White[b]};StackTarget=White[3-a-b];
        }
        internal static int RollMask(Random r,int slot,int mark)
        {
            if(r==null||slot<0||slot>=8||mark<0||mark>2)throw new ArgumentOutOfRangeException();
            int bit=slot<2?0:1<<(slot-2);
            var options=Enumerable.Range(0,64).Where(m=>Enumerable.Range(0,6).Count(i=>(m&(1<<i))!=0)==3 &&
                (bit==0||mark==0||((m&bit)!=0)==(mark==1))).ToArray();
            return options[r.Next(options.Length)];
        }
        internal Vector2 Point(double bearing,float radius)
        {
            var angle=(bearing+North*45)*Math.PI/180;
            return Center+new Vector2((float)Math.Sin(angle),-(float)Math.Cos(angle))*radius;
        }
        internal Vector2 Guide(int tank)=>Point(tank==0?-120:120,10);
        internal Vector2 BelowShield(int side) => Point(side==0?-135:135,12);
        internal void AssignMoogleTowers(Vector2[] positions)
        {
            // 以骑神为北。蓝标在西、南、东中按实站就近分配，无标按左右预站位分塔。
            var nearest = (from west in Blue
                           from south in Blue
                           from east in Blue
                           where west!=south && west!=east && east!=south
                           orderby Vector2.Distance(positions[west],Point(-100,20)) +
                               Vector2.Distance(positions[south],Point(180,20)) +
                               Vector2.Distance(positions[east],Point(100,20))
                           select new[]{west,south,east}).First();
            nearest.CopyTo(Blue,0);
            var right = Point(90,1)-Center;
            White.OrderBy(slot=>Vector2.Dot(positions[slot]-Center,right)).ToArray().CopyTo(White,0);
        }
        internal Vector2 Stand(int s)
        {
            if(s<2)return Point(s==0?-16:16,20);
            int k=Array.IndexOf(Blue,s);
            return k>=0?Point(JumpAngles[k],20):Point((Array.IndexOf(White,s)-1)*1.2,19.75f);
        }
        internal Vector2 Tower(int s)
        {
            int k=Array.IndexOf(Blue,s);
            return Point(k>=0?BlueTowers[k]:WhiteTowers[Array.IndexOf(White,s)],12);
        }
        internal Vector2 PortalAt(int i)=>Point(i<4?i*90:45+(i-4)*90,i<4?9:18);
        internal Vector2 Intercept(int tank,Vector2 holder)=>Vector2.Lerp(Guide(tank),holder,.6f);
        internal static bool Within(Vector2 a,Vector2 b,float radius)=>Vector2.DistanceSquared(a,b)<=radius*radius;
        internal static bool Segment(Vector2 source,Vector2 dest,Vector2 p,float half)
        {
            var d=dest-source;float len=d.Length();
            if(len<.01f)return Within(source,p,half);var unit=d/len;var v=p-source;
            float along=Vector2.Dot(v,unit);
            return along>=0 && along<=len+.03f && Math.Abs(v.X*unit.Y-v.Y*unit.X)<=half;
        }
        internal static bool Blade(Vector2 source,Vector2 toward,Vector2 p)
        {
            var dir=toward-source;var v=p-source;
            return v.LengthSquared()<=256 && (v.LengthSquared()<.0001f||Vector2.Dot(Vector2.Normalize(dir),Vector2.Normalize(v))>=.70710678f);
        }
    }
}
