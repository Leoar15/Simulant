using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.M12s
{
    // 整合文档 61–117 行、初始站位图与两张看刀例图。4A1，北是 -Y。
    internal sealed class M12Opening
    {
        private static readonly Vector2[] Quadrants =
        {
            new Vector2(-1,-1), new Vector2(1,1), new Vector2(-1,1), new Vector2(1,-1),
            new Vector2(-1,1), new Vector2(1,-1), new Vector2(-1,-1), new Vector2(1,1)
        };
        internal static readonly Vector2[] Cardinals =
            { new Vector2(0,-1), new Vector2(1,0), new Vector2(0,1), new Vector2(-1,0) };
        internal static readonly string[] Numbers = { "4","2","3","1","3","1","4","2" };
        internal readonly bool Vertical;
        internal readonly Vector2[] First, Second;
        internal readonly Vector2[] Lineup = new Vector2[8], Shift = new Vector2[8], Final = new Vector2[8];
        internal readonly bool[] NeedFire = new bool[8];
        internal static bool Melee(int s) => s < 2 || s == 4 || s == 5;
        internal static string Side(Vector2 p)
        {
            Vector2 d = p - M12Plan.Center;
            return Math.Abs(d.X) > Math.Abs(d.Y) ? (d.X < 0 ? "D" : "B") : (d.Y < 0 ? "A" : "C");
        }

        // 每组四个实体依次为火、暗、两只扇形。第二轮 0–3 在内，4–7 在外。
        internal M12Opening(int fireCardinal, bool vertical, int innerFireQuadrant)
        {
            Vertical = vertical;
            Vector2 c = M12Plan.Center, f = Cardinals[fireCardinal], w = Cardinals[(fireCardinal + 1) % 4];
            First = new[]{c+14*f, c-14*f, c+14*w, c-14*w};
            Vector2 d = Quadrants[innerFireQuadrant], blade = new Vector2(-d.X,d.Y);
            Second = new[]{c+5*d,c-5*d,c+5*blade,c-5*blade,c-9.9f*d,c+9.9f*d,c+9.9f*blade,c-9.9f*blade};
            bool crosses = vertical ? w.Y != 0 : w.X != 0;
            for (int s=0; s<8; ++s)
            {
                Vector2 q = Quadrants[s];
                Lineup[s] = c + (Melee(s) ? 4f : 7f)*q;
                Shift[s] = !Melee(s) || !crosses ? Lineup[s] :
                    c + (vertical ? new Vector2(5.35f*q.X,3.75f*q.Y) : new Vector2(3.75f*q.X,5.35f*q.Y));
                NeedFire[s] = Vector2.Dot(q,f) < 0;
                if (Melee(s))
                {
                    // 内火两人一起走 A/C。内暗坦走 A/C，近战输出走 B/D。
                    if (NeedFire[s]) Final[s] = c + new Vector2(0,6.8f*d.Y);
                    else Final[s] = c + (s < 2 ? new Vector2(0,-6.8f*d.Y) : new Vector2(-6.8f*d.X,0));
                }
                else
                {
                    // 外组看刀。纵刀退东西，横刀退南北；暗组远程输出多靠近正点。
                    Vector2 outer = NeedFire[s] ? -d : d;
                    float away = NeedFire[s] ? 16.2f : s < 4 ? 16.4f : 14.6f;
                    float along = NeedFire[s] ? 7.7f : s < 4 ? 9.7f : 3.4f;
                    Final[s] = c + new Vector2(outer.X*(vertical ? away : along),outer.Y*(vertical ? along : away));
                }
            }
        }

        internal bool Clipped(Vector2 p,Vector2[] actors)
        {
            for(int i=0;i<actors.Length;i++)
            {
                if (i%4<2) continue;
                Vector2 d = p-actors[i];
                // B4DC 是两片夹角各 30 度、长 50 米的相反扇形。
                if (Math.Abs(Vertical ? d.X : d.Y) <= .2679492f*Math.Abs(Vertical ? d.Y : d.X)) return true;
            }
            return false;
        }
    }

    internal sealed partial class M12Plan
    {
        internal void Opening()
        {
            var m = new M12Opening(Rng.Next(4),Rng.Next(2)==0,Rng.Next(4));
            int kickTarget = Rng.Next(8);
            At(3.5,"本体归中",v=>v.Place(-1,Center,(float)Math.PI));
            BossCast(11.1,5,0xB528,"境中奇焰",(float)Math.PI);
            BossCast(25.5,3,0xB4D8,"自我复制",(float)Math.PI);
            Step(24.8,36.7,"一运传统式预站位",m.Lineup,2.15f,"站 "+M12Opening.Numbers[Self]+
                (M12Opening.Melee(Self) ? " 方向贴目标圈，见刀沿圈挪一步" : " 标朝场中一侧，和近战配对"),37.10,"一运　自我复制");
            At(28.6,"正点四分身",v=>{
                for(int i=0;i<4;i++)v.Place(i,m.First[i]);
            });
            OpeningVolley(m,false,37.0);
            // 蛇踢在第一轮暗圈命中前起读；等暗圈结束再动。
            Vector2 forward = Vector2.Zero;
            At(40.95,"蛇踢锁定随机队员",v=>{
                Vector2 aim = v.Pos[kickTarget]-Center;
                forward = aim.LengthSquared() < .001f ? M12Opening.Cardinals[0] : Vector2.Normalize(aim);
                float face = Face(Center,Center+forward);
                v.Place(-1,Center,face);
                v.Cast(-1,0xB527,4.7f,Center,face);
            });
            At(41.42,"躲蛇踢",v=>{
                v.Hint((m.NeedFire[Self] ? "火组，下一轮接火" : "暗组，下一轮接暗")+"。先去本体背后！",m.NeedFire[Self] ? "火组" : "暗组");
                for(int s=0;s<8;s++)if(s!=Self)v.Move(s,Center-forward*4.3f,45.55,46.05);
                v.Guide(Center-forward*4.3f,2,4.5);
            });
            At(45.95,"蛇踢正面半场",v=>{
                if(Vector2.Dot(v.Pos[Self]-Center,forward)>=0)v.Fail("蛇踢打正面半场，先绕到本体背后。");
                v.Cone(Center,Face(Center,Center+forward),180,40,ImpactSeconds);
            });
            At(46.3,"本体转回正北",v=>v.Place(-1,Center,(float)Math.PI));
            At(49.25,"四分身各自分裂",v=>{
                for(int i=0;i<4;i++)
                {
                    Vector2 d = m.First[i]-Center;
                    Vector2 side = new Vector2(-d.Y,d.X);
                    if(side.LengthSquared()<.01f)side=Vector2.UnitX;
                    side = Vector2.Normalize(side)*5;
                    v.Place(i,m.First[i]-side);
                    v.Place(i+4,m.First[i]+side);
                }
                v.Hint((m.NeedFire[Self] ? "跟火，找斜点" : "跟暗，找空正点的对面")+
                    (M12Opening.Melee(Self) ? "，看内侧分身" : "，看外侧分身"));
            });
            At(54.25,"火暗先跳",v=>{
                foreach(int id in new[]{0,1,4,5})v.Place(id,m.Second[id]);
            });
            At(55.28,"扇形后跳",v=>{
                foreach(int id in new[]{2,3,6,7})v.Place(id,m.Second[id]);
            });
            string duty = M12Opening.Melee(Self) ? (m.NeedFire[Self] ? "内火分摊" : "内暗分散")
                : m.NeedFire[Self] ? "外火靠边分摊" : Self<4 ? "外暗贴边" : "外暗往正点多走";
            Step(54.4,61.35,"火暗换组",m.Final,2.7f,duty+"，去 "+M12Opening.Side(m.Final[Self])+" 方向",62.88,
                m.NeedFire[Self] ? "火组" : "暗组");
            OpeningVolley(m,true,58.45);
            At(63.25,"收回一运分身",v=>{for(int i=0;i<8;i++)v.Hide(i);});
            AddSobat(65.0);
        }

        private void OpeningVolley(M12Opening m,bool second,double start)
        {
            var actors = second ? m.Second : m.First;
            var label = second ? "八分身" : "四分身";
            At(start,label+"有翼灾变",v=>{
                int a=8;
                for(int i=0;i<actors.Length;i++)
                {
                    int kind=i%4;
                    uint action = kind==0 ? 0xB4DDu : kind==1 ? 0xB4DFu : m.Vertical ? 0xB4DAu : 0xB4DBu;
                    v.Cast(i,action,2.7f,actors[i]);
                    if(kind<2)continue;
                    for(int j=0;j<2;j++)
                    {
                        float angle=(float)((m.Vertical ? 0 : Math.PI/2)+j*Math.PI);
                        if(angle>Math.PI)angle-=(float)(2*Math.PI);
                        v.Place(a,actors[i],angle);
                        v.Cast(a++,0xB4DC,3.7f,actors[i],angle);
                    }
                }
                v.Say(m.Vertical ? "纵刀打 A/C 轴" : "横刀打 B/D 轴");
            });
            if(!second)Step(start+.05,start+2.85,"沿目标圈避刀",m.Shift,0,hold:start+4.36);
            // 火锁最近一人，暗锁最近两人。两种攻击先取同一批引导目标，再按各自命中时刻检查 5 米范围。
            var targets = new int[actors.Length][];
            At(start+2.98,label+"锁定引导",v=>{
                var pos=v.Pos;
                for(int i=0;i<actors.Length;i++)if(i%4<2)
                {
                    int n=i%4==0 ? 1 : 2;
                    targets[i]=Enumerable.Range(0,8).OrderBy(s=>Vector2.DistanceSquared(pos[s],actors[i])).Take(n).ToArray();
                    foreach(int s in targets[i])v.Ring(pos[s],5,n==1 ? .35 : 1.32,n==1);
                }
            });
            At(start+3.23,label+"天顶猛击",v=>ResolveOpeningVolley(v,m,actors,targets,second,true));
            At(start+4,label+"扇形判定",v=>{
                if(m.Clipped(v.Pos[Self],actors))v.Fail("踩到有翼灾变，"+(m.Vertical ? "纵刀左右躲。" : "横刀上下躲。"));
            });
            At(start+4.28,label+"强力魔法",v=>ResolveOpeningVolley(v,m,actors,targets,second,false));
        }

        private void ResolveOpeningVolley(M12View v,M12Opening m,Vector2[] actors,int[][] targets,bool second,bool fire)
        {
            var pos=v.Pos;
            int count=0;
            bool badStack=false;
            for(int i=fire?0:1;i<actors.Length;i+=4)
            {
                int helper=16+(i/4)*2;
                foreach(int target in targets[i])
                {
                    Vector2 at = pos[target];
                    if(fire)
                    {
                        v.Hit(i,0xB4DE,at);
                        v.Place(i,at);
                        if(!second)actors[i]=at;
                    }
                    else
                    {
                        v.Place(helper,actors[i],Face(actors[i],at));
                        v.Hit(helper++,0xB4E0,at,Face(actors[i],at));
                    }
                    int[] hits=Enumerable.Range(0,8).Where(s=>Vector2.DistanceSquared(pos[s],at)<=25).ToArray();
                    foreach(int s in hits)v.Status(s,(ushort)(fire ? 0xB79 : 0xCFB),fire?25f:24f);
                    if(!hits.Contains(Self))continue;
                    count++;
                    if(fire && hits.Length!=2)badStack=true;
                }
            }
            if(badStack)v.Fail("天顶猛击需要两人一起分摊。");
            else if(count>1)v.Fail(fire ? "同时吃到两次火分摊。" : "强力魔法重叠，两个暗圈中心要分开超过 5 米。");
            else if(second && (count==1)!=(m.NeedFire[Self]==fire))v.Fail(fire ? "第二轮火分摊分组错误。" : "第二轮暗圈分配错误。");
            else if(!second && !fire && (count==1)!=m.NeedFire[Self])v.Fail("一轮暗圈引导错位，检查数字点内外和同组间距。");
        }

        // B521–B524 依次为原地、左转、掉头、右转；后续 B525 仍是正面半场。
        internal void AddSobat(double start)
        {
            int turn = Rng.Next(4);
            Vector2 second = Vector2.Zero;
            double share = start+5.56, kick = start+10.14, end = start+12.59;
            At(start,"双重飞踢读条",v=>{
                v.Place(-1,Center,(float)Math.PI);
                v.Icon(0,0x256);
                v.Cast(-1,0xB520,4.7f,Center,(float)Math.PI);
                v.Hint(Self<2 ? "双坦朝北一起接正面死刑" : "双重飞踢，去南侧背后");
                for(int s=0;s<8;s++)
                {
                    Vector2 p=s<2 ? P(s*1.2f,-4.2f) : P((s-4.5f)*.6f,3.8f);
                    if(s!=Self)v.Move(s,p,start+4.4,share+.05);
                    else v.Guide(p,2,4.7);
                }
            });
            At(share,"双重飞踢分摊",v=>{
                var pos=v.Pos;
                Vector2 mt=pos[0]-Center;
                if(mt.LengthSquared()<.01f)mt=M12Opening.Cardinals[0];
                mt=Vector2.Normalize(mt);
                float heading=Face(Center,Center+mt);
                v.Hit(-1,(uint)(0xB521+turn),pos[0],heading);
                bool front=Vector2.Dot(pos[Self]-Center,mt)>=0;
                if(Self==0 && (mt.Y>-.7f || Vector2.Dot(pos[1]-Center,mt)<0))v.Fail("MT 把死刑朝北带，让 ST 一起分摊。");
                else if(front!=(Self<2))v.Fail(Self<2 ? "和 MT 一起接正面死刑。" : "双重飞踢正面只有双坦参与。");
                second=turn==0 ? mt : turn==1 ? new Vector2(mt.Y,-mt.X) : turn==2 ? -mt : new Vector2(-mt.Y,mt.X);
                heading=Face(Center,Center+second);
                v.Place(-1,Center,heading);
                v.Place(8,Center,heading);
                v.Cast(8,0xB525,4.3f,Center,heading);
                v.Hint("转向后全员躲背后"+(Self<2 ? (Self==0 ? "，再往左出圈" : "，再往右出圈") : ""));
                for(int s=0;s<8;s++)
                {
                    Vector2 p=Center-second*(s<2 ? 1.6f : 3.8f);
                    if(s!=Self)v.Move(s,p,kick-.35,s<2 ? kick+.05 : end+.1);
                    else v.Guide(p,1.4f,kick-share);
                }
            });
            At(kick,"双重飞踢第二脚",v=>{
                if(Vector2.Dot(v.Pos[Self]-Center,second)>=0)v.Fail("第二脚打转向后的正面，双坦也要躲。");
                v.Cone(Center,Face(Center,Center+second),180,40,ImpactSeconds);
                for(int s=0;s<2;s++)
                {
                    Vector2 p=Center+new Vector2(second.Y,-second.X)*(s==0 ? 12.1f : -12.1f);
                    if(s!=Self)v.Move(s,p,end-.22,end+.1);
                    else v.Guide(p,2.5f,end-kick);
                }
                v.Hint("魔力连击，按新面向 MT 左、ST 右，其他人留背后");
            });
            At(end,"魔力连击",v=>{
                var pos=v.Pos;
                bool overlap=false;
                for(int s=0;s<2;s++)
                {
                    v.Place(9+s,Center);
                    v.Hit(9+s,0xB526,pos[s]);
                    v.Ring(pos[s],10,.65);
                    if(Self==s)overlap|=Enumerable.Range(0,8).Any(i=>i!=s && Vector2.DistanceSquared(pos[i],pos[s])<=100);
                    else overlap|=Vector2.DistanceSquared(pos[Self],pos[s])<=100;
                }
                if(overlap)v.Fail("魔力连击以双坦为中心，避开 10 米范围。");
            });
        }
    }
}
