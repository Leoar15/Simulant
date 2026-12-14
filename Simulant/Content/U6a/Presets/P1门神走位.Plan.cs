using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal static class P1KnightsPlan
    {
        internal static readonly Vector2 C = new Vector2(100,100);
        internal const float Half = 22, TearRadius = 9;
        private static readonly Vector2[] Axes = {
            new Vector2(0,-1),new Vector2(1,-1),new Vector2(1,0),new Vector2(1,1),
            new Vector2(0,1),new Vector2(-1,1),new Vector2(-1,0),new Vector2(-1,-1)
        };
        // N = tank cross, NE = tank square, E/W = two DPS circles, SE = healer triangle,
        // S = healer cross, SW = DPS square, NW = DPS triangle.
        internal static readonly uint[] Icons={284,283,281,282,284,283,281,282};
        internal static Vector2 Point(int dir,float radius) => C+Vector2.Normalize(Axes[(dir+8)%8])*radius;
        internal static int[] Permute(Random r,int first,int length)
        {
            int[] a=Enumerable.Range(first,length).ToArray();
            for(int i=length-1;i>0;i--) {int j=r.Next(i+1),v=a[i];a[i]=a[j];a[j]=v;}
            return a;
        }
        internal static int[] ChainSlots(Random r)
        {
            var t=Permute(r,0,2); var h=Permute(r,2,2); var d=Permute(r,4,4);
            return new[]{t[0],t[1],Math.Max(d[0],d[1]),h[0],h[1],d[2],Math.Min(d[0],d[1]),d[3]};
        }
        // 莫古力宏的三角是西北奶、东南输出。其他三个对子和原方案同向。
        internal static int[] MoogleChainSlots(Random random)
        {
            var slots = ChainSlots(random);
            int healer = slots[3];
            slots[3] = slots[7];
            slots[7] = healer;
            return slots;
        }
        internal static int[] SlashSlots(Random r,int mine,int choice)
        {
            var a=Permute(r,0,8);
            if(choice!=0) {
                int at=Array.IndexOf(a,mine),to=choice==1?r.Next(4):4+r.Next(4);
                int v=a[to]; a[to]=mine;a[at]=v;
            }
            // Spread west to east by party slot on each side, independent of assignment probability.
            Array.Sort(a,0,4);Array.Sort(a,4,4);return a;
        }
        internal static Vector2 SlashSpot(int index,bool north)
        {
            int side=north?-1:1;
            if(index>=4) return C+new Vector2((index-5.5f)*0.3f,-side*6f);
            float[] x={-22f,-8.5f,8.5f,22f}, y={8.5f,22f,22f,8.5f};
            return C+Vector2.Normalize(new Vector2(x[index],side*y[index]))*11;
        }
        internal static bool Inside(Vector2 p) => Math.Max(Math.Abs(p.X-C.X),Math.Abs(p.Y-C.Y))<Half;
        internal static Vector2 Tear(Vector2 pos)
        {
            var d=pos-C; float m=Math.Max(Math.Abs(d.X),Math.Abs(d.Y));
            return m<0.01f?C:C+d*(Half/m);
        }
        internal static bool Laser(Vector2 from,Vector2 to,Vector2 p,float width,float len)
        {
            var v=to-from;if(v.LengthSquared()<0.0001f)return false;
            var u=Vector2.Normalize(v);var d=p-from;float along=Vector2.Dot(u,d);
            return along>=0 && along<=len && Math.Abs(u.X*d.Y-u.Y*d.X)<=width;
        }
        internal static bool Cone(Vector2 origin,Vector2 target,Vector2 p,float cosine,float len)
        {
            var v=target-origin; var d=p-origin;
            return v.LengthSquared()>0.0001f && d.LengthSquared()<=len*len &&
                (d.LengthSquared()<0.0001f || Vector2.Dot(Vector2.Normalize(v),Vector2.Normalize(d))>=cosine);
        }
        internal static bool Near(Vector2 a,Vector2 b,float radius) => Vector2.DistanceSquared(a,b)<=radius*radius;
        internal static bool Intercepts(Vector2 source,Vector2 holder,Vector2 tank)
        {
            var line=holder-source;float len=line.LengthSquared();if(len<0.1f)return false;
            float along=Vector2.Dot(tank-source,line)/len;
            return along>=0f && along<=1f && Near(tank,source+along*line,1.35f);
        }
        internal static bool Breaks(Vector2 a,Vector2 b) => !Near(a,b,32);
        internal static string CheckSlash(Vector2[] pos,int[] marked,int coneTarget,Vector2[] prior)
        {
            var ends=marked.Select(s=>Tear(pos[s])).ToArray();
            for(int i=0;i<4;i++) {
                int slot=marked[i];if(!Inside(pos[slot])||Near(pos[slot],C,0.15f)) return "点名玩家未在场内给出射线方向";
                if(prior.Concat(ends.Take(i)).Any(p=>Near(p,ends[i],TearRadius))) return "两道次元裂缝距离过近";
                if(Enumerable.Range(0,8).Any(s=>s!=slot && Laser(C,pos[slot],pos[s],4,70))) return "直线波及了其他队员";
            }
            for(int s=0;s<8;s++){
                if(!Inside(pos[s]))return "队员出界";
                if(ends.Concat(prior).Any(p=>Near(p,pos[s],TearRadius)))return "队员靠近了次元裂缝";
                if(Cone(C,pos[coneTarget],pos[s],0.5f,40)==marked.Contains(s))return "扇形分摊人数或朝向错误";
            }
            return null;
        }
        internal static IEnumerable<int> SlashErrors(Vector2[] pos,int[] marked,int coneTarget,Vector2[] prior,bool north)
            => SlashErrorsAt(pos,marked,coneTarget,prior,index=>SlashSpot(index,north));

        internal static IEnumerable<int> SlashErrorsAt(Vector2[] pos,int[] marked,int coneTarget,Vector2[] prior,Func<int, Vector2> intended)
        {
            var offenders=new HashSet<int>();
            var ends=marked.Select(s=>Tear(pos[s])).ToArray();
            for(int i=0;i<marked.Length;i++)
            {
                int owner=marked[i];
                if(!Inside(pos[owner]) || Near(pos[owner],C,.15f) || prior.Any(r=>Near(r,ends[i],TearRadius)))offenders.Add(owner);
                for(int j=0;j<i;j++)if(Near(ends[i],ends[j],TearRadius))
                {
                    int other=marked[j];
                    offenders.Add(Vector2.DistanceSquared(pos[owner],intended(i))>=Vector2.DistanceSquared(pos[other],intended(j))?owner:other);
                }
                foreach(int other in Enumerable.Range(0,8).Where(s=>s!=owner && Laser(C,pos[owner],pos[s],4,70)))
                {
                    if(!Near(pos[owner],intended(i),2))offenders.Add(owner);
                    else offenders.Add(other);
                }
            }
            for(int s=0;s<8;s++)
                if(!Inside(pos[s]) || ends.Concat(prior).Any(r=>Near(r,pos[s],TearRadius)) || Cone(C,pos[coneTarget],pos[s],.5f,40)==marked.Contains(s))
                    offenders.Add(s);
            return offenders;
        }
        internal static Vector2[] DashPath(int cardinal,int turn)
        {
            int a=cardinal*2,b=(a+turn*2+8)%8;
            return new[]{Point(a,22),Point(b,22),Point(b+4,22),Point(a+4,22),Point(a,22)};
        }
        internal static Vector2 DashSafe(int cardinal,int turn,bool mt)
        {
            var path=DashPath(cardinal,turn);
            return C+Vector2.Normalize((path[1]-C)+(path[3]-C))*(mt?21.2f:14.1f);
        }
        internal static Vector2 MoogleDashSafe(int cardinal,int turn,bool execution)
        {
            // 门神宏的裂缝更靠近斜角。队伍避开轴上白球，ST 与人群拉开 5 米并留在裂缝外。
            var direction = Vector2.Normalize(DashSafe(cardinal,turn,false) - C);
            return C + direction * (execution ? 18.13f : 12.93f);
        }
        internal static readonly float[][] Orbs={new[]{0f,0.5f,1f},new[]{1f/3,2f/3,1f},new[]{0.5f,1f},new[]{1f/3,2f/3,1f}};
    }
}
