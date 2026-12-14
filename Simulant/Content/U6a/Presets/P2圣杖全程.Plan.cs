using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal sealed class P2SanctityPlan
    {
        internal static readonly Vector2 C=new Vector2(100,100);
        // Stage origin 01:33.586; the 4s native Sanctity cast ends at 01:37.586.
        internal const double Epoch=93.586, GazeCast=16.609,Gaze=17.769, Handoff=26.414;
        internal static readonly double[] Jump={17.591,19.377,21.161,22.942},Charge={17.680,19.244,20.804};
        // Bright Flare is absent from the fight-3 cast table. Offsets from the first dash
        // are from the public P2Thordan scene; radius and three drops per path leg agree with BossMod.
        private static readonly double[,] Appear={{.38,.83,.83},{1.98,2.44,2.44},{3.63,3.63,4.01}};
        private static readonly double[,] Ignite={{2.36,2.68,3.03},{3.97,4.29,4.64},{5.54,5.85,6.21}};
        internal static double Show(int w,int j)=>Charge[0]+Appear[w,j];
        internal static double Flare(int w,int j)=>Charge[0]+Ignite[w,j];
        internal readonly int[] Mark;internal readonly bool[] Away=new bool[8];
        internal readonly int Turn,DarkDeg,BossDeg,EyeDeg;
        internal P2SanctityPlan(int turn,int dark,int boss,int eye,int one,int two)
        {
            Turn=turn;DarkDeg=dark;BossDeg=boss;EyeDeg=eye;Mark=new[]{one,two};
            for(int s=0;s<8;s++)Away[s]=s%2==0;
            if(!Away[one]){Away[one]=true;Away[one^1]=false;}
            if(Away[two]){Away[two]=false;Away[two^1]=true;}
        }
        internal static P2SanctityPlan Draw(Random r,int me,int duty)
        {
            int[] slots=Enumerable.Range(0,8).OrderBy(s=>r.Next()).ToArray();
            if(duty!=0){
                int dest=duty==1?0:duty==2?1:r.Next(2,8),old=Array.IndexOf(slots,me);
                slots[old]=slots[dest];slots[dest]=me;
            }
            int boss=r.Next(8),eye=(boss+r.Next(2,7))%8;
            return new P2SanctityPlan(r.Next(2)==0?-1:1,45+90*r.Next(4),45*boss,45*eye,slots[0],slots[1]);
        }
        internal void UseMoogleGroups()
        {
            // MT 小队负责脚下二刀，ST 小队负责对面一刀。同组双点时，无点组的近战填空。
            for (int slot=0;slot<8;slot++) Away[slot]=slot%2==1;
            if (Mark[0]%2==Mark[1]%2)
            {
                int fill = Mark[0]%2==0 ? 5 : 4;
                Away[fill]=!Away[fill];
            }
            Away[Mark[0]]=true;
            Away[Mark[1]]=false;
        }
        internal bool Late=>(DarkDeg+(Turn>0?0:90))%180==45;
        internal double Dodge=>Charge[0]+(Late?4.33:3.08);
        internal static Vector2 At(double bearing,float radius){
            double a=bearing*Math.PI/180;return C+new Vector2((float)Math.Sin(a),-(float)Math.Cos(a))*radius;
        }
        internal Vector2 Boss=>At(BossDeg,25);internal Vector2 Eye=>At(EyeDeg,40);internal Vector2 Dark=>At(DarkDeg,15);
        internal Vector2 Place(int slot,bool rotated){
            double bearing=DarkDeg+(Away[slot]?180:0)+Turn*(rotated?32:12);
            return At(bearing,19.9f)+(At(bearing+90,1)-C)*((slot%4-1.5f)*.12f);
        }
        internal Vector2 Path(int rider,int index){
            float s=Turn,k=rider==0?1:-1;
            var p=index==0?new Vector2(5*s,0):index==1?new Vector2(0,21):index==2?new Vector2(-19.4f*s,-8):new Vector2(14.8f*s,-14.8f);
            return C+k*p;
        }
        internal Vector2 Orb(int rider,int leg,int index)=>Vector2.Lerp(Path(rider,leg),Path(rider,leg+1),leg==0?index*.5f:(index+1)/3f);
        internal static float Face(Vector2 from,Vector2 to)=>(float)Math.Atan2(to.X-from.X,to.Y-from.Y);
        internal static bool Sees(Vector2 p,float h,Vector2 source)
        {
            var d=source-p;
            return d.LengthSquared()<.0001f||Vector2.Dot(Vector2.Normalize(d),new Vector2((float)Math.Sin(h),(float)Math.Cos(h)))>=.70710678f;
        }
        internal float SafeFace(Vector2 p)
        {
            var a=Vector2.Normalize(Boss-p);var b=Vector2.Normalize(Eye-p);var d=-a-b;
            if(d.LengthSquared()<.00001f)d=new Vector2(-a.Y,a.X);
            return (float)Math.Atan2(d.X,d.Y);
        }
        internal static bool SwitchedSide(Vector2 before,Vector2 after)=>Vector2.Dot(before-C,after-C)<0;
    }
}
