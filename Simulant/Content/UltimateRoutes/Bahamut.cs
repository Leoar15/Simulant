using System;
using System.Linq;
using System.Numerics;
using static Simulant.Content.UltimateRoutes.Layout;

namespace Simulant.Content.UltimateRoutes
{
    // UCoB, territory 733. Mechanic checkpoints and move targets are authored here.
    // Timing landmarks: https://github.com/OverlayPlugin/cactbot/blob/main/ui/raidboss/data/04-sb/ultimate/unending_coil_ultimate.txt
    // Rotation choices: https://materiaraiding.com/ultimate/ucob and https://clees.me/guides/ucob/
    // Dimensions/icons: https://github.com/awgil/ffxiv_bossmod/tree/master/BossMod.Ultimate/Stormblood/Ultimate/UCOB
    // Fixed progression for HP pushes. The training clock does not simulate HP, LB, aggro or damage.
    internal static class Bahamut
    {
        // Unlike most raid maps the origin here really is (0,0).
        private static readonly Vector2 C = Vector2.Zero;
        private static Vector2 P(double x, double y) => new Vector2((float)x, (float)y);
        private static Vector2 R(double degrees, double radius) =>
            P(Math.Sin(degrees * Math.PI / 180) * radius, -Math.Cos(degrees * Math.PI / 180) * radius);
        private static readonly int[] Compass = {0,4,6,2,5,3,7,1};
        private static readonly int[] LinkAngle = {300,60,180};
        private static Vector2 Node(int n) => R(LinkAngle[n],10);
        private static Vector2[] Ring(double radius, double start=0) => Slots(i=>R(start+45*Compass[i],radius));
        private static Vector2[] Front(int mt = 0) => Slots(i=>i==mt ? P(0,-8) : P(0,6));
        private static int Twin(Stage s, Vector2 p, bool visible=true, double facing=180) =>
            s.Actor(8159,1482,p,visible,facing);
        private static int Nael(Stage s, Vector2 p, bool visible=true, double facing=180) =>
            s.Actor(8161,2612,p,visible,facing);
        private static int Prime(Stage s, Vector2 p, bool visible=true, double facing=0) =>
            s.Actor(8168,3210,p,visible,facing);
        private static readonly uint[] DragonNames = {2630,2631,2632,6958,6957};

        internal static Stage[] Build(Random rng) => new[] {
            TwinPhase(rng), NaelPhase(rng), Quickmarch(rng), Blackfire(rng), Fellruin(rng),
            Heavensfall(rng), Tenstrike(rng), Octet(rng), Adds(rng), Golden(rng)
        };

        // Test against the actual cone axis of the bait, not only assigned map points.
        private static bool Clear(Vector2[] party, int i, int[] baits, Vector2 origin, double halfAngle)
        {
            var toPlayer=party[i]-origin;
            foreach(var bait in baits)
            {
                if(i==bait) continue;
                var aim=party[bait]-origin;
                if(Vector2.Dot(toPlayer,aim)>=Math.Cos(halfAngle*Math.PI/180)*aim.Length()*toPlayer.Length())return false;
            }
            return true;
        }

        private static void Tornado(Stage s,double at,Vector2[] from,Vector2[] to,int actor=0)
        {
            s.Hit(at-1.1,"旋风 · 落点",0,from,"分散，不要往下一处集合点放风",3,2);
            s.Hit(at,"旋风",9898,source:actor,cast:2);
            var b=s.Hit(at+.25,"旋风 · 躲开",0,to,"离开刚才脚下，别踩回去",1.35,2);
            for(int i=0;i<8;i++)b.Trail(i,1.35,1.25);
        }

        private static void FireTrail(Stage s,double first,int source,int bait,double a,Vector2[] others)
        {
            var start=(Vector2[])others.Clone();
            start[bait]=R(a,19.5);
            s.Hit(first-1.15,"液体地狱 · 起点",0,start,"其余人留在内侧",5,3)
                .Guide(bait,"贴边顺时针引五滩，第一发前就起跑","五滩点名");
            for(int i=0;i<5;i++)
            {
                var next=(Vector2[])others.Clone();
                next[bait]=R(a+(i+1)*20,19.5);
                s.Hit(first+i*1.15,"液体地狱 "+(i+1),9901,next,"顺时针",1.15,3,source:source)
                    .Puddles().Trail(bait,1.15,5.7).Guide(bait,"保持跑动，已放 "+(i+1)+"/5");
            }
        }

        // Keep at most three NPCs alive per chapter and reuse them between waves.
        // A ball follows the chosen exercise lane, allowing a different player to
        // step in front of it on Tenstrike's second wave.
        private static int Ball(Stage s,int lane,double start,double end,Vector2 from)
        {
            int index=s.Actors.Where(x=>x.BaseId==8160).Select(x=>x.Index).Skip(lane).DefaultIfEmpty(-1).First();
            if(index<0)index=s.Actor(8160,2210,C,false);
            Vector2 to=Node(lane);
            double heading=Math.Atan2(to.X-from.X,from.Y-to.Y)*180/Math.PI;
            int n=(int)Math.Ceiling((end-start)*4);
            for(int i=0;i<=n;i++)
                s.Place(start+(end-start)*i/n,index,Vector2.Lerp(from,to,(float)i/n),heading);
            s.Hide(end+.18,index);
            return index;
        }

        private static void Hatch(Stage s,double generate,double resolve,int source,int[] marked,Vector2[] waiting,
            Vector2 from,bool wind=false)
        {
            var spots=(Vector2[])waiting.Clone();
            var telegraph=s.Hit(generate,"魔力炼成 · "+marked.Length+" 球",9902,hint:"黑圈里单人接球",source:source,cast:3);
            for(int i=0;i<marked.Length;i++)
            {
                spots[marked[i]]=Node(i);
                telegraph.Mark(marked[i],118).Guide(marked[i],"接第 "+(i+1)+" 圈"+(wind?"，旋风后再入":""),"第 "+(i+1)+" 圈");
            }
            var soak=s.Hit(resolve,"魔力球 · 入圈",0,spots,"其他人避开黑圈和球路",5,3,marked[0],source);
            for(int i=0;i<marked.Length;i++)
            {
                int slot=marked[i];
                Vector2 node=Node(i);
                int orb=Ball(s,i,generate,resolve,from);
                s.Hit(resolve,"魔力球",9903,lead:0,source:orb);
                soak.Tower(node,2,1).Tell(slot,"独自踩 "+(i+1)+" 号圈")
                    .Check((p,j)=>j==slot?Vector2.Distance(p[j],node)<=2:Vector2.Distance(p[j],node)>8);
            }
        }

        private static Stage TwinPhase(Random rng)
        {
            var s=new Stage(1,"P1 双塔尼亚 · 旋风、火池与三枚拘束器",128);
            Twin(s,Node(0),true,300);
            var west=Slots(i=>i==0?R(300,15):P(-3,0));
            var east=Slots(i=>i==1?R(60,15):P(3,0));
            var south=Slots(i=>i==0?P(0,15):P(0,3));
            s.Start=west;
            s.Hit(6.5,"垂直下落 · 顺劈",9896,west,"MT 单独朝外，其余人背后",target:0)
                .Check((p,i)=>Clear(p,i,new[]{0},Node(0),60));
            Tornado(s,12.6,Ring(9),Ring(6,25));
            int stack=rng.Next(2,8);
            s.Hit(15.8,"火球",9900,All(P(-3,0)),"全队回到身后分摊",target:stack)
                .Mark(stack,117).Stack(stack,4,8);
            s.Hit(23.9,"死刑 · 换坦",9897,west,"MT 吃死刑，ST 接走",target:0,cast:4);
            s.Hit(26,"74% · 拘束器一",0,hint:"西北 1 号圈，向东北 2 号点拉");
            s.Hit(27,"垂直下落 · 顺劈",9896,Slots(i=>i==1?R(300,15):P(-3,0)),
                "ST 接仇恨，扇形朝西北",target:1)
                .Check((p,i)=>Clear(p,i,new[]{1},Node(0),60));
            s.Place(30,0,Node(1),60);
            FireTrail(s,34.5,0,6,170,east);
            int first=rng.Next(4,8);
            int bait=first==6?7:6;
            var parked=(Vector2[])east.Clone();
            parked[bait]=R(270,19.5);
            Hatch(s,43.3,46.6,0,new[]{first},parked,Node(1));
            // The second ranged bait overlaps the ball, keep the marked DPS in the link.
            parked[first]=Node(0);
            FireTrail(s,47.9,0,bait,270,parked);
            s.Hit(58.3,"死刑 · 换坦",9897,east,"ST 吃死刑，MT 接走",target:1,cast:4);
            int wind=rng.Next(4,8);
            var before=Ring(9);
            var after=Ring(6,25);
            // Use an empty clock sector adjacent to the link for the orb target.
            SwapTo(before,wind,6);
            SwapTo(after,wind,6);
            Hatch(s,65.3,70.2,0,new[]{wind},All(P(1,0)),Node(1),true);
            Tornado(s,68.3,before,after);
            s.Hit(74.3,"垂直下落 · 顺劈",9896,Slots(i=>i==0?R(60,14):C),"MT 朝东北",target:0)
                .Check((p,i)=>Clear(p,i,new[]{0},Node(1),60));
            s.Hit(75,"44% · 拘束器二",0,hint:"东北 2 号圈，向南拉");
            s.Place(79,0,Node(2),180);
            FireTrail(s,83.4,0,6,280,south);
            int[] duo=Shuffle(rng,4,5,6,7);
            var formation=(Vector2[])south.Clone();
            int fire=duo[2];
            formation[fire]=R(60,19.5);
            Hatch(s,92.2,95.6,0,duo.Take(2).ToArray(),formation,Node(2));
            formation[duo[0]]=Node(0);
            formation[duo[1]]=Node(1);
            // The bait stays along the outer wall while seven players soak at the boss.
            FireTrail(s,96.9,0,fire,60,formation);
            stack=duo[3];
            var stackSeven=All(P(0,4));
            stackSeven[fire]=R(160,19);
            s.Hit(105,"火球 · 七人分摊",9900,stackSeven,"放火留场外，其余人集合",target:stack)
                .Mark(stack,117).Stack(stack,4,7).Guide(fire,"不要带火进人群","火");
            s.Hit(111.4,"死刑 · 换坦",9897,south,"ST 接仇恨",target:0,cast:4);
            s.Hit(114.4,"垂直下落 · 顺劈",9896,Slots(i=>i==1?P(0,15):P(0,3)),"ST 朝南",target:1)
                .Check((p,i)=>Clear(p,i,new[]{1},Node(2),60));
            var picks=Shuffle(rng,4,5,6,7);
            var order=PairOrder(picks[0],picks[1],6,7);
            Hatch(s,117,122.2,0,picks.Take(2).ToArray(),All(C),Node(2),true);
            Tornado(s,120,Slots(i=>Ring(9)[order[i]]),Slots(i=>Ring(6,12)[order[i]]));
            s.Hit(125.5,"垂直下落 · 顺劈",9896,Slots(i=>i==1?P(0,15):C),"ST 向南",target:1)
                .Check((p,i)=>Clear(p,i,new[]{1},Node(2),60));
            s.Hit(127,"拘束器三",0,hint:"正南 3 号圈，准备天崩击退");
            return s;
        }

        private static void SwapTo<T>(T[] a,int i,int j)
        {
            T tmp=a[i];a[i]=a[j];a[j]=tmp;
        }
        private static int[] PairOrder(int x,int y,int left,int right)
        {
            int[] a=Enumerable.Range(0,8).ToArray();
            SwapTo(a,x,left);
            SwapTo(a,y,Array.IndexOf(a,right));
            return a;
        }


        private static void Claws(Stage s,double at,int actor,int tank)
        {
            for(int j=0;j<5;j++)s.Hit(at+j*.8,"巴哈姆特之爪 "+(j+1),9909,
                target:tank,source:actor,lead:j==0?3:0);
        }

        private static Beat Lightning(Stage s,Random rng,double at,int actor,bool inside=false)
        {
            int[] seats=Shuffle(rng);
            s.Hit(at-6.1,"雷光链 · 点名",9927,source:actor,lead:0)
                .Guide(seats[0],"雷去西北","双雷 1 号").Guide(seats[1],"雷去东北","双雷 2 号");
            var stack=All(P(0,3));
            stack[seats[0]]=P(inside?-4:-9,-3);
            stack[seats[1]]=P(inside?4:9,-3);
            return s.Hit(at,"雷光链 · 双雷",9928,stack,inside?"月环内北侧分雷":"两侧放雷",source:actor,target:seats[0])
                .Spread(5.1,seats[0],seats[1]).Guide(seats[0],"左雷","双雷 1 号").Guide(seats[1],"右雷","双雷 2 号");
        }

        // S = share, I = inside, O = outside, D = random single dive requiring a spread.
        // A following circle/donut is always centered on the new position after a dive.
        private static void Quote(Stage s,Random rng,int actor,double start,string order,Vector2 origin)
        {
            string calls=string.Join(" → ",order.Select(c=>c=='I'?"月环":c=='O'?"钢铁":c=='S'?"分摊":"分散"));
            s.Hit(start-5,"台词 · "+calls,0,lead:0);
            Vector2 center=origin;
            for(int i=0;i<order.Length;i++)
            {
                var at=start+3.05*i;
                switch(order[i])
                {
                    case 'I':
                        s.Hit(at,"月流电圈",9916,All(center),"靠近奈尔脚下",source:actor).Donut(center,6);
                        break;
                    case 'O':
                        var safe=center.Length()<1?P(0,11):center-Unit(center)*11;
                        s.Hit(at,"钢铁战车",9915,All(safe),"远离奈尔",source:actor).Circle(center,9.5);
                        break;
                    case 'S':
                        int share=rng.Next(8);
                        s.Hit(at,"热离子光束",9917,All(C),"中间集合分摊",source:actor,target:share)
                            .Stack(share,4,8);
                        break;
                    case 'D':
                        int pick=rng.Next(8);
                        var places=Ring(5);
                        s.Hit(at,"凶鸟冲",9918,places,"八方分散，观察落点",source:actor,target:pick).Spread(3.1);
                        center=places[pick];
                        s.Place(at+.1,actor,center);
                        break;
                }
            }
        }

        private static void Doom(Stage s,Random rng,double at,int n,int dark,int light,double delay,
            int thunder=-1,bool thunderFirst=false)
        {
            int[] victims=Shuffle(rng);
            var curse=s.Hit(at,"死亡风暴 · "+n+" 人",9929,source:dark,lead:0);
            int[] bolts=Shuffle(rng,victims.Skip(n).ToArray());
            // This drill places each puddle on the outer side of the clockwise route.
            // Cleanse pickups are ordered from shortest to longest remaining timer.
            for(int i=0;i<n;i++)
            {
                int take=victims[i];
                curse.Tell(take,"第 "+(i+1)+" 个净化，约 "+new[]{6,10,16}[i]+" 秒死宣");
                Vector2 drop=R(180+i*60,6);
                Vector2 wait=R(240+i*60,6);
                double impact=at+delay+i*3.65;
                var dodge=All(wait);
                var pickup=Slots(j=>j==take?drop:wait);
                double cleanse=impact+1.5;
                if(thunder>=0 && (thunderFirst?i==0:i==n-1))
                {
                    // Third and fourth Chain Lightnings overlap a cleanse and a
                    // wing respectively. Combine them into one movement target.
                    var p=thunderFirst?dodge:pickup;
                    p[bolts[0]]=R(thunderFirst?300:60,6);
                    p[bolts[1]]=R(120,6);
                    double lightning=thunderFirst?impact:cleanse;
                    s.Hit(lightning-6.1,"雷光链 · 点名",9927,source:thunder,lead:0)
                        .Guide(bolts[0],"先去"+Bearing(p[bolts[0]])+"放雷","双雷 1 号")
                        .Guide(bolts[1],"先去"+Bearing(p[bolts[1]])+"放雷","双雷 2 号");
                    s.Hit(lightning,"雷光链 · 双雷",9928,source:thunder,target:bolts[0],lead:0)
                        .Spread(5.1,bolts[0],bolts[1]);
                }
                s.Hit(impact,"救世之翼 "+(i+1),9930,dodge,"顺时针躲大圈，再踩白点",2.4,3,source:light,cast:3)
                    .Ground(drop).Circle(drop,4);
                s.Hit(cleanse,"死宣解除 "+(i+1),0,pickup,
                    Role(take)+" 取白点，其他人让开",1.5,3)
                    .Tower(drop,1.85,1).Guide(take,"回到白点").Check((p,j)=>j!=take || Vector2.Distance(p[j],drop)<1.85);
            }
        }

        private static void Sector(Stage s,Beat wave,int helper,double angle)
        {
            s.Place(wave.At-2.8,helper,C,angle);
            s.Hit(wave.At,"热离子爆发",9913,source:helper,cast:2.7,lead:0);
            s.Hide(wave.At+.3,helper);
            wave.Cone(C,R(angle,20),24,22.5);
        }

        private static Stage NaelPhase(Random rng)
        {
            var s=new Stage(2,"P2 奈尔 · 台词、冰火雷、死宣与五龙俯冲",213);
            s.Start=Ring(8,22.5);
            Nael(s,C,false);
            int gem=s.Actor(8162,2628,C,false);
            int[] dragons=new int[5];
            int[] spawn=Shuffle(rng).Take(5).OrderBy(i=>i).ToArray();
            for(int i=0;i<5;i++)
            {
                int a=spawn[i]*45;
                dragons[i]=s.Actor((uint)(8163+i),DragonNames[i],R(a,23),false);
                s.Place(30.2,dragons[i],R(a,23),a+180);
            }
            s.Hit(7.5,"天崩地裂",9912,s.Start,"距中心约 8 米，径向击退 11 米",tolerance:1.75,source:gem)
                .Circle(C,5).Knock(C,11);
            int[] meteors=Shuffle(rng);
            s.Hit(13,"陨石流一",9920,Ring(13,22.5),"站进安全扇区，八方分散",source:gem,target:meteors[0])
                .Spread(4,meteors.Take(4).ToArray());
            var pillar=Enumerable.Range(0,8).Select(i=>s.Actor(6358,2618,C,false)).ToArray();
            for(int j=0;j<2;j++)
            {
                double rot=22.5*j;
                var cone=s.Hit(j==0?14.5:18.6,"热离子爆发 "+(j+1),0,
                    Ring(j==0?13:8,22.5-rot),"交错扇形",2.3,3,source:gem);
                for(int k=0;k<8;k++)Sector(s,cone,pillar[k],k*45-rot);
                if(j==0)s.Hit(16.1,"陨石流二",9920,Ring(10,0),"扇形交换后分散",1.6,3,meteors[4],gem)
                    .Spread(4,meteors.Skip(4).ToArray());
            }
            s.Place(19,0,P(0,-8),0);
            s.Hit(19.1,"月华冲",9921,Ring(8),"当前坦克北侧单吃",target:0).Ground(P(0,-8)).Spread(5,0);
            Claws(s,21.2,0,0);
            s.Place(26,0,C,0);
            s.Hit(30.2,"龙神的加护",9922,Front(),"五龙就位，观察方位",cast:3);
            // Ice hits are treatment cues; alternating fire in/out is scored separately.
            int[] ice=Shuffle(rng);
            for(int pass=0;pass<2;pass++)
            for(int j=0;j<8;j++)
            {
                double t=40.2+pass*39+(j<4?j*2.05:15.25+(j-4)*2.05);
                s.Hit(t,"寒冰球",9926,source:dragons[1],target:ice[j],lead:0);
            }
            bool steel=rng.Next(2)==0;
            s.Hit(38.2,steel?"台词 · 月环 → 钢铁":"台词 · 月环 → 分摊",0,lead:0);
            Lightning(s,rng,43.2,dragons[2],true).Donut(C,6);
            s.Hit(43.2,"月流电圈",9916,lead:0);
            QuoteTail(s,46.2,steel);
            int[] fire=Shuffle(rng);
            s.Hit(48.9,"烈火球一",9925,All(P(0,3)),"第一次火线进人群",target:fire[0],source:dragons[0]).Link(-dragons[0]-1,fire[0],5)
                .Stack(fire[0],4,8);
            Doom(s,rng,46.9,2,dragons[3],dragons[4],3);
            Claws(s,57.3,0,0);
            s.Hit(64,"烈火球二",9925,Slots(i=>i==fire[1]?P(0,13):C),"第二次火线出去",target:fire[1],source:dragons[0]).Link(-dragons[0]-1,fire[1],5)
                .Spread(4.1,fire[1]).Guide(fire[1],"火线单吃，第三次火也别进","火线");
            Lightning(s,rng,68,dragons[2]);
            Quote(s,rng,0,71.3,rng.Next(2)==0?"SI":"SO",C);
            Doom(s,rng,75.7,3,dragons[3],dragons[4],2.3,dragons[2]);
            var three=Slots(i=>i==fire[1]?P(0,-8):P(0,3));
            s.Hit(89.8,"烈火球三",9925,three,"第二次单吃者留外，其余人分摊",target:fire[2],source:dragons[0]).Link(-dragons[0]-1,fire[2],5)
                .Stack(fire[2],4,7).Guide(fire[1],"仍有火，别进人群","仍有火");
            Claws(s,93.2,0,0);
            Quote(s,rng,0,104.5,rng.Next(2)==0?"DI":"DO",C);
            s.Place(110,0,C);
            s.Hit(110.8,"烈火球四",9925,All(P(0,3)),"火线先集合，双雷再出去",target:fire[3],source:dragons[0]).Link(-dragons[0]-1,fire[3],5)
                .Stack(fire[3],4,8);
            Doom(s,rng,111.5,3,dragons[3],dragons[4],2.4,dragons[2],true);
            s.Hit(132.4,"凶鸟尖喙",9910,Front(),"单体死刑，ST 接仇恨",target:0,cast:4);
            DiveBombs(s,rng,dragons,spawn,gem);
            Claws(s,159.5,0,1);
            string[] options={"IO","IS","SO","SI","DO","DI"};
            Quote(s,rng,0,176,options[rng.Next(6)],C);
            s.Place(181,0,C);
            Quote(s,rng,0,187,options[rng.Next(6)],C);
            s.Place(192,0,C);
            s.Hit(198.4,"凶鸟尖喙 · 换坦",9910,Front(1),"MT 接回",target:1,cast:4);
            Claws(s,205.3,0,0);
            return s;
        }

        private static void QuoteTail(Stage s,double at,bool steel)
        {
            if(steel)s.Hit(at,"钢铁战车",9915,All(P(0,11)),"向南出钢铁").Circle(C,9.5);
            else s.Hit(at,"热离子光束",9917,All(C),"集合分摊",target:2).Stack(2,4,8);
        }

        private static void DiveBombs(Stage s,Random rng,int[] dragons,int[] spawn,int gem)
        {
            int[] picks=Shuffle(rng,2,3,4,5,6,7);
            bool scatter=rng.Next(2)==0;
            s.Hit(137.6,scatter?"台词 · 陨石流 → 月华冲":"台词 · 月华冲 → 分摊",0,lead:0);
            // Bait the pairs into the gap between the two drakes; offset the solo
            // bait so the width-20 dive is tangent to the middle of the arena.
            double[] angles={22.5*(spawn[0]+spawn[1]),45*spawn[2]+24,22.5*(spawn[3]+spawn[4])+12};
            int[] group={0,0,1,2,2};
            for(int i=0;i<3;i++)
            {
                int slot=picks[i];
                var to=R(angles[i],20);
                s.Hit(137.6+i*4,"绿标 "+(i+1),0,lead:0).Mark(slot,20).Guide(slot,"去"+Bearing(to)+"诱导","本人绿标");
                s.Hit(143.5+i*4,"五龙诱导 "+(i+1)+" · "+(i==1?"单龙":"双龙"),0,
                    Slots(j=>j==slot?to:C),"落点确定后回中",4,3).Guide(slot,"把俯冲引向外圈");
            }
            for(int i=0;i<4;i++)
            {
                var hole=R(angles[i/2]+(i%2==0?-20:20),19.5);
                s.Hit(142.8+i*1.5,"超新星 "+(i+1),9919,lead:0).Ground(hole).Circle(hole,5);
            }
            for(int i=0;i<5;i++)
            {
                var from=R(spawn[i]*45,23);
                var aim=R(angles[group[i]],20);
                double at=148.9+4*group[i];
                s.Place(at-4,dragons[i],from,Math.Atan2(aim.X-from.X,from.Y-aim.Y)*180/Math.PI);
                var dive=s.Hit(at,"低温俯冲 "+(i+1),9931u+(uint)i,source:dragons[i],cast:4,lead:0);
                // Check bait placement at the lock and the safe centre on the return.
                // While a later green marker is moving, exempt only that designated bait.
                int moving=group[i]==0?picks[2]:-1;
                var line=Unit(aim-from);
                dive.Check((p,j)=>j==moving || Math.Abs((p[j].X-from.X)*line.Y-(p[j].Y-from.Y)*line.X)>10);
                s.Hide(at+.35,dragons[i]);
            }
            var spread=Ring(5.9,angles[2]-45*Compass[picks[2]]);
            spread[picks[2]]=R(angles[2],15);
            var diveStack=Slots(i=>i==1?P(0,-5.5):i==picks[2]?R(angles[2],15):C);
            if(scatter)
            {
                s.Hit(152.3,"陨石流",9920,spread,"八方分散",3,2,source:gem).Spread(4);
                s.Hit(155.3,"月华冲",9921,Slots(i=>i==1?P(0,-5.5):C),"ST 单吃",target:1)
                    .Ground(P(0,-5.5)).Spread(5,1);
            }
            else
            {
                s.Hit(152.3,"月华冲",9921,diveStack,"ST 单吃",target:1)
                    .Ground(P(0,-5.5)).Spread(5,1);
                s.Hit(154.5,"热离子光束",9917,All(C),"回中分摊",target:picks[4]).Stack(picks[4],4,8);
            }
        }

        private static void Breath(Stage s,double at,int count=1)
        {
            for(int i=0;i<count;i++)
                s.Hit(at+2*i,"核爆吐息"+(count==1?"":" "+(i+1)),9940,Front(),
                    "MT 独自面北，其余人身后",target:0)
                    .Check((p,j)=>Clear(p,j,new[]{0},C,60));
        }
        private static void Flatten(Stage s,double at) =>
            s.Hit(at,"夷为平地",9941,Front(),"MT 单吃重击",target:0,cast:4);
        private static void Giga(Stage s,double at) =>
            s.Hit(at,"十亿核爆",9942,All(P(0,5)),"集合，准备全屏伤害",cast:6);

        private static Stage Trio(int index,string title,double duration,double at=5)
        {
            var s=new Stage(3,"P3 "+title,duration){Start=Front()};
            Prime(s,C);
            Twin(s,C,false);
            Nael(s,C,false);
            s.Hit(at,title,9953u+(uint)index,hint:"观察场边，辨认方位",cast:4);
            s.Hide(at+2,0);
            return s;
        }

        private static void ReturnPrime(Stage s,double at)
        {
            s.Place(at,0,C,0);
            s.Hide(at,1);
            s.Hide(at,2);
        }

        // Three adjacent spawns at 45 degree intervals. The party runs between
        // the lines on either side and moves in as the twisters appear.
        private static void TrioDive(Stage s,Random rng,double at,int axis,bool heavens)
        {
            int side=rng.Next(2)==0?-45:45;
            int[] angles=heavens ? new[]{axis+side,axis-side,axis} : new[]{axis,axis+side,axis-side};
            for(int actor=0;actor<3;actor++)
            {
                int a=angles[actor];
                s.Place(at-5,actor,R(a,22),a+180);
                if(heavens && actor==2) continue;
                s.Hit(at,actor==0?"百万核爆冲":actor==1?"旋风冲":"月流冲",
                    actor==0?9953u:actor==1?9906u:9923u,source:actor,cast:4,lead:0)
                    .Line(R(a,24),R(a+180,30),actor==0?6:4);
                s.Hide(at+.35,actor);
            }
            var split=Slots(i=>R(axis+(i%2==0?-1:1)*(72+12*(i/2)),17));
            s.Hit(at,"躲俯冲 · 引旋风",0,split,(heavens?"奈尔":"巴哈")+"为北，奇数左、偶数右",5,2.25);
            var wind=s.Hit(at+1.1,"旋风 · 内收",0,Slots(i=>split[i]*.7f),"俯冲后立刻内收",1.1,3);
            for(int i=0;i<8;i++)wind.Trail(i,1.1,1.25);
        }

        private static void Quakes(Stage s,Beat wave,int[] marked)
        {
            foreach(int i in marked)
            {
                wave.Mark(i,40).Guide(i,"到外侧引地火","地火点名");
                s.Hit(wave.At,"大地摇动 · 扇形",9946,lead:0).Ground(C).Aim(C,wave.Spots[i]);
            }
        }

        private static void Wings(Stage s,Beat wind)
        {
            wind.Link(0,-1,4).Link(1,-1,4).Spread(5,0,1);
            for(int i=0;i<2;i++)s.Hit(wind.At,"风暴之翼 · 冲击",9944,lead:0).Ground(wind.Spots[i]);
        }

        private static Stage Quickmarch(Random rng)
        {
            var s=Trio(1,"进军的三重奏",73.1,37.3);
            s.Actors[0].Visible=false;
            s.Start=All(Node(2));
            s.Hit(5.3,"第七灵灾",9937,s.Start,"在南侧拘束器内承受击退",tolerance:1.6)
                .Tower(Node(2),2,8).Knock(C,11);
            for(int i=0;i<3;i++)s.Hit(8.3+i,"灵灾之炎 "+(i+1),9938,lead:0);
            s.Hit(13.3,"灵灾之焰",9939,hint:"坦克极限技时机");
            s.Place(16.3,0,C,0);
            Breath(s,22.3);
            Flatten(s,30.3);
            int a=rng.Next(8)*45;
            TrioDive(s,rng,45.6,a,false);
            var spread=Slots(i=>R(a+(i%2==0?-1:1)*(30+40*(i/2)),10));
            s.Hit(49.6,"百万核爆 · 分散",9948,spread,"两队分开，引开红圈",3,2.75).Spread(5);
            ReturnPrime(s,50.6);
            int solo=rng.Next(4,8);
            int[] share=Enumerable.Range(4,4).Where(i=>i!=solo).ToArray();
            var pattern=Slots(i=>R(a+(i==0||i==2?-90:i==1||i==3?90:i==solo?0:180),
                i<2?5.5:i<4?12:i==solo?10:8));
            var avoid=s.Hit(51.6,"红圈 · 离开原位",0,Slots(i=>spread[i]*.36f),
                "向内躲开红圈，再找分摊和地火位",2,2.5);
            for(int i=0;i<8;i++)
            {
                int helper=s.Actor(6358,3210,spread[i],false);
                s.Hit(51.6,"百万核爆 · 红圈",9949,lead:0,source:helper,cast:3).Ground(spread[i]);
                avoid.Trail(i,2,6);
            }
            var stacks=s.Hit(53.6,"百万核爆 · 三人分摊",9950,pattern,"无圈输出去北，两奶左右散开",3,3,share[0])
                .Stack(share[0],4,3);
            foreach(int i in share)stacks.Mark(i,39).Guide(i,"南侧三人分摊","三人分摊");
            var targets=Shuffle(rng,2,3,4,5,6,7);
            stacks.Link(targets[0],-1,4).Link(targets[1],-1,4);
            int[] cones={solo,2,3};
            var shaker=s.Hit(55.9,"大地摇动",9945,pattern,"避开三个扇形，双坦接线",3)
                .Check((p,i)=>i<2 || Clear(p,i,cones,C,45));
            Quakes(s,shaker,cones);
            var dodge=(Vector2[])pattern.Clone();
            foreach(int i in cones)dodge[i]*=1.6f;
            Wings(s,s.Hit(57.9,"风暴之翼",9943,dodge,"坦克内侧接线，地火向外躲",2));
            var pools=s.Hit(57.9,"离开地火",0,lead:0);
            foreach(int i in cones)pools.Trail(i,2,5);
            Breath(s,62);
            Flatten(s,70);
            return s;
        }

        // The tower action originates at a dedicated invisible Bahamut helper.
        // Preserve the individual eight-second tells instead of resolving one
        // cast at the boss's position for the entire group.
        private static void TowerCast(Stage s,Beat soak,Vector2 position)
        {
            int helper=s.Actor(6358,3210,position,false);
            s.Hit(soak.At,"百万核爆塔",9951,lead:0,source:helper,cast:8);
            soak.Tower(position,3,1);
        }

        private static Stage Blackfire(Random rng)
        {
            var s=Trio(2,"黑炎的三重奏",51.2);
            int a=rng.Next(8)*45;
            s.Place(7,0,R(a+90,22),a+270);
            s.Place(7,1,R(a-90,22),a+90);
            s.Place(7,2,R(a,22),a+180);
            // All eight bait and move as a stack. Bend the route at the wall.
            Vector2[] run={R(a,-7),R(a,-.4),R(a,6.2),R(a,12.8),R(a,19.4),R(a+20,19.4)};
            s.Hit(7.85,"黑炎 · 起跑",0,All(run[0]),"奈尔为北，从场中偏南集合起跑",4,2);
            for(int i=0;i<5;i++)
            {
                int bait=rng.Next(8);
                s.Hit(9+i*1.15,"液体地狱 "+(i+1),9901,All(run[i+1]),"全员一起朝奈尔移动",1.15,2,bait,1)
                    .Puddles().Trail(bait,1.15,6);
            }
            int pick=rng.Next(8);
            s.Hit(12.4,"热离子光束",9917,hint:"跑动中全员分摊",lead:2,target:pick,source:2).Stack(pick,4,8);
            s.Hit(13.4,"百万核爆冲",9953,cast:4,lead:0).Line(R(a+90,24),R(a-90,24),6);
            s.Hide(14,0);
            s.Hide(14,1);
            var tanks=Shuffle(rng,0,1);
            var heal=Shuffle(rng,2,3);
            var damage=Shuffle(rng,4,5,6,7);
            int[] marked={tanks[0],heal[0],damage[0],damage[1]};
            int[] towers={tanks[1],heal[1],damage[2],damage[3]};
            int offset=rng.Next(2)*45;
            int[] dirs={a-90+offset,a-180+offset,a+offset,a+90+offset};
            var share=All(R(a+180,7));
            var tower=(Vector2[])share.Clone();
            var marks=s.Hit(14.1,"百万核爆 · 分组",0,lead:0);
            for(int i=0;i<4;i++)
            {
                marks.Mark(marked[i],39).Guide(marked[i],"去南侧分摊","分摊点名");
                share[towers[i]]=R(dirs[i]+24,13);
                tower[towers[i]]=R(dirs[i],16.5);
                marks.Guide(towers[i],"去"+Bearing(tower[towers[i]])+"踩塔","踩塔组");
                var hole=R(dirs[i]+27,20);
                s.Hit(19.5+i*1.2,"超新星 "+(i+1),9919,lead:0,source:2).Ground(hole).Circle(hole,5);
            }
            var stack=s.Hit(21.4,"百万核爆 · 四人分摊",9950,share,"有圈南集合，无圈在塔边等黑洞",7,3,marked[0])
                .Stack(marked[0],4,4);
            foreach(int i in marked)stack.Guide(i,"到南侧四人分摊","四人分摊");
            var soak=s.Hit(23.4,"百万核爆 · 四塔",0,tower,"黑洞后进塔，一人一塔",2,2.9);
            foreach(int i in towers)TowerCast(s,soak.Tell(i,"进塔"),tower[i]);
            ReturnPrime(s,23.5);
            Giga(s,29.7);
            Breath(s,38.7,3);
            return s;
        }

        private static Stage Fellruin(Random rng)
        {
            var s=Trio(3,"灾厄的三重奏",51.8);
            var where=Shuffle(rng,0,1,2);
            for(int i=0;i<3;i++)s.Place(7.1,i,Node(where[i]),LinkAngle[where[i]]+180);
            Vector2 nael=Node(where[2]);
            int south=LinkAngle[where[2]];
            bool first=rng.Next(2)==0;
            int dive=rng.Next(8);
            // An eight-way spread rotated half a sector leaves the tanks adjacent.
            bool right=Vector2.Dot(Node(where[0])-nael,R(south+90,1))>0;
            int[] lanes={right?7:-7,right?-7:7,-5,5,-3,3,-1,1};
            var spread=Slots(i=>nael+R(south+22.5*lanes[i],4.6));
            s.Hit(9.4,first?"台词 · 月环 → 分散 → 陨石":"台词 · 分散 → 月环 → 陨石",0,
                hint:"奈尔所在的拘束器为南",lead:0);
            Vector2 donut=first?nael:spread[dive];
            var lunar=s.Hit(first?14.4:17.4,"月流电圈",9916,All(nael),"靠近奈尔",source:2)
                .Donut(donut,6);
            var raven=s.Hit(first?17.4:14.4,"凶鸟冲",9918,spread,"相对八方分散，坦克准备接线",source:2,target:dive)
                .Spread(3.1);
            s.Place(first?17.5:14.5,2,spread[dive]);
            var targets=Shuffle(rng,2,3,4,5,6,7);
            (first?raven:lunar).Link(targets[0],-1,4).Link(targets[1],-1,4);
            var links=Slots(i=>i<2?Node(where[i]):nael);
            Wings(s,s.Hit(20.4,"风暴之翼",9943,links,"双坦分别去另外两圈，其余六人回奈尔圈",3,3)
                .Guide(0,"接线去巴哈圈","接线").Guide(1,"接线去双塔圈","接线"));
            s.Hit(21.4,"以太失控",9905,links,"留在拘束器中",1,1.95,source:1,cast:5)
                .Tower(links[0],2,1).Tower(links[1],2,1).Tower(nael,2,6);
            ReturnPrime(s,23.4);
            var meteors=Slots(i=>nael+R(south+22.5*lanes[i],6.3));
            meteors[0]=links[0]; meteors[1]=links[1];
            s.Hit(24.7,"陨石流",9920,meteors,"出圈分散",3,2.5).Spread(4,Shuffle(rng).Take(4).ToArray());
            Giga(s,29.5);
            Breath(s,34.8);
            Flatten(s,43.8);
            Breath(s,48.8);
            return s;
        }

        private static Stage Heavensfall(Random rng)
        {
            var s=Trio(4,"天地的三重奏",61.2);
            int a=rng.Next(8)*45;
            TrioDive(s,rng,13.4,a,true);
            int[] order={-1,1,-3,3,-5,5,-7,7};
            var dirs=order.Select(x=>a+x*22.5+7.5*rng.Next(-1,2)).ToArray();
            var pre=Slots(i=>R(dirs[i],8));
            var towers=Slots(i=>R(dirs[i],19));
            s.Hit(18.9,"天崩地裂 · 咏唱",9911,source:2,cast:3,lead:0);
            var red=s.Hit(19.4,"百万核爆 · 红圈",9949,pre,"奈尔为北，左右两队从北向南数塔",5,2.8)
                .Ground(R(a+90,15));
            foreach(int i in new[]{2,3})red.Circle(R(a+(i==2?-90:90),15),6);
            var push=s.Hit(20.9,"天崩地裂 · 击退",9912,pre,"距中心约 8 米，对准自己的塔",1.5,1.7)
                .Circle(C,5).Knock(C,11);
            var tower=s.Hit(23.4,"百万核爆 · 八塔",0,towers,"微调到塔中，一人一塔",2,2.8);
            for(int i=0;i<8;i++)
            {
                string hint=(i%2==0?"逆":"顺")+"时针第 "+(1+i/2)+" 塔";
                red.Guide(i,hint); push.Guide(i,hint);
                TowerCast(s,tower,towers[i]);
            }
            // Opposite cones sweep 22.5 degrees per pair. Gather behind
            // the first pair then step into the space it has just cleared.
            int rotation=rng.Next(2)==0?1:-1;
            double safe=a-rotation*22.5;
            var axes=dirs.Select(dir=>Vector2.Dot(R(dir,1),R(safe,1))>=0?a:a+180).ToArray();
            var baits=Shuffle(rng);
            var position=Slots(i=>Unit(R(dirs[i],1)+R(axes[i]-rotation*22.5,1))*12.4f);
            s.Hit(26.5,"超新星 · 内收",0,position,"塔外侧留黑洞，向内躲",3,2.6);
            for(int i=0;i<3;i++)
            {
                Vector2 hole=towers[baits[i]];
                s.Hit(26.5+i*1.1,"超新星 "+(i+1),9919,lead:0,source:2)
                    .Ground(hole).Circle(hole,5);
            }
            // Reposition the invisible helpers after the towers have resolved.
            s.Actor(6358,2618,C,false);
            s.Actor(6358,2618,C,false);
            var helpers=s.Actors.Where(x=>x.BaseId==6358).Select(x=>x.Index).ToArray();
            for(int j=0;j<8;j++)
            {
                double shift=j*22.5*rotation;
                var lane=Slots(i=>j==0?R(axes[i]-rotation*22.5,10.5):R(axes[i],10-j*.5));
                var fan=s.Hit(28+j*.71,"热离子爆发 "+(j+1),0,lane,
                    j==0?(rotation>0?"顺":"逆")+"时针，先等第一对扇形":j==1?"进入第一对扇形的空位":"向内收",j==0?2:.71,2.7);
                for(int k=0;k<2;k++)Sector(s,fan,helpers[(2*j+k)%10],a+k*180+shift);
            }
            ReturnPrime(s,34.5);
            int pick=rng.Next(8);
            s.Hit(35.7,"火球",9900,All(C),"柱子消失后中间分摊",3,3,pick,1).Mark(pick,117).Stack(pick,4,8);
            Giga(s,40.7);
            Breath(s,49.7,3);
            return s;
        }

        private static Stage Tenstrike(Random rng)
        {
            var s=Trio(5,"连击的三重奏",56.2);
            s.Place(7.5,1,C,180);
            s.Place(7.5,2,R(0,22));
            int[] seats=Shuffle(rng);
            var first=Slots(i=>C);
            var second=Slots(i=>C);
            for(int i=0;i<3;i++)
            {
                first[seats[i]]=Node(i);
                first[seats[i+3]]=R(LinkAngle[i]+48,16);
                second[seats[i]]=R(LinkAngle[i],20);
                second[seats[i+3]]=Node(i);
            }
            first[seats[6]]=second[seats[6]]=R(90,18);
            first[seats[7]]=second[seats[7]]=R(210,18);
            for(int pass=0;pass<2;pass++)
            {
                var spots=pass==0?first:second;
                int[] meteor=pass==0?new[]{4,5,6,7}:new[]{0,1,2,3};
                var mark=s.Hit(12.3+pass*4,"魔力炼成 "+(pass+1),9902,source:1,cast:3,lead:3);
                var ball=s.Hit(13.3+pass*4,pass==0?"三球 · 首接":"三球 · 截球",0,spots,
                    pass==0?"有标入圈，后备在侧面待命":"首接直退到墙，后备单人进圈",4,2.8,source:1);
                s.Hit(13.3+pass*4,pass==0?"陨石流 · 输出":"陨石流 · 辅助",9920,source:2,
                    target:meteor[0],lead:0).Spread(4,meteor);
                for(int j=0;j<3;j++)
                {
                    int take=seats[j+pass*3];
                    Vector2 center=Node(j);
                    int orb=Ball(s,j,12.3+pass*4,13.3+pass*4,C);
                    s.Hit(13.3+pass*4,"魔力球",9903,lead:0,source:orb);
                    mark.Mark(seats[j],118);
                    ball.Guide(seats[j],pass==0?"接 "+(j+1)+" 圈":"直退到边缘引球",pass==0?"接 "+(j+1)+" 圈":"引球")
                        .Tell(seats[j+3],pass==0?"后备 "+(j+1)+" 圈":"拦截 "+(j+1)+" 圈")
                        .Tower(center,2,1)
                        .Check((p,k)=>k==take?Vector2.Distance(p[k],center)<2:Vector2.Distance(p[k],center)>8);
                }
            }
            ReturnPrime(s,26.2);
            int[] order=Shuffle(rng);
            for(int pass=0;pass<2;pass++)
            {
                var picks=order.Skip(pass*4).Take(4).OrderBy(i=>i).ToArray();
                var spots=All(Node(2));
                for(int i=0;i<4;i++)spots[picks[i]]=R(-108+i*72,14);
                var b=s.Hit(26.2+pass*5,"大地摇动 "+(pass+1),9945,spots,"四人扇形，另一组在南圈等候",5,3)
                    .Check((p,j)=>Clear(p,j,picks,C,45));
                Quakes(s,b,picks);
            }
            Giga(s,39.2);
            Flatten(s,50.2);
            Breath(s,53.2);
            return s;
        }

        private static Stage Octet(Random rng)
        {
            var s=Trio(6,"群龙的八重奏",46);
            int[] players=Shuffle(rng);
            int[] drakes={0,1,4,2,3};
            int north=rng.Next(8);
            int sign=north%2==0?-1:1;
            bool offset=rng.Next(7)==0;
            // Rotate and mirror a viable wall layout. Each drake snapshots the
            // heading of the moving group four seconds before its own dive.
            int[] lanes=offset?new[]{2,3,5,6,1}:
                (rng.Next(2)==0?new[]{2,3,4,5,7}:new[]{1,2,4,6,7});
            int[] spawns=new int[8];
            spawns[0]=north;
            for(int i=0;i<5;i++)spawns[3+drakes[i]]=north+sign*lanes[i];
            int[] pair=Shuffle(rng,Enumerable.Range(1,7).Except(lanes).ToArray());
            spawns[1]=north+sign*(offset?7:pair[0]);
            spawns[2]=north+sign*(offset?4:pair[1]);
            for(int i=0;i<5;i++)s.Actor((uint)(8163+i),DragonNames[i],C,false);
            for(int i=0;i<8;i++)
            {
                int dir=spawns[i]*45;
                s.Place(7.4,i,R(dir,22),dir+180);
            }
            int start=45*(spawns[0]+4+(offset?sign:0));
            string turn=sign<0?"逆时针":"顺时针";
            s.Hit(7,"看八龙",0,All(C),"看巴哈，正点逆时针，斜点顺时针",3,3);
            s.Hit(13,"月流冲 · 标记",0,All(R(start,19)),
                offset?"对面有奈尔，沿"+turn+"多走一格":"巴哈正对面贴墙",5.6,2.8)
                .Mark(players[0],119);
            // After the first dive, run at the wall. The adjustment changes
            // sprint timing, not the position where the party turns inward.
            s.Hit(17.4,"月流冲",9923,All(R(start,19)),"第一冲结束后"+turn+"跑",3,3,
                players[0],2,4);
            s.Hide(17.9,2);
            s.Hit(18.45,"月流冲 · 躲开",0,lead:0).Trail(players[0],1.05,4);
            double[] times={24.4,26.6,28.6,30.6,32.6};
            for(int k=0;k<5;k++)
            {
                int d=drakes[k],actor=d+3;
                double travel=times[k]-4-17.4;
                double turnAtLock=offset?15*travel:17*Math.Min(travel,7)+20*Math.Max(travel-7,0);
                var origin=R(spawns[actor]*45,22);
                var direction=Unit(R(start+sign*turnAtLock,19)-origin);
                s.Place(times[k]-4,actor,origin,Math.Atan2(direction.X,-direction.Y)*180/Math.PI);
                s.Hit(times[k]-4,"绿标 "+(k+2),0,lead:0).Mark(players[k+1],20);
                s.Hit(times[k],"低温俯冲 "+(k+2),9931u+(uint)d,lead:0,source:actor,cast:4)
                    .Line(origin,origin+direction*52,10);
                s.Hide(times[k]+.4,actor);
            }
            double phi=start;
            for(int step=1;step<=13;step++)
            {
                phi+=sign*(offset?15:step<=7?17:20);
                s.Hit(17.4+step,step==13?"红标 · 转向":turn+"贴边跑",0,All(R(phi,19)),
                    step==7&&!offset?"第二冲后开疾跑":step==13?"出现红标，全队转向场中":"保持队形，别超前",1.1,4)
                    .Trail(players[0],1,2);
            }
            s.Hit(30.41,"百万核爆冲 · 红标",0,lead:0).Mark(players[6],41);
            Vector2 prime=R(north*45,22);
            var path=Unit(R(phi,19)-prime);
            s.Place(30.6,0,prime,Math.Atan2(path.X,-path.Y)*180/Math.PI);
            s.Hit(34.6,"百万核爆冲",9953,All(C),"进中避开俯冲，准备坦克极限技",4,3,
                cast:4).Line(prime,prime+path*60,6).Trail(players[6],4.2,6);
            s.Hide(35,0);
            // Tank LB + knockback immunity route: the last line, the four
            // towers and the stack are resolved together. Walk across the towers.
            s.Hit(39.4,"旋风冲 · 蓝标",0,hint:"坦克极限技，全员防击退",lead:2).Mark(players[7],42);
            int a=rng.Next(2)*45;
            var towers=Ring(8,a);
            var bait=(Vector2[])towers.Clone();
            for(int i=0;i<8;i++)
            {
                if(i<4)bait[i]*=.78f;
                else {bait[i]=R(Compass[i]*45,1.8);towers[i]=C;}
            }
            var stack=s.Hit(42.4,"百万核爆 · 分摊与引旋风",9950,bait,"坦奶从内侧穿塔，输出中间分摊",4,3,4)
                .Stack(4,4,4);
            for(int i=4;i<8;i++)stack.Mark(i,39);
            s.Hit(43.5,"旋风冲",9906,source:1,target:players[7],cast:4,lead:0);
            var finish=s.Hit(44.3,"百万核爆 · 四塔",0,towers,"离开旋风落点，在塔内结算",2,2.8);
            for(int i=0;i<8;i++)
            {
                finish.Trail(i,1.9,1.25);
                if(i<4)TowerCast(s,finish,towers[i]);
            }
            s.Hide(44.6,1);
            return s;
        }

        private static Stage Adds(Random rng)
        {
            var s=new Stage(4,"P4 双目标 · 三球、旋风、连续台词与换坦",140);
            Vector2 twin=P(-2,-2),nael=P(2,-2);
            Twin(s,twin,true,315);
            Nael(s,nael,true,45);
            s.Hit(3.6,"龙神的加护",9960,hint:"双目标，各自拉向外侧");
            bool inside=rng.Next(2)==0;
            for(int pass=0;pass<2;pass++)
            {
                int mt=pass,st=1-pass;
                var outward=Slots(i=>i==mt?P(-7,-7):i==st?P(7,-7):P(0,4));
                outward[6]=P(7,6);
                if(pass==0)s.Start=outward;
                double pair=pass==0?13.1:69.3,fire=pass==0?16.2:78.4;
                s.Hit(pair,"垂直下落 · 顺劈",9896,outward,"双塔朝西北，奈尔朝东北",target:mt)
                    .Check((p,i)=>Clear(p,i,new[]{mt},twin,55));
                Claws(s,pair,1,st);
                FireTrail(s,fire,0,6,120,outward);
                int[] marked=Shuffle(rng,4,5,6,7).Take(3).OrderBy(x=>x).ToArray();
                // D1 and D2 hold the two northern links. The unmarked DPS's
                // partner fills their vacancy; the last ranged goes south.
                if(!marked.Contains(4))marked=new[]{6,5,7};
                double generated=fire+9,twister=generated+4.15;
                var before=Ring(9,15);
                var after=Ring(6,35);
                int[] clocks={6,0,1};
                int[] slots=Enumerable.Range(0,8).ToArray();
                for(int i=0;i<3;i++)SwapTo(slots,marked[i],Array.IndexOf(slots,clocks[i]));
                Hatch(s,generated,twister+1.8,0,marked,All(C),twin,true);
                Tornado(s,twister,Slots(i=>before[slots[i]]),Slots(i=>after[slots[i]]));
                double quote=pass==0?37.1:99.1;
                string order=inside?(rng.Next(2)==0?"IOD":"IDS"):(rng.Next(2)==0?"ODS":"OSD");
                Quote(s,rng,1,quote,order,nael);
                inside=!inside;
                Tornado(s,quote+9.2,Ring(8),Ring(5,22.5));
                s.Place(quote+11,1,nael,45);
                double wide=pass==0?57.2:133.5,swap=pass==0?65.3:120.4;
                s.Hit(wide,"百万核爆",9914,All(P(0,3)),"双目标身后集合",source:1,cast:5);
                s.Hit(swap,"死刑 · 双坦互换",9897,outward,"读条结束后交换目标",target:mt,cast:4);
                s.Hit(swap+(pass==0?0:.6),"凶鸟尖喙",9910,target:st,source:1,cast:4,lead:0);
            }
            s.Hit(137.5,"双目标击破",0,hint:"同时击破，进入万亿核爆转场");
            s.Hide(138,0);s.Hide(138,1);
            return s;
        }

        private static void Akh(Stage s,double at,int hits)
        {
            bool both=hits==3||hits==6;
            int tank=hits==5?1:0;
            var spots=Slots(i=>(both?i<2:i==tank)?P(0,-7):P(0,6));
            for(int i=0;i<hits;i++)
                s.Hit(at+i*1.1,"死亡轮回 "+(i+1)+"/"+hits,i==0?9962u:9963u,spots,
                    both?"双坦北侧分摊，其他人身后":Role(tank)+" 北侧单吃，模拟无敌",
                    i==0?5:1.1,3,tank,cast:i==0?4:0).Stack(tank,4,both?2:1);
        }

        private static void Exa(Stage s,Random rng,double start,int cycle,int[] helpers)
        {
            // Three pairs of parallel tracks, six 8 m advances per lane.
            // Pick the lane nearer the centre and step into its wake at the wall.
            int a=rng.Next(4)*90;
            int sign=rng.Next(2)==0?-1:1;
            int[] pair=Shuffle(rng,0,1,2);
            double lateral=sign*(pair[0]==0?4:pair[0]==1?12:-4);
            Vector2 wait=R(a,18.2)+R(a+90,lateral+(lateral>0?-8:8));
            Vector2 enter=R(a,19.3)+R(a+90,lateral);
            if(Math.Abs(lateral)>10)enter=R(a,18.85)+R(a+90,lateral*11/12);
            s.Hit(start,"百京核爆 "+cycle,9967,All(wait),"贴边等第一轮爆炸，别提前进",6,2.5,cast:4);
            var checks=Enumerable.Range(0,8).Select(i=>s.Hit(start+i*1.5,"百京核爆 · 第 "+(i+1)+" 波",0,lead:0)).ToArray();
            for(int wave=0;wave<3;wave++)
            for(int i=0;i<6;i++)
            {
                double at=start+i*1.5+wave*1.5;
                for(int side=0;side<2;side++)
                {
                    double lane=sign*(-20+8*pair[wave]+24*side);
                    var point=R(a,20-i*8)+R(a+90,lane);
                    int helper=helpers[wave*2+side];
                    s.Place(i==0?at-4.05:at-.03,helper,point,a+180);
                    s.Hit(at,"百京核爆 · 第 "+(wave+1)+" 列",i==0?9968u:9969u,
                        lead:0,source:helper,cast:i==0?4:0).Ground(point);
                    if(i==5)s.Hide(at+.2,helper);
                    checks[i+wave].Circle(point,6);
                }
            }
            s.Hit(start+1.5,"进入第一轮落点",0,All(enter),"沿边平移进刚刚炸过的位置",1.5,2.5);
            s.Hit(start+8,"等末轮通过",0,All(enter),"留在第一排身后",3,3);
        }

        private static Stage Golden(Random rng)
        {
            var s=new Stage(5,"P5 黄金巴哈姆特 · 核爆、死亡轮回与狂暴",280);
            Prime(s,C);
            int bird=s.Actor(8169,3204,R(0,14),false);
            s.Start=All(P(0,5));
            s.Hit(16.2,"万亿核爆",9961,hint:"转场演练，等待凤凰复苏");
            s.Hide(17,0);
            s.Place(36,bird,R(0,14));
            s.Hit(41.3,"转生之炎",9970,hint:"复苏，准备极限技",source:bird);
            s.Hide(46,bird);
            s.Place(47.1,0,C,0);
            s.Hit(47.1,"黄金巴哈姆特",9991,hint:"双坦先北，其余人身后");
            s.Hit(61.2,"黄金巴哈姆特 · 开始",0,Slots(i=>i<2?P(0,-7):P(0,6)),"准备全员分摊");
            double[] stack={67.2,122.5,155.8,205.5,256.2};
            for(int i=0;i<stack.Length;i++)
            {
                int pick=rng.Next(8);
                s.Hit(stack[i],"无尽顿悟 "+(i+1),9964,All(P(0,5)),"身后八人分摊",6,3,pick,cast:6)
                    .Stack(pick,4,8);
            }
            Akh(s,73.3,3);Akh(s,105,4);Akh(s,167.9,5);Akh(s,217.6,6);
            double[] exas={85.8,134.6,184.3,235.1};
            var helpers=Enumerable.Range(0,6).Select(i=>s.Actor(6358,3210,C,false)).ToArray();
            for(int i=0;i<4;i++)Exa(s,rng,exas[i],i+1,helpers);
            int[] enrage={0,1,2,3,4,5,6,7};
            for(int i=0;i<8;i++)
            {
                double time=i==0?268.3:270.5+1.3*(i-1);
                s.Hit(time,"狂暴 · 无尽顿悟 "+(i+1),i==0?9965u:9966u,Ring(9),
                    "八方分散，模拟按仇恨依次点名",i==0?10:1.2,3,enrage[i],cast:i==0?10:0).Spread(4);
            }
            return s;
        }
    }
}
