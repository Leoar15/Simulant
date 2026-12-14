using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal sealed class P2MeteorPlan
    {
        // Timings relative to 02:00.000 in the reference pull. Geometry uses the Mana north/south strat.
        internal const double FireHit=9.134, IceHit=9.312, FirstHit=13.540, Knock=23.923, SecondHit=26.863;
        internal static readonly double[] Drops={14.964,16.389,17.813,19.241,20.668,22.095,23.521};
        internal static readonly Vector2 Center=new Vector2(100,100);
        internal static readonly string[] Roles={"MT","ST","H1","H2","D1","D2","D3","D4"};
        internal static readonly string[] Cardinals={"北","东","南","西"};
        internal static readonly int[] Supports={0,3,1,2}, Dps={6,5,7,4};
        private static readonly int[] MoogleDps={4,7,5,6};
        private readonly bool _moogle;
        internal readonly int[] Sector=new int[8], Lane=new int[8];
        internal readonly bool[] Marked=new bool[8], Inner=new bool[8];
        internal readonly bool SupportMeteors;
        internal readonly int ExtraMask;
        internal bool MeteorRole(int slot) => (slot<4)==SupportMeteors;
        internal int Duty(int s) => Marked[s]?1:MeteorRole(s)?2:Inner[s]?3:4;
        internal static Vector2 At(double degrees, float radius)
        {
            double a=degrees*Math.PI/180;
            return Center+new Vector2((float)Math.Sin(a),-(float)Math.Cos(a))*radius;
        }
        internal static int BaseSector(int slot) => Array.IndexOf(slot<4?Supports:Dps,slot);
        internal int StartSector(int slot) => _moogle && slot>=4 ? Array.IndexOf(MoogleDps,slot) : BaseSector(slot);
        internal bool CardinalTower(int s)
            => _moogle ? Marked[s] || (s>=4 && !Marked[SupportsForSector(Sector[s])]) : MeteorRole(s);
        private int SupportsForSector(int q) => Array.IndexOf(Sector,q,0,4);
        internal static int Bits(int n) => (n&1)+((n>>1)&1)+((n>>2)&1)+((n>>3)&1);
        internal P2MeteorPlan(Random random,int self,int duty) : this(random,self,duty,false) { }
        internal P2MeteorPlan(Random random,int self,int duty,bool moogle)
        {
            _moogle=moogle;
            SupportMeteors=duty==0 ? random.Next(2)==0 : duty<=2 ? self<4 : self>=4;
            if (moogle)
            {
                ExtraMask = ArrangeMoogle(random,self,duty);
                return;
            }
            int[] prim=(int[])(SupportMeteors?Supports:Dps).Clone(), other=SupportMeteors?Dps:Supports;
            var choices=Enumerable.Range(1,15).Where(v=>Bits(v)==2 && (duty!=1 && duty!=2 || ((v&(1<<BaseSector(self)))!=0)==(duty==1))).ToArray();
            int mark=choices[random.Next(choices.Length)];
            for(int q=0;q<4;q++) Marked[prim[q]]=(mark&(1<<q))!=0;
            // West -> north and east -> south when both side candidates have prey; otherwise keep a marked cardinal.
            foreach(int ns in new[]{0,2})
                if(!Marked[prim[ns]])
                {
                    int want=ns==0?3:1, from=Marked[prim[want]]?want:(want+2)%4;
                    int tmp=prim[ns]; prim[ns]=prim[from]; prim[from]=tmp;
                }
            var masks=Enumerable.Range(1,14).Where(v=>(Bits(v)==1||Bits(v)==2) &&
                (duty!=3 && duty!=4 || ((v&(1<<BaseSector(self)))!=0)==(duty==4))).ToArray();
            ExtraMask=masks[random.Next(masks.Length)];
            for(int q=0;q<4;q++)
            {
                Sector[prim[q]]=Sector[other[q]]=q;
                bool extra=(ExtraMask&(1<<q))!=0;
                // Practice subset: north/south both have the central tower. No cursed 120-degree runs.
                int main=q%2==0?0:random.Next(-1,2);
                int second=0;
                if(extra)
                {
                    var rem=new[]{-1,0,1}.Where(i=>i!=main).ToArray();
                    second=rem[random.Next(rem.Length)];
                    if(q%2==1 && (second==0 || main==1 && second==-1)) {int tmp=main;main=second;second=tmp;}
                }
                Lane[prim[q]]=main; Lane[other[q]]=second; Inner[other[q]]=!extra;
            }
        }
        // 莫古力 2.5 运整组换位。AC 或 BD 已对穿时保留原组，其余把侧组与对面的空缺正点整组交换。
        private int ArrangeMoogle(Random random,int self,int duty)
        {
            int original=StartSector(self);
            var choices=Enumerable.Range(1,15).Where(mask=>
            {
                if(Bits(mask)!=2) return false;
                bool inMarkedPair=(mask&(1<<original))!=0;
                if(duty==1 || duty==2) return inMarkedPair==(duty==1);
                // 输出要练内塔时，必须与坦奶陨石同组，让出第一座外塔。
                return duty!=3 || self<4 || inMarkedPair;
            }).ToArray();
            int prey=choices[random.Next(choices.Length)];
            int[] source={0,1,2,3};
            if(prey!=5 && prey!=10)
            {
                int flank=(prey&2)!=0 ? 1 : 3;
                int missing=(prey&1)!=0 ? 2 : 0;
                source[missing]=flank;
                source[flank]=missing;
            }
            for(int q=0;q<4;q++)
            {
                int from=source[q];
                int support=Supports[from],dps=MoogleDps[from];
                Sector[support]=Sector[dps]=q;
                Marked[SupportMeteors?support:dps]=(prey&(1<<from))!=0;
            }
            var masks=Enumerable.Range(1,14).Where(mask=>
            {
                if(Bits(mask)!=1 && Bits(mask)!=2) return false;
                bool inner=!CardinalTower(self) && (mask&(1<<Sector[self]))==0;
                return duty!=3 && duty!=4 || inner==(duty==3);
            }).ToArray();
            int extra=masks[random.Next(masks.Length)];
            for(int q=0;q<4;q++)
            {
                int support=Supports[source[q]],dps=MoogleDps[source[q]];
                int primary=Marked[support]?support:dps, other=primary==support?dps:support;
                bool two=(extra&(1<<q))!=0;
                Inner[other]=!two;
                // 每个梯形的外塔从三处抽一至两座。优先中、左、右，红标也可能只有偏侧塔。
                var lanes=new[]{0,-1,1}.OrderBy(l=>random.Next()).Take(two?2:1)
                    .OrderBy(l=>l==0 ? 0 : l<0 ? 1 : 2).ToArray();
                Lane[primary]=lanes[0];
                if(two) Lane[other]=lanes[1];
            }
            return extra;
        }
        internal Vector2 Base(int s) => At(90*StartSector(s),10);
        internal Vector2 Ice(int s) => At(90*Sector[s],10);
        internal static Vector2 Fire(int q) => At(q*90+45,11.5f);
        internal Vector2 Tower1(int s) => At(90*Sector[s]+(Inner[s]?45:Lane[s]*30),Inner[s]?6:18);
        internal Vector2 Soak1(int s)
        {
            if(Inner[s]) return At(90*Sector[s]+45,4.15f);
            if(_moogle && Marked[s] && Lane[s]!=0)
                return At(90*Sector[s]+24*Lane[s],18.8f);
            return Tower1(s);
        }
        internal double LastAngle(int s) => 90*Sector[s]+(Marked[s]?180:CardinalTower(s)?0:45);
        internal Vector2 Tower2(int s) => At(LastAngle(s),18);
        internal Vector2 BeforeKnock(int s) => Inner[s]?At(LastAngle(s),2):
            Marked[s]?At(LastAngle(s)-7,18.2f):At(LastAngle(s),19.4f);
        internal int MeteorArc(int slot)
        {
            int partner=Array.FindIndex(Marked,other=>other);
            if(partner==slot) partner=Array.FindLastIndex(Marked,other=>other);
            return 180+30*(Lane[partner]-Lane[slot]);
        }
        internal double DropLead(int slot) => _moogle && Lane[slot]<0 ? .35 : .02;
        private double DropAngle(int s,int n)
        {
            if(!_moogle || Lane[s]==0) return Sector[s]*90+18+17.5*n;
            // 左塔到对面正点较远，贴场边持续跑。右塔收短步长，给对面首颗保留间隔。
            return Sector[s]*90+24*Lane[s]+(n+1)*(Lane[s]<0 ? 21.2 : 17.25);
        }
        internal Vector2 Drop(int s,int n) => At(DropAngle(s,n),_moogle && Lane[s]!=0 ? 19.4f : 19f);
        internal Vector2[] FinishRoute(int s)
        {
            if(!_moogle) return null;
            double from=DropAngle(s,6),delta=LastAngle(s)-7-from;
            return new[]{At(from+delta/3,19.5f),At(from+2*delta/3,19.5f)};
        }
        internal Vector2[] FirstRoute(int s)
        {
            int angle=90*Sector[s];
            if(Inner[s]) return new[]{At(angle,3)};
            return Lane[s]==0?new Vector2[0]:new[]{At(angle,18.8f),At(angle+Lane[s]*15,19.1f)};
        }
        internal Vector2[] OuterRoute(int s)
        {
            double a=Sector[s]*90+30*Lane[s], delta=LastAngle(s)-a;
            int pieces=Math.Max(1,(int)Math.Ceiling(Math.Abs(delta)/18));
            return Enumerable.Range(0,pieces).Select(i=>At(a+i*delta/pieces,19.6f)).ToArray();
        }
        internal static bool Linked(Vector2 a, Vector2 b) => Vector2.DistanceSquared(a,b)<=25;
        internal static bool InPool(Vector2 p,Vector2 center) => Vector2.DistanceSquared(p,center)<=49;
    }
}
