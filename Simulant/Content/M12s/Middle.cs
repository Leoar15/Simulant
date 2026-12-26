using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.M12s
{
    internal sealed partial class M12Plan
    {
        // 4A1 标点，位置按绝对北计算。影子在半径 14m，B/D 的回溯分摊圈覆盖半径 11m 的标点。
        private static readonly Vector2[] Shadows = {
            P(0,-14),P(9.9f,-9.9f),P(14,0),P(9.9f,9.9f),
            P(0,14),P(-9.9f,9.9f),P(-14,0),P(-9.9f,-9.9f)
        };
        private static readonly Vector2[] Sources = {
            P(0,-10),P(8.66f,-5),P(8.66f,5),P(0,10),P(-8.66f,5),P(-8.66f,-5),Center
        };
        private static readonly string[] SourceNames = { "正北","东北","东南","正南","西南","西北","场中" };
        private const string ClockFace = "A1B2C3D4";
        private static readonly int[] WaveBaits = { 1,2,6,7 };
        private static readonly int[] Bursts = { 3,4,5 };
        private static readonly Vector2 NorthJump = P(0,-11);
        private static Vector2[] BySlot(Func<int,Vector2> at) => Enumerable.Range(0,8).Select(at).ToArray();
        private static bool OnB(int s) => s<2 || s==4 || s==5;
        private static bool InFan(Vector2 from, float heading, Vector2 p, double halfAngle)
        {
            Vector2 d=p-from;
            return d.LengthSquared()<.001 || d.X*Math.Sin(heading)+d.Y*Math.Cos(heading)>=d.Length()*Math.Cos(halfAngle*Math.PI/180);
        }

        private static void MiddleEffect(M12View v,int actor,uint action,Vector2 where,float heading=0)
        {
            v.Place(actor,where,heading);
            v.Hit(actor,action,where,heading);
        }

        internal void Second()
        {
            // clock[职业] = 影子方位，slot[方位] = 职业。七根技能线锁定后，按攻略分工继续回溯，防止个人失误中断练习。
            int[] clock=Enumerable.Range(0,8).OrderBy(i=>Rng.Next()).ToArray();
            int[] slot=Enumerable.Range(0,8).Select(i=>Array.IndexOf(clock,i)).ToArray();
            int mine=clock[Self];
            At(82,"二运开始",v=>v.Place(-1,Center,(float)Math.PI));
            Step(82.1,90,"模仿细胞集合",BySlot(i=>P(i%4-1.5f,i/4+.6f)),0,"二运　看自己的影子连线",cue:"二运　模仿细胞");
            BossCast(89,3,0xB4E1,"模仿细胞");
            for(int i=0;i<4;i++)
            {
                int pair=i;
                At(92.6+pair*1.65,"打印影子 "+ClockFace[i]+ClockFace[i+4],v=>{
                    foreach(int id in new[]{pair,pair+4})
                        v.Place(id,Shadows[id],Face(Shadows[id],Center));
                });
            }
            At(99.8,"确认影子",v=>{
                for(int i=0;i<8;i++)v.Tether(i,slot[i],0x175);
            });
            Step(100,104.9,"认影子",BySlot(i=>Vector2.Lerp(Center,Shadows[clock[i]],.45f)),0,
                "你的影子在 "+ClockFace[mine]+"，记住位置",cue:"你的影子　"+ClockFace[mine]);
            At(103,"记录影子",v=>{
                for(int i=0;i<8;i++){v.Untether(i,0x175);}
            });
            BossCast(103.1,3,0xB4D8,"自我复制");
            SecondLines(slot,mine);
            SecondJump(clock,slot,mine);
            SecondReplay(clock,slot,mine);
        }

        private void SecondLines(int[] slot,int mine)
        {
            // 同类小怪按从 A 起顺时针排序。顺检含 A，逆检不含 A。图标对应 16F 扇、170 圈、171 分摊。
            var kind=new uint[]{0x16F,0x16F,0x170,0x170,0x171,0x171}.OrderBy(_=>Rng.Next()).Concat(new[]{0x176u}).ToArray();
            var holder=slot.OrderBy(_=>Rng.Next()).Take(7).ToArray();
            var take=new[]{6,Array.IndexOf(kind,0x16Fu),Array.IndexOf(kind,0x171u),Array.IndexOf(kind,0x170u),
                -1,Array.LastIndexOf(kind,0x170u),Array.LastIndexOf(kind,0x171u),Array.LastIndexOf(kind,0x16Fu)};
            var job=new[]{"接本体线","A 顺接扇形","A 顺接分摊","A 顺接大圈","不接线","A 逆接大圈","A 逆接分摊","A 逆接扇形"};
            Func<int,int> actor=i=>i==6?-1:34+i;
            At(108,"六等分分身",v=>{
                for(int i=0;i<6;i++) v.Place(actor(i),Sources[i],Face(Sources[i],Center));
            });
            At(114.5,"七根机制线",v=>{
                for(int i=0;i<7;i++)v.Tether(actor(i),holder[i],kind[i]);
            });
            int goal=take[mine];
            // 隐藏他人连线后，仍需看得到各分身发出的线型。仅列出随机排列，不指定接哪根。
            string lines=string.Join("、",kind.Take(6).Select(id=>id==0x16F?"扇形":id==0x170?"大圈":"分摊"));
            Step(114.56,122.4,"接线",BySlot(s=>{
                int a=take[Array.IndexOf(slot,s)];
                return a<0 ? P(0,5.5f) : Vector2.Lerp(Sources[a],Center,.055f);
            }),0,ClockFace[mine]+" 影子　"+job[mine]+(goal<0?"":"，贴近"+SourceNames[goal]),
                cue:ClockFace[mine]+" 影子　分身线从北顺时针："+lines);
            // 靠近发线端可换线。所有权独立更新；锁定时检查本人是否多接、少接或接错。
            for(int tick=0;tick<32;tick++)
                At(114.72+.245*tick,"接线检查",v=>{
                    var pos=v.Pos;
                    for(int i=0;i<7;i++)
                    {
                        int closest=holder[i];
                        float dist=Math.Min(2.15f,Vector2.Distance(pos[closest],Sources[i]));
                        for(int s=0;s<8;s++)
                        {
                            float d=Vector2.Distance(pos[s],Sources[i]);
                            if(d+.05f<dist){closest=s;dist=d;}
                        }
                        if(closest==holder[i])continue;
                        v.Untether(actor(i),kind[i]); holder[i]=closest; v.Tether(actor(i),closest,kind[i]);
                    }
                });
            At(122.49,"线锁定",v=>{
                bool wrong=false;
                for(int i=0;i<7;i++)
                {
                    wrong|=(goal==i)!=(holder[i]==Self);
                    v.Untether(actor(i),kind[i]);
                    v.Tether(actor(i),slot[Array.IndexOf(take,i)],0x175);
                }
                if(wrong)v.Fail("连线不符，"+ClockFace[mine]+" 影子应"+job[mine]);
            });
            At(128.25,"落火飞溅断线",v=>{
                for(int i=0;i<7;i++) v.Untether(actor(i),0x175);
            });
        }

        private void SecondJump(int[] clock,int[] slot,int mine)
        {
            // 图 20/22。以 A 为跳跃中心，水波四人靠北墙，南侧无连线者必须最远。
            var jump=new[]{NorthJump,P(2.35f,-18.6f),P(6.8f,-16.7f),P(18.3f,3.2f),
                P(0,18.6f),P(-18.3f,3.2f),P(-6.8f,-16.7f),P(-2.35f,-18.6f)};
            var aim=new[]{"A 点引跳","北偏右引炎波","东北引炎波","东偏南放大圈","最南引大圈","西偏南放大圈","西北引炎波","北偏左引炎波"};
            BossCast(122.7,5.7,0xB4E3,"落火飞溅",(float)Math.PI);
            Step(122.55,128.4,"落火飞溅",BySlot(s=>jump[clock[s]]),1.95f,ClockFace[mine]+" 影子　"+aim[mine],
                cue:ClockFace[mine]+" 影子　"+(mine==0?"本体线":mine==4?"无线":mine==1||mine==7?"扇形线":mine==2||mine==6?"分摊线":"大圈线"));
            At(126.6,"引跳落点",v=>v.Ring(NorthJump,5,1.8));
            At(128.55,"炎波锁向",v=>{
                v.Place(-1,NorthJump,(float)Math.PI);
                MiddleEffect(v,8,0xB4E4,NorthJump);
                var pos=v.Pos;
                var nearest=Enumerable.Range(0,8).Where(s=>s!=slot[0]).OrderBy(s=>Vector2.DistanceSquared(pos[s],NorthJump)).Take(4);
                if(nearest.Contains(Self)!=WaveBaits.Contains(mine))v.Fail("炎波由 B、1、4、D 影子在北侧引导");
                foreach(int k in WaveBaits)v.Cone(NorthJump,Face(NorthJump,pos[slot[k]]),15,50,.75);
            });
            At(129.3,"四道炎波",v=>{
                var pos=v.Pos;
                foreach(int k in WaveBaits)
                    MiddleEffect(v,8+k,0xB4E5,NorthJump,Face(NorthJump,pos[slot[k]]));
            });
            At(130.6,"三枚大圈",v=>{
                var pos=v.Pos;
                if((mine==4)!= (Enumerable.Range(0,8).OrderByDescending(s=>Vector2.DistanceSquared(pos[s],NorthJump)).First()==Self))
                    v.Fail("最远的 C 影子要在正南引大圈");
                if(Bursts.Any(k=>k!=mine && Vector2.Distance(pos[Self],pos[slot[k]])<20))v.Fail("进入其他人的大圈");
                foreach(int k in Bursts)
                {
                    var impact=pos[slot[k]];
                    MiddleEffect(v,8+k,0xB4E7,impact);
                    v.Ring(impact,20,ImpactSeconds);
                }
            });
            var east=P(7.6f,-8.4f);var west=P(-7.6f,-8.4f);
            Step(130.65,136.2,"四人分摊",BySlot(s=>{
                int k=clock[s];var p=k<4?east:west;
                return p+new Vector2((k%4-1.5f)*.55f,k==1||k==7?-1.6f:.4f);
            }),0, (mine<4?"A1B2 去 1":"C3D4 去 4")+" 分摊"+(mine==1||mine==7?"，靠北朝外喷扇形":""));
            At(136.2,"重猛击",v=>{
                var pos=v.Pos;
                foreach(int id in new[]{2,6})
                {
                    var impact=pos[slot[id]];
                    MiddleEffect(v,8+id,0xB4E8,impact);
                    v.Ring(impact,5,ImpactSeconds,true);
                }
                int anchor=slot[mine<4?2:6];
                if(Vector2.Distance(pos[Self],pos[anchor])>5 || Vector2.Distance(pos[Self],mine<4?east:west)>5)
                    v.Fail("未进入本组重猛击分摊");
                foreach(int k in new[]{1,7})v.Turn(slot[k],(float)Math.PI);
                for(int i=0;i<6;i++)v.Hide(34+i);
            });
            float kickHeading=Rng.Next(2)==0?1.27f:-1.27f;
            BossCast(136.6,5,0xB527,"蛇踢",kickHeading);
            At(137.5,"扇形锁向",v=>{
                var pos=v.Pos;
                foreach(int k in new[]{1,7})
                {
                    int s=slot[k];float h=v.Heading(s);
                    v.Cone(pos[s],h,30,50,.6);MiddleEffect(v,8+k,0xB4EA,pos[s],h);
                    if(s==Self && (Math.Cos(h)>0 || Enumerable.Range(0,8).Any(j=>s!=j && InFan(pos[s],h,pos[j],15))))
                        v.Fail("扇形要面向北侧场外，避开队友");
                    MiddleEffect(v,16+k,0xB4EB,pos[s],h);
                }
            });
            var safe=NorthJump-new Vector2((float)Math.Sin(kickHeading),(float)Math.Cos(kickHeading))*4.5f;
            Step(138.06,141.6,"躲蛇踢",BySlot(i=>safe+new Vector2(i%4-1.5f,i/4-.5f)),0,
                kickHeading>0?"蛇踢　去左后方":"蛇踢　去右后方");
            At(141.6,"蛇踢结算",v=>{
                if(InFan(NorthJump,kickHeading,v.Pos[Self],90))v.Fail("蛇踢打首领正面半场");
                v.Cone(NorthJump,kickHeading,180,40,ImpactSeconds);
            });
        }

        private void SecondReplay(int[] clock,int[] slot,int mine)
        {
            bool near=Rng.Next(2)==0;
            var replay=new[]{P(5.3f,-9),P(2.5f,-18.9f),P(6.8f,-16.3f),P(9.8f,-8.6f),
                P(-5.3f,-9),P(-9.8f,-8.6f),P(-6.8f,-16.3f),P(-2.5f,-18.9f)};
            At(145,"影子重现",v=>{
                for(int i=0;i<8;i++)v.Place(i,Shadows[i],Face(Shadows[i],Center));
                v.Place(-1,NorthJump,(float)Math.PI);
            });
            BossCast(148.8,3,0xB4EC,"时空重现",(float)Math.PI);
            Step(151.85,160,"回溯 AC",BySlot(s=>replay[clock[s]]),2.2f,ClockFace[mine]+" 影子　"+
                (WaveBaits.Contains(mine)?"北侧再引炎波":mine==0||mine==4?"贴目标圈分摊":"1 / 4 偏外分摊"));
            BossCast(155,5,near?0xB52Eu:0xB52Fu,near?"近界阴怒":"远界阴怒",(float)Math.PI);
            At(157,"阴怒波提示",v=>{
                v.Hint((near?"打最近两人":"打最远两人")+"，A 和 2、C 和 3 两两分摊",near?"打最近两人":"打最远两人");
            });
            At(160,"AC 还原",v=>{
                var pos=v.Pos;
                v.Hit(0,0xB4ED,Shadows[0]);v.Hit(4,0xB4EE,Shadows[4]);
                v.Ring(Shadows[0],5,ImpactSeconds);v.Ring(Shadows[4],20,ImpactSeconds);
                if(Vector2.Distance(pos[Self],Shadows[0])<=5 || Vector2.Distance(pos[Self],Shadows[4])<=20)
                    v.Fail("AC 回溯，离开 A 钢铁和 C 大圈");
                var order=Enumerable.Range(0,8).OrderBy(s=>Vector2.DistanceSquared(pos[s],NorthJump)).ToArray();
                var targets=near?order.Take(2):order.Skip(6);
                bool shouldBait=near ? (mine==0||mine==4) : (mine==3||mine==5);
                if(targets.Contains(Self)!=shouldBait)v.Fail(near?"A、C 影子应最近":"2、3 影子应最远");
                foreach(int s in targets)v.Ring(pos[s],6,1.3,true);
                foreach(int k in WaveBaits)v.Cone(Shadows[0],Face(Shadows[0],pos[slot[k]]),15,50,1.5);
            });
            At(161.3,"阴怒波",v=>{
                var pos=v.Pos;
                foreach(int k in near?new[]{0,4}:new[]{3,5})
                    MiddleEffect(v,8+k,0xB530,pos[slot[k]]);
                int partner=mine==0?3:mine==3?0:mine==4?5:mine==5?4:-1;
                if(partner>=0 && Vector2.Distance(pos[Self],pos[slot[partner]])>6)v.Fail("阴怒波，未与搭档分摊");
            });
            At(161.5,"炎波重现",v=>{
                var pos=v.Pos;
                foreach(int k in WaveBaits)MiddleEffect(v,8+k,0xB8E1,Shadows[0],Face(Shadows[0],pos[slot[k]]));
                MiddleEffect(v,16,0xBBE3,Shadows[4]); v.Hide(0); v.Hide(4);
            });
            // 后三轮的朝向和大圈中心来自影子，不能沿用玩家上一轮的朝向或当前站位。
            void ReplayPair(int cone,int circle,double cast)
            {
                float h=Face(Shadows[cone],Center);
                At(cast,"回溯 "+ClockFace[cone]+ClockFace[circle],v=>{
                    v.Hit(cone,0xB4F1,Shadows[cone],h);v.Hit(circle,0xB4EE,Shadows[circle]);
                });
                At(cast+1.3,"回溯大圈",v=>{
                    MiddleEffect(v,8+circle,0xBBE3,Shadows[circle]);
                    if(Vector2.DistanceSquared(v.Pos[Self],Shadows[circle])<=400)v.Fail(ClockFace[circle]+" 影子大圈");
                    v.Ring(Shadows[circle],20,ImpactSeconds);
                });
                At(cast+1.8,"回溯扇形",v=>{
                    MiddleEffect(v,8+cone,0xB922,Shadows[cone],h);
                    if(InFan(Shadows[cone],h,v.Pos[Self],15))v.Fail(ClockFace[cone]+" 影子扇形");
                    v.Cone(Shadows[cone],h,30,50,ImpactSeconds);
                    v.Hide(cone); v.Hide(circle);
                });
            }
            Step(161.54,165.18,"13 回溯",BySlot(i=>P(OnB(i)?7.8f:-7.8f,-11.25f)),0,
                "13 回溯　先留北，再去 "+(OnB(Self)?"B 点":"D 点"));
            ReplayPair(1,5,163.9);
            At(165.93,"双塔预警",v=>{
                v.Place(-1,P(8,-7),.55f);
                v.Ring(Shadows[2],5,3.47,true);v.Ring(Shadows[6],5,3.47,true);
            });
            Step(165.95,169.4,"BD 分摊",BySlot(i=>P(OnB(i)?12.4f:-12.4f,-.8f)),0,
                "B 点坦近，D 点奶远");
            At(169.4,"BD 分摊判定",v=>{
                foreach(int k in new[]{2,6}){MiddleEffect(v,8+k,0xBE5D,Shadows[k]);v.Hide(k);}
                if(Vector2.DistanceSquared(v.Pos[Self],Shadows[OnB(Self)?2:6])>25)v.Fail("BD 分摊按职业分组");
            });
            Step(169.45,173.1,"24 回溯",BySlot(s=>P(OnB(s)?6:-6,-11.3f)),0,"24 回溯　回北避开东南大圈");
            ReplayPair(7,3,171.9);
            At(174,"二运结束",v=>v.Place(-1,Center,(float)Math.PI));
            Step(174.05,176,"回中",BySlot(s=>P(OnB(s)?2:-2,-4)),0,"回中准备变异细胞");
        }

        private static readonly string[] BallColor={"蓝","绿","紫","橙"};
        private static Vector2 Hole(int side) => P(side==0?-10:10,0);
        private static string HoleMark(int side) => side==0?"D":"B";
        private static int OrbId(int side,int color) => 26+2*color+side;
        // 蓝紫和绿橙各占一条对角线。近球半径 6，远球半径 12，倾角取自本地 ACT 场地坐标。
        private static Vector2 OrbOffset(int color,bool near,bool swap)
        {
            float x=near?3.44f:5.07f,y=near?4.91f:10.88f;
            bool north=color>=2;
            bool west=(color==1||color==2)^swap;
            return new Vector2(west?-x:x,north?-y:y);
        }

        internal void Third()
        {
            // 本攻略为蓝 TN 撞上、蓝 DPS 撞下的 2+2。蓝 T 接一仇，状态互换后交给另一位。
            var blue=new bool[8];
            blue[Rng.Next(2)]=true; blue[2+Rng.Next(2)]=true;
            foreach(int d in Enumerable.Range(4,4).OrderBy(_=>Rng.Next()).Take(2))blue[d]=true;
            int early=Rng.Next(2), pair=Rng.Next(2);
            int firstDonut=pair==1?early:1-early;
            bool near=Rng.Next(2)==0;
            At(176.02,"三运开始",v=>v.Place(-1,Center,(float)Math.PI));
            Step(176.1,182,"三运准备",BySlot(i=>P(i%4-1.5f,(i/4)*2-1)),0,"三运　变异细胞",cue:"三运　变异细胞");
            BossCast(181.5,3,0xB505,"变异细胞",(float)Math.PI);
            At(186.2,"第一组变异细胞",v=>{
                for(int s=0;s<8;s++)v.Status(s,(ushort)(blue[s]?0x12A3:0x12A1),17);
                v.Hint((blue[Self]?"蓝 β　准备撞球":"红 α　避开所有球")+"，"+(blue[0]?"MT":"ST")+" 接一仇",blue[Self]?"蓝 β":"红 α");
            });
            BossCast(187.7,3,0xB4FB,"魔力球",(float)Math.PI);
            ThirdBalls(blue,early,pair);
            At(203.25,"细胞变异",v=>{
                for(int s=0;s<8;s++)v.Status(s,0x12A2,2);
                v.Hint("变异换色，"+(blue[0]?"ST":"MT")+" 接一仇，回中避开其余碎片","变异换色");
            });
            At(205.25,"第二组变异细胞",v=>{
                for(int s=0;s<8;s++)v.Status(s,(ushort)(blue[s]?0x12A1:0x12A3),28);
            });
            Step(203.4,208,"躲球回中",BySlot(s=>P(0,s<4?-2:2)),0);
            BossCast(215,3,0xB500,"魔力球苏醒",(float)Math.PI);
            ThirdDodge(211.6,219.8,firstDonut);
            ThirdDodge(219.88,224.9,1-firstDonut);
            // 踩第二轮安全区时已开始远近读条，蓝组、红组按新颜色处理。
            var boss=P(firstDonut==0?4:-4,-3.5f);
            At(224.1,"首领跟进",v=>v.Place(-1,boss,(float)Math.PI));
            BossCast(224.2,5,near?0xB52Bu:0xB52Cu,near?"阴界近景":"阴界远景",(float)Math.PI);
            string outlook=near?"阴界近景":"阴界远景";
            At(224.25,outlook+"　先躲第二轮",v=>v.Hint(outlook+"　先躲第二轮",outlook+"　"+(blue[Self]?"红 α":"蓝 β")));
            var approach=BySlot(s=>boss+new Vector2((s%4-1.5f)*.55f,(blue[s]!=near?0:10)+s/4*.6f));
            Step(225,229.2,"阴界四人分摊",approach,0,(blue[Self]?"现在红 α　避开分摊":"现在蓝 β　四人分摊")+
                (blue[Self]!=near?"，进首领脚下":"，去南侧远离首领"));
            var locked=boss;
            At(229.2,"阴界波锁定",v=>{
                var pos=v.Pos;
                int target=Enumerable.Range(0,8).OrderBy(i=>(near?1:-1)*Vector2.DistanceSquared(pos[i],boss)).First();
                locked=pos[target]; v.Ring(locked,6,1.3,true);
                if(target==Self && blue[Self])v.Fail("红色不能引导阴界波");
            });
            At(230.5,"阴界波",v=>{
                MiddleEffect(v,8,0xB52D,locked);
                if((Vector2.Distance(v.Pos[Self],locked)<=6)==blue[Self])
                    v.Fail(blue[Self]?"红 α 不能吃分摊":"蓝 β 必须吃分摊");
            });
            BossCast(232.3,5,0xB528,"境中奇焰",(float)Math.PI);
            At(233.4,"变异细胞结束",v=>MiddleEffect(v,8,0xB507,boss));
            At(237.7,"拉回场中",v=>v.Place(-1,Center,(float)Math.PI));
            AddSobat(241.55);
        }

        private void ThirdBalls(bool[] blue,int early,int pair)
        {
            var swap=new[]{Rng.Next(2)==0,Rng.Next(2)==0};
            int hitSide=1-early;
            var origin=new Vector2[8];
            var end=new double[8];
            for(int i=0;i<8;i++)
            {
                int side=i/4,c=i%4;
                bool close=side==early && c%2==pair;
                origin[i]=Hole(side)+OrbOffset(c,close,swap[side]);
                end[i]=close?204.55:207.55;
            }
            At(194,"东西黑洞",v=>{
                for(int i=0;i<2;i++)v.Place(24+i,Hole(i));
            });
            At(194.65,"八色碎片",v=>{
                for(int i=0;i<8;i++)v.Place(OrbId(i/4,i%4),origin[i],Face(origin[i],Hole(i/4)));
            });
            var stop=BySlot(s=>blue[s]?origin[4*hitSide+pair+(s<4?2:0)]:P(0,s<4?-1.2f:1.2f));
            string job=blue[Self]? (Self<4?"上半场撞":"下半场撞")+BallColor[pair+(Self<4?2:0)]+"球":"留场中别碰球";
            Step(194.8,201.65,"撞球准备",stop,0,"近球在 "+HoleMark(early)+"　去另一侧 "+HoleMark(hitSide)+" 撞同色对角，"+job);
            // 采样移动中的球。有人近身触发，半径 5 米内分摊，记录错碰；漏撞后按攻略顺序继续以便练习下一轮。
            var touched=new bool[8];
            bool wrong=false,received=false;
            for(int j=0;j<=46;j++)
            {
                double t=201.5+.2*j;
                At(t,"碎片移动与接触",v=>{
                    var pos=v.Pos;
                    for(int i=0;i<8;i++)
                    {
                        int side=i/4,c=i%4,id=OrbId(side,c);
                        bool required=side==hitSide && c%2==pair;
                        double travel=t-201.5-(required?Math.Min(3,t-201.5):0);
                        if(travel>=end[i]-201.5)continue;
                        var p=Vector2.Lerp(origin[i],Hole(side),(float)(travel/(end[i]-201.5)));
                        if(travel>0)v.Place(id,p,Face(p,Hole(side)));
                        if(touched[i])continue;
                        float d=Vector2.Distance(pos[Self],p);
                        if(!required)
                        {
                            if(d<=1.5f && !wrong){wrong=true; v.Fail("误撞了"+HoleMark(side)+" 侧的"+BallColor[c]+"球");}
                            continue;
                        }
                        if(t>203.2 || !pos.Any(q=>Vector2.DistanceSquared(q,p)<=4))continue;
                        touched[i]=true;
                        MiddleEffect(v,8+i,0xB4FE,p);v.Ring(p,5,.85);
                        if(d>5)continue;
                        if(blue[Self] && (Self<4)==(c>=2))received=true;
                        else if(!wrong){wrong=true; v.Fail("红 α 避开碎片，蓝 TN 撞上、蓝 DPS 撞下");}
                    }
                });
            }
            At(203.2,"撞球检查",v=>{
                if(blue[Self] && !received && !wrong)v.Fail("未参与指定的双人撞球");
                MiddleEffect(v,17,0xB507,Center);
            });
            for(int i=0;i<8;i++)
            {
                int side=i/4,c=i%4,id=OrbId(side,c);
                double arrival=end[i]+(side==hitSide && c%2==pair?3:0);
                At(arrival,"黑洞吸收"+BallColor[c],v=>{v.Hit(id,0xB4FF,Hole(side));v.Hide(id);});
            }
        }

        private void ThirdDodge(double start,double hit,int donut)
        {
            var safe=Hole(donut);var unsafeSide=Hole(1-donut);
            Step(start,hit,"黑洞判定",BySlot(s=>safe+new Vector2(.35f*(s%4-1.5f),s<4?-3.4f:3.4f)),0,
                "去 "+HoleMark(donut)+" 点黑洞正上或正下，避开横向扇形");
            At(hit-2,"月环、钢铁和十字扇形",v=>{
                v.Ring(safe,5,2,true);v.Ring(unsafeSide,8,2);
                foreach(float h in new[]{0f,(float)Math.PI})
                {
                    v.Cone(safe,h+(float)Math.PI/2,120,40,2);
                    v.Cone(unsafeSide,h,120,40,2);
                }
            });
            At(hit,"黑洞爆发",v=>{
                var p=v.Pos[Self];
                MiddleEffect(v,8,0xB501,unsafeSide);MiddleEffect(v,9,0xB502,safe);
                bool hitCone=false;
                for(int i=0;i<2;i++)
                {
                    float h=i*(float)Math.PI;
                    MiddleEffect(v,10+i,0xB503,unsafeSide,h);
                    MiddleEffect(v,12+i,0xB504,safe,h+(float)Math.PI/2);
                    hitCone|=InFan(unsafeSide,h,p,60)||InFan(safe,h+(float)Math.PI/2,p,60);
                }
                if(hitCone || Vector2.DistanceSquared(p,safe)>25 || Vector2.DistanceSquared(p,unsafeSide)<=64)
                    v.Fail("黑洞攻击，安全区在 "+HoleMark(donut)+" 上下");
            });
            if(hit>220)At(hit+.05,"收回黑洞",v=>{v.Hide(24);v.Hide(25);});
        }
    }
}
