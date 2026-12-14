using System;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // Stage starts at the beginning of Strength's four-second cast. Absolute pull times
    // come from the reference pull. The five rings are aligned to Cactbot's Spiral Thrust.
    internal sealed class P2StrengthPlan
    {
        internal static readonly Vector2 Center=new Vector2(100,100);
        internal const double First=16.647, Storm=16.870, MercyLock=21.723, MercyHit=23.282;
        internal static double Ring(int index) => First+1.9*index;
        internal static readonly string[] Rose={"北","东北","西","西北"};
        internal static readonly string[] Roles={"MT","ST","H1","H2","D1","D2","D3","D4"};
        private static readonly int[] Axes={0,45,270,315};
        private static readonly bool[,] Cached=new bool[8,8];
        private static readonly Vector2[,] LocalMid=new Vector2[8,8],LocalThird=new Vector2[8,8];
        internal readonly int Axis, QuakeStep;
        internal readonly Vector2[] Knight=new Vector2[3], Mid=new Vector2[8], Third=new Vector2[8];
        internal readonly Vector2 Quake;
        internal P2StrengthPlan(int axis,int sourceStep,int entryMask)
        {
            Axis=axis; QuakeStep=sourceStep;
            var localQ=Direction(sourceStep*45)*7.5f;
            Quake=World(localQ);
            for(int i=0;i<3;i++)
                Knight[i]=World(Direction((i+1)*45+(((entryMask>>i)&1)*180))*23);
            for(int s=0;s<8;s++)
            {
                int sign=Group(s); Vector2 m,z;
                lock(Cached){if(!Cached[sourceStep,s]){ PlanRoute(StartLocal(s)*sign,BaitLocal()*sign,localQ,out LocalMid[sourceStep,s],out LocalThird[sourceStep,s]);Cached[sourceStep,s]=true; } m=LocalMid[sourceStep,s];z=LocalThird[sourceStep,s];}
                Mid[s]=World(m);Third[s]=World(z);
            }
        }
        private bool _moogle;
        // 原版分散按朝外看分左右。莫古力宏和配图按背靠电网、面向场中看：
        // A/C 安全时从西向东，北侧 D4 ST D2，南侧 D1 MT D3。
        private int RouteSlot(int s)
        {
            if (!_moogle) return s;
            // 4、D、3、C 属于 MT 组。南北轴及东北轴对调两组，四条轴均对调同组近远。
            int slot = Axis < 2 ? s ^ 1 : s;
            return slot >= 4 ? slot ^ 2 : slot;
        }
        internal void UseMoogleSplit()
        {
            if (_moogle) return;
            _moogle=true;
            for (int s=0; s<8; ++s)
            {
                int other=RouteSlot(s);
                if (other<=s) continue;
                var first = Mid[s]; Mid[s] = Mid[other]; Mid[other] = first;
                var second = Third[s]; Third[s] = Third[other]; Third[other] = second;
            }
        }
        internal int Group(int s) => RouteSlot(s)%2==0 ? 1 : -1;
        private static Vector2 Direction(double deg)
        {
            double rad=deg*Math.PI/180;
            return new Vector2((float)Math.Sin(rad),-(float)Math.Cos(rad));
        }
        private Vector2 World(Vector2 p)
        {
            var f=Direction(Axes[Axis]); var right=new Vector2(-f.Y,f.X);
            return Center+p.X*right-p.Y*f;
        }
        private static Vector2 StartLocal(int s)
        {
            switch(s/2){
                case 0: return new Vector2(0,-19.9f);
                case 1: return new Vector2(0,-14.3f);
                case 2: return new Vector2(-5.7f,-18.4f);
                default:return new Vector2(5.7f,-18.4f);
            }
        }
        private Vector2 BaitLocal()=>new Vector2(0,QuakeStep%4==0?-7.5f:-3.8f);
        internal Vector2 Spread(int s)=>World(StartLocal(RouteSlot(s))*Group(s));
        internal Vector2 Bait(int s)=>World(BaitLocal()*Group(s));
        internal Vector2 Dodge(int s)=>World((BaitLocal()+new Vector2(4.2f,0))*Group(s));
        internal static float Face(Vector2 from,Vector2 to)=>(float)Math.Atan2(to.X-from.X,to.Y-from.Y);
        private static bool SafeRing(Vector2 p,Vector2 origin,int wave)
        {
            float d=Vector2.Distance(p,origin);
            return d>6*(wave+1)+.55f || (wave>0 && d<6*wave-.55f);
        }
        // Select three ordinary-speed legs. Each leg has an independent movement allowance
        // and each ring has a 0.55y margin for path and actor interpolation.
        private static void PlanRoute(Vector2 a,Vector2 b,Vector2 q,out Vector2 mid,out Vector2 third)
        {
            float best=float.MaxValue;mid=third=default;
            for(int x=-10;x<=10;x++) for(int y=-10;y<=10;y++)
            {
                var z=b+new Vector2(x*.5f,y*.5f);
                float tail=Vector2.Distance(z,b);
                if(tail>4.82f||!SafeRing(z,q,2))continue;
                for(int i=-15;i<=15;i++) for(int j=-15;j<=15;j++)
                {
                    var m=a+new Vector2(i*.5f,j*.5f);
                    float first=Vector2.Distance(a,m),middle=Vector2.Distance(m,z);
                    if(first>7.16f||middle>8.73f||m.Length()>20.35f||!SafeRing(m,q,1))continue;
                    float score=first+middle+tail+0.13f*tail+0.04f*middle;
                    if(score<best){best=score;mid=m;third=z;}
                }
            }
            if(best==float.MaxValue)throw new InvalidOperationException("当前震源找不到可达的避震路径。");
        }
    }
}
