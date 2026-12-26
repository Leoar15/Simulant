using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static Simulant.Content.U6a.Presets.P1KnightsPlan;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(1.1)]
    internal sealed class P1门神走位 : DsrPracticePreset
    {
        public override PhaseData Phase=>U6a.P1;
        public override string Name=>"P1 门神（开场至天火锁链）";
        protected override string MoogleDescription => KnightsInstructions + "锁链按手柄图案站位，北侧从左到右为三角治疗、叉坦克、方坦克。";
        public override string Description=>"开场内圈与七人分摊、两轮多维空间斩、信仰击退、四次冲锋、光球与处刑，直至四对手柄锁链和八人天火。第一轮标记去北，第二轮标记去南，同侧按岗位顺序从西到东放线。开场由 ST 截线引导盾击，MT 引导处刑。练习采用 9 米裂缝、32 米断链。省略治疗打断、血量和后续纯粹灵魂。";
        public override Type SimLogicType=>typeof(P1门神走位Logic);
        public override List<SimOptionBase> Options {get;}=new List<SimOptionBase>{
            GuideOption(),
            new ComboBoxOption<int>(nameof(P1门神走位Logic.PlayerSlot),"自身岗位",1,new Map<int>{[1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"}),
            new ComboBoxOption<int>(nameof(P1门神走位Logic.Segment),"练习范围",0,new Map<int>{[0]="开场至天火锁链",[1]="单练两轮多维空间斩",[2]="单练天火锁链"}),
            new ComboBoxOption<int>(nameof(P1门神走位Logic.Mark),"首轮劈砍分工",0,new Map<int>{[0]="随机",[1]="直线点名",[2]="扇形分摊"}),
            new ComboBoxOption<int>(nameof(P1门神走位Logic.Hints),"个人站位提示",0,new Map<int>{[0]="显示",[1]="关闭"})
        };
    }

    internal partial class P1门神走位Logic : DsrGuideLogic
    {
        [SimOption] public int PlayerSlot {get;set;}
        [SimOption(Optional=true)] public int Segment {get;set;}
        [SimOption(Optional=true)] public int Mark {get;set;}
        [SimOption] public int Hints {get;set;}
        private static readonly string[] Roles={"MT","ST","H1","H2","D1","D2","D3","D4"};
        private static readonly string[] Dirs={"北","东北","东","东南","南","西南","西","西北"};
        private readonly SimActor[] _helpers=new SimActor[5];
        private readonly List<Vector2> _rifts=new List<Vector2>();
        private readonly List<SimActor> _riftModels=new List<SimActor>();
        private readonly bool[] _broken=new bool[4];
        private readonly List<int> _riftOwners=new List<int>();
        private int[] _order,_slots;
        private int _card,_turn;
        private SimActor _axe,_sword,_mage;
        private int Me=>PlayerSlot-1;
        private Vector2[] Snapshot()=>Party.Select(a=>a.JudgementPosition).ToArray();
        private static float Heading(Vector2 a,Vector2 b)=>(float)Math.Atan2(b.X-a.X,b.Y-a.Y);
        private void Say(string text)=>GameChat.SendEcho("［门神］"+text);
        private void Guide(string text) => GuideEcho("［门神］"+text);
        private bool ShowHints => Hints==0 && !EntityManager.BlindPractice;
        private void Fail(string mech,string detail,IEnumerable<int> slots) => ReportPracticeMistake(slots,mech+"："+detail);
        public P1门神走位Logic(PluginHost host,SimPresetBase preset):base(host,preset){}
        protected override void BuildTimeline(SimTimeline t)=>t.At(0,()=>GeneratePartyMembers(PlayerSlot,ReadyKnights),"准备八人小队");
        private void Spawn(uint id,uint name,Vector2 p,Action<SimActor> ready,bool targetable=false)
        {
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec{BNpcBaseId=id,BNpcNameId=name,
                Level=90,MaxHealthPoints=3000000,Pos=new Vector3(p,0),Heading=0,Targetable=targetable},ready);
        }
        private void ReadyKnights()
        {
            _order=SlashSlots(Random,Me,Mark);
            _slots=UseMoogleGuide ? MoogleChainSlots(Random) : ChainSlots(Random);
            _card=Random.Next(4);_turn=Random.Next(2)==0?-1:1;
            var ready=WhenAllActorsReady(HeartMode==0?8:11,()=>Scheduler.ScheduleAfter(0.5,BeginExercise,"门神就位"));
            Spawn(12601,3634,C+new Vector2(0,-1),a=>{_sword=a;ready();},true);
            Spawn(12602,3639,C,a=>{_axe=a;ready();},true);
            Spawn(12603,3642,Point(0,22),a=>{_mage=a;ready();});
            SpawnHelpers(_helpers,new Vector3(C,0),ready);
            if(HeartMode!=0) SpawnHeartActors(ready);
        }
        private void MoveBot(int s,Vector2 p,double arrive,double hold=10)
        {
            if(s==Me)return;
            var now=Scheduler.ElapsedSeconds;
            Party[s].MoveForMechanic(SimPosition.Ellipse(p,0.04f),now+arrive,now+Math.Max(arrive,hold),urgent:true);
        }
        private void Effect(SimActor src,uint id,SimActor target,float heading,IEnumerable<int> slots)
            =>src.ExecuteActionEffect(id,target,heading,slots.Select(s=>Party[s]),8,0,false);
        private void AtEffect(SimActor src,uint id,Vector2 p,float heading,IEnumerable<int> slots)
            =>src.ExecuteActionEffectAt(id,new Vector3(p,0),heading,hitTargets:slots.Select(s=>Party[s]),packetTargetCapacity:8,damageHits:false);
        private void BeginExercise()
        {
            for(int i=0;i<8;i++) Party[i].Pos=C+new Vector2((i%4-1.5f)*0.4f,i<4?-1:1);
            var t=new SimTimeline();
            if(HeartMode==1) {
                for(int d=0;d<8;d++) Party[_slots[d]].Pos=Point(d,18.4f);
                AddHeart(t,P1HeartPlan.PrisonAfterFlame);
            } else if(Segment==0) {
                Opener(t);Slashes(t,34.7);Charges(t,50.7);Chains(t,76.9);
                if(HeartMode==2)
                    AddHeart(t,UseMoogleGuide ? MooglePrisonStart : P1HeartPlan.PrisonInFull);
                else End(t,85.9);
            } else if(Segment==1) {Slashes(t,2);End(t,16.2);}
            else {Chains(t,2);End(t,11);}
            EntityManager.SupportRun?.Append(t,8,86,_axe,this,166.75,_sword);
            Play(t);
        }
        private void End(SimTimeline t,double when)
        {
            t.At(when,()=>{if(!IsStage) Session.TrySetResult(SimSessionResult.Cleared);Say(PracticeCompletion("本次站位通过。")); FinishTimeline();},"结束门神练习");
        }
        private void Opener(SimTimeline t)
        {
            t.At(1,()=>{Guide("ST 接盾击去北，其余七人在场中偏南靠近。");for(int s=0;s<8;s++)MoveBot(s,s==1?Point(0,4):C+new Vector2((s%4-1.5f)*0.3f,3.6f+(s/4)*0.35f),4,27);});
            t.At(2.2,()=>_sword.Cast(25300u,target:_sword,castTime:4));
            t.At(14.25,()=>{
                _axe.Cast(25306u,target:_axe,castTime:5,executeOnFinish:false);
                _holder=Random.Next(8);_sword.TetherTo(Party[_holder],84);
                BlindCue("［盾击］"+(_holder==Me?"你被连线":"连线 "+Roles[_holder]));
                if(_holder!=1) {Guide("盾击线在 "+Roles[_holder]+"，ST 穿过连线后去北。");MoveBot(1,Vector2.Lerp(_sword.Pos,Party[_holder].Pos,0.48f),1.4,3);}
                else Guide("盾击直接点 ST，ST 去北。");
            });
            t.Repeat(14.35,0.10,48,_=>{
                if(_holder==1)return;
                if(!Intercepts(_sword.Pos,Party[_holder].JudgementPosition,Party[1].JudgementPosition))return;
                _sword.CancelTether(0,84);_holder=1;_sword.TetherTo(Party[1],84);MoveBot(1,Point(0,4),1.35,10);
                if(Me==1)Guide("盾击已接，向北。");
                if(Me==1)BlindCue("［盾击］你已接线");
            },"ST 穿过盾击连线");
            t.At(19.25,()=>{
                var p=Snapshot();var outside=Enumerable.Range(0,8).Where(s=>!Near(C,p[s],6)).ToArray();
                Effect(_axe,25306u,_axe,0,outside);
                if(_holder!=1)Fail("盾击交接","ST 未接到盾击连线。",new[]{1});
                var source=_sword.Pos;var dir=Heading(source,p[_holder]);
                var bash=Enumerable.Range(0,8).Where(s=>Laser(source,p[_holder],p[s],4,Vector2.Distance(source,p[_holder])+0.1f)).ToArray();
                Effect(_sword,25297u,Party[_holder],dir,bash);_sword.CancelTether(0,84);
                if (UseMoogleGuide && HeartMode==2)
                    Party[_holder].SetStatus((ushort)0xC5D,5.95f,source:_sword);
                if(outside.Length>0)Fail("开场虚空空间斩","需全员进入内圈。",outside);
                if(_holder==1&&bash.Any(s=>s!=1))Fail("开场盾击","盾击波及了队友。",BashErrors(p,bash));
                int bait=Enumerable.Range(0,8).OrderByDescending(s=>Vector2.DistanceSquared(p[s],_mage.Pos)).First();
                _stackBait=bait;
                _mage.Cast(25309u,target:Party[bait],castTime:5,executeOnFinish:false);
            });
            void Bladedance()
            {
                var p=Snapshot();var src=_sword.Pos;
                var hit=Enumerable.Range(0,8).Where(s=>Cone(src,p[_holder],p[s],0.7071068f,16)).ToArray();
                Effect(_sword,25299u,Party[_holder],Heading(src,p[_holder]),hit);
                if(_holder==1&&hit.Any(s=>s!=1))Fail("圣剑舞","ST 的扇形波及了队友。",BashErrors(p,hit));
            }
            if (UseMoogleGuide && HeartMode==2)
            {
                t.At(21.34,()=>_sword.ExecuteActionEffect(25298u,_sword),"圣剑舞起手");
                t.Repeat(22.30,.445,6,_=>Bladedance(),"圣剑舞连续斩击");
            }
            else t.At(22.3,Bladedance);
            t.At(24.3,()=>{
                var p=Snapshot();var hit=Enumerable.Range(0,8).Where(s=>Near(p[_stackBait],p[s],4)).ToArray();
                Effect(_mage,25309u,Party[_stackBait],0,hit);
                if(hit.Length!=7||hit.Contains(1))Fail("开场分摊","七名非盾击队员需进入分摊。",Enumerable.Range(0,8).Where(s=>hit.Contains(s)==(s==1)));
            });
        }
        private int _stackBait,_holder;
        private static IEnumerable<int> BashErrors(Vector2[] positions,int[] hits)
            => positions[1].Y>=C.Y ? new[]{1} : hits.Where(s=>s!=1);
        private void Slashes(SimTimeline t,double start)
        {
            t.At(start,()=>{_sword.SetTargetable(false); _sword.ActorSetPos(new Vector3(Point(0,55),0),0);
                _axe.Cast(25302u,target:_axe,castTime:5,executeOnFinish:false);MarkSlashes(true);});
            t.At(start+6.1,()=>ResolveSlash(true));
            t.Repeat(start+6.2,0.2,35,_=>CheckHazards(),"监控第一轮遗留的裂缝");
            t.At(start+6.95,()=>{Effect(_axe,25365u,_axe,0,Array.Empty<int>());MarkSlashes(false);});
            t.At(start+13.2,()=>ResolveSlash(false));
        }
        private int[] SlashOrder(bool north)=>north?_order:_order.Skip(4).Concat(_order.Take(4)).ToArray();
        private static string SlashMark(int index, bool north) => (north ? "1AB2" : "4DC3")[index].ToString();
        internal static Vector2 MoogleSlashSpot(int index, bool north)
        {
            if (index >= 4) return SlashSpot(index, north);
            var point = DsrGuidePreset.Knights[SlashMark(index, north)].Value;
            return new Vector2(point.X, point.Y);
        }
        private void MarkSlashes(bool north)
        {
            if (UseMoogleGuide)
            {
                // 按点名时从西到东的站位分配四束，避免队友交叉抢点。
                int first = north ? 0 : 4;
                var line = _order.Skip(first).Take(4).OrderBy(slot=>Party[slot].JudgementPosition.X).ToArray();
                line.CopyTo(_order, first);
            }
            var order=SlashOrder(north);
            for(int i=0;i<8;i++){
                int s=order[i];if(i<4) Party[s].ActorControl(ActorControlCategory.TargetIcon,234,Party[s].Id);
                if(s==Me)BlindCue("［门神］"+(i<4?"直线点名 · 第 "+(i+1)+" 人":"无标"));
                MoveBot(s,UseMoogleGuide ? MoogleSlashSpot(i,north) : SlashSpot(i,north),4.9,7.1);
                if(s==Me&&ShowHints)
                {
                    if (UseMoogleGuide && i<4) Say("去 "+SlashMark(i,north)+" 标点放直线。");
                    else Say(i<4?(north?"北半场":"南半场")+"从西向东第 "+(i+1)+" 束直线。":(north?"南":"北")+"侧分摊。");
                }
            }
        }
        private void ResolveSlash(bool north)
        {
            var order=SlashOrder(north);var marked=order.Take(4).ToArray();var p=Snapshot();
            int bait=order.Skip(4).OrderBy(s=>Vector2.DistanceSquared(p[s],C)).First();
            for(int i=0;i<4;i++){
                var hits=Enumerable.Range(0,8).Where(s=>Laser(C,p[marked[i]],p[s],4,70)).ToArray();
                AtEffect(_helpers[i],25303u,C,Heading(C,p[marked[i]]),hits);
            }
            var cone=Enumerable.Range(0,8).Where(s=>Cone(C,p[bait],p[s],0.5f,40)).ToArray();
            AtEffect(_helpers[4],25582u,C,Heading(C,p[bait]),cone);
            var prior = _rifts.ToArray();
            var error = CheckSlash(p, marked, bait, prior);
            if (error != null)
                Fail("多维空间斩",error,UseMoogleGuide
                    ? SlashErrorsAt(p,marked,bait,prior,i=>MoogleSlashSpot(i,north))
                    : SlashErrors(p,marked,bait,prior,north));
            foreach(int slot in marked) {
                var tip=Tear(p[slot]);_rifts.Add(tip);_riftOwners.Add(slot);
                Spawn(13071,3293,tip,actor=>_riftModels.Add(actor));
            }
        }
        private void CheckHazards()
        {
            var p=Snapshot();
            ReportPracticeEntries("门神场边",Enumerable.Range(0,8).Where(s=>!Inside(p[s])));
            ReportPracticeEntries("次元裂缝",Enumerable.Range(0,8).Where(s=>_rifts.Any(r=>Near(p[s],r,TearRadius))));
        }
        private void Knockback()
        {
            Effect(_axe,25308u,_axe,0,Enumerable.Range(0,8));
            SimKnockback.Resolve(Scheduler,Party,KnockbackEffect.RadialFromRow(C,169),suspendFor:0.85);
        }
        private void Charges(SimTimeline t,double start)
        {
            var path=DashPath(_card,_turn);
            int tank = UseMoogleGuide ? 1 : 0;
            t.At(start,()=>{
                _sword.SetTargetable(true);_sword.ActorSetPos(new Vector3(path[0],0),Heading(path[0],C));
                for(int s=0;s<8;s++)MoveBot(s,Point(_card*2+4,5f),3.8,9);
                Guide(UseMoogleGuide ? "以剑骑为 12 点，开防击退，去首次冲锋同侧的下半场。白球炸开后 ST 远离队友接处刑。" :
                    "首次信仰队友会开防击退。看剑骑首次冲锋，再向第一冲去向一侧的安全象限移动。MT 去得更远，单独接处刑。");
            });
            t.At(start+1.15,()=>_axe.Cast(25308u,target:_axe,castTime:4,executeOnFinish:false));
            t.At(start+2.2,()=>_sword.Cast(25300u,target:_sword,castTime:4));
            t.At(start+4.4,()=>{for(int s=0;s<8;s++)if(s!=Me)Party[s].SetStatus((ushort)(s==2||s==3||s==7?160:1209),4,source:Party[s]);});
            t.At(start+5.15,Knockback);
            t.Repeat(start+5.65,0.2,58,_=>CheckHazards(),"场边及裂缝");
            double[] times={8.39,9.45,10.52,11.59};
            double[][] delays={new[]{0.24,0.51,0.91},new[]{0.30,0.52,0.96},new[]{0.26,0.48},new[]{0.25,0.55,0.99}};
            for(int n=0;n<4;n++){
                int d=n; Vector2 from=path[d],to=path[d+1];
                t.At(start+times[d],()=>{
                    float heading=Heading(from,to);var p=Snapshot();
                    int[] hit=Enumerable.Range(0,8).Where(s=>Laser(from,to,p[s],3,Vector2.Distance(from,to))).ToArray();
                    AtEffect(_sword,25294u,to,heading,hit);
                    _sword.ActorSetPos(new Vector3(to,0),heading);
                    if(d==0)for(int s=0;s<8;s++)MoveBot(s,UseMoogleGuide ? MoogleDashSafe(_card,_turn,false) : DashSafe(_card,_turn,s==tank),2.2,12);
                    if(hit.Length>0)Fail("光翼斩",Names(hit)+" 进入了冲锋路线。",hit);
                });
                for(int nOrb=0;nOrb<Orbs[d].Length;nOrb++){
                    var at=Vector2.Lerp(from,to,Orbs[d][nOrb]);double when=start+times[d]+delays[d][nOrb];
                    SimActor orb=null;
                    t.At(when,()=>{Spawn(13070,4385,at,a=>orb=a);if(_rifts.Any(p=>Near(at,p,7)))Fail("裂缝与光球","光球掉在裂缝旁，触发连锁爆炸。",_riftOwners.Where((owner,index)=>Near(at,_rifts[index],7)));});
                    t.At(when+1.15,()=>orb?.Cast(25295u,target:orb,castTime:1,executeOnFinish:false));
                    t.At(when+2.16,()=>{
                        var p=Snapshot();var hit=Enumerable.Range(0,8).Where(s=>Near(p[s],at,9)).ToArray();
                        AtEffect(orb??_helpers[0],25295u,at,0,hit);
                        if(hit.Length>0)Fail("光球爆炸",Names(hit)+" 进入了光球范围。",hit);
                    });
                    t.At(when+4.4,()=>{if(orb!=null)EntityManager.Delete(orb);});
                }
            }
            if (UseMoogleGuide)
                t.At(start+12.20,()=>{
                    MoveBot(tank,MoogleDashSafe(_card,_turn,true),1.7,3);
                    if (Me==tank && ShowHints) Say("头顶白球已炸，ST 沿对角线远离人群，单独接处刑。");
                },"莫古力白球后 ST 拉开");
            t.At(start+14.13,()=>{
                var p=Snapshot();var hit=Enumerable.Range(0,8).Where(s=>Near(p[s],p[tank],5)).ToArray();
                AtEffect(_sword,25301u,p[tank],0,hit);_sword.ActorSetPos(new Vector3(p[tank],0),Heading(p[tank],C));
                if(hit.Length!=1)Fail("处刑",Names(hit.Where(s=>s!=tank))+" 与 "+Roles[tank]+" 重叠。",hit.Where(s=>s!=tank));
            });
            t.At(start+17.05,()=>{
                _rifts.Clear();_riftOwners.Clear();foreach(var actor in _riftModels)EntityManager.Delete(actor);_riftModels.Clear();
                _sword.ActorSetPos(new Vector3(Point(0,1),0),0);
                for(int s=0;s<8;s++)MoveBot(s,Point(s,1.1f),4,12);
            });
        }
        private static string Names(IEnumerable<int> slots)=>string.Join("、",slots.Select(s=>Roles[s]));
        private void Chains(SimTimeline t,double start)
        {
            t.At(start,()=>{
                _sword.ActorSetPos(new Vector3(Point(0,1),0),0);
                for(int d=0;d<8;d++){
                    var a=Party[_slots[d]];a.ActorControl(ActorControlCategory.TargetIcon,Icons[d],a.Id);
                    if(_slots[d]==Me)BlindCue("［天火锁链］"+DsrBlindIdentity.Shape(Icons[d])+" · 搭档 "+Roles[_slots[(d+4)%8]]);
                    MoveBot(_slots[d],Point(d,2.4f),3.7,6.4);
                    if(_slots[d]==Me && ShowHints)Say("天火锁链站场心偏"+Dirs[d]+"，借击退向"+Dirs[d]+"断链。");
                }
                _mage.Cast(25310u,target:_mage,castTime:7,executeOnFinish:false);
            });
            t.At(start+1.1,()=>_axe.Cast(25308u,target:_axe,castTime:4,executeOnFinish:false));
            t.At(start+4,()=>{for(int d=0;d<4;d++){var a=Party[_slots[d]];var b=Party[_slots[d+4]];a.TetherTo(b,9);
                a.SetStatus((ushort)769,3.5f,source:_mage);b.SetStatus((ushort)769,3.5f,source:_mage);}});
            t.At(start+5.1,Knockback);
            t.At(start+6.02,()=>{for(int d=0;d<8;d++)MoveBot(_slots[d],Point(d,18.4f),0.6,4);});
            t.Repeat(start+4.05,0.08,44,_=>{
                CheckHazards();var p=Snapshot();
                for(int d=0;d<4;d++)if(!_broken[d]&&Breaks(p[_slots[d]],p[_slots[d+4]])){
                    _broken[d]=true;Party[_slots[d]].CancelTether(0,9);
                    Party[_slots[d]].RemoveStatus((ushort)769,_mage);Party[_slots[d+4]].RemoveStatus((ushort)769,_mage);
                }
            },"检查场边及同标锁链");
            t.At(start+7.15,()=>{
                var bad=Enumerable.Range(0,4).Where(d=>!_broken[d]).ToArray();
                if(bad.Length>0){var s=bad.SelectMany(d=>new[]{_slots[d],_slots[d+4]}).ToArray();Effect(_mage,25312u,_mage,0,s);Fail("圣锁",Names(s)+" 未拉断同标记锁链。",s.Where(slot=>Vector2.Dot(Party[slot].JudgementPosition-C,Point(Array.IndexOf(_slots,slot),1)-C)<=16.001f));}
            });
            t.At(start+7.7,()=>{
                var p=Snapshot();var clipped=new HashSet<int>();
                for(int s=0;s<8;s++){
                    var hits=Enumerable.Range(0,8).Where(j=>Near(p[s],p[j],10)).ToArray();
                    AtEffect(_helpers[s%5],25311u,p[s],0,hits);
                    foreach(var j in hits)if(j!=s)clipped.Add(j);
                }
                if(clipped.Count>0)Fail("天火",Names(clipped)+" 被其他队员的分散击中。",clipped);
            });
        }
    }
}
