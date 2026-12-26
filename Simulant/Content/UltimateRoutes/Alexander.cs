using System;
using System.Linq;
using System.Numerics;
using static Simulant.Content.UltimateRoutes.Layout;

namespace Simulant.Content.UltimateRoutes
{
    // Event times and action IDs checked against
    // https://github.com/OverlayPlugin/cactbot/blob/main/ui/raidboss/data/05-shb/ultimate/the_epic_of_alexander.txt
    // Geometry cross-check: https://github.com/awgil/ffxiv_bossmod/tree/master/BossMod.Ultimate/Shadowbringers/Ultimate/TEA
    // Assignments informed by https://ffxiv.tuufless.com/elemental/tea/ . These are
    // movement drills. HP, dispels, damage thresholds, invulns and LB are reminders.
    internal static class Alexander
    {
        internal static Stage[] Build(Random rng) => new[]
        {
            Liquid(rng),
            new Stage(1, "P1.5 限界突破 · 一运麻将", 30.65) { Legacy = 15 },
            Justice(rng),
            Inception(rng),
            new Stage(3, "P3.2 次元断绝阵列 · 虫洞", 46.1) { Legacy = 32 },
            Judgment(),
            Perfect(rng)
        };

        private static float Dist(Vector2 a, Vector2 b) => Vector2.Distance(a,b);

        // A cone bait must be the closest player. Other players must stay out of
        // the actual bait direction, even if the bait is off their assigned marker.
        private static void Bait(Beat beat, Vector2 origin, int slot, double degrees, double range = 50)
        {
            double cos = Math.Cos(degrees * Math.PI / 360);
            beat.Check((p,i) => i == slot
                ? p.All(x => Dist(x,origin) >= Dist(p[slot],origin))
                : Dist(p[i],origin) > range ||
                  Vector2.Dot(Unit(p[slot]-origin),Unit(p[i]-origin)) < cos);
        }

        private static Stage Liquid(Random rng)
        {
            var s = new Stage(1,"P1 活水 · 人偶、手掌与八方水",143);
            int boss = s.Actor(11335,9211,C,facing:0);
            int hand = s.Actor(11336,9212,C,false);
            // Use the north spout as local north for the opening.
            var spouts = new[] { R(0,18), R(240,18), R(120,18) };
            var whirl = spouts.Select(x => s.Actor(11337,9213,x,false)).ToArray();
            var dolls = new[] { P(13,-10),P(-13,-10),P(-11,1.5),P(11,1.5) };
            var adds = dolls.Select(x => s.Actor(11338,9214,x,false)).ToArray();
            s.Start = Slots(i => i == 0 ? P(0,-5) : P(0,5));
            s.Hit(11.4,"流体摆动",18864,s.Start,"MT 面北独吃扇形，其他人背后集合",target:0)
                .Check((p,i) => i==0 || p[i].Y >= C.Y || Math.Abs(p[i].X-C.X)>C.Y-p[i].Y || Dist(p[i],C)>11.5);
            s.Hit(19.5,"倾泻",18470,hint:"全屏伤害，正北水柱定北",cast:4);
            for (int i=0;i<3;i++) s.Place(20,whirl[i],spouts[i]);
            bool together = rng.Next(2)==0;
            s.Place(21,hand,together ? P(0,10) : C);
            for (int i=0;i<4;i++) s.Place(25,adds[i],dolls[i]);
            var pickup = Slots(i => i<2 ? P(0,i==0 ? -6 : 10) : i<4 ? P(i==2 ? -5 : 5,7) : dolls[i-4]);
            s.Hit(27,"人偶认领",0,pickup,"D1 东北、D2 西北、D3 西南、D4 东南，各压到 25% 以下再喂")
                .Guide(1,together ? "先拉开手，引导合体" : "先合手，引导分离",together ? "合体" : "分离");
            var bait = new[] { P(0,-13),P(4,-8),P(-11,15),P(11,15),dolls[0],dolls[1],dolls[2],dolls[3] };
            if (!together) bait[1]=P(-8.2,12.3);
            bait[0]=P(.2,-13);
            var sign = together ? 1 : -1;
            var before = bait.ToArray();
            before[0] = P(sign*3,-17.8);
            before[2] = P(-15,11);
            before[3] = P(15,11);
            s.Hit(33.7,"水柱引导",0,before,"MT 正北，H1 西南、H2 东南，看到扇形横移");
            var delta = together ? P(0,-3) : P(-8.2,10);
            s.Place(34,hand,delta,together ? 0 : 180);
            s.Hit(35.8,together ? "祈祷之手" : "离别之手",together ? 18475u : 18476u,
                hint:together ? "摊掌合体，MT 接手" : "握拳分离，ST 拉南",source:hand);
            var wave = s.Hit(36.7,"水柱扇形 · 可见",18869,bait,"三人横移躲明扇，贴回水柱等待暗扇",source:whirl[0],cast:3);
            int[] baits = {0,2,3};
            SpoutCones(s,wave,whirl,spouts,baits.Select(i=>before[i]).ToArray());
            s.Hit(37.7,"流体摆动",18864,hint:"双扇形死刑，坦克开减伤",target:0);
            s.Hit(37.7,"流体强击",18871,lead:0,source:hand,target:together ? 0 : 1);
            var invis = s.Hit(38.7,"水柱扇形 · 不可见",18870,bait,"保持最近，别扫到人偶",target:0,source:whirl[0]);
            SpoutBaits(s,invis,whirl,spouts,baits);
            Exhaust(s,39.7,bait,dolls,adds,0);
            var balls = new int[2];
            for (int i=0;i<2;i++) balls[i]=s.Actor(11339,9215,spouts[i+1],false);
            Orbs(s,41.6,whirl,spouts,balls);
            // Keep the last dolls clear of the north feed lane through exhaust #2.
            var feed = new[] { P(-4,-6),P(4,-6),P(-1,3),P(1,3),dolls[0],dolls[1],dolls[2],dolls[3] };
            int[] order = {4,5,6,7};
            if (rng.Next(2)==0) Array.Reverse(order,0,2);
            if (rng.Next(2)==0) Array.Reverse(order,2,2);
            double[] times = {45,48,52.6,54.9};
            for (int i=0;i<4;i++)
            {
                int d=order[i];
                feed[d] = P(d==4 || d==7 ? 2 : -2,1);
                s.Place(times[i]-.3,adds[d-4],feed[d]);
                s.Hit(times[i],"喂人偶 " + (i+1),18464,feed,Role(d)+" 带人偶进本体，其余留在外侧",
                    source:adds[d-4]).Guide(d,"确认血量低于 25% 后靠近");
                s.Hide(times[i]+.25,adds[d-4]);
                if (i==1) Exhaust(s,50.3,feed,dolls,adds,2);
            }
            var split = Slots(i => i<2 ? P(i==0 ? -5 : 5,-5) : P(0,5));
            s.Place(53,boss,C,315);
            s.Place(53,hand,C,45);
            s.Hit(56.7,"流体摆动",18864,split,"双坦各拉一边，背对人群",target:0).Spread(6,0,1);
            s.Hit(56.7,"流体强击",18871,lead:0,source:hand,target:1);
            s.Place(62,boss,C,0);
            s.Place(62,hand,C,0);
            Protean(s,69.8);
            Splash(s,81.1);
            s.Hit(86.6,"排水 · 接线",18471,split,"坦克各截一根水线，远离队伍",source:whirl[1],target:0)
                .Link(-whirl[1]-1,0,3).Link(-whirl[2]-1,1,3).Spread(6,0,1);
            s.Hit(86.6,"排水",18471,source:whirl[2],target:1,lead:0);
            s.Hit(91.7,"倾泻",18470,hint:"第二轮水柱，准备驱散",cast:4);
            var throttle = s.Hit(95.9,"窒息",18472,hint:"六人窒息，H1 从队列头、H2 从队列尾驱散",source:whirl[0]);
            int[] affected = Shuffle(rng).Take(6).OrderBy(x => x).ToArray();
            foreach (int i in affected) throttle.Tell(i,"被窒息");
            for (int i=0;i<2;i++) throttle.Tell(i+2,"依次驱散 " + string.Join("、",
                (i==0 ? affected.AsEnumerable() : affected.Reverse()).Take(3).Select(Role)));
            Protean(s,107);
            var late = new[] { P(0,-13),P(5,-7),P(-6,1),P(6,1),P(-8,5),P(8,5),P(-10,14),P(10,14) };
            var safe=new[] {P(-9.5,-7),P(11,-4.5),P(-1,1.5),P(3.5,3),P(-3.5,8.5),P(8.5,8.5),P(-3.5,6),P(5.5,5)};
            var again=s.Hit(113,"水柱二次引导",18869,safe,"MT 北，D3 西南、D4 东南，躲明扇",source:whirl[0],cast:3);
            SpoutCones(s,again,whirl,spouts,new[]{P(-5,-7),R(250,12),R(110,12)});
            var last = s.Hit(115.1,"水柱暗扇",18870,late,"远程接水柱暗扇",source:whirl[0],target:0);
            SpoutBaits(s,last,whirl,spouts,new[]{0,6,7});
            Orbs(s,119.1,whirl,spouts,balls);
            s.Place(120,hand,together ? P(0,10) : C,together ? 180 : 0);
            s.Hit(124.2,together ? "离别之手" : "祈祷之手",together ? 18476u : 18475u,
                Slots(i => i==0 ? P(0,-6) : i==1 ? P(0,together ? 14 : -6) : P(6,2)),
                together ? "双坦拉开本体与手" : "将手和本体重叠",source:hand);
            Splash(s,127.4);
            s.Hit(134.1,"流体摆动",18864,split,"最后扇形，坦克朝外",target:0);
            s.Hit(142.1,"倾泻 · 狂暴线",18867,hint:"压平血量击破，下一段一运麻将",cast:4);
            foreach (double at in new[] {42.8,70,89.1,109,129.3})
                s.Hit(at,"苦痛之手",18477,hint:"本体和手血差控制在 5% 内",source:hand,cast:3);
            return s;
        }

        private static void SpoutCones(Stage s,Beat main,int[] whirl,Vector2[] spouts,Vector2[] aims)
        {
            for(int i=0;i<3;i++)
            {
                main.Cone(spouts[i],aims[i],40,30);
                var caster=i==0 ? main : s.Hit(main.At,"水柱扇形",18869,source:whirl[i],cast:3,lead:0);
                caster.Aim(spouts[i],aims[i]);
            }
        }

        private static void SpoutBaits(Stage s,Beat main,int[] whirl,Vector2[] spouts,int[] baits)
        {
            for(int i=0;i<3;i++)
            {
                Bait(main,spouts[i],baits[i],30);
                if(i!=0) s.Hit(main.At,"水柱暗扇",18870,source:whirl[i],target:baits[i],lead:0);
            }
        }

        private static void Exhaust(Stage s,double at,Vector2[] pos,Vector2[] dolls,int[] adds,int start)
        {
            var b=s.Hit(at,"人偶排气",18462,pos,"各吃自己的排气，其他人远离",source:adds[start]);
            for (int j=start;j<4;j++)
            {
                int n=j;
                if(n!=start) s.Hit(at,"人偶排气",18462,source:adds[n],lead:0);
                b.Check((p,i) => i==n+4 || Dist(p[i],dolls[n])>9);
            }
        }

        private static void Orbs(Stage s,double at,int[] whirl,Vector2[] spouts,int[] balls)
        {
            for (int i=0;i<2;i++)
            {
                var pos = spouts[i+1];
                s.Place(at,balls[i],pos);
                s.Place(at+2,balls[i],pos+new Vector2(0,-5));
                s.Place(at+4,balls[i],pos+new Vector2(0,-10));
                s.Hide(at+6,balls[i]);
            }
            s.Hit(at,"加压",18473,hint:"水球沿外圈穿过，避免接触",source:whirl[1]);
            for (int index=1;index<=2;index++)
            {
                var b=s.Hit(at+index*2,"水球避让",0,lead:0);
                for (int i=1;i<=2;i++) b.Circle(spouts[i]+new Vector2(0,-5*index),2.4);
            }
        }

        private static void Splash(Stage s,double at)
        {
            for (int i=0;i<6;i++) s.Hit(at+1.1*i,"溅开 "+(i+1)+"/6",18866,
                hint:i==0 ? "连续全屏伤害" : "",lead:i==0 ? 3 : .8);
        }

        private static void Protean(Stage s,double at)
        {
            // Four near baits alternate with four Sluice targets. Leave the
            // north shadow wave empty, and vacate the first puddles before hit two.
            int[] angles = {315,45,290,70,225,135,250,110};
            var initial = Slots(i => R(i<4 ? 0 : 180,6));
            var near = Slots(i => R(angles[i],i<2 || i==4 || i==5 ? 5 : 12));
            var far = Slots(i => R(angles[i],i<2 || i==4 || i==5 ? 12 : 5));
            if(at==107) near[0]=P(-5,-7); // Bait the north spout while resolving liquid waves.
            s.Hit(at-3,"八方水引导",0,initial,"TN 北、DPS 南，重叠引导后散开");
            s.Hit(at,"万变水波 · 明扇",18466,near,"双坦和近战先近，奶远先远，正北留空",cast:3)
                .Cone(C,P(0,-1),40,30).Cone(C,P(0,1),40,30).Aim(C,P(0,-1));
            s.Hit(at,"万变水波 · 南",18468,cast:3,lead:0).Ground(C).Aim(C,P(0,1));
            for (int n=0;n<2;n++)
            {
                var b=s.Hit(at+(n==0 ? 2.1 : at==107 ? 5.1 : 5.2),"八方水 · 暗扇 "+(n+1),18467,n==0 ? near : far,
                    n==0 ? "最近四人接扇，最远四人放水圈" : "交换内外，避开水圈",tolerance:2.5)
                    .Cone(C,P(0,-1),40,30);
                foreach (int slot in n==0 ? new[]{0,1,4,5} : new[]{2,3,6,7})
                {
                    b.Tell(slot,"接暗扇");
                    s.Hit(b.At,"万变水波 · 暗扇",18469,target:slot,lead:0).Ground(C).Aim(C,b.Spots[slot]);
                    b.Check((p,i) => i==slot ? p.Count(x => Dist(C,x)<Dist(C,p[i]))<4 :
                        Vector2.Dot(Unit(p[i]-C),Unit(p[slot]-C)) < Math.Cos(Math.PI/12));
                }
                if (n==0)
                {
                    var puddle=s.Hit(at+(at==107 ? 5 : 5.1),"冲洗 · 水圈",18865,hint:"离开放圈位置",cast:3);
                    foreach (int slot in new[]{2,3,6,7}) puddle.Puddles().Trail(slot,3,5);
                }
            }
        }


        private const double P2 = 226.1; // Justice Kick is part of the preceding Limit Cut.

        private static Stage Justice(Random rng)
        {
            var s = new Stage(2,"P2 双体 · 四传法庭、冰水雷与终审",425-P2);
            var east=P(10,0);
            var west=P(-10,0);
            int bj=s.Actor(11340,9216,west,facing:270);
            int cc=s.Actor(11342,9218,east,facing:90);
            int shield=s.Actor(11343,8658,P(6,0),false);
            int water=s.Actor(11337,9213,P(0,-12),false);
            int flame=s.Actor(11337,9213,P(0,12),false);
            var grid=new[] { P(13,0),P(-13,0),P(-6,-6),P(6,-6),P(6,6),P(-6,6),P(-1,-7),P(1,7) };
            s.Start=grid;
            s.Hit(238.3-P2,"龙卷风",18882,grid,"MT 东侧巡航，ST 西侧正义。准备分开接法庭",source:cc,cast:4);
            int first=rng.Next(2)*4;
            var colors=Shuffle(rng,0,1,2,3);
            var alpha=new[] {"α","β","γ","δ"};
            var afflict=s.Hit(241.3-P2,"非最终审判",18494,grid,
                (first==0 ? "TN" : "DPS")+" 持毒。前两传按职能，后三四传看终审",cast:4).Spread(2);
            for (int i=0;i<8;i++)
                {
                    string status=i/4==first/4 ? "持有 "+alpha[colors[i%4]] : "无毒";
                    afflict.Guide(i,status+"，一传找 "+Role(i^4),status);
                }
            int h=2+rng.Next(2);
            int lightning=4+rng.Next(4);
            var dps=Enumerable.Range(4,4).Where(x=>x!=lightning).ToArray();
            int hNext=5-h;
            s.Hit(247.4-P2,"系统连接",18495,hint:Role(h)+" 水、"+Role(lightning)+" 雷",cast:3)
                .Mark(h,68).Mark(lightning,69).Guide(h,"第一水，去北","第一水").Guide(lightning,"第一雷，找 ST","第一雷");
            int rotation=rng.Next(4)*45;
            int[] sectors={75,255,285,15,105,195,345,165};
            var bait=Slots(i=>R(rotation+sectors[i],17.8));
            var blades=new int[2];
            for (int i=0;i<2;i++)
            {
                int dir=rotation+i*90;
                blades[i]=s.Actor(11341,9217,R(dir,20),false);
                s.Place(250.2-P2,blades[i],R(dir,20),dir+180);
                s.Hide(257-P2,blades[i]);
            }
            s.Hit(255.4-P2,"制导",18479,bait,"外圈引导鹰式破坏炮，避开飞轮轴线",source:cc,cast:2).Spread(2);
            s.Hit(256.2-P2,"飞轮",18517,bait,"飞轮经过后往中心撤",source:blades[0],cast:6)
                .Line(R(rotation,24),R(rotation+180,24),3).Line(R(rotation+90,24),R(rotation+270,24),3)
                .Aim(R(rotation,20),C);
            s.Hit(256.2-P2,"飞轮",18517,source:blades[1],cast:6,lead:0).Aim(R(rotation+90,20),C);
            var middle=Slots(i=>R(rotation+sectors[i],5));
            var hawk=s.Hit(260.6-P2,"鹰式破坏炮",18481,middle,"进场中躲八个大圈，别碰异色",cast:5,source:cc).Spread(2);
            for (int i=0;i<8;i++) hawk.Puddles().Trail(i,5,10);
            s.Hit(262.5-P2,"光子",18486,hint:"全员 1 血，快速回复，准备一传",source:cc,cast:3);
            var a=new[] { P(13,0),P(-8,1),P(-3,-6),P(3,6) };
            var p=Slots(i=>a[i%4]);
            p[4]=P(6,0);
            var pass=s.Hit(266-P2,"法庭一传",0,p,"ST-D2、H1-D3、H2-D4 贴合，MT-D1 等扇形",tolerance:2.3);
            for (int i=1;i<4;i++) Touch(pass,i,i+4,alpha[colors[i]]);
            var dodge=grid.ToArray();
            dodge[0]=P(8,1);
            dodge[4]=P(6,1);
            s.Hit(272.7-P2,"回旋碎踢",19058,dodge,"MT 穿背躲扇形，D1 等待交接",source:cc,cast:3)
                .Cone(east,P(14,0),9,90);
            dodge[4]=dodge[0];
            var delayed=s.Hit(273.3-P2,"法庭一传 · 补传",0,dodge,"MT 与 D1 交接，立即去水雷位");
            Touch(delayed,0,4,alpha[colors[0]]);
            var firstWater=All(C);
            firstWater[h]=P(0,-12);
            firstWater[hNext]=P(2,5);
            firstWater[0]=P(12,3);
            firstWater[1]=P(-9,2);
            firstWater[lightning]=P(-9,-1);
            for (int i=0;i<3;i++) firstWater[dps[i]]=P(-3+3*i,-8);
            WaterLightning(s,277.3,firstWater,h,4,lightning,1,1);
            s.Place(278-P2,water,firstWater[h]);

            var marked=Shuffle(rng,4,5,6,7).Take(2).ToArray();
            bool swap=(marked[0]&1)==(marked[1]&1);
            var side=new[] {1,-1,-1,1,swap ? 1 : -1,swap ? -1 : 1,-1,1};
            int ice=rng.Next(2);
            var missiles=s.Hit(284.4-P2,"导弹齐发",18509,hint:Role(ice)+" 引冰。"+
                (swap ? "双三连同侧，近战交换" : "三连左右各一，保持原侧"),cast:3);
            missiles.Cue("三连点名 "+Role(marked[0])+"、"+Role(marked[1]));
            missiles.Mark(ice,67).Guide(ice,"冰圈靠北，冻住水柱","冰圈");
            foreach (int i in marked) missiles.Mark(i,65).Tell(i,"三连点名");
            var ground=Slots(i=>i==ice ? P(0,-10) : i<2 ? P(-8,-2) :
                i<4 ? P(13,i==2 ? -11 : 11) : P(side[i]*4,i<6 ? 1 : 5));
            s.Hit(285.6-P2,"大地导弹引导",0,ground,"双奶在东侧最远点引导，出圈后去三连位")
                .Spread(2).Check((pos,i)=>i<2 || i>3 || pos.Count(x=>Dist(x,west)>Dist(pos[i],west))<2);
            var mines=new[] {P(9,-5),P(-9,-5)};
            var count=Slots(i=>i<2 ? mines[i] : P(side[i]*8,i<4 ? 8 : i<6 ? 5 : 11));
            var outOfFire=count.ToArray();
            outOfFire[ice]=ground[ice];
            outOfFire[2]=P(-1,-2);
            outOfFire[3]=P(6,9);
            outOfFire[7]=P(6,12);
            s.Hit(288.6-P2,"大地导弹 · 火圈",18510,outOfFire,"两奶躲火，冰圈去北冻水柱",cast:3)
                .Puddles().Trail(2,3,5).Trail(3,3,5);
            s.Hit(290.6-P2,"隐形地雷散布",18513,hint:"等地雷生成、冰圈结算后再踩",cast:3).Ground(mines[0]);
            s.Hit(290.6-P2,"隐形地雷散布",18513,lead:0,cast:3).Ground(mines[1]);
            var iceAndCount=count.ToArray();
            iceAndCount[ice]=ground[ice];
            s.Hit(292.7-P2,"寒冰导弹",18511,lead:0,target:ice,source:bj).Spread(6,ice);
            var three=s.Hit(292.7-P2,"三人计数",18512,iceAndCount,
                "H1 D3 西、H2 D4 东，近战补位。冰坦北，其余坦克踩雷").Spread(2);
            foreach (int i in marked) three.Stack(i,6.1,3).Tell(i,"三人分摊中心");
            three.Ground(count[marked[0]]);
            s.Hit(292.7-P2,"三人计数",18512,lead:0).Ground(count[marked[1]]);
            s.Hit(295.6-P2,"引爆地雷",18514,count,"各坦单吃一枚").Ground(mines[0])
                .Tower(mines[0],3,1).Tower(mines[1],3,1);
            s.Hit(295.6-P2,"引爆地雷",18514,lead:0).Ground(mines[1]);

            // Map the current colour through both transfers. Swapping melee for
            // enumerations also swaps the T/D pairings for transfer #2.
            int[] partner={swap ? 4 : 5,swap ? 5 : 4,6,7};
            var recipients=new int[4];
            var second=All(C);
            var meet=new[] {P(9,-1),P(-9,-1),P(-6,8),P(6,8)};
            for (int i=0;i<4;i++) second[i]=second[partner[i]]=meet[i];
            var two=s.Hit(298-P2,"法庭二传",0,second,"坦克找同侧近战，奶与远程按原组交接");
            for (int i=0;i<4;i++)
            {
                int holder=first==0 ? partner[i] : i;
                recipients[colors[holder%4]]=first==0 ? i : partner[i];
                Touch(two,i,partner[i],alpha[colors[holder%4]]);
            }
            var needTN=Shuffle(rng,0,1,2,3);
            var needD=Shuffle(rng,4,5,6,7);
            int w2=dps[rng.Next(dps.Length)];
            var secondWater=new[] {P(2,0),P(-2,0),P(-10,1),P(10,1),P(-3,10),P(3,10),P(-1.5,13),P(1.5,13)};
            WaterLightning(s,306.7,secondWater,w2,4,1,0,2);
            s.Place(307-P2,flame,P(0,12));
            var verdict=s.Hit(308.5-P2,"终审开庭",18491,hint:"读取终审所需颜色，准备三传",cast:4);
            for (int i=0;i<4;i++)
            {
                verdict.Tell(needTN[i],"终审要 "+alpha[i]);
                verdict.Tell(needD[i],"终审要 "+alpha[i]);
            }
            s.Place(311-P2,cc,east,270);
            s.Place(313.5-P2,shield,P(6,0),270);
            var attack=new[] {P(3,0),P(-7,9),P(-6,-4),P(1,-8),P(2,-3),P(2,3),P(-1,-2),P(-1,2)};
            s.Hit(313.5-P2,"限制器减档 · 护盾",18483,attack,"从正面打掉巡航护盾，ST 引火烧南水",source:cc,cast:2).Spread(2);
            s.Place(311.6-P2,bj,west,140);
            s.Hit(315.5-P2,"大火炎放射",18501,attack,"ST 引火，其余人避开西南",cast:3.9)
                .Aim(west,P(0,12)).Check((pos,i)=>i==1 || Vector2.Dot(Unit(pos[i]-west),Unit(P(0,12)-west))<.89);
            s.Hit(315.5-P2,"大火炎放射",18502,lead:0).Aim(west,P(0,12));
            s.Hide(316-P2,flame);
            s.Hide(321-P2,shield);
            var transfer=All(C);
            for (int i=0;i<4;i++) transfer[recipients[i]]=transfer[first==0 ? needD[i] : needTN[i]]=meet[i];
            var third=s.Hit(322-P2,"法庭三传",0,transfer,"有毒找需要这个颜色的无毒队员");
            for (int i=0;i<4;i++) Touch(third,recipients[i],first==0 ? needD[i] : needTN[i],alpha[i]);
            s.Hit(327.6-P2,"龙卷风",18882,hint:"全屏伤害，准备第三次水雷",source:cc,cast:4);
            var thirdWater=new[] {P(-11,0),P(-3,5),P(-11,3),P(10,9),P(7,6),P(10,6),P(7,10),P(10,12)};
            thirdWater[w2]=P(3,-6);
            int w3=Shuffle(rng,4,5,6,7).First(i=>i!=w2);
            WaterLightning(s,336.2,thirdWater,w3,4,0,2,3);
            s.Place(337-P2,flame,P(10,9));
            var line=All(C);
            for (int i=0;i<4;i++) line[needTN[i]]=line[needD[i]]=P(-4.5+i*3,-8);
            var last=s.Hit(345-P2,"法庭四传",0,line,"按 α β γ δ 西到东，终审相同者一组");
            for (int i=0;i<4;i++) Touch(last,needTN[i],needD[i],alpha[i]);
            s.Place(348-P2,cc,C,0);
            var hide=Slots(i=>P((Array.IndexOf(i<4 ? needTN : needD,i)-1.5)*2.3,i<4 ? -14.5 : -17.5));
            s.Hit(354.5-P2,"螺旋桨强风",18482,hide,"北侧冰柱后遮挡视线，保持同色纵列",source:cc,cast:6)
                .Check((pos,i)=>pos[i].Y<C.Y-12 && Math.Abs(pos[i].X-C.X)*12<(C.Y-pos[i].Y)*3.8);
            s.Hit(356.5-P2,"终审闭庭",18492,hide,"保持队列等判决，判决后回中",cast:5).Spread(1.7);
            s.Hide(357-P2,water);
            s.Hide(357-P2,flame);
            s.Place(360-P2,bj,P(-3,-5),0);
            s.Place(360-P2,cc,P(3,-5),0);
            var tanks=Slots(i=>i<2 ? P(0,-10) : P(0,2));
            s.Hit(366.8-P2,"光子 · 双坦",18486,tanks,"双坦 1 血，奶满后重叠",source:cc,cast:3);
            s.Hit(374.8-P2,"双重火箭飞拳",18503,tanks,"双坦分摊",target:1,cast:4).Stack(1,3,2);
            var jump=Slots(i=>i==6 ? P(0,15) : C);
            s.Hit(381.4-P2,"超级跳跃",18505,jump,"D3 最远引跳，落点远离队伍",cast:3.9)
                .Check((pos,i)=>pos.All(x=>Dist(P(-3,-5),x)<=Dist(P(-3,-5),pos[6])));
            s.Place(382.1-P2,bj,jump[6],0);
            s.Hit(382.1-P2,"超级跳 · 落地",18506,jump,target:6).Ground(jump[6]).Spread(10,6);
            s.Hit(384.4-P2,"末世宣言",18507,hint:"引导激光，贴近正义侧方躲开");
            for (int i=0;i<5;i++)
                s.Hit(384.8+i-P2,"末世射线 "+(i+1),18508,i==0 ? All(P(10,11)) : null,lead:3)
                    .Cone(jump[6],C,30,60);
            s.Place(390-P2,bj,west,270);
            foreach (double t in new[] {395,403.1}) s.Hit(t-P2,"龙卷风",18882,All(C),"回中抬血，压平双体",source:cc,cast:4);
            s.Hit(413.7-P2,"死刑判决 · 狂暴线",18518,hint:"优先击破正义",cast:8);
            s.Hit(423.7-P2,"黑暗命运 · 狂暴线",18490,hint:"击破巡航，准备时间停止",source:cc,cast:8);
            return s;
        }

        private static void Touch(Beat b,int a,int d,string color)
        {
            b.Tell(a,color+" 找 "+Role(d)).Tell(d,color+" 找 "+Role(a))
                .Check((p,i) => i!=a && i!=d ? Dist(p[i],p[a])>1.6 && Dist(p[i],p[d])>1.6 :
                    Dist(p[a],p[d])<=1.6);
        }

        private static void WaterLightning(Stage s,double t,Vector2[] pos,int h,int count,int l,int receiver,int n)
        {
            s.Hit(t-P2,"压缩水雷 "+n,18496,pos,Role(h)+" 水分摊，"+Role(l)+" 雷传 "+Role(receiver),target:h)
                .Stack(h,8,count).Stack(l,8,2).Spread(1.8)
                .Check((p,i)=>i!=receiver || Dist(p[l],p[receiver])<=8)
                .Tell(h,"压缩水中心").Tell(l,"带雷").Tell(receiver,"接雷");
            s.Hit(t-P2,"压缩雷",18497,lead:0,target:l);
        }


        private const double P3=492;

        private static Stage Inception(Random rng)
        {
            var s=new Stage(3,"P3 至尊 · 时间停止、时空潜行",630-P3);
            int side=rng.Next(2)==0 ? -1 : 1;
            int alex=s.Actor(11347,9220,P(0,-16));
            var bjAt=P(side*9,0);
            var ccAt=P(-side*9,0);
            int bj=s.Actor(11340,9216,bjAt);
            int cc=s.Actor(11342,9218,ccAt);
            s.Start=All(C);
            // One support and one DPS per Stasis assignment.
            var tn=Shuffle(rng,0,1,2,3);
            var damage=Shuffle(rng,4,5,6,7);
            var frozen=All(C);
            frozen[tn[0]]=P(9,-2);
            frozen[damage[0]]=P(9,2);
            frozen[tn[1]]=P(-9,-2);
            frozen[damage[1]]=P(-9,2);
            frozen[tn[2]]=P(side<0 ? -18 : -14,0);
            frozen[damage[2]]=P(side<0 ? 14 : 18,0);
            frozen[tn[3]]=P(side*17,-4);
            frozen[damage[3]]=P(side*17,4);
            var stasis=s.Hit(500-P3,"时间停止",18522,frozen,
                "无标东、红绿西，蓝线拉开，加重刑去正义外侧",lead:8,tolerance:2,cast:8)
                .Check((p,i)=> i==tn[1] || i==damage[1] ? Dist(p[tn[1]],p[damage[1]])<=5 :
                    i!=tn[2] && i!=damage[2] || Dist(p[tn[2]],p[damage[2]])>=30);
            stasis.Link(tn[1],damage[1],28).Link(tn[2],damage[2],29);
            string[] duty={"无标 · 引导东侧","红绿线 · 靠近","蓝线 · 拉远","加重刑 · 远离引导"};
            string[] mark={"无标","红绿线","蓝线","加重刑"};
            for (int j=0;j<4;j++) stasis.Guide(tn[j],duty[j],mark[j]).Guide(damage[j],duty[j],mark[j]);
            int blueCC=side==1 ? tn[2] : damage[2];
            int[] swords={tn[side<0 ? 0 : 1],damage[side<0 ? 0 : 1],blueCC};
            int[] fire={tn[side<0 ? 1 : 0],damage[side<0 ? 1 : 0]};
            s.Hit(503.1-P3,"加重刑",18529,hint:"时间停止中，保持站位",target:tn[3]);
            for (int n=0;n<3;n++)
            {
                var sword=s.Hit(505.1+n*1.05-P3,"阿尔法之剑 "+(n+1),18539,n==2 ? frozen : null,
                    target:swords[n],source:cc,lead:1);
                Cleave(sword,ccAt,swords[n],3);
                if(n<2) Cleave(s.Hit(505.2+n*2.2-P3,"大火炎放射 "+(n+1),18540,
                    target:fire[n],source:bj,lead:1),bjAt,fire[n],2);
            }
            s.Hide(508-P3,bj);
            s.Hide(508-P3,cc);
            s.Place(511.4-P3,alex,C,0);
            Heat(s,521.5-P3,1,3.1);
            s.Hit(537.9-P3,"时空潜行阵列",18543,All(C),"MT 接仇恨，观察本体方位，准备放水晶",cast:4);
            int north=rng.Next(2)*180;
            int justice=north+(rng.Next(2)==0 ? 90 : -90);
            int flank=justice>north ? 1 : -1;
            var prime=R(north,18);
            var brute=R(justice,16);
            var chase=R(justice+180,16);
            s.Place(542-P3,alex,prime,north+180);
            s.Place(542-P3,bj,brute,justice+180);
            s.Place(542-P3,cc,chase,justice);
            int cat=s.Actor(11345,9222,C,false);
            int heart=s.Actor(11346,9223,C,false);
            s.Place(546-P3,cat,R(north+180,19),north);
            s.Hit(551-P3,"声援",19020,hint:"让真心穿过四枚水晶",source:cat);
            s.Place(551-P3,heart,R(north+180,19),north);
            s.Hide(554-P3,cat);
            int[] pick=Shuffle(rng);
            int[] crystal=pick.Take(4).OrderBy(i=>i).ToArray();
            int[] orb=pick.Skip(4).OrderBy(i=>i).ToArray();
            var crystals=new int[4];
            var balls=new int[4];
            var drop=All(C);
            var cast=s.Hit(552.4-P3,"审判结晶",18523,hint:"本体为新北，南放四水晶，北拉四绿球",cast:3);
            for(int i=0;i<4;i++)
            {
                var pos=P((i%2==0 ? -5.2 : 5.2)*(north==0 ? 1 : -1),
                    (i<2 ? 4 : 14.4)*(north==0 ? 1 : -1));
                drop[crystal[i]]=pos;
                drop[orb[i]]=R(north-75+50*i,17.5);
                cast.Tell(crystal[i],"放水晶 "+(i+1)).Tell(orb[i],"引绿球 "+(i+1));
                crystals[i]=s.Actor(11348,9224,pos,false);
                balls[i]=s.Actor(11344,9221,C,false);
                s.Place(552.5-P3,balls[i],R(north-75+50*i,7));
                s.Place(557-P3,balls[i],drop[orb[i]]);
                s.Place(558.2-P3,crystals[i],pos);
                s.Hide(559-P3,balls[i]);
            }
            var landing=s.Hit(558.2-P3,"水晶落地",18524,drop,"水晶两排对齐。绿球间隔至少 12 米",lead:5.6)
                .Check((pos,slot)=> !orb.Contains(slot) || orb.All(i=>slot==i || Dist(pos[i],pos[slot])>12));
            for (int i=0;i<4;i++)
            {
                landing.Mark(crystal[i],96).Link(-balls[i]-1,orb[i],12);
                var shard=i==0 ? landing : s.Hit(558.2-P3,"水晶落地",18524,lead:0);
                shard.Ground(drop[crystal[i]]);
                var blast=s.Hit(558.2-P3,"以太爆发",18546,lead:0,target:orb[i],source:balls[i]);
                if(i==0) blast.Spread(6,orb);
            }
            var edge=R(north+flank*40,18);
            for (int i=0;i<4;i++) s.Hide(564.6-P3,crystals[i]);
            s.Place(560-P3,heart,R(north+180,14),north);
            s.Place(562-P3,heart,R(north+180,5),north);
            s.Place(564-P3,heart,C,north);
            s.Hit(564-P3,"水晶破碎",19080,All(edge),"沿场边远离水晶，在正义侧集合",lead:5.8,
                tolerance:4,source:crystals[0]);
            s.Hit(565-P3,"真心 · 谜之法典",19024,hint:"看真心移动方向，预判十字",source:heart);
            var stream=Slots(i=>i==0 ? brute + R(north+180,2)-C :
                i==1 ? R(justice,12) : edge);
            for (int i=0;i<3;i++)
            {
                var b=s.Hit(569.5+2.15*i-P3,"大火炎放射 "+(i+1),18540,stream,
                    "MT 引向外南，ST 向中，队伍引第三喷",target:i,source:bj);
                if(i<2) Cleave(b,brute,i,2);
                else b.Check((p,k)=>k>1 || Vector2.Dot(Unit(p[k]-brute),Unit(edge-brute))<.75);
            }
            s.Hide(575-P3,bj);
            s.Hide(575-P3,cc);
            int approach=rng.Next(8)*45;
            var cross=R(approach,19);
            s.Place(577-P3,heart,cross,approach+180);
            s.Place(581-P3,alex,cross,approach+180);
            s.Hide(582-P3,heart);
            int[] timed=Shuffle(rng,4,5,6,7);
            int shared=timed[0];
            int tether=timed[1];
            var crossPos=Slots(i=>i<2 || i==shared ? R(approach-90,12) : R(approach+90,12));
            crossPos[tether]=R(approach+90,16);
            crossPos[0]=R(approach-90,15);
            s.Hit(581-P3,"时空潜行",18526,hint:"面朝真心，双坦和分摊去左，其余去右",cast:5)
                .Guide(shared,"分摊，跟双坦","分摊").Guide(tether,"蓝线拉远，稍后去西引剑","蓝线");
            s.Hit(589.1-P3,"连带刑与加重刑",18530,crossPos,
                "双坦分摊，蓝线拉开，十字结算前别动",lead:7,target:shared)
                .Stack(shared,4,3).Link(0,tether,29)
                .Check((p,i)=>i!=0 && i!=tether || Dist(p[0],p[tether])>=30);
            s.Hit(589.1-P3,"加重刑",18529,lead:0,target:timed[2]);
            s.Hit(589.4-P3,"十字圣礼",18527,crossPos)
                .Aim(cross,C).Line(cross,R(approach+180,30),8)
                .Line(cross+R(approach+90,30)-C,cross+R(approach-90,30)-C,8);
            s.Hide(590-P3,alex);
            s.Place(591-P3,bj,P(-16,0),90);
            s.Place(591-P3,cc,C,0);
            var next=Slots(i=>i==1 ? P(18,0) : i==2 ? P(0,-2) : i==3 ? P(0,2.5) :
                i==tether ? P(-3,0) : P(6,0));
            int[] chosen={2,3,tether};
            for (int i=0;i<3;i++)
            {
                var b=s.Hit(595.3+i*1.1-P3,"阿尔法之剑 "+(i+1),18539,next,
                    "双奶南北，蓝线 DPS 西，引跳 ST 最东，其余东",lead:5.9,target:chosen[i],source:cc);
                Cleave(b,C,chosen[i],3);
            }
            s.Hit(598.3-P3,"超级跳跃",18506,next,"远离 ST 落点",target:1,source:bj)
                .Ground(next[1]).Spread(10,1).Check((pos,i)=>Dist(pos[i],P(-16,0))<=Dist(pos[1],P(-16,0)));
            s.Place(598.3-P3,bj,next[1],270);
            s.Hide(600-P3,bj);
            s.Hide(600-P3,cc);
            s.Place(600-P3,alex,C,0);
            Heat(s,610.9-P3,0,5.1);
            // The existing wormhole drill executes action 18542 at its own t=0.
            s.Hit(629.3-P3,"次元断绝阵列",18542,All(C),"回中，准备虫洞麻将",cast:4).CastOnly();
            return s;
        }

        private static void Cleave(Beat b,Vector2 origin,int target,int nearest)
        {
            b.Check((p,i)=>i==target ? p.Count(x=>Dist(x,origin)<Dist(p[target],origin))<nearest :
                Vector2.Dot(Unit(p[target]-origin),Unit(p[i]-origin)) < Math.Cos(Math.PI/4));
        }

        private static void Heat(Stage s,double at,int tank,double delay)
        {
            var pose=Slots(i=>i==tank ? P(0,-6) : P(0,6));
            s.Hit(at,"神罚射线",19072,pose,Role(tank)+" 单吃，准备无敌覆盖三连枪",target:tank,cast:5)
                .Spread(5,tank);
            for (int i=0;i<3;i++)
                s.Hit(at+delay+2.1*i,"圣炎 "+(i+1),19074,pose,"正面扇形，非当前坦克去背后",target:tank)
                    .Check((pos,k)=>k==tank || Vector2.Dot(Unit(pos[k]-C),Unit(pos[tank]-C))<.7);
        }

        private static Stage Judgment()
        {
            const double origin=675.4;
            var s=new Stage(3,"P3.3 召唤 · 正义波动与神圣审判",789-origin);
            int prime=s.Actor(11347,9220,C,facing:0);
            int bj=s.Actor(11340,9216,P(-9,0),false);
            int cc=s.Actor(11342,9218,P(9,0),false);
            s.Start=Slots(i=>i<2 ? P(0,-4) : P(0,5));
            foreach (double t in new[]{682.9,690}) s.Hit(t-origin,"百万神圣",19075,All(P(0,4)),"连续两次全屏伤害",cast:4);
            s.Hit(699.4-origin,"召唤亚历山大",19029,hint:"巡航 → 正义 → 至尊，预留坦克 LB3",cast:3);
            s.Place(705-origin,prime,P(0,-14));
            s.Place(705-origin,bj,P(-9,0),90);
            s.Place(705-origin,cc,P(9,0),270);
            var group=All(P(6,0));
            s.Hit(705.7-origin,"正义风暴",18550,group,"优先击破巡航",source:bj);
            s.Hit(731.7-origin,"黑暗命运 · 巡航狂暴线",18549,hint:"巡航击破后转火正义",source:cc,cast:25);
            s.Hide(732-origin,cc);
            for (int n=1;n<=16;n++)
            {
                double t=708.7+n*3;
                var target=t<732 ? group : All(P(-6,0));
                s.Hit(t-origin,"正义震荡波 "+n+"/16",18551,target,"伤害递增，集中接群疗与减伤",lead:2.9,tolerance:5,source:bj);
            }
            s.Hide(757-origin,bj);
            s.Hit(765-origin,"集火至尊",0,All(P(0,-8)),"在审判前击破本体");
            s.Hit(771.9-origin,"神圣审判",18553,hint:"审判倒数，预留坦克极限技");
            s.Hit(783.3-origin,"坦克 LB3",0,All(C),"倒数 4 秒开启坦克 LB3，减伤护盾",tolerance:5);
            s.Hit(787.3-origin,"神圣审判 · 落地",18554,hint:"转入完美亚历山大");
            return s;
        }


        private static Stage Perfect(Random rng)
        {
            var s=new Stage(4,"P4 完美 · 未来观测 α / β、神圣大审判、时间牢狱",350);
            s.Actor(11349,9042,C,facing:0);
            s.Start=Slots(i=>i<2 ? P(0,-6) : P(0,6));
            var order=Shuffle(rng);
            bool motion=rng.Next(2)==0;
            var decree=s.Hit(9.1,"终审判决",18557,hint:"白大西、黑大东，其他人在黑大西侧",cast:4);
            for(int i=0;i<8;i++) decree.Tell(order[i],i==0 ? "白大" : i==4 ? "黑大" : i<4 ? "白小 · 趋近" : "黑小 · 远离");
            Ordained(s,16.1,motion,false);
            // Approximate the forced march by a three-second ordinary run.
            // Validate the initial spacing and the resulting landing separately.
            var start=All(P(10,0));
            start[order[0]]=P(-16,0);
            start[order[4]]=P(14,0);
            var finish=All(P(-8,0));
            finish[order[0]]=start[order[0]];
            finish[order[4]]=start[order[4]];
            var lockOn=s.Hit(19.2,"强制移动 · 起点",0,start,"白大西、黑大东，小光暗靠黑大西侧",lead:9,tolerance:2);
            lockOn.Guide(order[0],"白大，远离其他白光","白大").Guide(order[4],"黑大，站在小暗东侧","黑大")
                .Check((p,i)=>i==order[0] || i==order[4] || (Array.IndexOf(order,i)<4 ?
                    Dist(p[i],p[order[0]])>=22 : Dist(p[i],p[order[4]])<=5 && p[i].X<p[order[4]].X));
            for(int i=1;i<4;i++)
            {
                lockOn.Guide(order[i],"白小，向白大走","白小").Guide(order[i+4],"黑小，背离黑大走","黑小");
            }
            s.Hit(23,"强制移动 · 落点",0,finish,"手动模拟强制移动，白大黑大原地",tolerance:3)
                .Check((p,i)=>i==order[0] || i==order[4] || (Array.IndexOf(order,i)<4 ?
                    Dist(p[i],p[order[0]])>5 : Dist(p[i],p[order[4]])<25));
            Ordained(s,26.3,!motion,false);
            bool separate=rng.Next(2)==0;
            Optical(s,36.5,separate,null,rng);
            Optical(s,42.7,!separate,null,rng);
            int[] projections=Enumerable.Range(0,4).Select(i=>s.Actor(11349,9042,C,false)).ToArray();
            Alpha(s,rng,projections);
            Punishment(s,108,0,true);
            Beta(s,rng,projections);
            Punishment(s,206.8,1,false);
            Almighty(s,226.2,rng);
            Punishment(s,252.6,0,false);
            Almighty(s,271.7,rng);
            s.Hit(302.8,"时空干涉",18582,All(C),"东北起顺时针，H2 H1 ST MT D3 D4 D2 依次进牢，D1 留场",cast:5);
            int[] sequence={3,2,1,0,6,7,5,4};
            var locked=All(C);
            for(int i=0;i<7;i++)
            {
                int occupant=sequence[i];
                var jail=R(45+i*45,14);
                locked[occupant]=jail;
                var b=s.Hit(316.4+5*i,"时间牢狱 "+(i+1)+"/7",0,locked,
                    Role(occupant)+" 进牢，已入牢者保持原位",lead:4.9,tolerance:4)
                    .Tower(jail,3,1).Tell(occupant,"本轮进牢");
                for(int k=0;k<i;k++) b.Guide(sequence[k],"已入牢，保持原位","已入牢");
            }
            s.Hit(347.6,"时间牢狱 · 狂暴线",18583,hint:"D1 最后输出，练习结束",cast:42);
            return s;
        }

        private static void Ordained(Stage s,double at,bool move,bool alpha)
        {
            uint action=alpha ? (move ? 18859u : 18860u) : (move ? 18558u : 18559u);
            s.Hit(at,move ? "行动命令" : "静止命令",action,
                hint:move ? "结算时保持小幅移动" : "提前停步，保持静止",lead:alpha ? 3 : 4,cast:alpha ? 0 : 4)
                .Motion(move);
        }

        private static void Optical(Stage s,double at,bool separate,int[] beta,Random rng)
        {
            bool projected=beta!=null;
            uint action=projected ? (separate ? 18861u : 18862u) : (separate ? 18570u : 18571u);
            s.Hit(at,"制导",action,hint:separate ? "八方分散" : "两组分摊",cast:projected ? 0 : 3)
                .Cue(separate ? "分散" : "分摊");
            double delay=at==42.7 ? 2 : 2.1;
            if (separate)
            {
                int[] angles={315,45,270,90,225,135,180,0};
                var pose=Slots(i=>R(angles[i],11));
                if (projected)
                {
                    int[] betaAngles={315,0,45,270,90,225,180,135};
                    for (int i=0;i<8;i++) pose[beta[i]]=R(betaAngles[i],11);
                }
                var split=s.Hit(at+delay,"个别判决",18572,pose,"保持 6 米以上间距",lead:delay,target:0).Spread(6);
                for(int i=0;i<8;i++)
                {
                    split.Mark(i,139);
                    if(i!=0) s.Hit(at+delay,"个别判决",18572,target:i,lead:0);
                }
                return;
            }
            int[] pick=projected ? new[]{beta[0],beta[4]} : Shuffle(rng).Take(2).ToArray();
            bool[] left=Enumerable.Range(0,8).Select(i=>projected ? Array.IndexOf(beta,i)<4 : i%2==0).ToArray();
            if(left[pick[0]]==left[pick[1]])
            {
                int[] priority={2,3,6,7,4,5,0,1};
                int swap=pick.OrderBy(x=>Array.IndexOf(priority,x)).Last();
                left[swap]=!left[swap];
            }
            var stack=Slots(i=>projected ? P(0,left[i] ? 0 : 11) : P(left[i] ? -7 : 7,0));
            var b=s.Hit(at+delay,"集体判决",18573,stack,projected ? "白组场中、黑组南" :
                "奇数组西、偶数组东。双标同侧时按 H 远 近 T 顺序留，另一标换边",target:pick[0],lead:delay);
            if(!projected)b.Cue("分摊点名 "+Role(pick[0])+"、"+Role(pick[1]));
            foreach(int i in pick)
                b.Mark(i,62).Stack(i,6,left.Count(x=>x==left[i])).Tell(i,"分摊中心");
            s.Hit(at+delay,"集体判决",18573,target:pick[1],lead:0);
        }

        private static void Alpha(Stage s,Random rng,int[] clones)
        {
            int[] draw=Shuffle(rng);
            int big=draw[0], shared=draw[1];
            bool first=rng.Next(2)==0;
            bool second=rng.Next(2)==0;
            double axis=rng.Next(8)*45+22.5;
            double[] angles={axis,axis-45,axis+45,axis+90};
            var point=R(axis,16.5);
            var right=R(axis+169,16.5);
            var left=R(axis+191,16.5);
            var solution=Slots(i=>i==big ? point : Array.IndexOf(draw,i)<5 ? left : right);
            s.Hit(57.6,"未来观测 α",18555,All(C),"记录两次动静、远刑与分摊，以及没有发射十字的分身",cast:5);
            s.Hit(66.8,"投影 α · 第一次",first ? 19213u : 19214u,hint:first ? "先动" : "先停")
                .Cue(first ? "行动" : "静止");
            var vision=s.Hit(72.7,"投影 α · 远刑",18596,target:big,hint:"看自己承担的判决");
            vision.Guide(big,"远刑 · 单独去不发射十字的分身前","远刑").Guide(shared,"分摊 · 和无标同组","分摊");
            for(int i=2;i<8;i++) vision.Guide(draw[i],i<5 ? "无标 · 进分摊" : "加重刑 · 避开分摊",i<5 ? "无标" : "加重刑");
            s.Hit(73.5,"投影 α · 连带刑",18598,lead:0,target:shared);
            for (int i=5;i<8;i++) s.Hit(73.5,"投影 α · 加重刑",18597,lead:0,target:draw[i]);
            s.Hit(74.9,"投影 α · 第二次",second ? 18585u : 18858u,hint:second ? "后动" : "后停")
                .Cue(second ? "行动" : "静止");
            for(int i=0;i<4;i++)
            {
                s.Place(75,clones[i],R(angles[i],22.5),angles[i]+180);
                if(i!=0) s.Hit(75.9,"预告 · 十字圣礼",18591,lead:0,source:clones[i]).Aim(R(angles[i],22.5),C);
            }
            var forecast=s.Hit(82.6,"未来确定 α",18556,hint:"顺序 "+(first ? "动" : "停")+
                (second ? "动" : "停")+"，远刑去 "+Bearing(point-C)+"，其余去对面",cast:22);
            for(int i=0;i<8;i++) forecast.Guide(draw[i],vision.Prompts[draw[i]],vision.BlindPrompts[draw[i]]);
            s.Hide(85.6,0);
            s.Hit(88.8,"未来确定 α · 就位",0,solution,"远刑单走，分摊左，加重右，先准备动静",lead:6);
            Ordained(s,89.8,first,true);
            s.Hit(92.8,"远刑",18528,solution,"避开远刑，连带刑四人分摊",target:big)
                .Spread(30,big).Stack(shared,4,4);
            s.Hit(92.8,"连带刑",18530,lead:0,target:shared);
            for(int i=5;i<8;i++) s.Hit(93.8,"加重刑",18529,lead:0,target:draw[i]);
            Ordained(s,93.8,second,true);
            for (int i=1;i<4;i++)
            {
                var origin=R(angles[i],22.5);
                var lateral=R(angles[i]+90,45)-C;
                s.Hit(93.8+(i-1)*.55,"十字圣礼 "+i,18569,i==3 ? solution : null,
                    i==1 ? "保留站位，等三道十字结束" : "",lead:i==1 ? 3 : 0,source:clones[i])
                    .Aim(origin,C).Line(origin,R(angles[i]+180,40),8).Line(origin-lateral,origin+lateral,8);
            }
            for(int i=0;i<4;i++) s.Hide(96,clones[i]);
            s.Place(98.8,0,C,0);
        }

        private static void Beta(Stage s,Random rng,int[] clones)
        {
            var group=Shuffle(rng);
            // Light: beacon, close, far, free. Dark: beacon, close, free, far.
            string[] duty={"白大","白小 · 红绿","白小 · 蓝线","白小","黑大","黑小 · 红绿","黑小 · 无线","黑小 · 蓝线"};
            bool separate=rng.Next(2)==0;
            double axis=rng.Next(3)*120;
            var donut=R(axis,15);
            s.Hit(132.3,"未来观测 β",19219,All(C),"记录光暗、连线、分摊或分散、月环方向",cast:5);
            var vision=s.Hit(147.7,"投影 β · 光暗连线",18531,hint:"白大去北偏西，黑大去东，黑小按线站在黑大左侧");
            for(int i=0;i<8;i++) vision.Tell(group[i],duty[i]);
            s.Hit(149,"投影 β · 分摊",18530,target:group[3]);
            for(int i=0;i<3;i++)
            {
                s.Place(149.5,clones[i],R(axis+120*i,15),axis+120*i+180);
                s.Hit(150.5,"投影 β · 正义跳",18589,lead:i==0 ? 2 : 0,target:group[i==0 ? 4 : i+5],source:clones[i]);
            }
            s.Hit(156,"投影 β · 制导",separate ? 18592u : 18593u,hint:separate ? "记住分散" : "记住分摊")
                .Cue(separate ? "分散" : "分摊");
            s.Hit(158.1,"投影 β · 判决",separate ? 18594u : 18595u,target:group[0]);
            s.Hit(161.5,"投影 β · 拜火圣礼",18590,hint:"记住月环 "+Bearing(donut-C),source:clones[0]);
            var forecast=s.Hit(170.3,"未来确定 β",19220,hint:"光暗强制移动 → 正义跳 → "+
                (separate ? "分散" : "分摊")+" → 月环",cast:35);
            for(int i=0;i<8;i++) forecast.Tell(group[i],duty[i]);
            s.Hide(173.3,0);
            var start=All(P(11,-1));
            start[group[0]]=P(-8,-16);
            start[group[4]]=P(14,0);
            start[group[5]]=P(12,-2);
            start[group[6]]=P(11,0);
            start[group[7]]=P(12,2);
            var initial=s.Hit(174.3,"强制移动 β · 起点",0,start,
                "白大北偏西，黑大东，黑小红绿西北、无线西、蓝线西南",tolerance:1.7);
            for(int i=0;i<8;i++) initial.Tell(group[i],duty[i]);
            var land=Slots(i=>i==group[0] || i==group[4] ? start[i] :
                start[i]+18*Unit(Array.IndexOf(group,i)<4 ? start[group[0]]-start[i] : start[i]-start[group[4]]));
            s.Hit(177.6,"强制移动 β · 落点",0,land,"手动模拟移动，白光趋近，黑暗远离",tolerance:3.5);
            var jump=All(P(0,-15.7));
            jump[group[4]]=P(16,0);
            jump[group[6]]=P(-16,0);
            jump[group[7]]=P(0,16);
            s.Hit(181.5,"连带刑与连线",18531,jump,"四白加黑红绿线北侧分摊，其余三黑分开引跳")
                .Stack(group[3],4,5).Link(group[1],group[5],28).Link(group[2],group[7],29)
                .Check((p,i)=>i==group[1] || i==group[5] ? Dist(p[group[1]],p[group[5]])<=5 :
                    i!=group[2] && i!=group[7] || Dist(p[group[2]],p[group[7]])>=30);
            s.Hit(181.5,"连带刑",18530,target:group[3],lead:0);
            for(int j=0;j<3;j++)
            {
                int t=group[j==0 ? 4 : j+5];
                s.Hit(182.5,"正义跳",18565,j==0 ? jump : null,j==0 ? "远离三处跳跃" : "",lead:j==0 ? 4 : 0,source:clones[j],target:t)
                    .Spread(10,t);
            }
            Optical(s,186.5,separate,group,rng);
            s.Hit(193.5,"拜火圣礼",18566,All(donut),"进入月环内侧",source:clones[0],tolerance:7.5)
                .Donut(donut,8);
            for(int i=0;i<3;i++) s.Hide(195,clones[i]);
            s.Place(198.5,0,C,0);
        }

        private static void Punishment(Stage s,double at,int mt,bool share)
        {
            var prep=Slots(i=>i==mt || share && i<2 ? P(0,-6) : P(0,6));
            s.Hit(at,"加重诛罚",18578,prep,share ? "双坦共同分摊三连击" : Role(mt)+" 无敌单吃三连击",cast:3);
            double[] offsets={3.1,4.2,5.3};
            for(int i=0;i<3;i++)
                s.Hit(at+offsets[i],"加重诛罚 "+(i+1)+"/3",18579,prep,"三连结束后换坦",target:mt)
                    .Stack(mt,4,share ? 2 : 1);
            var swap=Slots(i=>i==1-mt ? P(0,-6) : P(0,6));
            s.Hit(at+9.2,"诛罚",18577,swap,Role(1-mt)+" 接仇单吃，其余去背后",target:1-mt,cast:5)
                .Spread(5,1-mt);
        }

        private static void Almighty(Stage s,double at,Random rng)
        {
            // Same three 8m grids as the local P4 drill. Pick an adjacent
            // third-to-first pair so the dogleg never cuts through wave two.
            string[] grid={"02120","11202","20001","10122","01210"};
            int[] order=Shuffle(rng,0,1,2);
            var groups=order.Select(n=>(from r in Enumerable.Range(0,5)
                from c in Enumerable.Range(0,5) where grid[r][c]-'0'==n
                select P(8*c-16,8*r-16)).ToArray()).ToArray();
            var plan=(from start in groups[2] from end in groups[0]
                where Dist(start,end)==8 && Dist(start,C)<19 && Dist(end,C)<19
                orderby start.Y+end.Y descending, Dist(start,C)+Dist(end,C)
                select new {start,end}).First();
            // Match P4神圣大审判: first telegraph starts 6.1 s after the
            // main cast begins, the same cells explode 8 s later.
            double showAt=at-3+6.1;
            double boomAt=showAt+8;
            s.Hit(at,"神圣大审判",18574,hint:"记住第一批与相邻的第三批，先站三再进一",cast:3);
            for(int i=0;i<3;i++)
            {
                foreach(var point in groups[i])
                    s.Hit(showAt+1.5+2*i,"预告 "+(i+1),18575,lead:point==groups[i][0] ? 1.5 : 0,cast:1.5).Ground(point);
            }
            for(int i=0;i<3;i++)
            {
                var now=i==0 ? plan.start : plan.end;
                var b=s.Hit(boomAt+2*i,"神圣大审判 "+(i+1),18576,All(now),
                    i==0 ? "站第三批，第一批炸完后移动" : "站第一批已炸过的位置",tolerance:2)
                    .Ground(groups[i][0]);
                foreach(var point in groups[i]) b.Circle(point,6);
                foreach(var point in groups[i].Skip(1))
                    s.Hit(boomAt+2*i,"审判落点",18576,lead:0).Ground(point);
            }
            int focus=rng.Next(8);
            s.Hit(boomAt+5,"株连",18580,All(plan.end),"留在安全格，八人分摊",target:focus,cast:5)
                .Stack(focus,6,8);
        }
    }
}
