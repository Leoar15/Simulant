using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // All points below are offsets seen from original dragon north, reflected in Y for a south-side warrior.
    internal sealed class WrathTailPlan
    {
        // Existing practice clock: the first Twisting Dive hits at 7.000. Third public clear, 08:10.051.
        internal const double ThunderMark=4.635,MercyCast=12.569,Mercy=13.375,DiveLock=14.20,Dive=20.196,
            Empty=20.419,Thunder=20.685,End=22.40;
        internal static readonly double[] Liquid={13.418,14.577,15.735,16.898,18.057};
        internal static readonly double[] Fire={17.297,18.814,20.329,21.844};
        internal const double EruptionDelay=3.96;
        internal readonly int Side,Green,Pyre,LiquidTask,ThunderA,ThunderB;
        internal WrathTailPlan(Random rng)
        {
            Side=rng.Next(2)==0?1:-1;Green=rng.Next(3,8);
            int[] marked={0,1,2,Green};
            Pyre=marked[rng.Next(4)]; var plain=Enumerable.Range(3,5).Where(i=>i!=Green).ToArray();
            LiquidTask=plain[rng.Next(4)];var available=Enumerable.Range(0,8).Where(i=>i!=Pyre && i!=LiquidTask).OrderBy(_=>rng.Next()).ToArray();
            ThunderA=available[0];ThunderB=available[1];
        }
        // Deterministic case constructor for offline replay of every supported assignment.
        internal WrathTailPlan(int side,int green,int pyre,int liquid,int thunderA,int thunderB)
        {Side=side;Green=green;Pyre=pyre;LiquidTask=liquid;ThunderA=thunderA;ThunderB=thunderB;}
        // 先抽出所有点名，再按 T、DPS、奶妈排列白龙右侧五人。点名跟随玩家移动。
        internal WrathTailPlan MoogleOrder(int[] players)
        {
            var before=(int[])players.Clone();
            int Priority(int slot)=>slot<2 ? slot : slot>=4 ? slot-2 : slot+4;
            var right=players.Skip(3).OrderBy(Priority).ToArray();
            Array.Copy(right,0,players,3,right.Length);
            int Remap(int task)=>Array.IndexOf(players,before[task]);
            // 面朝战士身后场外，一组左、二组右。同组点名按队列顺序补位。
            int ThunderRank(int slot)=>(slot%2)*8+slot;
            bool firstOnLeft=ThunderRank(before[ThunderA])<ThunderRank(before[ThunderB]);
            bool swap=firstOnLeft!=(Side==1);
            return new WrathTailPlan(Side,Remap(Green),Remap(Pyre),Remap(LiquidTask),
                Remap(swap?ThunderB:ThunderA),Remap(swap?ThunderA:ThunderB));
        }
        internal static Vector2 Pt(float x,float y)=>new Vector2(x,y);
        internal Vector2 DragonLocal(Vector2 warriorFrame)=>Pt(warriorFrame.X,warriorFrame.Y*Side);
        internal static Vector2 Polar(float deg,float r)=>Pt((float)Math.Sin(deg*Math.PI/180)*r,-(float)Math.Cos(deg*Math.PI/180)*r);
        private int EastRank(int task)=>Enumerable.Range(3,5).Where(i=>i!=Green).ToList().IndexOf(task);
        internal Vector2 Protean(int t)
        {
            if(t==Green)return Pt(0,19);
            float angle=t<3?new[]{253,218,310}[t]:new[]{48,76,104,132}[EastRank(t)];
            return DragonLocal(Polar(angle,t<3?15:14.2f));
        }
        internal bool IsThunder(int t)=>t==ThunderA||t==ThunderB;
        internal Vector2 Final(int t)=>t==ThunderA?Pt(-3.7f,-13.1f):t==ThunderB?Pt(3.7f,-13.1f):
            t==Pyre?Pt(-2.5f,-8):t==LiquidTask?Pt(3,-8):Pt(0,-7);
        internal struct Step
        {
            internal double At;
            internal Vector2 Point;
            internal Step(double time,float x,float y){At=time;Point=Pt(x,y);}
            internal Step(double time,Vector2 pos){At=time;Point=pos;}
        }
        internal Step[] Route(int t)
        {
            if(t==Pyre){
                int row=t==Green?3:t;
                if(row==3)return new[]{new Step(14.25,-17,13),new Step(15.2,-16,4),new Step(17.5,Final(t))};
                if(Side==1 && row==0)return new[]{new Step(13.42,-17,3),new Step(14.9,-16,-8),new Step(17.9,Final(t))};
                if((Side==1 && row==1)||(Side==-1 && row==2))return new[]{new Step(13.42,-17,8),new Step(14.9,-16,-4),new Step(17.9,Final(t))};
                if(Side==1)return new[]{new Step(13.42,-17,-2),new Step(14.9,-10,4),new Step(17.5,Final(t))};
                if(row==0)return new[]{new Step(13.42,-17,13),new Step(15.9,-10,4),new Step(17.5,Final(t))};
                return new[]{new Step(13.42,-17,-2),new Step(14.9,-10,4),new Step(17.15,Final(t))};
            }
            if(t==LiquidTask){
                int lane=Side==1?EastRank(t):3-EastRank(t);
                switch(lane){
                    case 0:return new[]{new Step(13.46,20,3),new Step(15.70,12,10),new Step(16.91,8.8f,-3),new Step(18.11,Final(t))};
                    case 1:return new[]{new Step(13.46,20,3),new Step(14.90,12,10),new Step(16.91,8.8f,-7),new Step(18.11,Final(t))};
                    case 2:return new[]{new Step(13.46,20,3),new Step(14.55,18,-10),new Step(16.48,8.8f,-11),new Step(18.11,Final(t))};
                    default:return new[]{new Step(13.46,18,-3),new Step(14.90,18,-10),new Step(16.91,8.8f,-11),new Step(18.11,Final(t))};
                }
            }
            return new[]{new Step(t==Green?14.25:13.45,0,0),new Step(17.08,Final(t))};
        }
        internal static bool InCircle(Vector2 p,Vector2 at,float r)=>Vector2.DistanceSquared(p,at)<=r*r;
        internal static bool InCone(Vector2 p,Vector2 source,Vector2 aim){
            var to=p-source; var axis=aim-source;
            if(to.LengthSquared()<.0001f || axis.LengthSquared()<.0001f)return true;
            return to.LengthSquared()<=2500 && Vector2.Dot(Vector2.Normalize(to),Vector2.Normalize(axis))>=.99144486f;
        }
        internal static bool InDive(Vector2 p,Vector2 source,Vector2 aim){
            var dir=aim-source;if(dir.LengthSquared()<.0001f)return false;
            dir=Vector2.Normalize(dir);var rel=p-source;float along=Vector2.Dot(rel,dir);
            return along>=0&&along<=48&&Math.Abs(rel.X*dir.Y-rel.Y*dir.X)<=10;
        }
    }
}
