using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // Komazou, camera facing Guerrique. Rows index roles in the west-to-east conga.
    // Times start with Death's cast. Main hit timestamps are calibrated to the
    // reference pull. Unlogged ring/twister/chain windows use AsuMech's public observation.
    internal static class FullDothPlan
    {
        internal static readonly int[] Order = { 0,1,4,5,6,7,2,3 };
        private static readonly int[] MoogleOrder = { 0,1,2,3,4,5,6,7 };
        internal static readonly double[] Quakes = { 19.11,21.03,22.9,24.78,26.65 };
        internal const double Death=4, Storm=10.956, Dooms=11.72, Lines=21.022, White=21.112, Thunder=21.20,
            TwistArm=22.50, TwistEnd=26.90, Tail=27.05, GazeSource=33.138, Push=34.254, Gaze=34.299, Fire=36.794, End=38.05;
        internal static readonly uint[] LinesId = { 0x6B8D,0x6B93,0x6B8B };
        internal static readonly int[] LaneTask = { 0,2,3,1 };
        internal static Vector2 Center => DothPlan.Center;
        internal static Vector2 Turn(Vector2 v,int q)
        {
            switch(q & 3){ case 1:return new Vector2(-v.Y,v.X); case 2:return -v; case 3:return new Vector2(v.Y,-v.X); default:return v; }
        }
        internal static Vector2 At(int q,float x,float y) => Center+Turn(new Vector2(x,y),q);
        internal static Vector2 Bearing(int degrees,float radius) =>
            Center+new Vector2((float)Math.Sin(degrees*Math.PI/180),-(float)Math.Cos(degrees*Math.PI/180))*radius;
        internal static int[] Assign(Random rng,int player,int force)
            => AssignInOrder(rng,player,force,Order);
        internal static int[] AssignMoogle(Random rng,int player,int force)
        {
            var slots=AssignInOrder(rng,player,force,MoogleOrder);
            // 两侧死宣引圆。中间两人按实际方、三角标调整，初始横排仍按职能顺序。
            if(rng.Next(2)==1) {int tmp=slots[2];slots[2]=slots[3];slots[3]=tmp;}
            return slots;
        }
        private static int[] AssignInOrder(Random rng,int player,int force,int[] order)
        {
            int[] sorted;
            do { sorted=Enumerable.Range(0,8).OrderBy(_=>rng.Next()).ToArray(); }
            while(force!=0 && sorted.Take(4).Contains(player)!=(force==1));
            var dd=order.Where(s=>sorted.Take(4).Contains(s)).ToArray();
            var rest=order.Where(s=>!dd.Contains(s)).OrderBy(_=>rng.Next()).ToArray();
            var a=new int[8];
            for(int k=0;k<4;k++){a[LaneTask[k]]=dd[k];a[4+k]=rest[k];}
            if(Array.IndexOf(order,a[6])>Array.IndexOf(order,a[7])) {int t=a[6];a[6]=a[7];a[7]=t;}
            return a;
        }
        internal static int Lane(int[] slots,int task) => Order.Where(s=>slots.Skip(task<4?0:4).Take(4).Contains(s)).ToList().IndexOf(slots[task]);
        internal static Vector2 Conga(int q,int slot) => At(q,(Array.IndexOf(Order,slot)-3.5f)*1.15f,0);
        internal static int MoogleLane(int[] slots,int task) => slots.Skip(task<4?0:4).Take(4).Count(slot=>slot<slots[task]);
        internal static Vector2 MoogleConga(int q,int slot) => At(q,(slot-3.5f)*1.15f,0);
        // 横排中间两人的死宣向北、白圈向南。两侧仍由死宣贴标点，白圈贴电网。
        internal static bool UsesSouthRoute(bool doom,int lane,bool moogle)
            => moogle && (lane==1 || lane==2) ? !doom : doom;
        internal static Vector2 MoogleBait(int q,bool doom,int lane)
        {
            if(!doom) return At(q,(lane-1.5f)*1.1f,-1.2f);
            return lane==0 || lane==3 ? At(q,lane==0?-5.8f:5.8f,0) : At(q,lane==1?-1.62f:1.62f,1.93f);
        }
        internal static Vector2 Spread(int q,bool doom,int lane)
        {
            float side=lane<2?-1:1;
            if(lane==0 || lane==3) return At(q,side*(doom?14:20),0);
            return At(q,side*12.53f,doom?14.94f:-14.94f);
        }
        internal static Vector2 Evade(int q,bool doom,int lane,int step)
        {
            float s=lane<2?-1:1; bool outer=lane==0 || lane==3;
            if(doom && !outer) return At(q,s*9,16.5f);
            if(doom) return step==0?At(q,s*10,-4):At(q,s*5,0);
            if(outer) return step==0?At(q,s*19.3f,3):At(q,s*11,2);
            return step==0?At(q,s*8,-10.4f):At(q,s*3,-2);
        }
        internal static Vector2 Bait(int q,bool doom,int lane)
        {
            if(!doom) return At(q,(lane-1.5f)*1.1f,1.2f);
            return lane==0 || lane==3 ? At(q,lane==0?-5.8f:5.8f,0) : At(q,lane==1?-1.62f:1.62f,-1.93f);
        }
        internal static bool CircleBait(Vector2[] byTask)
        {
            // Require both outer Dooms to be the most separated Dooms. The supported
            // strategy also puts both outside the non-Doom conga; no speculative failed marker assignments.
            float pair=Vector2.DistanceSquared(byTask[0],byTask[1]);
            for(int i=0;i<4;i++)for(int j=i+1;j<4;j++)
                if((i!=0||j!=1)&&Vector2.DistanceSquared(byTask[i],byTask[j])>=pair) return false;
            float lesser=Math.Min(Vector2.DistanceSquared(byTask[0],Center),Vector2.DistanceSquared(byTask[1],Center));
            return byTask.Skip(2).All(x=>Vector2.DistanceSquared(x,Center)<lesser);
        }
        internal static Vector2 Anchor(int q,int task,Vector2[] white,float radius)
        {
            if(task>=6) return At(q,0,task==6?-radius:radius);
            int pool=task<4?task:task-2;
            var v=white[pool]-Center;
            if(v.LengthSquared()<0.0001f) return Center;
            return Center + Vector2.Normalize(v)*(task<4?radius:-radius);
        }
        internal static float Heading(Vector2 v) => (float)Math.Atan2(v.X,v.Y);
        internal static bool Sees(Vector2 origin,float heading,Vector2 source)
        {
            var d=source-origin;
            if(d.LengthSquared()<0.0001f) return true;
            return Vector2.Dot(Vector2.Normalize(d),new Vector2((float)Math.Sin(heading),(float)Math.Cos(heading)))>=0.70710678f;
        }
        internal static float SafeHeading(Vector2 origin,Vector2 a,Vector2 b)
        {
            // Opposite sources have two safe side views. Pick the best among 128 directions.
            var n=Vector2.Normalize(a-origin); var m=Vector2.Normalize(b-origin);
            double score=double.MaxValue;float best=0;
            for(int i=0;i<128;i++){float h=(float)(i*Math.PI/64);var d=new Vector2((float)Math.Sin(h),(float)Math.Cos(h));
                double s=Math.Max(Vector2.Dot(d,n),Vector2.Dot(d,m));if(s<score){score=s;best=h;}}
            return best;
        }
        internal static bool QuakeHits(int q,int wave,Vector2 p)
        {
            var r=Vector2.Distance(p,At(q,0,-9));
            return r>=6*wave && r<6*(wave+1);
        }
        internal static bool LineHits(int q,int line,Vector2 p)
        {
            var a=Bearing(90*q+60*line,23); var f=Vector2.Normalize(Center-a);var d=p-a;
            float along=Vector2.Dot(d,f), cross=Math.Abs(d.X*f.Y-d.Y*f.X);
            return along>=0 && along<=(line==0?48:line==1?50:60) && cross<=(line==0?10:5);
        }
        internal static bool ThunderHits(Vector2 a,Vector2 b) => Vector2.DistanceSquared(a,b)<=25;
        internal static bool TwistHits(Vector2 a,Vector2 b) => Vector2.DistanceSquared(a,b)<=2.25f;
    }
}
