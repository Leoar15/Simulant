using System;
using System.Linq;
using System.Numerics;
using static Simulant.Content.UltimateRoutes.Layout;

namespace Simulant.Content.UltimateRoutes
{
    // Encounter timing anchors: https://github.com/quisquous/cactbot/blob/main/ui/raidboss/data/04-sb/ultimate/ultima_weapon_ultimate.txt
    // Geometry and IDs: https://github.com/awgil/ffxiv_bossmod/tree/master/BossMod.Ultimate/Stormblood/Ultimate/UWU
    // Midruda / reverse Z / 2211 / fan: https://ffxiv.tuufless.com/elemental/uwu/
    // Fixed kill windows leave room for the late mechanics, even where a high DPS party would skip them.
    internal static class Ultima
    {
        // UWUEnums.TetherID and cactbot ultima_weapon_ultimate.ts (0004, 0009).
        private const uint MesohighLink=4, FettersLink=9, SpinyLink=17;
        internal static Stage[] Build(Random rng)
        {
            int burning = rng.Next(2, 4);
            return new[] { Garuda(rng), Ifrit(rng), Titan(rng), Interlude(),
                Predation(rng), Annihilation(rng,burning), Suppression(rng,burning), Roulette(rng) };
        }

        // BNpcBase / BNpcName pairs cross-checked against Resources/NpcIndexes/BNpcNames.csv.
        private static int Wind(Stage s, Vector2 p, bool visible = true) => s.Actor(8722, 1644, p, visible);
        private static int Fire(Stage s, Vector2 p, bool visible = true) => s.Actor(8730, 1185, p, visible);
        private static int Earth(Stage s, Vector2 p, bool visible = true) => s.Actor(8727, 1801, p, visible);
        private static int Weapon(Stage s, Vector2 p, bool visible = true) => s.Actor(8734, 2137, p, visible);
        private static Vector2 Dir(double bearing, double length) => R(bearing, length) - C;
        private static Vector2 Local(double north, double east, double south) =>
            C + Dir(north + 90, east) + Dir(north + 180, south);
        private static Vector2[] Except(int slot, Vector2 one, Vector2 others)
            => Slots(i => i == slot ? one : others);
        private static double Bearing(Vector2 from, Vector2 to)
            => Math.Atan2(to.X - from.X, from.Y - to.Y) * 180 / Math.PI;
        private static string Names(int[] slots) => string.Join("、", slots.Select(i => Role(i)));
        private static void Dash(Beat b, double angle, double halfWidth = 9)
            => b.Line(R(angle, 25), R(angle + 180, 25), halfWidth);
        private static void Cross(Stage s, Beat b, double heading)
        {
            Dash(b, heading, 5);
            Dash(b, heading + 90, 5);
            var start=R(heading,19.5);
            var other=R(heading+90,19.5);
            b.Ground(start).Aim(start,C);
            s.Hit(b.At,b.Name,b.Action,lead:0,source:b.Source).Ground(other).Aim(other,C);
        }
        private static void Slides(Stage s, Beat b, Vector2 source, double axis, bool echo = false)
        {
            // Do not start five cast bars on one actor. Only the central ray carries the main
            // cast, and the other four use helper action effects at the same resolution time.
            var rays=echo?new[]{-22.5,22.5,-90,90,180}:new double[]{0,-45,45,-135,135};
            uint helper=echo?11298u:b.Action==11134?11135u:11120u;
            for(int j=0;j<rays.Length;j++){
                var end=source+Dir(axis+rays[j],45);
                b.Line(source,end,3);
                if(j==0 && !echo) continue;
                var ray=j==0?b:s.Hit(b.At,b.Name,helper,lead:0,source:b.Source);
                ray.Ground(source).Aim(source,end);
            }
        }
        private static Beat Nearest(Beat b, int tank, Vector2 source)
            => b.Check((p, i) => i == tank || Vector2.DistanceSquared(p[i], source) >
                Vector2.DistanceSquared(p[tank], source));
        private static Beat Drop(Stage s,Beat b,params Vector2[] oldSpots)
        {
            b.Ground(oldSpots[0]);
            foreach (var p in oldSpots) b.Circle(p, 3);
            foreach (var p in oldSpots.Distinct().Skip(1))
                s.Hit(b.At,b.Name,b.Action,source:b.Source,lead:0).Ground(p);
            return b;
        }
        private static void Tumults(Stage s, double t, int count, int earth)
        {
            for (int i = 0; i < count; ++i)
                s.Hit(t + i * 1.1, "怒震 " + (i + 1) + "/" + count, 11288,
                    hint: i == 0 ? "全队连续受击，保持治疗范围" : "", source: earth, lead: i == 0 ? 2 : .15);
        }
        private static Stage Garuda(Random rng)
        {
            var s = new Stage(1, "P1 迦楼罗 · 双消与双线觉醒", 173);
            int boss = Wind(s, C);
            int spine = s.Actor(8726, 2091, P(-13, 0), false);
            int[] sisters = { s.Actor(8723, 1645, C, false), s.Actor(8723, 1645, C, false) };
            int[] plumes = Enumerable.Range(0, 4).Select(_ => s.Actor(8725, 1648, C, false)).ToArray();
            int healer = rng.Next(2, 4);
            var open = Slots(i => i == 0 ? P(0,-5) : i == 1 ? P(4,0) : i <= 3 ? P(9,0) : P(-2,4));
            s.Start = open;
            var slip = open.ToArray();
            slip[0] = P(-4.5,-1);
            s.Place(.1, boss, C, 0);
            s.Hit(8.8,"螺旋气流",11091,slip,"MT 从正面绕侧，双奶东，ST 挡在奶前",cast:2.5)
                .Cone(C,P(0,-10),11.7,90).Mark(healer,16).Guide(healer,"寒风点名，站 ST 身后","寒风点名");
            s.Place(9.2,boss,C,90);
            Nearest(s.Hit(11.4,"寒风之歌",11074,open,"ST 吃首段后带队向西避龙卷",target:healer),
                1,C).Check((p,i) => i==1 || i==2 || i==3 || p[i].X < C.X+1);
            var west = P(-8,0);
            s.Place(14,boss,west,0);
            s.Place(15,spine,P(-13,0));
            s.Hit(34,"刺羽连线",0,lead:18.8).Link(-spine-1,1,SpinyLink).Guide(1,"接刺羽，留到第二层","本人连线");
            for(int i=0;i<4;i++) s.Place(15.3+i*.15,plumes[i],R(45+90*i,10));
            var adds = Slots(i => i==0 ? P(-8,-4.8) : i==1 ? P(-13,0) : P(-8,4));
            s.Hit(17.5,"大龙卷风",11073,adds,"ST 先接西侧刺羽，其他人打白羽",cast:3)
                .Ground(open[1]).Circle(open[1],8).Tower(adds[1],2,1);
            s.Hit(22.0,"刺羽 · 第一层低气压",11077,target:1,source:spine,lead:1);
            s.Hit(23.6,"龙卷持续",11073,source:boss,lead:.3).Ground(open[1]);
            var dodge = adds.ToArray();
            dodge[0] = P(-4,0);
            s.Hit(24.2,"螺旋气流",11091,dodge,"MT 横移，再回正面",cast:2.5).Cone(west,P(-8,-12),11.7,90);
            s.Hit(27.6,"下行突风",11088,adds,"MT 单吃，保留刺羽",target:0).Spread(4,0);
            for(int i=0;i<4;i++) s.Hide(28+i*.3,plumes[i]);
            s.Hit(29.7,"龙卷消失",11073,lead:.2).Ground(open[1]);
            s.Hit(34,"刺羽 · 第二层低气压",11077,All(P(-8,3)),"刺羽两层后击杀，集合骗飞翎雨",source:spine,target:1);
            s.Hide(34.9,boss);
            Drop(s,s.Hit(37.5,"飞翎雨",11085,All(P(-4,-1)),"听叫声离开落点"),P(-8,3));
            s.Place(39.2,boss,C,270);
            s.Hit(42.2,"寒风之啸",11092,hint:"等刺羽爆炸后再进罩",cast:3);
            var shield = P(-13,0);
            s.Hit(43.2,"刺羽爆炸",11078,All(P(-5,0)),"停在风罩外缘",source:spine,cast:3).Circle(shield,6.5);
            s.Hide(43.35,spine);
            var inner=P(-8,0);
            var outer=P(-5,0);
            s.Hit(46.3,"ST 消两层 · 充能一",11189,Slots(i=>i==4||i==5?outer:inner),
                "ST 进罩消两层，近战留外",tolerance:1.5).Tower(shield,6.5,6);
            var first=Slots(i=>i==1||i==4||i==5?outer:inner);
            s.Hit(51.5,"烈风刃一",11080,first,"ST、D1、D2 在外，其余五人在罩内贴边",tolerance:1.5,
                target:rng.Next(8),cast:2).Tower(shield,6.5,5).Stack(1,5,8);
            s.Hit(57.6,"烈风刃二",11080,All(outer),"全员出罩贴边叠层",tolerance:1.5,
                target:rng.Next(8),cast:2).Circle(shield,6.5).Stack(0,5,8);
            for(int i=0;i<2;i++){
                int cleanse=4+i;
                s.Hit(60.8+4.1*i,Role(cleanse)+" 消两层 · 充能"+(i==0?"二":"三"),11189,
                    Except(cleanse,inner,outer),"依次消层，ST 保留两层",tolerance:1.5,target:cleanse)
                    .Tower(shield,6.5,1).Guide(cleanse,"单独进罩消层","消层点名");
            }
            s.Hit(69.2,"风罩结束",0,All(P(-4,2)),"集合骗雨");
            s.Hide(69.5,boss);
            Drop(s,s.Hit(72.1,"飞翎雨",11085,All(P(0,6)),"躲雨后准备全屏"),P(-4,2));
            s.Place(73.8,boss,C);
            s.Hit(76.8,"大气爆发",11093,All(P(0,5)),"场中减伤",cast:3);
            s.Hit(88,"双分身 · 诱导落点",0,All(P(0,6)),"南侧集合，听叫声散开");
            Drop(s,s.Hit(92.9,"飞翎雨",11085,All(P(5,5)),"转东南观察分身"),P(0,6));
            var cardinals=Shuffle(rng,0,1,2,3).Take(2).ToArray();
            int mt = new[]{0,3,2}.First(x=>cardinals.Contains(x));
            int st = cardinals.Single(x=>x!=mt);
            var marks=Shuffle(rng,2,3,4,5,6,7);
            var assist = new[]{R(90*mt,19),R(90*st,19)};
            double safe=(Math.Abs(mt-st)==2) ? (mt%2==0?90:180) : (mt+st==3&&mt*st==0?315:(mt+st)*45);
            var songs=Slots(i=>i==0?R(90*mt,11.25):i==1?R(90*st,11.25):R(safe,9.65));
            for(int i=0;i<2;i++) s.Place(94,sisters[i],assist[i],Bearing(assist[i],C));
            var block=s.Hit(99.8,"双寒风之歌",11083,songs,"MT 北逆找，ST 东顺找，双坦拦截",tolerance:2,
                target:marks[0],source:sisters[0]).Mark(marks[0],16).Mark(marks[1],16);
            for(int i=0;i<2;i++) Nearest(block,i,assist[i]).Guide(i,"挡在分身与队伍之间");
            s.Hit(99.8,"另一侧寒风",11083,target:marks[1],source:sisters[1],lead:0);
            s.Hit(100.1,"台风眼",11090,hint:"留在白圈内",lead:2).Donut(C,12);
            s.Hit(100.2,"邪轮旋风",11086,songs,cast:3).Circle(C,8.7);
            Drop(s,s.Hit(104.2,"飞翎雨",11085,All(C),"向中间躲雨"),songs[0],songs[1],songs[2]);
            for(int i=0;i<2;i++){
                s.Hide(104.3,sisters[i]);
                s.Hit(105.8,"大龙卷风",11073,lead:.5).Ground(songs[i]).Circle(songs[i],8);
            }
            for(int i=0;i<4;i++){
                s.Place(108,plumes[i],R(45+90*i,12));
                s.Hide(116+i*.35,plumes[i]);
            }
            s.Hit(112,"再清白羽",0,Except(0,P(0,-4),P(0,4)),"快速清羽，ST 左线，D4 右线");
            s.Place(116,sisters[0],P(-19,0),90);
            s.Place(116,sisters[1],P(19,0),270);
            s.Place(117,boss,C,0);
            var tether=Slots(i=>i==1?P(-10,0):i==7?P(10,0):i==0?P(4,-1):P(0,4));
            s.Hit(121.8,"螺旋气流",11091,tether,"ST 接西，D4 接东，MT 躲正面",cast:2.5).Cone(C,P(0,-9),11.7,90);
            s.Hit(123,"台风眼",11090,lead:1).Donut(C,12);
            tether[0]=P(0,-4);
            Nearest(Nearest(s.Hit(125,"中高压双线 · 充能四",11081,tether,"ST 消两层觉醒，D4 消一层",
                source:sisters[0],target:1).Link(-sisters[0]-1,1,MesohighLink)
                .Link(-sisters[1]-1,7,MesohighLink).Spread(3,1,7),1,P(-19,0)),7,P(19,0));
            s.Hit(125,"东侧中高压",11081,target:7,source:sisters[1],lead:0);
            s.Hit(125.1,"下行突风",11088,target:0,lead:.2);
            Drop(s,s.Hit(129.6,"飞翎雨",11085,All(P(-4,0)),"躲开脚下落点"),tether.Distinct().ToArray());
            s.Hide(130,sisters[0]);
            s.Hide(130,sisters[1]);
            s.Hit(137,"引导正面",0,Except(0,P(0,-4),P(0,4)),"MT 面北");
            s.Hit(142.2,"螺旋气流",11091,Except(0,P(4,-1),P(0,4)),"MT 侧躲",cast:2.5).Cone(C,P(0,-10),11.7,90);
            s.Hit(150.6,"觉醒 · 邪轮旋风",11086,All(P(0,10)),"先出再进",cast:3).Circle(C,8.7);
            s.Hit(152.6,"邪气龙卷",11087,All(P(0,3)),"回内圈，集合分摊").Donut(C,7);
            s.Place(153,boss,C,180);
            s.Hit(155.4,"觉醒 · 下行突风",11088,All(P(0,4)),"全队接正面",target:0).Stack(0,4,8);
            s.Place(159,boss,C,0);
            s.Hit(163.4,"末轮螺旋气流",11091,Except(0,P(4,-1),P(0,4)),"侧躲后击破",cast:2.5).Cone(C,P(0,-10),11.7,90);
            s.Hide(166,boss);
            s.Hit(169,"超越之光 · 治疗",0,Except(2,C,P(0,7)),"H1 拾取超越之光，留给转场治疗极限技").Tower(C,2,1);
            return s;
        }

        private static Beat Erupt(Stage s, int fire, double t, Vector2[] after, Vector2[] before, int pulse)
        {
            var b=s.Hit(t,"地火喷发 "+(pulse+1)+"/4",11098,after,"离开上一圈，D3、D4 继续引导",lead:2.1,source:fire)
                .Ground(before[6]).Circle(before[6],8);
            if (before[6]!=before[7]){
                b.Circle(before[7],8);
                s.Hit(t,"地火喷发 · 左路",11098,lead:0,source:fire).Ground(before[7]);
            }
            return b;
        }
        private static void Fetters(Stage s,int fire,double t,int tank,int partner)
        {
            string link=Role(tank)+" ↔ "+Role(partner);
            // 11289 applies the debuff at t. Show the assigned pair for a training window
            // after that hit instead of revealing their tether before the cast.
            const double window=10;
            s.Hit(t,"火狱之锁",11289,target:partner,source:fire,lead:0);
            s.Hit(t+window,"火狱之锁",0,hint:link+" 连线，注意持续掉血",lead:window)
                .Link(tank,partner,FettersLink).Tell(tank,link).Tell(partner,link);
        }
        private static Stage Ifrit(Random rng)
        {
            var s=new Stage(2,"P2 伊弗利特 · 火钉逆 Z 与觉醒四冲",161);
            double entry=90*rng.Next(4);
            int fire=s.Actor(8730,1185,R(entry,19),true,entry+180);
            var start=All(R(entry+90,13));
            s.Start=start;
            Dash(s.Hit(3,"深红旋风",11103,start,"观察火神，横向避冲",cast:3),entry);
            s.Hit(4,"光辉炎柱",11105,start,"先避火圈再进中",cast:4).Ground(C).Circle(C,8);
            s.Place(7.1,fire,C);
            var frontal=Except(1,P(0,4),P(0,-4));
            s.Hit(10.1,"地狱之火炎",11102,frontal,"ST 向南拉，其他人站背后",cast:3);
            s.Hit(18.3,"火神爆裂",11095,frontal,"以盾或防击退抵消，维持站位").Spread(6,1);
            for(int i=0;i<3;i++)
                s.Hit(new[]{21.2,24.3,28.4}[i],"烈焰焚烧 "+(i+1)+"/3",11094,frontal,
                    i==2?"ST 吃完第三口后 MT 接手":"ST 单吃正面",target:1).Spread(7,1);
            double axis=22.5+45*rng.Next(8);
            double[] nailAngles={axis+112.5,axis-112.5,axis+22.5,axis-22.5};
            var nails=nailAngles.Select(angle=>s.Actor(8731,1186,R(angle,13),false)).ToArray();
            for(int i=0;i<4;i++) s.Place(31.5,nails[i],R(nailAngles[i],13));
            s.Place(33,fire,R(axis,5),axis);
            int h=rng.Next(2,4);
            var middle=Except(0,R(axis,8),C);
            s.Hit(37,"四根火狱之楔",0,middle,"短边为北，D3 右长钉起，D4 左长钉起");
            Fetters(s,fire,40.6,1,rng.Next(4,8));
            s.Hit(42.7,"灼热咆哮",11099,target:h,cast:2,hint:Role(h)+" 去长边正中放热风")
                .Guide(h,"沿长边中线向外，远离队友","热风");
            var before=middle.ToArray();
            before[h]=R(axis+180,18);
            before[6]=R(axis+123,15.7);
            before[7]=R(axis-123,15.7);
            s.Hit(46.7,"火钉 · 第一组诱导",11097,before,"两根长边钉各压两次，沿外圈往短边走",cast:2.5).Spread(14,h);
            for(int i=0;i<4;i++){
                var after=before.ToArray();
                after[0]=R(axis,3);
                double turn=new[]{92,50,18,18}[i];
                after[6]=R(axis+turn,i==3?5.5:15.7);
                after[7]=R(axis-turn,i==3?5.5:15.7);
                Erupt(s,fire,48.8+2*i,after,before,i).Spread(14,h)
                    .Guide(6,i<2?"右路转短边钉":"压完短钉回中").Guide(7,i<2?"左路转短边钉":"压完短钉回中");
                before=after;
            }
            // Both eruptions must overlap each nail twice. The route deliberately delays the kills
            // so even a practice party with no damage model sees the full reverse-Z sequence.
            for(int i=0;i<4;i++){
                double t=55.2+3.35*i;
                s.Hit(t,"楔爆炸 "+(i+1)+"/4",11096,hint:"长右 → 长左 → 短右 → 短左，分次击破",source:nails[i],lead:1);
                s.Hide(t+.1,nails[i]);
            }
            s.Hide(65.7,fire);
            s.Place(69.9,fire,C);
            s.Hit(72.9,"地狱之火炎 · 觉醒",11102,All(C),"中间集合，记住第四钉",cast:3);
            double group=315;
            h=rng.Next(2,4);
            int other=5-h;
            s.Place(76,fire,R(group,10),group);
            s.Hit(81.2,"灼热咆哮一",11099,Except(0,R(group,14),R(group,7)),
                Role(h)+" 去正南离队，D3、D4 东侧起",target:h,cast:2);
            before=Except(h,R(group-135,17),R(group,15.5));
            before[6]=before[7]=R(group+135,17);
            s.Hit(85.3,"引导四连喷发",11097,before,"D3、D4 沿北侧往西北靠拢",cast:2.5).Spread(14,h);
            int clone=Fire(s,C,false);
            for(int i=0;i<4;i++){
                var after=before.ToArray();
                after[6]=after[7]=i==3?R(group,15.5):R(group+101-34*i,17);
                after[h]=R(group-135-11.25*(i+1),15.5);
                Erupt(s,fire,87.3+2*i,after,before,i).Spread(14,h);
                before=after;
            }
            s.Place(91.3,clone,R(90,19),270);
            int clone2=Fire(s,C,false), clone3=Fire(s,C,false);
            s.Place(91.3,clone2,R(0,19));
            var doubleDash=s.Hit(94.3,"双深红旋风",11103,before,"斜角躲十字冲锋",source:clone,cast:3).Spread(14,h);
            s.Hit(94.3,"双深红旋风 · 北",11103,lead:0,source:clone2,cast:3);
            Dash(doubleDash,0); Dash(doubleDash,90);
            s.Hide(94.5,clone); s.Hide(94.5,clone2);
            var pair=Except(h,R(group-135,17),R(group,14.5));
            s.Hit(99.2,"灼热咆哮二",11099,pair,Role(other)+" 去正东，另一奶回南",target:other,cast:2);
            pair[other]=R(group+135,17);
            int stack=rng.Next(4,8);
            s.Hit(109.6,"烈焰碎击",11101,pair,"双奶分开，其余六人分摊",target:stack)
                .Stack(stack,4,6).Mark(stack,117).Spread(14,h,other);
            s.Hide(113.6,fire);
            int real=rng.Next(4);
            int[] line={fire,clone,clone2,clone3};
            int swap=line[real]; line[real]=fire; line[0]=swap;
            for(int i=0;i<4;i++) s.Place(115.4,line[i],R(nailAngles[i],19.4),nailAngles[i]+180);
            double north=nailAngles[3];
            var drift=new[]{0,-25,real%2==0?-45:-52,real%2==0?-45:-78};
            for(int i=0;i<4;i++){
                var p=Except(other,R(north+180+drift[i],17.5),R(north+drift[i],17.5));
                double t=new[]{121.1,122.5,124.0,125.4}[i];
                var b=s.Hit(t,"深红旋风 "+(i+1)+"/4"+(i==real?" · 真身":""),11103,p,
                    "第四钉起，逆时针跟进，第 "+(real+1)+" 冲附十字",source:line[i],cast:3)
                    .Spread(14,other).Guide(other,"热风在队伍对面同步转","热风");
                Dash(b,nailAngles[i]); s.Hide(t+.1,line[i]);
                if(i==real) Cross(s,s.Hit(t+2.2,"觉醒十字余焰",11104,lead:2),nailAngles[i]+45);
            }
            s.Place(129.5,fire,C,0);
            frontal=Except(0,P(0,-4),P(0,4));
            var lastWind=frontal.ToArray();
            lastWind[other]=P(17,0);
            s.Hit(133.6,"烈焰焚烧 1/3",11094,lastWind,"MT 北，热风奶单独等最后一次灼热",target:0)
                .Spread(7,0).Spread(14,other);
            s.Hit(133.6,"灼热",11100,lead:0).Ground(lastWind[other]);
            for(int i=1;i<3;i++)
                s.Hit(new[]{133.6,136.7,140.8}[i],"烈焰焚烧 "+(i+1)+"/3",11094,frontal,
                    "MT 北侧单吃，其余在南",target:0).Spread(7,0);
            before=frontal.ToArray();
            before[6]=before[7]=R(90,15);
            s.Hit(145,"末轮地火",11097,before,"D3、D4 由东往南绕场",cast:2.5);
            for(int i=0;i<4;i++){
                var after=before.ToArray();
                after[6]=after[7]=i==3?P(0,4):R(126+36*i,15);
                Erupt(s,fire,147+2*i,after,before,i);
                before=after;
            }
            stack=rng.Next(2,8);
            s.Hit(156,"烈焰碎击",11101,All(P(0,4)),"八人分摊后击破",target:stack).Mark(stack,117).Stack(stack,4,8);
            s.Hide(157,fire);
            s.Hit(159,"超越之光 · 法系",0,Except(7,C,P(0,7)),"D4 拾取，转场法系极限技").Tower(C,2,1);
            return s;
        }

        private static Beat Weight(Stage s,int earth,double t,Vector2[] after,Vector2[] before,string text="躲上一圈")
        {
            var b=s.Hit(t,"大地之重",11109,after,text,source:earth).Ground(before[0]);
            foreach(var pos in before.Distinct()) b.Circle(pos,6);
            foreach(var pos in before.Distinct().Skip(1))
                s.Hit(t,"大地之重",11109,source:earth,lead:0).Ground(pos);
            return b;
        }
        private static void Awakened(Stage s,int earth,double time,double bait)
        {
            s.Place(time-2.3,earth,C,bait);
            Slides(s,s.Hit(time,"觉醒地裂",11121,All(R(bait+22.5,14)),
                "先躲第一组，记住中线",source:earth,cast:2.2),C,bait);
            Slides(s,s.Hit(time+2,"地裂 · 追打",11298,All(R(bait,14)),
                "回到第一条地裂中间",source:earth,lead:1.9),C,bait,true);
        }
        private static void Busters(Stage s,int tank,double t,double next)
        {
            var pos=Except(tank,P(0,4),P(0,-4));
            s.Place(t-3,0,C,180);
            s.Hit(t,"碎岩",11106,pos,Role(tank)+" 拉向南侧，其他人北",target:tank).Spread(6,tank);
            s.Hit(next,"山崩",11107,pos,"正面死刑，随后回队",target:tank).Spread(6,tank);
        }
        private static Stage Titan(Random rng)
        {
            var s=new Stage(3,"P3 泰坦 · 三连桶与觉醒地裂",171);
            int titan=Earth(s,C);
            s.Start=All(P(0,18.7));
            s.Hit(3,"大地粉碎",11517,s.Start,"贴边远离落点",cast:3).Circle(C,18);
            s.Hit(8.3,"大地之怒",11152,All(C),"回场中减伤",cast:3);
            Busters(s,0,16.4,19.5);
            var party=All(P(0,-4));
            s.Hit(22,"诱导大地之重",11108,party,"北侧重合骗圈");
            Weight(s,titan,24.5,All(P(0,4)),party);
            Weight(s,titan,27.5,party,All(P(0,4)));
            double axis=rng.Next(4)*90;
            int side=rng.Next(2)*2-1;
            Vector2 land=R(axis,14);
            Vector2 end=Local(axis,side*4,14);
            Vector2 start=end-Vector2.Normalize(end-land)*24;
            s.Hide(27.6,titan);
            s.Place(29.8,titan,land,axis+180);
            s.Hit(32.8,"大地粉碎",11110,All(R(axis+180,14)),"去落点对面，再靠近泰坦",cast:3)
                .Ground(land).Circle(land,24);
            var bombs=Enumerable.Range(0,6).Select(_=>s.Actor(8728,1803,C,false)).ToArray();
            var row=new[]{-13,-8,-3,10,15}.Select(x=>Local(axis,side*x,12-Math.Abs(x)*.22)).ToArray();
            s.Hit(35.1,"花岗岩炸弹",11112,hint:"看炸弹缺口，面向泰坦");
            var gap=s.Hit(38.1,"塌方 · 缺口",11113,All(start),"对准缺口，贴近泰坦",source:bombs[0]);
            for(int j=0;j<row.Length;j++){
                s.Place(35.2,bombs[j],row[j]);
                gap.Circle(row[j],4);
                s.Hide(43.6,bombs[j]);
            }
            var push=s.Hit(41.1,"大怒震",11111,All(start),"从泰坦脚下击退至炸弹缺口",tolerance:1.3,cast:4).Knock(land,24);
            // Test the projected landing as well as the start of the knockback.
            push.Check((p,i)=>Vector2.Distance(p[i]+Layout.Unit(p[i]-land)*24,end)<3.7);
            var priority=new[]{1,4,5,6,7,2,3};
            int[] jailed=Shuffle(rng,priority).Take(3).OrderBy(j=>Array.IndexOf(priority,j)).ToArray();
            var cells=Enumerable.Range(0,3).Select(_=>s.Actor(8729,1804,C,false)).ToArray();
            var goals=Enumerable.Range(0,3).Select(i=>Local(axis,4*side,8.5-5.5*i)).ToArray();
            var chain=Slots(i=>jailed.Contains(i)?goals[Array.IndexOf(jailed,i)]:
                Local(axis,-5*side,i==0?-4:4));
            var pick=s.Hit(43.2,"花岗岩牢狱",11115,All(end),"炸弹到泰坦依次 "+Names(jailed),lead:1.6,target:jailed[0]);
            for(int j=0;j<3;j++){
                pick.Tell(jailed[j],"第 "+(j+1)+" 桶");
                if(j>0) s.Hit(43.2,"牢狱 "+(j+1),11116,target:jailed[j],lead:.1);
                s.Place(47.8,cells[j],goals[j]);
                s.Hit(65.9,"牢狱崩坏",11117,source:cells[j],cast:18,lead:0).CastOnly();
            }
            s.Place(44,bombs[5],end);
            var advance=Slots(i=>i==jailed[0]?chain[i]:Vector2.Lerp(end,chain[i],.7f));
            s.Hit(46.1,"塌方 · 起爆点",11113,advance,"缺口落弹，立刻散到两侧",
                source:bombs[5],lead:2.8,tolerance:0).Ground(end).Circle(end,4);
            var line=s.Hit(47.7,"地裂 · 三连桶",11119,chain,"连成直线，其他人去另一侧",
                tolerance:1.9,cast:2.2);
            Slides(s,line,land,axis+180);
            for(int j=0;j<3;j++) line.Tell(jailed[j],"第 "+(j+1)+" 桶").Tower(goals[j],2,1);
            s.Hit(49.5,"爆破 · 点燃第一桶",11114,chain,"每桶间距不超过六米",source:bombs[5],cast:3.5)
                .Check((p,i)=>i==jailed[0]?Vector2.Distance(p[i],end)<=6:Vector2.Distance(p[i],end)>6);
            s.Hide(49.7,bombs[5]);
            for(int j=0;j<3;j++){
                int from=jailed[j], to=j<2?jailed[j+1]:-1;
                s.Hit(50.1+j*.55,"牢狱爆破 "+(j+1)+"/3",11118,chain,"连爆留下黄圈，泰坦入圈觉醒",source:cells[j],lead:.5)
                    .Ground(goals[j]).Check((p,i)=>i==from || (i==to?Vector2.Distance(p[from],p[i])<=6:
                        jailed.Contains(i)||Vector2.Distance(p[from],p[i])>6));
                s.Hide(50.2+j*.55,cells[j]);
            }
            Slides(s,s.Hit(52.1,"地裂",11119,chain,"原位避开中线",cast:2.2),land,axis+180);
            s.Place(53,titan,goals[2],axis+180);
            s.Hit(56,"收尾黄圈 · 觉醒",0,Except(1,Local(axis,-3*side,-4),Local(axis,-4*side,4)),
                "ST 接手拉进末桶黄圈，人群另一侧").Circle(goals[2],5);
            Tumults(s,54.2,8,titan);
            s.Place(65,titan,C);
            s.Hit(67,"集合骗圈",11108,All(P(0,6)),"南侧集合");
            Weight(s,titan,70,All(P(0,13)),All(P(0,6)));
            Weight(s,titan,73,All(P(0,6)),All(P(0,13)));
            Awakened(s,titan,75,180);
            double second=90*rng.Next(4);
            var landing=R(second,14);
            s.Hide(81.1,titan);
            s.Place(83.3,titan,landing,second+180);
            var edge=All(R(second+180,15));
            s.Hit(86.3,"大地粉碎",11110,edge,"判断落点，靠对边",cast:3).Ground(landing).Circle(landing,24);
            int trapped=rng.Next(2,4);
            s.Hit(88.6,"单奶牢狱",11115,edge,"集中火力打破 "+Role(trapped)+" 的石牢",target:trapped);
            s.Place(89,cells[0],edge[0]);
            s.Hit(96.1,"牢狱崩坏",11448,source:cells[0],cast:7,lead:0).CastOnly();
            s.Hit(93,"解救治疗",0,Except(trapped,edge[0],R(second+180,12)),"在七秒内集合破牢").Stack(trapped,4,8);
            s.Hide(94,cells[0]);
            s.Place(98,titan,C,second+180);
            Awakened(s,titan,102.9,second+180);
            Tumults(s,108,6,titan);
            Busters(s,1,115.6,119.6);
            // Four central bombs. The two groups separate around the outside before dodging
            // the awakened rays, then converge into the lanes vacated by the first set.
            double spin=45+90*rng.Next(4);
            for(int i=0;i<4;i++){
                var p=R(spin+90*i,5);
                s.Place(121.6+2*i,bombs[i],p);
                s.Hit(124.6+2*i,"塌方 "+(i+1)+"/4",11113,lead:2,source:bombs[i]).Ground(p).Circle(p,4);
                s.Hit(128.1+2*i,"爆破 "+(i+1)+"/4",11114,lead:2,source:bombs[i],cast:3.5).Ground(p).Circle(p,6);
                s.Hide(128.3+2*i,bombs[i]);
            }
            var bait=All(R(spin,15.5));
            s.Hit(124,"四炸弹 · 分队",0,bait,"坦近逆时针，奶远顺时针");
            for(int i=0;i<2;i++){
                var next=Slots(j=>R(spin+((j<2||j==4||j==5)?-30:30)*(i+1),15.5));
                Weight(s,titan,126.6+3*i,next,bait,"外围两组绕场");
                bait=next;
            }
            var split=Slots(j=>R(spin+((j<2||j==4||j==5)?-95:90),15.5));
            s.Place(129.7,titan,C,spin+60);
            Slides(s,s.Hit(131.9,"觉醒地裂",11121,split,"继续绕场，避开第一排",cast:2.2),C,spin+60);
            Weight(s,titan,132.7,split,bait,"停在地裂间隙");
            var back=Slots(j=>R(spin+((j<2||j==4||j==5)?-75:105),15.5));
            Slides(s,s.Hit(133.9,"地裂 · 追打",11298,back,"顺时针回第一组射线"),C,spin+60,true);
            Busters(s,0,140,144);
            bait=All(P(0,-4));
            s.Hit(146.5,"末轮集合",11108,bait,"MT 归队，南北往返");
            for(int j=0;j<3;j++){
                var next=All(P(0,j==1?-4:4));
                Weight(s,titan,149.1+j*3,next,bait);
                bait=next;
            }
            Tumults(s,156.8,8,titan);
            s.Hide(165.5,titan);
            s.Hit(168,"超越之光 · 近战",0,Except(4,C,P(0,7)),"D1 拾取，转场近战极限技").Tower(C,2,1);
            return s;
        }

        private static Stage Interlude()
        {
            var s=new Stage(4,"P4 拉哈布雷亚 · 四极限技转场",60);
            int mage=s.Actor(8732,2143,C,false);
            int weapon=Weapon(s,C,false);
            int wind=Wind(s,R(270,12),false), earth=Earth(s,R(0,12),false), fire=Fire(s,R(90,12),false);
            var bits=Enumerable.Range(0,6).Select(j=>s.Actor(8733,5563,R(j*60,6),false)).ToArray();
            s.Start=All(P(0,17));
            s.Hit(3,"诱导爆炸",11509,s.Start,"远离场中，准备法系极限技").Ground(C).Circle(C,14);
            foreach(int bit in bits){
                s.Place(5,bit,s.Actors[bit].Pos);
                s.Hit(18,"雾散爆发",11122,source:bit,cast:12,lead:0).CastOnly();
                s.Hide(16,bit);
            }
            // LB decisions are positional cues. No real LB bar, damage, or lethal failed casts.
            s.Hit(10,"魔导浮游炮 · 自爆读条",0,Except(7,P(0,10),P(0,7)),"D4 法系 LB3 瞄准场心")
                .Guide(7,"第一个极限技，盖住六个浮游炮","第一个极限技").Face(7,C);
            s.Hit(15.8,"自爆前清场",0,All(P(0,5)),"准备治疗 LB3，驱散死亡宣告");
            s.Place(17.5,mage,C);
            s.Hit(18.2,"毒雾",11123,hint:"全队濒死，H1 准备治疗 LB3");
            s.Hit(22,"治疗 LB3",0,All(P(0,4)),"H1 解除全员死亡宣告").Tell(2,"第二个极限技").Stack(2,8,8);
            s.Hit(27.2,"冥暗开始读条",0,Except(4,P(0,2),P(0,7)),"D1 贴近拉哈布雷亚");
            s.Hit(44.2,"冥暗",11124,source:mage,cast:17,lead:0).CastOnly();
            s.Hit(33.5,"近战 LB3",0,Except(4,P(0,2),P(0,7)),"冥暗读完前击破")
                .Tell(4,"第三个极限技").Face(4,C).Tower(C,3,1);
            s.Hide(39,mage);
            s.Place(44.2,weapon,C);
            s.Hit(51.4,"坦克 LB3",0,All(P(0,6)),"MT 读条后半开坦克 LB3").Tell(0,"第四个极限技");
            s.Hit(53.4,"究极",11147,All(P(0,6)),"全队留在减伤范围",source:weapon,cast:5).Stack(0,8,8);
            int[] primals={wind,earth,fire};
            for(int i=0;i<3;i++){
                int actor=primals[i];
                s.Place(54,actor,s.Actors[actor].Pos,Bearing(s.Actors[actor].Pos,C));
                s.Hit(54.8+i,"蛮神以太回收",11295u+(uint)i,source:actor,lead:.2);
                s.Hide(55+i,actor);
            }
            s.Hit(58,"究极神兵降临",11125,source:weapon,lead:1);
            return s;
        }

        private static Beat Laser(Stage s,double time,int slot,Vector2[] pos)
            => s.Hit(time,"诱导射线",11131,pos,Role(slot)+" 二仇单吃射线",target:slot,cast:3).Spread(4,slot);

        private static Stage Predation(Random rng)
        {
            var s=new Stage(5,"P5.1 追击之究极幻想 · 双判定",47.4);
            int weapon=Weapon(s,C), fire=Fire(s,C,false), titan=Earth(s,C,false), wind=Wind(s,C,false);
            var open=Except(0,P(0,-6),P(0,6));
            s.Start=open;
            s.Place(.1,weapon,C,0);
            s.Hit(4,"魔导核爆",11143,open,"全队减伤，MT 分开",cast:4);
            s.Hit(6.3,"吸附式炸弹",11129,open,"MT 单独吃点名",target:0).Spread(2,0);
            Laser(s,12.4,1,Except(1,P(10,0),P(0,-6)));
            s.Hit(17.4,"引爆吸附式炸弹",11130,All(P(0,-6)),"八人靠 MT 分摊",target:0).Stack(0,4,8);
            s.Hit(23.5,"追击之究极幻想",11126,All(C),"找风神对角，先看火冲和地裂",cast:3);
            s.Hide(27.9,weapon);
            // A complete dodge, without deliberately eating Ifrit's afterburn for LB.
            // Rotate and reflect the layout. Each combination has a reachable two-step safe lane.
            double axis=rng.Next(4)*90;
            int side=rng.Next(2)==0?-1:1;
            var g=Local(axis,-side*4,4);
            var u=Local(axis,-side*9,-9);
            var rock=R(axis,16);
            var flame=R(axis+side*135,19.4);
            s.Place(30.3,weapon,u,Bearing(u,C));
            s.Place(30.3,wind,g,Bearing(g,C));
            s.Place(30.3,fire,flame,Bearing(flame,C));
            s.Place(30.3,titan,rock,axis+180);
            var first=All(R(axis+side*35,18.8));
            var second=All(R(axis+side*58,18.8));
            Dash(s.Hit(38.2,"追击 · 深红旋风",11103,first,"先贴边，避开火冲和泰坦正面",
                source:fire,cast:3),axis+side*135);
            Slides(s,s.Hit(38.2,"地裂",11121,source:titan,cast:2.2),rock,axis+180);
            s.Hit(38.2,"邪轮旋风",11086,source:wind,cast:3).Circle(g,8.7);
            Cross(s,s.Hit(40.2,"追击 · 十字余焰",11104,second,
                "沿场边"+(side>0?"顺时针":"逆时针")+"挪，避十字与神兵",source:fire,lead:2),axis);
            Slides(s,s.Hit(40.2,"地裂 · 追打",11298,source:titan,lead:2),rock,axis+180,true);
            s.Hit(40.2,"邪气龙卷",11087,source:wind,lead:2).Donut(g,7,20);
            s.Hit(40.2,"青磷放射",11132,lead:2).Circle(u,14);
            foreach(int actor in new[]{fire,titan,wind,weapon}) s.Hide(41.5,actor);
            Drop(s,s.Hit(45.4,"飞翎雨",11085,All(C),"回场中躲雨",source:wind),second[0]);
            return s;
        }

        private static void Orb(Stage s,int actor,int number,double t,Vector2[] pos)
        {
            bool pair=number<=2;
            var center=pos[0];
            s.Place(t-1.4,actor,center);
            s.Hit(t,"以太爆雷 "+number+"/4",11137,pos,pair?"双坦接绿球":"MT 单接绿球",source:actor)
                .Tower(center,2.5,pair?2:1).Tower(center,6,pair?2:1);
            s.Hide(t+.1,actor);
        }

        private static Stage Annihilation(Random rng,int burning)
        {
            // Absolute reference points keep the overlaps with Tumult, laser and Annihilation clear.
            const double z=1047;
            var s=new Stage(5,"P5.2 爆击之究极幻想 · 绿球 2211",98);
            int weapon=Weapon(s,P(0,-14)), fire=Fire(s,P(0,16),false);
            int titan=Earth(s,C,false), wind=Wind(s,C,false);
            int left=Wind(s,P(-16,0),false), right=Wind(s,P(16,0),false);
            int orb=s.Actor(8735,2138,C,false);
            int[] rocks=Enumerable.Range(0,6).Select(_=>s.Actor(8728,1803,C,false)).ToArray();
            s.Start=All(C);
            var before=All(P(0,-9));
            before[6]=before[7]=R(240,15.5);
            s.Place(1054-z,fire,P(0,-19),180);
            s.Hit(1057.8-z,"火神再现",11097,before,"D3、D4 从西南逆时针引火，其他人北侧",source:fire,cast:2.5);
            for(int i=0;i<4;i++){
                var next=before.ToArray();
                next[6]=next[7]=R(204-36*i,15.5);
                Erupt(s,fire,1059.8-z+2*i,next,before,i);
                before=next;
            }
            Fetters(s,fire,1064.8-z,1,rng.Next(4,8));
            s.Hide(1066-z,fire);
            s.Hit(1069.9-z,"光辉炎柱",11133,All(P(0,-10)),"北侧靠内，避开外圈",cast:3.2).Donut(C,12);
            for(int j=0;j<6;j++){
                Vector2 point=R(60*j,4);
                s.Place(1067.9-z+2*j,rocks[j],point);
                s.Hit(1070.9-z+2*j,"塌方 "+(j+1)+"/6",11113,source:rocks[j],lead:1.8)
                    .Ground(point).Circle(point,4);
                s.Hide(1074.4-z+2*j,rocks[j]);
            }
            var origin=P(-11,11);
            double direction=Bearing(origin,P(0,-10));
            s.Place(1071-z,titan,origin,direction);
            var first=All(P(6.5,-13));
            Slides(s,s.Hit(1074.9-z,"神兵地裂",11134,first,"北侧诱导，两组地裂一起躲",cast:2.2),P(0,-14),180);
            Slides(s,s.Hit(1074.9-z,"泰坦地裂",11121,source:titan,cast:2.2),origin,direction);
            Slides(s,s.Hit(1076.2-z,"泰坦地裂 · 追打",11298,All(P(0,-14)),"回正北",source:titan,lead:1.3),origin,direction,true);
            Tumults(s,1079.3-z,7,titan);
            var split=Except(0,P(6,-13),P(0,-11));
            s.Hit(1082.3-z,"吸附式炸弹",11129,split,"MT 单吃，ST 换仇",target:0).Spread(2,0);
            s.Place(1084.1-z,left,P(-16,0),90);
            s.Place(1084.1-z,right,P(16,0),270);
            s.Place(1086-z,wind,C,0);
            s.Hide(1086.8-z,titan);
            s.Hit(1087.3-z,"双邪轮旋风",11084,split,"避开东西分身",source:left,cast:3)
                .Circle(P(-16,0),8.5).Circle(P(16,0),8.5);
            s.Hit(1087.3-z,"东侧邪轮旋风",11084,source:right,cast:3,lead:.2);
            s.Hit(1089.3-z,"寒风之啸",11092,source:wind,cast:3);
            s.Hide(1090-z,left); s.Hide(1090-z,right);
            var separate=Except(0,P(6,-7),P(-6,-10));
            Drop(s,s.Hit(1092.6-z,"飞翎雨一",11085,separate,"MT 顺时针，其他人逆时针，远离落点",
                source:left),split[0],split[1]);
            s.Hit(1093.4-z,"引爆吸附式炸弹",11130,separate,"MT 无敌覆盖炸弹和射线",target:0).Spread(4,0);
            Laser(s,1094.5-z,0,separate);
            s.Hide(1094.6-z,wind);
            Drop(s,s.Hit(1096.2-z,"飞翎雨二",11085,Except(0,P(6,-12),P(-6,-5)),
                "全员逆时针，MT 换回一仇",source:wind),separate[0],separate[1]);
            s.Hit(1101.8-z,"爆击之究极幻想",11596,All(P(-7,-5)),"从神兵西南脚开始，先骗三圈",cast:3);
            s.Hide(1106.2-z,weapon);
            s.Place(1110.4-z,weapon,P(0,-9));
            s.Place(1110-z,titan,C,0);
            s.Place(1110-z,fire,P(-18,0),90);
            var a=All(P(-8,-3)); var b=All(P(-5,4.2)); var c=All(P(0,-.3));
            s.Hit(1110.4-z,"诱导大地之重",11108,a,"神兵西南集合",source:titan);
            Weight(s,titan,1113.4-z,b,a,"往南躲，保持分摊");
            int stack=rng.Next(2,8);
            s.Hit(1115.4-z,"烈焰碎击",11101,b,"分摊后进场心",source:fire,target:stack).Mark(stack,117).Stack(stack,4,8);
            s.Place(1115.6-z,wind,P(0,18),0);
            Weight(s,titan,1116.4-z,c,b,"进场心");
            s.Hit(1116.5-z,"台风眼",11090,c,"双坦去东，D3 南，双奶西，其他北",source:wind,cast:3).Donut(C,12);
            var one=Slots(i=>i<2?P(6,-5):i==6?P(0,8):i<4?P(-8,0):P(0,-9));
            Orb(s,orb,1,1118.2-z,one);
            Nearest(s.Hit(1118.6-z,"中高压",11081,one,"D3 单接南线",source:wind,target:6,lead:2.9)
                .Link(-wind-1,6,MesohighLink).Spread(3,6),6,P(0,18));
            Weight(s,titan,1119.5-z,one,c,"保持分组，观察灼热");
            s.Hit(1119.5-z,"灼热咆哮",11099,hint:Role(burning)+" 去南，另一奶北",target:burning,source:fire,cast:2)
                .Guide(burning,"热风留南，稍后接线","热风");
            s.Hide(1121-z,wind);
            var two=Slots(i=>i<2?P(9,-7):i==burning?P(0,15):P(0,-14));
            Drop(s,s.Hit(1123.2-z,"飞翎雨",11085,two,"避雨，热风留南，双坦再接",source:wind).Spread(14,burning),
                one.Distinct().ToArray());
            Orb(s,orb,2,1123.6-z,two);
            var move=Slots(i=>i==0?R(22.5,15):i==burning?R(157.5,15):R(-22.5,15));
            Dash(s.Hit(1127.7-z,"深红旋风",11103,move,"MT 东北，热风南，其他西北",source:fire,cast:3).Spread(14,burning),90);
            Slides(s,s.Hit(1128.6-z,"觉醒地裂",11121,move,"先在缝隙等地裂",source:titan,cast:2.2),C,0);
            var echo=Slots(i=>i==0?R(45,14):i==burning?R(151,15):R(-45,14));
            Slides(s,s.Hit(1130.6-z,"地裂 · 追打",11298,echo,"地裂结算后再进内",source:titan).Spread(14,burning),C,0,true);
            s.Place(1130.7-z,wind,P(0,18),0);
            s.Hide(1131-z,titan); s.Hide(1131-z,fire);
            var solo=Slots(i=>i==0?P(6,-5):i==burning?P(0,10.5):P(-5,-7));
            Orb(s,orb,3,1132.6-z,solo);
            s.Hit(1133.7-z,"台风眼",11090,solo,"热风奶接南线，留在内圈",source:wind,cast:3)
                .Donut(C,12).Spread(14,burning);
            Orb(s,orb,4,1135.9-z,solo);
            Nearest(s.Hit(1136-z,"中高压",11081,solo,"热风奶单接",target:burning,source:wind)
                .Link(-wind-1,burning,MesohighLink).Spread(14,burning),burning,P(0,18));
            s.Hit(1138.8-z,"魔导核爆",11143,solo,"保持间距，准备躲雨",cast:4).Spread(14,burning);
            s.Hide(1139-z,wind);
            Drop(s,s.Hit(1140.7-z,"飞翎雨",11085,Except(burning,P(-5,10),P(0,-9)),
                "热风奶留南，其余北侧",source:wind).Spread(14,burning),solo.Distinct().ToArray());
            s.Hide(1142.9-z,weapon);
            return s;
        }


        private static Stage Suppression(Random rng,int burning)
        {
            const double z=1145;
            var s=new Stage(5,"P5.3 乱击之究极幻想 · 扇形分工",92);
            int weapon=Weapon(s,C,false), wind=Wind(s,C,false), fire=Fire(s,C,false), titan=Earth(s,C,false);
            int a=s.Actor(8723,1645,C,false), b=s.Actor(8723,1645,C,false);
            int gaol=s.Actor(8729,1804,C,false);
            int[] feathers=Enumerable.Range(0,4).Select(_=>s.Actor(8724,1647,C,false)).ToArray();
            var open=Except(burning,P(0,10),P(0,-8));
            s.Start=open;
            s.Place(1147.1-z,weapon,C);
            s.Hit(1150.5-z,"台风眼",11090,open,"最后一次热风，南北分离",cast:3).Donut(C,12).Spread(14,burning);
            Laser(s,1154.2-z,1,Except(1,P(7,0),P(0,-7)));
            var edge=Except(0,P(0,11),P(0,-11));
            s.Hit(1162.3-z,"台风眼",11090,edge,"白圈内贴边，准备出中圈",cast:3).Donut(C,12);
            var outwards=Except(0,P(0,15),P(0,-15));
            s.Hit(1164.4-z,"光辉炎柱",11133,outwards,"离开场心",cast:3.2).Ground(C).Circle(C,12);
            s.Hit(1167.5-z,"扩散射线",11128,outwards,"MT 正面独吃，盾奶补盾",target:0).Spread(10,0);
            var inside=Except(0,P(0,7),P(0,-7));
            s.Hit(1171.6-z,"火神爆裂",11508,inside,"回内，以盾或防击退抵消").Guide(3,"提前补盾");
            s.Hit(1173.6-z,"台风眼",11090,inside,"内圈",cast:3).Donut(C,12);
            Laser(s,1179.2-z,1,Except(1,P(8,0),P(0,-7)));
            s.Hit(1183.3-z,"火神爆裂",11508,inside,"以盾或防击退抵消").Guide(3,"提前补盾");
            s.Hit(1185.5-z,"台风眼",11090,inside,"内圈",cast:3).Donut(C,12);
            s.Hit(1190-z,"扩散射线",11128,inside,"MT 单吃",target:0).Spread(10,0);
            s.Hit(1195-z,"乱击之究极幻想",11597,All(C),"双坦西南，其他人西北扇形散开",cast:3);
            s.Hide(1199.4-z,weapon);
            s.Place(1201-z,fire,P(0,-16));
            s.Place(1201-z,wind,P(0,-14),0);
            s.Place(1201-z,titan,P(0,-12));
            s.Place(1201-z,a,P(-17,-5),150);
            s.Place(1201-z,b,P(14,8),270);
            var roles=Shuffle(rng,2,3,4,5,6,7);
            var eruption=roles.Take(3).ToArray();
            int stone=roles[0], songA=roles[3], songB=roles[4], pillar=roles[5];
            var fan=Slots(i=>i<2?P(-10,11):R(280+(i-2)*14,16));
            var decide=s.Hit(1201.2-z,"乱击分工",0,fan,"地火顺时针，绿标和无标去西南",lead:4)
                .Mark(songA,16).Mark(songB,16).Guide(songA,"寒风，躲坦后","寒风").Guide(songB,"寒风，躲坦后","寒风")
                .Guide(pillar,"无标，跟坦后准备引光柱","无标");
            foreach(int i in eruption) decide.Guide(i,"地火，顺时针","地火");
            var bait=Slots(i=>eruption.Contains(i)?R(354,15):i==0?P(-10,5):i==1?P(-5,8):P(-11,10));
            s.Hit(1205.1-z,"引导地火",0,bait,"地火北侧起，寒风和光柱到坦克身后");
            s.Hit(1205.7-z,"花岗岩牢狱点名",11115,hint:"地火三人中 "+Role(stone)+" 末圈入牢",
                target:stone,source:titan).Guide(stone,"第四圈放在东南分身后","第四圈入牢");
            for(int j=0;j<4;j++){
                var move=bait.ToArray();
                foreach(int i in eruption)
                    move[i]=j<3?R(new[]{30,69,114}[j],15):i==stone?bait[i]:P(6,12);
                var last=bait[stone];
                var hit=s.Hit(1206.7-z+new[]{0,2,4,5.9}[j],"地火喷发 "+(j+1)+"/4",11098,move,
                    j<3?"地火三人沿边转向东南":"入牢者留在东南，另两人向南",source:fire,lead:2).Ground(last);
                if(j==3) hit.Check((p,i)=>i==stone||Vector2.Distance(p[i],last)>8);
                else hit.Circle(last,8);
                bait=move;
                if(j==1){
                    var mark=s.Hit(1209.8-z,"双寒风之歌",11083,hint:"绿标与光柱躲在双坦身后",
                        source:a,target:songA,lead:2).Mark(songA,16).Mark(songB,16);
                    mark.Check((p,i)=>i!=songA&&i!=songB&&i!=pillar||
                        p[i].Y>p[0].Y && p[i].X<p[1].X);
                    s.Hit(1209.8-z,"另一侧寒风",11083,source:b,target:songB,lead:.1);
                }
            }
            var jail=bait[stone];
            s.Place(1211-z,gaol,jail);
            s.Hit(1218.1-z,"牢狱崩坏",11448,source:gaol,cast:7,lead:0).CastOnly();
            s.Place(1209.7-z,weapon,P(-19,0),90);
            s.Hit(1211.7-z,"光柱点名",11138,hint:Role(pillar)+" 往西顺时针引光柱",source:weapon,target:pillar,cast:2);
            s.Hit(1212-z,"寒风之歌 · 大扇形",11150,source:wind,cast:2).Cone(P(0,-14),P(0,-18),22,150);
            s.Hide(1212.9-z,a); s.Hide(1212.9-z,b);
            var rain1=Slots(i=>i==stone?jail:i==pillar?R(270,16):P(0,12));
            Drop(s,s.Hit(1214.4-z,"飞翎雨一",11085,rain1,"光柱顺时针，其他人向南救牢",source:a),
                bait.Where((x,i)=>i!=stone).Distinct().ToArray());
            s.Hit(1216-z,"大龙卷风",11073,source:a,cast:3).Ground(bait[0]).Circle(bait[0],8).Circle(bait[1],8);
            s.Hit(1216-z,"大龙卷风",11073,source:b,cast:3,lead:0).Ground(bait[1]);
            s.Hide(1214.5-z,wind);
            var rain2=Slots(i=>i==stone?jail:i==pillar?R(309,16):P(7,9));
            Drop(s,s.Hit(1216.4-z,"飞翎雨二",11085,rain2,"靠近石牢集火，光柱继续走",source:wind),
                rain1[pillar],rain1[0]);
            for(int j=0;j<6;j++)
                s.Hit(1213.7-z+j*1.1,"追踪光柱 "+(j+1)+"/6",11139,source:weapon,lead:1)
                    .Puddles().Trail(pillar,1.35,3).Guide(pillar,"向北持续跑动");
            var beam=P(-19,0);
            s.Hit(1216.8-z,"魔科学激光 · 中",11140,hint:"避开中线，救牢",cast:3)
                .Line(beam,beam+Dir(90,44),4);
            s.Hide(1217.3-z,gaol);
            s.Place(1217.9-z,weapon,beam,105);
            s.Hit(1219-z,"破牢归队",0,Except(pillar,R(355,16),P(10,3)),"光柱北侧收尾，其他人向东");
            s.Hit(1221-z,"魔科学激光 · 右",11141,Except(pillar,P(11,-11),P(10,-2)),
                "东侧准备集合",cast:3).Line(beam,beam+Dir(105,44),4);
            s.Place(1221-z,titan,P(0,-14));
            s.Place(1221-z,wind,P(0,18),0);
            s.Place(1221-z,fire,P(18,0),270);
            s.Place(1222-z,weapon,beam,75);
            var north=P(0,-14);
            var dodge=All(P(6,1));
            Slides(s,s.Hit(1224.3-z,"觉醒地裂",11121,dodge,"偏东集合，避开正中",source:titan,cast:2.2),north,180);
            s.Hit(1225.1-z,"魔科学激光 · 左",11142,hint:"避开北侧激光",cast:3)
                .Line(beam,beam+Dir(75,44),4);
            for(int j=0;j<4;j++) s.Place(1225-z,feathers[j],R(45+90*j,18));
            var tether=Except(0,P(0,8),P(0,1));
            Slides(s,s.Hit(1226.3-z,"地裂 · 追打",11298,tether,"其余人回中，MT 取南线",source:titan),north,180,true);
            Nearest(s.Hit(1227.1-z,"中高压",11081,tether,"MT 消层击落羽毛",source:wind,target:0)
                .Link(-wind-1,0,MesohighLink).Spread(3,0),0,P(0,18));
            int stack=rng.Next(1,8);
            s.Hit(1228-z,"烈焰碎击",11101,tether,"MT 留南，另七人分摊",source:fire,target:stack)
                .Mark(stack,117).Stack(stack,4,7);
            for(int i=0;i<4;i++){
                s.Hit(1228.2-z,"羽毛爆炸",11075,source:feathers[i],lead:.5).Circle(R(45+90*i,18),8);
                s.Hide(1228.3-z,feathers[i]);
            }
            s.Hide(1229-z,titan); s.Hide(1229-z,fire); s.Hide(1230-z,wind);
            Drop(s,s.Hit(1232.8-z,"飞翎雨",11085,All(P(0,-5)),"躲雨，全队减伤",source:wind),tether[0],tether[1]);
            s.Hit(1233.2-z,"魔导核爆",11143,All(P(0,-5)),"准备坦克 LB3",cast:4);
            s.Hide(1234-z,weapon);
            return s;
        }


        private static void PairOrbs(Stage s,int[] orbs,int n,Vector2[] pos,double time)
        {
            int west=n*4, east=n*4+2;
            for(int j=west;j<west+4;j++){
                var site=j<east?pos[0]:pos[2];
                double half=n==0?3:6;
                var spawn=site+new Vector2(0,(float)(j%2==0?-half:half));
                s.Place(17.75,orbs[j],spawn,Bearing(spawn,site));
                s.Place(time-.8,orbs[j],site+(spawn-site)*.35f,Bearing(spawn,site));
                s.Hide(time+.15,orbs[j]);
            }
            s.Hit(time,n==0?"以太爆雷 · 南侧短线":"以太爆雷 · 北侧长线",11145,pos,
                n==0?"双坦西南，其他六人东南，先截短线":"治疗抬血后，两组同侧去北截长线",source:orbs[west])
                .Tower(pos[0],8,2).Tower(pos[2],8,6);
            s.Hit(time,"东侧爆雷",11145,source:orbs[east],lead:0);
        }
        private static void Detonate(Stage s,double t,int slot,Vector2[] group)
            => s.Hit(t,"引爆吸附式炸弹",11130,group,"全员跟 "+Role(slot)+" 重合分摊",target:slot)
                .Stack(slot,4,8);

        private static Stage Roulette(Random rng)
        {
            var s=new Stage(5,"P5.4 以太波动 · 三神乱序与狂暴",155);
            int weapon=Weapon(s,C,false), wind=Wind(s,C,false), fire=Fire(s,C,false), titan=Earth(s,C,false);
            int clone=Fire(s,C,false);
            var orbs=Enumerable.Range(0,8).Select(_=>s.Actor(8736,2324,C,false)).ToArray();
            s.Start=All(P(0,-5));
            s.Place(2.5,weapon,C);
            s.Hit(5.4,"坦克 LB3",0,s.Start,"读条后半由 MT 开坦克 LB3").Guide(0,"保护全队");
            s.Hit(7.5,"究极",11147,s.Start,"全队减伤",cast:5).Stack(0,8,8);
            var start=Slots(i=>R(i<2?225:135,3));
            s.Hit(17.7,"以太波动",11144,start,"双坦西南，其他人东南，开坦克 LB1 后击退",cast:4,tolerance:1.6)
                .Check((p,i)=>Vector2.Distance(Layout.Unit(p[i]-C),Layout.Unit(start[i]-C))<.4)
                .Knock(C,10);
            PairOrbs(s,orbs,0,Slots(i=>R(i<2?225:135,13)),20.1);
            PairOrbs(s,orbs,1,Slots(i=>R(i<2?315:45,13)),25.2);
            int[] victims=Shuffle(rng).Take(3).ToArray();
            var tag=s.Hit(38.9,"三重吸附式炸弹",11151,All(P(0,-8)),"依次分摊 "+Names(victims));
            for(int i=0;i<3;i++) tag.Tell(victims[i],"第 "+(i+1)+" 次分摊");
            string order=new[]{"GIT","IGT","TIG"}[rng.Next(3)];
            double t=42.9;
            for(int j=0;j<3;j++){
                int marked=victims[j];
                string next="第 "+(j+1)+" 神，分摊 "+Role(marked);
                switch(order[j]){
                    case 'G':
                        s.Hit(t,"召唤迦楼罗",11475,hint:next,cast:2).Cue(next);
                        s.Place(t+.3,wind,C);
                        var outwards=All(P(0,-11));
                        s.Hit(t+7.2,"邪轮旋风",11086,outwards,"先出后进",source:wind,cast:3).Circle(C,8.7);
                        Detonate(s,t+8.4,marked,All(P(0,-5)));
                        s.Hit(t+9.3,"邪气龙卷",11087,All(P(0,-3)),"内圈停住",source:wind).Donut(C,7);
                        s.Hit(t+14.1,"大气爆发",11093,source:wind,cast:3,hint:"准备团队减伤");
                        s.Hide(t+19,wind);
                        Drop(s,s.Hit(t+21.8,"飞翎雨",11085,All(P(0,-8)),"向北躲雨",source:wind),P(0,-3));
                        t+=18.1;
                        break;
                    case 'I':
                        s.Hit(t,"召唤伊弗利特",11476,hint:next,cast:2).Cue(next);
                        s.Place(t+.3,fire,P(0,-19));
                        s.Place(t+.3,clone,P(19,0),270);
                        var corner=All(P(-11,-11));
                        s.Hit(t+4.5,"诱导地火",11097,All(P(0,-8)),"北侧诱导后跑西北",source:fire);
                        var rush=s.Hit(t+7.2,"双深红旋风",11103,corner,"西北角重合",source:fire,cast:3);
                        s.Hit(t+7.2,"双深红旋风 · 东",11103,source:clone,cast:3,lead:0);
                        Dash(rush,0); Dash(rush,90);
                        s.Hit(t+7.2,"地火喷发",11098,source:fire,lead:0).Ground(P(0,-8)).Circle(P(0,-8),8);
                        Detonate(s,t+8.5,marked,corner);
                        s.Hide(t+9,clone);
                        s.Place(t+10,fire,C);
                        s.Hit(t+15.2,"地狱之火炎",11102,All(P(0,-8)),"减伤后回北",source:fire,cast:3);
                        s.Hide(t+16,fire);
                        t+=20.1;
                        break;
                    default:
                        s.Hit(t,"召唤泰坦",11477,hint:next,cast:2).Cue(next);
                        s.Place(t+.3,titan,C);
                        var near=All(P(0,-4));
                        var far=All(P(0,-12));
                        s.Hit(t+2.1,"诱导大地之重",11108,near,"贴近泰坦，南北往返",source:titan);
                        Weight(s,titan,t+5.1,far,near);
                        Weight(s,titan,t+8.1,near,far);
                        Detonate(s,t+8.8,marked,near);
                        Weight(s,titan,t+11.1,far,near);
                        s.Hit(t+14.2,"大地之怒",11152,source:titan,cast:3,hint:"全队减伤");
                        s.Hide(t+15,titan);
                        t+=20.1;
                        break;
                }
            }
            s.Place(t,weapon,P(0,-13));
            s.Hit(t,"究极以太 · 狂暴蓄力",11148,hint:"北侧集中输出，能量满后依次退场");
            s.Hit(t+7,"最后输出窗口",0,All(P(0,-8)),"贴近神兵，完成全程站位练习");
            // No DPS calculation. A sample damage ranking is used for the eight victim cues.
            int[] orderOut={2,3,1,0,6,7,5,4};
            for(int j=0;j<8;j++)
                s.Hit(t+(j==7?49:25+3*j),"堡垒围攻 "+(j+1)+"/8",11154,target:orderOut[j],lead:1.5)
                    .Tell(orderOut[j],"判定退场");
            s.Hit(t+51,"黑蛇究极 · 狂暴",11155,hint:"狂暴时间到",lead:1.8);
            return s;
        }

    }
}
