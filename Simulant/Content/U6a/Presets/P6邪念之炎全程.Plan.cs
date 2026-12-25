using System;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal sealed class P6WrothPlan
    {
        internal static readonly Vector2 C=new Vector2(100,100);
        // Fight 3 starts Wroth at 11:19.482. Orb/spawn timings are relative to the
        // same cast in the public AsuMech scene. The 4-on-2-on-2 and stripe geometry
        // is independently described by BossMod and Tuufless (Mana double dragons).
        internal static readonly double[] Stack={13.284,14.931,16.494,18.052}, Spawn={4.29,6.31,9.50}, Blast={16.60,18.60,21.59};
        internal const double Dive=13.372, LaneVisual=25.179, Lane=26.158, Flames=27.095, PoolDelay=.97, PoolLife=13.87;
        internal const double PracticeDwell=2.3; // drills prolonged occupancy, not the server's DoT tick
        internal readonly int LaneX,SourceEnd,CornerX,CornerZ,StartX,StartZ;
        internal readonly bool Wing;
        internal bool Moogle { get; set; }
        internal readonly Vector2[,] Orb=new Vector2[3,3];
        internal P6WrothPlan(Random random,int lane,int end,int cx,int cz,bool wing)
        {
            LaneX=lane;SourceEnd=end;CornerX=cx;CornerZ=cz;Wing=wing;StartX=lane<0?1:-1;StartZ=-cz;
            for(int w=0;w<3;w++){
                int[] cols={-1,0,1};
                for(int i=2;i>0;i--){int j=random.Next(i+1);int v=cols[i];cols[i]=cols[j];cols[j]=v;}
                int sign=w==0?0:w==1?1:-1;
                for(int j=0;j<3;j++)Orb[w,j]=C+new Vector2(sign*cx*13+cols[j]*6,sign*cz*13+(j-1)*6);
            }
        }
        internal Vector2 White=>C+new Vector2(LaneX*11,SourceEnd*34);
        internal float WhiteHeading=>SourceEnd<0?0:(float)Math.PI;
        internal Vector2 Side=>C+new Vector2(StartX*18,0);
        // 黑龙在画面上方时，横轴沿地图南北，纵轴沿东西。距离从场心算起，按起跑角镜像。
        private Vector2 CornerPoint(float horizontal,float vertical)
            => C+new Vector2(StartX*vertical,StartZ*horizontal);

        internal Vector2 Route(int stage)
        {
            // 前三下斜穿同一安全角。第一批十字在第三下后 0.106 秒结算，两轴都要留在 9 米以外。
            // 第四下折出角落，纵向进 4 米内避开第二批十字，横向仍给回中留路。
            switch(stage){
                case 0:return CornerPoint(10.5f,18.5f);
                case 1:return CornerPoint(14.5f,14.25f);
                case 2:return CornerPoint(17.75f,10.25f);
                case 3:return CornerPoint(14.75f,2.75f);
                default:return C+new Vector2(0,-StartZ*2.1f);
            }
        }
        internal Vector2 Final(int index)
        {
            if (Moogle) return P6邪念之炎Logic.MoogleDestination(index, Wing, StartZ);
            var p=P6邪念之炎Logic.Destination(index,Wing);
            p.Y=100+(Wing?-1.5f:-13f)*StartZ+(index>=6?0.7f:0f);
            return p;
        }
        internal Vector2 Cluster(Vector2 point,int slot)=>point+new Vector2((slot%3-1)*.12f,(slot/3-1)*.12f);
        internal static bool StayedTooLong(double entered,double now)=>entered>=0 && now-entered>=PracticeDwell;
        internal static bool InFire(Vector2 p,Vector2 fire)=>Vector2.DistanceSquared(p,fire)<=36;
    }
}
