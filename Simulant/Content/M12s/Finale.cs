using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.M12s
{
    internal sealed partial class M12Plan
    {
        // 国服 4A1「盗火改」。影子编号、接线编号和小队是三种独立的分组。
        // 0..7 从北顺时针。塔位按 2 月 14 日的 ACT 261，判定时间对照 20/21/22 及国服时间轴。
        internal sealed class Dream
        {
            internal const string Marks = "A1B2C3D4";
            internal const uint Wind = 2015013, Dark = 2015014, Earth = 2015015, Fire = 2015016;
            internal readonly int[] Shadow = Enumerable.Range(0,8).ToArray(), Line = new int[8];
            internal readonly bool CardFirst, VerticalA, CardStack, LightSupport, WindAtLeft, AbsorbA, WestSafe;
            internal bool Sides => VerticalA == AbsorbA;
            internal int SafeSign => WestSafe ? -1 : 1;
            internal static int Side(int slot) => (slot & 1) == 0 ? -1 : 1;
            internal static bool Front(int slot) => (slot & 2) == 0;
            internal static bool StoresStack(int mark) => mark==0 || mark==2 || mark==5 || mark==7;
            internal static bool Cardinal(int mark) => (mark&1)==0;
            internal bool IsStack(int mark) => Cardinal(mark)==CardStack;
            internal bool IsLight(int slot) => (slot<4)==LightSupport;
            internal string Knife => VerticalA ? "A 上下刀，1、4 点安全" : "C 上下刀，2、3 点外躲钢铁";
            internal string Replay => CardFirst ? "正点先，MT 组 A → 4，ST 组 B → 3" : "斜点先，MT 组 4 → A，ST 组 3 → B";
            internal string Pattern => CardStack ? "摊、13 出、摊、24 出" : "AC 出、摊、BD 出、摊";
            internal string Portal => (WestSafe ? "D 岛" : "B 岛") + (Sides ? "两侧安全" : "目标圈安全");

            internal Dream(Random rng)
            {
                CardFirst=rng.Next(2)==0; VerticalA=rng.Next(2)==0; CardStack=rng.Next(2)==0;
                LightSupport=rng.Next(2)==0; WindAtLeft=rng.Next(2)==0;
                AbsorbA=rng.Next(2)==0; WestSafe=rng.Next(2)==0;
                for(int i=7;i>0;i--)
                {
                    int j=rng.Next(i+1), n=Shadow[i]; Shadow[i]=Shadow[j]; Shadow[j]=n;
                }
                for(int i=0;i<8;i++)
                    Line[i]=IsStack(Shadow[i])==StoresStack(Shadow[i]) ? Shadow[i] : Shadow[i]^1;
            }

            internal static Vector2 Clock(int mark,float radius)
            {
                double theta=mark*Math.PI/4;
                return P((float)Math.Sin(theta)*radius,-(float)Math.Cos(theta)*radius);
            }

            internal static Vector2 Island(int side) => P(side*14,0);
            internal static bool OnIsland(Vector2 p, int side) => Vector2.DistanceSquared(p,Island(side))<=100;
            internal static Vector2 Pre(int i)
            {
                int side=Side(i);
                return P(side*(Front(i)?9.7574f:18.2426f), side*(i<4?4.2426f:-4.2426f));
            }
            internal uint Kind(Vector2 p)
            {
                bool left=p.X<100 ? p.X<86 : p.X<114;
                return left==WindAtLeft ? (p.Y<100 ? Wind : Fire) : (p.Y<100 ? Earth : Dark);
            }
            internal Vector2 Tower(int i)
            {
                var point=Pre(i);
                return (Kind(point)>=Earth)==IsLight(i) ? point : Pre(i^4);
            }
            internal uint Element(int i) => Kind(Tower(i));
            internal Vector2 Soak(int i)
            {
                var tower=Tower(i);
                if(Element(i)==Wind) return tower-new Vector2(Side(i)*1.65f,0);
                if(Element(i)==Dark) return tower+new Vector2(0,1.65f);
                return tower;
            }
            internal string TowerHint(int i)
            {
                var pt=Tower(i);
                string pos=(pt.Y<100)==(Side(i)<0)?"左":"右";
                string kind=Element(i)==Wind?"光风雷，偏向对岛":Element(i)==Dark?"光暗雷，向场外引激光":
                    Element(i)==Fire?"火，热病期间停步":"土，踩完离开石笋";
                return (IsLight(i)?"有光踩单色":"无光踩三色")+"，面向首领"+pos+(Front(i)?"前":"后")+" "+kind;
            }
            // 面朝场中，暗塔最前、吹来的风塔右前。火土只看近战/远程。
            internal Vector2 Ray(int i)
            {
                int s=Side(i);
                switch(Element(i))
                {
                    case Wind: return P(-s*7f,s*6f);
                    case Dark: return P(s*5.6f,0);
                    default: return Front(i)?P(s*8.7f,0):P(s*14f,s*7f);
                }
            }
            internal Vector2 FirstSafe(int slot) => P(Side(slot)*(VerticalA?9:13),VerticalA?-8:7);
            internal static bool InsideFan(Vector2 point,Vector2 origin,bool vertical)
            {
                var d=point-origin;
                return vertical ? Math.Abs(d.Y)>=Math.Abs(d.X) : Math.Abs(d.X)>=Math.Abs(d.Y);
            }
            internal static Vector2 A => P(0,-12);
            internal static Vector2 C => P(0,12);
            internal static Vector2 Kick => P(0,4.5f);
            internal bool FirstHit(Vector2 p) => InsideFan(p,A,VerticalA) || InsideFan(p,C,!VerticalA)
                || Vector2.DistanceSquared(p,Kick)<=100;
            internal Vector2 Round(int slot,int round)
            {
                int mark=Line[slot], side=mark<4?1:-1;
                return (mark&3)==round && !IsStack(mark) ? P(11.4f*side,13.1f) : P(7.85f*side,-7.15f);
            }
            internal static Vector2 Rewind(int slot,bool card)
            {
                // 影子半径 14，钢铁半径 20。向远离另两个影子的方向偏约两米。
                bool west=Side(slot)<0;
                if(card) return west?P(2.2f,-14):P(14,-2.2f);
                return P(-11.5f,west?-9.9f:9.9f);
            }
            internal Vector2 LastIsland(int i) => Sides ? P(SafeSign*13f,Side(i)*5.2f) : P(SafeSign*7f,0);
            internal Vector2 LastDodge(int i) => Sides ? P(Side(i)*8f,-8.5f) : Center;
        }

        private static Vector2[] DreamTargets(Func<int,Vector2> point) => Enumerable.Range(0,8).Select(point).ToArray();
        private static void DreamHide(M12View v)
        {
            for(int i=0;i<8;i++) v.Hide(i);
        }

        // 257 场景组 1 在读条时切换，约 1.3 秒后显示下一场地。
        private void Projection(double time,bool blue)
        {
            BossCast(time,4,0xBBE2,"心象投影");
            At(time,"投影开始",v=>{ if(blue)v.Map(1,64,32);else v.Map(1,1024,512); });
            At(time+5.25,"切换场地",v=>{ if(blue)v.Map(1,256,128);else v.Map(1,16,2048); });
        }

        private static void DreamSplit(M12View v,bool enter)
        {
            if(enter){ v.Map(0x21,64,512); v.Map(0x20,4,8); }
            else { v.Map(0x21,1,256); v.Map(0x20,1,2); }
        }
        private static void DreamFanHit(M12View v,Vector2 origin,bool vertical,int actor)
        {
            float heading=vertical?0:(float)Math.PI/2;
            v.Hit(actor,0xB516,origin,heading);
            v.Hit(actor+1,0xB516,origin,heading-(float)Math.PI);
            v.Cone(origin,heading,90,60,ImpactSeconds);
            v.Cone(origin,heading-(float)Math.PI,90,60,ImpactSeconds);
        }
        private static void DreamKickHit(M12View v,Vector2 origin,int actor)
        {
            v.Hit(actor,0xBE95,origin);
            v.Ring(origin,10,ImpactSeconds);
        }
        private static void DreamTriple(M12View v)
        {
            v.Place(0,Dream.A); v.Place(1,Dream.C); v.Place(2,Dream.Kick);
        }

        internal void Finale()
        {
            var d=new Dream(Rng);
            if(!LateStart)
            {
                At(260,"四运准备",v=>v.Place(-1,Center,(float)Math.PI));
                BossCast(265.3,5,0xB509,"境中奇梦");
                At(271.5,"绿色场地",v=>v.Map(1,16,8));
                DreamShadows(d);
                DreamFirstSplit(d);
                DreamRounds(d);
            }
            DreamTowers(d);
            DreamRewinds(d);
            DreamEnrage();
        }

        private void DreamShadows(Dream d)
        {
            BossCast(273.5,3,0xB4E1,"模仿细胞");
            for(int k=0;k<2;k++)
            {
                bool card=k==0?d.CardFirst:!d.CardFirst;
                At(277.7+2.1*k,card?"正点影子":"斜点影子",v=>{
                    for(int i=card?0:1;i<8;i+=2)
                    {
                        var p=Dream.Clock(i,14);
                        v.Place(i,p,Face(p,Center));
                        v.Ring(p,1.6f,1.8,true);
                    }
                    if(card==d.CardFirst)v.Hint(d.Replay,d.CardFirst ? "正点先" : "斜点先");
                });
            }
            int shadow=d.Shadow[Self], line=d.Line[Self];
            string what=Dream.StoresStack(shadow)?"分摊":"大圈";
            string remember="影子 "+Dream.Marks[shadow]+"，稍后接同色"+what;
            At(281.8,"影子初始连线",v=>{
                for(int i=0;i<8;i++)v.Tether(d.Shadow[i],i,0x175);
                v.Hint(remember,"影子 "+Dream.Marks[shadow]+"　"+what);
            });
            Step(281.9,290.9,"认影子",DreamTargets(i=>Dream.Clock(d.Shadow[i],8)),0,hold:291.75);
            Projection(287.7,true);
            At(291.7,"影子暂隐",v=>{
                for(int i=0;i<8;i++)v.Untether(i,0x175);
                DreamHide(v);
            });
            BossCast(294.8,3,0xB4D8,"自我复制·三分身");
            At(299.8,"三分身",DreamTriple);
            Projection(306.3,false);
            At(306.3,"记住上下刀",v=>{
                for(int k=0;k<2;k++)
                {
                    bool vertical=k==0?d.VerticalA:!d.VerticalA;
                    Vector2 source=k==0?Dream.A:Dream.C;
                    float h=vertical?0:(float)Math.PI/2;
                    v.Cast(k,vertical?0xB510u:0xB50Fu,4.7f,source);
                    v.Cast(8+2*k,0xB512,4.7f,source,h);
                    v.Cast(9+2*k,0xB512,4.7f,source,h-(float)Math.PI);
                }
                v.Cast(2,0xB511,4.7f,Dream.Kick);
                v.Hint("记忆："+d.Knife+"，此时不结算",(d.VerticalA?"A":"C")+" 上下刀");
            });
            At(311.55,"隐藏三分身",DreamHide);
            BossCast(313.4,3,0xB4D8,"自我复制·八分身");
            Step(313.4,325.5,"同色接线预站",DreamTargets(i=>{
                int pair=d.Shadow[i]&~1;
                return (Dream.Clock(pair,7)+Dream.Clock(pair+1,7))*.5f;
            }),0,remember,327.81);
            for(int k=0;k<4;k++)
            {
                int mark=k;
                At(319.6+k,"八分身出场",v=>{
                    for(int m=mark;m<8;m+=4){
                        Vector2 p=Dream.Clock(m,10);
                        v.Place(m,p,Face(p,Center));
                    }
                });
            }
            At(327.8,"同色接线",v=>{
                for(int i=0;i<8;i++)
                {
                    int mark=d.Line[i];
                    v.Tether(mark,i,d.IsStack(mark)?0x171u:0x170u);
                }
            });
            Step(327.8,333.9,"接同色"+what+"线",DreamTargets(i=>Dream.Clock(d.Line[i],9)),2.8f,
                "影子 "+Dream.Marks[shadow]+"，接 "+Dream.Marks[line]+" "+what+"线。"+d.Pattern,
                cue:"影子 "+Dream.Marks[shadow]+"　"+Dream.Marks[line]+" "+what+"线");
            Projection(332.1,true);
            At(336.1,"分身线锁定",v=>{
                for(int i=0;i<8;i++)v.Untether(i,d.IsStack(i)?0x171u:0x170u);
                DreamHide(v);
            });
        }

        private void DreamFirstSplit(Dream d)
        {
            Step(334,340.5,"躲上下刀和蛇踢",DreamTargets(d.FirstSafe),0,d.Knife+"。MT 组左，ST 组右");
            At(337.4,"三分身重新出现",DreamTriple);
            At(339.45,"准备分岛",v=>v.Map(0x21,16,32));
            BossCast(339.6,5,0xB4F2,"林德布鲁姆陨石");
            At(340.6,"力量喷涌和蛇踢",v=>{
                var pos=v.Pos[Self];
                DreamFanHit(v,Dream.A,d.VerticalA,8); DreamFanHit(v,Dream.C,!d.VerticalA,10);
                DreamKickHit(v,Dream.Kick,2);
                if(d.FirstHit(pos))v.Fail("吃到力量喷涌或蛇踢，"+d.Knife);
            });
            int side=Dream.Side(Self);
            Step(340.7,347.1,"分岛",DreamTargets(i=>Dream.Island(Dream.Side(i))),0,
                side<0?"MT 组上 D 岛":"ST 组上 B 岛",348.65);
            At(342,"双岛预兆",v=>{
                v.Ring(Dream.Island(-1),10,5.1,true);
                v.Ring(Dream.Island(1),10,5.1,true);
            });
            At(347.1,"林德布鲁姆陨石分岛",v=>{
                if(!Dream.OnIsland(v.Pos[Self],side))v.Fail("未进本组小岛");
                DreamHide(v);
            });
            BossCast(347.6,3,0xB4F3,"陨落");
            At(348.4,"分岛地板",v=>{v.Map(0x21,64,128);v.Map(0x20,4,8);});
            Step(348.6,358.2,"光点名预站",DreamTargets(Dream.Pre),0,"面向首领，坦奶左、DPS 右，坦近前、奶远后",366.35);
            At(351.8,"显示八塔",v=>DreamShowTowers(v,d,14.15));
            BossCast(353.7,3,0xB529,"境中奇奥");
            At(358.2,"境中奇奥光点名",v=>{
                Vector2[] pos=v.Pos;
                bool hit=Vector2.Distance(pos[Self],Dream.Pre(Self))>3;
                for(int i=0;i<8;i++)if(d.IsLight(i))
                {
                    v.Hit(8+i,0xB9D9,pos[i]);
                    v.Status(i,0x1044,6.7f);
                    if(i!=Self && Vector2.Distance(pos[i],pos[Self])<=6)hit=true;
                }
                if(hit)v.Fail("境中奇奥站位重叠或没在自己塔位");
                v.Hint("记住换位，暂不踩塔。"+d.TowerHint(Self),d.IsLight(Self)?"本人有光":"本人无光");
            });
            Projection(360.9,false);
            At(366.1,"收起双岛",v=>{v.ClearTowers();DreamSplit(v,false);});
        }

        private void DreamRounds(Dream d)
        {
            At(366.2,"恢复八分身连线",v=>{
                for(int i=0;i<8;i++)
                {
                    int m=d.Line[i]; var p=Dream.Clock(m,10);
                    v.Place(m,p,Face(p,Center)); v.Tether(m,i,0x175);
                }
                v.Hint("你接 "+Dream.Marks[d.Line[Self]]+" 线。"+d.Pattern,
                    "本人 "+Dream.Marks[d.Line[Self]]+(d.IsStack(d.Line[Self])?" 分摊线":" 大圈线"));
            });
            double start=366.3;
            for(int k=0;k<4;k++)
            {
                int round=k;
                bool stack=d.IsStack(k);
                double hit=371.4+k*5.03+(stack?0:1.3);
                int mine=d.Line[Self];
                bool outNow=!stack && (mine&3)==round;
                string hint=outNow ? (mine<4?"去 2 点外放大圈":"去 3 点外放大圈")
                    : (mine<4?"留在 1 点方向":"留在 4 点方向")+(stack?"分摊":"躲大圈");
                Step(start,hit,"分身线第"+(k+1)+"次",DreamTargets(i=>d.Round(i,round)),0,
                    Dream.Marks[k]+"、"+Dream.Marks[k+4]+" 线，"+hint,round==3?390:hit+.10,
                    Dream.Marks[k]+"、"+Dream.Marks[k+4]+(stack?" 分摊点名":" 大圈点名"));
                At(start,"分身线点名",v=>{
                    for(int m=round;m<8;m+=4)v.Icon(Array.IndexOf(d.Line,m),stack?0x145u:0x17Fu);
                });
                At(hit,"分身线判定",v=>{
                    var pos=v.Pos;
                    bool bad=false;
                    for(int m=round;m<8;m+=4)
                    {
                        int owner=Array.IndexOf(d.Line,m);
                        v.Untether(m,0x175);
                        v.Hit(8+m,stack?0xB519u:0xB518u,pos[owner]);
                        bool same=(mine<4)==(m<4);
                        if(stack)
                        {
                            if((Vector2.Distance(pos[Self],pos[owner])<=5)!=same)bad=true;
                            if(owner==Self && pos.Count(p=>Vector2.Distance(p,pos[owner])<=5)!=4)bad=true;
                        }
                        else if(Self==owner)
                        {
                            if(pos.Count(p=>Vector2.Distance(p,pos[owner])<=20)>1)bad=true;
                        }
                        else if(Vector2.Distance(pos[Self],pos[owner])<=20)bad=true;
                        v.Hide(m);
                    }
                    if(bad)v.Fail("第"+(round+1)+"次"+(stack?"分摊":"大圈")+"，"+hint);
                });
                start=hit+.08;
            }
        }

        private static void DreamShowTowers(M12View v,Dream d,double duration)
        {
            for(int i=0;i<8;i++)
            {
                Vector2 p=Dream.Pre(i);
                v.Tower(i,d.Kind(p),p);
                v.Ring(p,3,duration,true);
            }
        }
        private void DreamTowers(Dream d)
        {
            int side=Dream.Side(Self);
            var kind=d.Element(Self);
            At(388.5,"回岛准备",v=>{
                if(LateStart)
                {
                    v.Place(-1,Center,(float)Math.PI);
                    v.Map(1,16,8);
                    v.Hint("承接前半记忆："+d.Replay+"。"+(d.VerticalA?"A":"C")+" 上下刀",
                        "前半记忆　"+(d.CardFirst?"正点先":"斜点先")+"　"+(d.VerticalA?"A":"C")+" 上下刀　"+(d.IsLight(Self)?"本人有光":"本人无光"));
                }
            });
            Step(LateStart?391:389,395.5,"回本组平台",DreamTargets(i=>Dream.Island(Dream.Side(i))),0,
                (side<0?"回 D 岛。":"回 B 岛。")+d.TowerHint(Self),395.72);
            Projection(391.5,true);
            At(395.5,"回岛判定",v=>{
                if(!Dream.OnIsland(v.Pos[Self],side)||Vector2.DistanceSquared(v.Pos[Self],Center)>400)
                    v.Fail("切换时站在本组小岛与原场地的交集");
            });
            At(396.7,"八塔复现",v=>{
                DreamSplit(v,true);
                DreamShowTowers(v,d,3.2);
                for(int i=0;i<8;i++)if(d.IsLight(i))v.Status(i,0x1044,7.9f);
            });
            // 让火塔站到热病消失，风、暗、土的后续回调会各自接管移动。
            Step(395.7,399.9,"陨石踩塔",DreamTargets(d.Soak),0,d.TowerHint(Self),405.66);
            Vector2 fireStart=default;
            bool moved=false;
            At(399.9,"八塔判定",v=>{
                v.ClearTowers();
                var pos=v.Pos;
                fireStart=pos[Self];
                var delta=fireStart-d.Tower(Self);
                if(delta.Length()>3)v.Fail("漏塔或踩错，"+d.TowerHint(Self));
                else if(kind==Dream.Dark && (delta.Y<=0 || Math.Abs(delta.X)>delta.Y))
                    v.Fail("暗塔从塔心朝站位射线，向南侧场外引导");
                for(int i=0;i<8;i++)
                {
                    Vector2 t=d.Tower(i);
                    v.Hit(8+i,0xB4F4,t);
                    switch(d.Element(i))
                    {
                        case Dream.Fire: v.Status(i,0x12A0,5); break;
                        case Dream.Earth: v.Ring(t,4,5.6); break;
                        case Dream.Wind: v.Status(i,0x129E,10.7f);break;
                        case Dream.Dark:
                            v.Status(i,0x129F,10.7f);
                            v.Status(i,0xD24,3);
                            v.Line(t,Face(t,pos[i]),50,10,.7);break;
                    }
                }
                v.Hint(kind==Dream.Fire?"热病五秒，停步":kind==Dream.Earth?"离开土塔石笋":
                    kind==Dream.Dark?"暗塔近线，死宣由练习自动解除":"风塔远线，落在对岛",
                    kind==Dream.Dark?"暗塔近线，死宣由练习自动解除":kind==Dream.Wind?"风塔远线":kind==Dream.Fire?"火塔热病":"土塔石笋");
            });
            At(400.5,"死宣激光与风塔击退",v=>{
                var pos=v.Pos;
                for(int i=0;i<8;i++)
                {
                    var origin=d.Tower(i);
                    if(d.Element(i)==Dream.Dark) v.Hit(8+i,0xB4F6,origin,Face(origin,pos[i]));
                    if(d.Element(i)!=Dream.Wind)continue;
                    var aim=pos[i]-origin;
                    // 风塔近、远列相差 8.49 米，练习用 24 米水平击退和落岛校验。
                    Vector2 landing=aim.LengthSquared()<.01f?origin:pos[i]+Vector2.Normalize(aim)*24;
                    if(!Dream.OnIsland(landing,-Dream.Side(i)))
                    {
                        if(i==Self && aim.Length()<=3)v.Fail("风塔落点不在对岛，偏向对岛踩塔");
                        landing=Dream.Island(-Dream.Side(i));
                    }
                    v.Warp(i,landing);
                }
            });
            if(kind==Dream.Fire)
                for(int j=1;j<=19;j++)At(399.9+j*.25,"热病停步",v=>{
                    if(!moved && Vector2.DistanceSquared(v.Pos[Self],fireStart)>.35f*.35f)
                    {
                        moved=true;
                        v.Fail("热病未结束就移动");
                    }
                });
            At(400.55,"土塔石笋预兆",v=>{
                for(int i=0;i<8;i++)if(d.Element(i)==Dream.Earth)v.Cast(8+i,0xB4F7,4.7f,d.Tower(i));
            });
            At(401.2,"近远预站",v=>{
                // 风塔落地后先避开内侧石笋，再贴目标圈。内侧风塔和外侧风塔落点不同。
                Vector2 Ready(int i) => d.Element(i)==Dream.Wind ? P(-Dream.Side(i)*14,Dream.Side(i)*6.7f) : d.Ray(i);
                for(int i=0;i<8;i++)
                    if(i!=Self && d.Element(i)!=Dream.Fire)v.Move(i,Ready(i),405.1,405.7);
                if(kind!=Dream.Fire)v.Guide(Ready(Self),1.4f,4.3);
            });
            At(405.55,"土塔石笋",v=>{
                var pos=v.Pos[Self];
                if(Enumerable.Range(0,8).Any(i=>d.Element(i)==Dream.Earth && Vector2.Distance(pos,d.Tower(i))<=4))
                    v.Fail("踩完土塔后离开原地");
            });
            string ray=kind==Dream.Wind?"风塔落地后在右前引远线":kind==Dream.Dark?"暗塔去最前引近线":
                       Dream.Front(Self)?"近战去中前，吃近线":"远程去左后，吃远线";
            Step(405.65,410.6,"大蛇的魔力",DreamTargets(d.Ray),0,"面朝首领，"+ray,424.05);
            At(410.6,"远近雷判定",v=>{
                var pos=v.Pos;
                bool bad=Vector2.Distance(pos[Self],d.Ray(Self))>2.7f;
                for(int i=0;i<8;i++)if(d.Element(i)==Dream.Dark||d.Element(i)==Dream.Wind)
                {
                    bool near=d.Element(i)==Dream.Dark;
                    var order=Enumerable.Range(0,8).Where(j=>j!=i).OrderBy(j=>Vector2.DistanceSquared(pos[i],pos[j]));
                    int target=near?order.First():order.Last();
                    int ideal=Enumerable.Range(0,8).Single(j=>d.Element(j)>=Dream.Earth && Dream.Front(j)==near
                        && Dream.Side(j)==Dream.Side(i));
                    if(target!=ideal && (i==Self || target==Self || ideal==Self))bad=true;
                    float h=Face(pos[i],pos[target]);
                    v.Cone(pos[i],h,30,60,.65);
                    v.Hit(8+i,0xB4FA,pos[i],h);
                }
                if(bad)v.Fail("远近引导错误，"+ray);
            });
        }

        private void DreamRewinds(Dream d)
        {
            BossCast(416,3,0xB51C,"空间裂断");
            At(413,"分身与黑洞",v=>{
                DreamTriple(v);
                v.Ring(d.AbsorbA?Dream.A:Dream.C,3.5f,6);
                v.Say("记住"+(d.VerticalA?"A":"C")+"上下刀，观察黑洞吸走谁");
            });
            At(419,"黑洞吸收",v=>{
                int m=d.AbsorbA?0:1;
                v.Hit(m,0xB51D,d.AbsorbA?Dream.A:Dream.C);
                v.Hide(m);
                v.Hint((d.AbsorbA?"A":"C")+" 被吸走，后两次"+(d.Sides?"两侧安全":"目标圈安全"),(d.AbsorbA?"A":"C")+" 被吸走");
            });
            int safe=d.SafeSign;
            var safePoint=Dream.Island(safe);
            var danger=Dream.Island(-safe);
            At(423,"剩余两分身跳岛",v=>{
                v.Place(d.AbsorbA?1:0,safePoint,Face(safePoint,Center));
                v.Place(2,danger,Face(danger,Center));
                v.Hint("扇形分身在"+d.Portal,"扇形分身在"+(d.WestSafe?"D 岛":"B 岛"));
            });
            Step(424,431.55,"准备回绿场",DreamTargets(i=>Dream.Island(Dream.Side(i)*(d.Element(i)==Dream.Wind?-1:1))),
                0,"回到本岛与大场地交集",432.95);
            Projection(427.6,false);
            At(432.65,"双岛暂隐",v=>{DreamHide(v);DreamSplit(v,false);});
            BossCast(434.7,3,0xB4EC,"时空重现");
            DreamReplay(432.9,441.3,d.CardFirst,"第一次");
            Projection(442.9,true);
            Step(441.45,446.9,"返回安全岛",DreamTargets(d.LastIsland),0,d.Portal,455.75);
            At(446.9,"回到安全岛",v=>{
                Vector2 p=v.Pos[Self];
                if(!Dream.OnIsland(p,safe)||Vector2.Distance(p,Center)>20)v.Fail("切场前未到安全岛");
            });
            At(448.1,"岛上分身重复攻击",v=>{
                DreamSplit(v,true);
                v.Place(0,safePoint,Face(safePoint,Center)); v.Place(1,danger);
            });
            Projection(450.4,false);
            At(451.3,"岛上蛇踢",v=>DreamKickHit(v,danger,1));
            At(451.6,"岛上力量喷涌",v=>{
                var p=v.Pos[Self];
                DreamFanHit(v,safePoint,!d.Sides,8);
                if(!Dream.OnIsland(p,safe) || Dream.InsideFan(p,safePoint,!d.Sides))
                    v.Fail("岛上分身，"+d.Portal);
            });
            At(455.6,"退出双岛",v=>{ DreamHide(v); DreamSplit(v,false); });
            DreamReplay(455.7,462.3,!d.CardFirst,"第二次");
            var north=P(0,-8.5f);
            At(462.35,"被吸走的分身重现",v=>{
                v.Place(0,north,0);
            });
            Step(462.4,467.1,"最后一刀",DreamTargets(d.LastDodge),0,
                d.Sides?"A 点分身两侧安全":"A 点分身，目标圈安全");
            At(467.1,"最后一次力量喷涌",v=>{
                var pos=v.Pos[Self];
                DreamFanHit(v,north,d.Sides,8);
                if(Dream.InsideFan(pos,north,d.Sides))v.Fail("A 点力量喷涌");
            });
            At(467.5,"回本体",v=>{DreamHide(v); v.Place(-1,Center,(float)Math.PI);});
            BossCast(467.9,5,0xB509,"境中奇梦结束",(float)Math.PI);
        }

        private void DreamReplay(double start,double hit,bool card,string wave)
        {
            string label=wave+"影子分摊";
            int mine=card?(Dream.Side(Self)<0?0:2):(Dream.Side(Self)<0?7:5);
            Step(start,hit,label,DreamTargets(i=>Dream.Rewind(i,card)),0,
                label+"，"+(card?"MT 组 A，ST 组 B":"MT 组 4，ST 组 3")+"。稍往外靠");
            At(start,label+"影子重现",v=>{
                for(int i=card?0:1;i<8;i+=2)
                {
                    var p=Dream.Clock(i,14);
                    v.Place(i,p,Face(p,Center));
                }
            });
            At(hit,label+"判定",v=>{
                Vector2 pos=v.Pos[Self];
                bool bad=Vector2.Distance(pos,Dream.Clock(mine,14))>5;
                for(int i=card?0:1;i<8;i+=2)
                {
                    var p=Dream.Clock(i,14);
                    bool stack=Dream.StoresStack(i);
                    v.Hit(8+i,stack?0xBE5Du:0xBBE3u,p);
                    v.Ring(p,stack?5:20,ImpactSeconds,stack);
                    if(!stack && Vector2.Distance(pos,p)<=20)bad=true;
                    v.Hide(i);
                }
                if(bad)v.Fail(label+"去 "+Dream.Marks[mine]+" 外侧避开钢铁");
            });
        }

        private void DreamEnrage()
        {
            AddSobat(476.04);
            BossCast(497.1,5,0xB46C,"自我复制·狂暴");
            for(int wave=0;wave<3;wave++)
            {
                int n=4<<wave;
                double hit=new[]{515.7,531.9,554.7}[wave];
                double spawn=new[]{502.15,517.3,533.5}[wave];
                float seconds=wave==2?10:5;
                string label="境中奇狱 · "+n+" 分身"+(wave==2?" 狂暴":"");
                At(spawn,label+"出现",v=>{
                    for(int j=0;j<n;j++)
                    {
                        int k=j*16/n;
                        var pos=Dream.Clock(k/2,16);
                        if(k%2!=0)pos=P(16*(float)Math.Sin(k*Math.PI/8),-16*(float)Math.Cos(k*Math.PI/8));
                        v.Place(j<8?j:j+26,pos,Face(pos,Center));
                    }
                    v.Say(label);
                });
                BossCast(hit-seconds,seconds,wave==2?0xB537u:0xB533u,label);
                At(hit-seconds,label+"读条",v=>{
                    for(int j=0;j<n;j++)
                    {
                        int k=j*16/n;
                        var p=P(16*(float)Math.Sin(k*Math.PI/8),-16*(float)Math.Cos(k*Math.PI/8));
                        v.Cast(j<8?j:j+26,n==16?0xBEC1u:n==8?0xB535u:0xB534u,seconds-.3f,p,Face(p,Center));
                    }
                });
            }
        }
    }
}
