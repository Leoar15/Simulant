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

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(2.2)]
    internal sealed class P2圣杖陨石 : DsrPracticePreset
    {
        public override string Name => "P2 圣杖后半（冰火、七陨石与双塔）";
        protected override string MoogleDescription => MeteorInstructions;
        public override string Description => "从二运冰火前开始。点名同为坦奶或同为输出，红标换到南北，顺时针绕半圈。练五或六外塔的正南北起跑布局，不含偏侧、诅咒塔与前半骑士冲锋。外侧用防击退，内侧对准末塔借击退入塔。练习将踩冰火记为失误。";
        public override PhaseData Phase => U6a.P2;
        public override Type SimLogicType => typeof(P2圣杖陨石逻辑);
        public override List<SimOptionBase> Options {get;}=new List<SimOptionBase>
        {
            GuideOption(),
            new ComboBoxOption<int>(nameof(P2圣杖陨石逻辑.PlayerSlot),"本人位置",1,new Map<int>
                { [1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4" }),
            new ComboBoxOption<int>(nameof(P2圣杖陨石逻辑.MyDuty),"本人任务",0,new Map<int>
                { [0]="随机",[1]="陨石点名",[2]="同组无标",[3]="异组内塔",[4]="异组外塔" }),
            new ComboBoxOption<int>(nameof(P2圣杖陨石逻辑.Guidance),"分工提示",1,new Map<int>{[0]="仅读点名",[1]="提示本人分工"})
        };
    }

    internal class P2圣杖陨石逻辑 : DsrGuideLogic
    {
        [SimOption] public int PlayerSlot {get;set;}
        [SimOption] public int MyDuty {get;set;}
        [SimOption] public int Guidance {get;set;}
        private P2MeteorPlan _p;
        private readonly SimActor[] _h=new SimActor[13];
        private SimActor _ice,_fire,_tower,_meteor,_knock;
        private readonly Vector2[] _ices=new Vector2[4];
        private readonly EventObject[] _pools=new EventObject[8];
        private readonly List<Vector2> _dropped=new List<Vector2>();
        private readonly List<SimActor> _comets=new List<SimActor>();
        private bool _cometsCleared;
        private double _origin;
        private static Vector3 V(Vector2 p) => new Vector3(p,0);
        public P2圣杖陨石逻辑(PluginHost host,SimPresetBase preset):base(host,preset){}
        protected override void BuildTimeline(SimTimeline timeline) => timeline.At(0,()=>GeneratePartyMembers(PlayerSlot,PrepareScene),"准备圣杖陨石小队");
        private void PrepareScene()=>PrepareMeteorActors(()=>BeginMeteor(true));
        protected void PrepareMeteorActors(Action next)
        {
            _p=new P2MeteorPlan(Random,PlayerSlot-1,MyDuty,UseMoogleGuide);
            var ready=WhenAllActorsReady(18,()=>Scheduler.ScheduleAfter(0.2,next,"圣杖骑士就绪"));
            Spawn(0x315E,3643,45,a=>_ice=a,ready);
            Spawn(0x313B,3642,135,a=>_fire=a,ready);
            Spawn(0x315C,3640,225,a=>_tower=a,ready);
            Spawn(0x315F,3644,315,a=>_meteor=a,ready);
            Spawn(0x313A,3639,0,a=>_knock=a,ready,true);
            SpawnHelpers(_h,V(P2MeteorPlan.Center),ready);
        }
        private void Spawn(uint id,uint name,int angle,Action<SimActor> receive,Action ready,bool middle=false)
        {
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec {
                BNpcBaseId=id,BNpcNameId=name,Level=90,MaxHealthPoints=1000000,Targetable=false,
                Pos=V(middle?P2MeteorPlan.Center:P2MeteorPlan.At(angle,22)),Heading=(float)(-angle*Math.PI/180)
            },a=>{receive(a);ready();});
        }
        private void Move(int s,Vector2 p,double arrive,double hold,Vector2[] via=null,double maxReaction=double.PositiveInfinity)
        {
            if(s==PlayerSlot-1) return;
            var dest=SimPosition.Ellipse(p,0.025f);
            if(via!=null && via.Length>0) Party[s].MoveForMechanic(dest,via,_origin+arrive,_origin+hold,maxReaction:maxReaction);
            else Party[s].MoveForMechanic(dest,_origin+arrive,_origin+hold,urgent:true,maxReaction:maxReaction);
        }
        protected Vector2 MeteorBase(int s)=>_p.Base(s);
        protected void SetMeteorActorsVisible(bool show)
        {
            var actors=new[]{_ice,_fire,_tower,_meteor,_knock};
            for(int i=0;i<actors.Length;i++){
                int angle=45+i*90;
                var p=show?(i==4?P2MeteorPlan.Center:P2MeteorPlan.At(angle,22)):new Vector2(180,180);
                actors[i].ActorSetPos(V(p),i==4?0:(float)(-angle*Math.PI/180));
            }
        }
        protected virtual string MeteorCompletion=>"［圣杖陨石］通过两轮八塔及七次双陨石。";
        protected void BeginMeteor(bool fresh)
        {
            _origin=Scheduler.ElapsedSeconds;
            if(fresh)for(int s=0;s<8;s++){Party[s].Pos=_p.Base(s);Move(s,_p.Base(s),0.4,1);}
            var tl=new SimTimeline(); AppendMeteor(tl); Scheduler.PlayAt(tl,_origin,_origin);
        }
        internal void AppendMeteor(SimTimeline tl)
        {
            tl.At(0.6,Mark,"分配南北陨石");
            tl.At(P2MeteorPlan.FirstHit-9.2,()=>_tower.Cast(29563,target:_tower,castTime:9.2f),"信仰骑士首轮召塔");
            tl.At(2.1,()=>_meteor.Cast(25576,target:_meteor,castTime:12),"神圣彗星读条");
            tl.At(P2MeteorPlan.SecondHit-8.2,()=>_tower.Cast(28650,target:_tower,castTime:8.2f),"信仰骑士末轮召塔");
            tl.At(P2MeteorPlan.FirstHit-12,()=>ShowTowers(false),"首轮八塔读条");
            tl.At(1.642,()=> {
                _ice.Cast(25574,target:_ice,castTime:7,executeOnFinish:false);
                _fire.Cast(28590,target:_fire,castTime:7,executeOnFinish:false);
                for(int q=0;q<4;q++){
                    _h[8+q].ActorSetPos(V(P2MeteorPlan.Fire(q)),0);
                    _h[8+q].Cast(28591,omenPosition:V(P2MeteorPlan.Fire(q)),castTime:7.5f,executeOnFinish:false);
                }
                _h[12].Cast(28592,omenPosition:V(P2MeteorPlan.Center),castTime:7.5f,executeOnFinish:false);
            },"严冬风暴与苍穹火刑读条");
            tl.At(8.642,()=>_fire.ExecuteActionEffect(28590,_fire),"苍穹火刑源");
            tl.At(P2MeteorPlan.FireHit,Fire,"苍穹火刑四圆与月环");
            tl.At(P2MeteorPlan.IceHit,Ice,"四组双人严冬风暴");
            // 首塔还有约四秒，但冰圈在 1.9 秒后就会判定自身。预留跑出七米半径的时间。
            tl.At(P2MeteorPlan.IceHit+0.03,()=>{
                for(int s=0;s<8;s++)Move(s,_p.Soak1(s),P2MeteorPlan.FirstHit-0.22,
                    P2MeteorPlan.FirstHit+0.12,_p.FirstRoute(s),maxReaction:.32);
            },"赶赴首轮塔");
            tl.At(P2MeteorPlan.FirstHit,()=>ResolveTowers(false),"首轮八塔判定");
            tl.At(P2MeteorPlan.FirstHit+0.025,BeginMeteors,"陨石开始移动");
            tl.At(P2MeteorPlan.SecondHit-11,()=>ShowTowers(true),"末轮八方塔读条");
            for(int n=0;n<7;n++){
                int wave=n;
                tl.At(P2MeteorPlan.Drops[n],()=>Drop(wave),"第"+(n+1)+"次双陨石");
            }
            tl.At(P2MeteorPlan.Knock-4,()=>_knock.Cast(25308,target:_knock,castTime:4,executeOnFinish:false),"坚定信仰读条");
            tl.At(P2MeteorPlan.Knock-2,()=> {
                for(int s=0;s<8;s++) if(s!=PlayerSlot-1 && !_p.Inner[s])
                    Party[s].SetStatus((ushort)(s==2||s==3||s==7?160:1209),4,source:Party[s]);
            },"外侧模拟队员开启防击退");
            tl.At(P2MeteorPlan.IceHit+0.52,()=>{foreach(var p in _pools) p?.SetSharedTimelineState(1);},"冰火地面显现");
            tl.Repeat(P2MeteorPlan.IceHit+0.5,0.12,118,_=>Observe(),"检查冰火地面与场边");
            tl.At(P2MeteorPlan.Knock,Knock,"坚定信仰击退");
            tl.At(P2MeteorPlan.SecondHit,()=>ResolveTowers(true),"末轮八方塔判定");
            AppendMeteorEnd(tl);
        }
        protected virtual void AppendMeteorEnd(SimTimeline tl)
        {
            tl.At(P2MeteorPlan.SecondHit+0.8,()=> {
                if(!IsStage) Session.TrySetResult(SimSessionResult.Cleared);
                GameChat.SendEcho(PracticeCompletion(MeteorCompletion)); FinishTimeline();
            },"完成圣杖后半");
        }
        protected void ClearComets()
        {
            _cometsCleared=true;
            foreach(var comet in _comets)
                if(comet.IsActive) EntityManager.Delete(comet);
            _comets.Clear();
        }
        protected SimActor MeteorHelper(int index) => _h[index];
        private void Mark()
        {
            var marked=Enumerable.Range(0,8).Where(s=>_p.Marked[s]).ToArray();
            foreach(int s in marked){
                Party[s].ActorControl(ActorControlCategory.TargetIcon,285,Party[s].Id);
                Party[s].SetStatus(562,24,source:_meteor);
            }
            int me=PlayerSlot-1;
            string axis=_p.Sector[marked[0]]%2==0 ? "南北" : "东西";
            var targets="［圣杖陨石］红标 "+string.Join("、",marked.Select(s=>P2MeteorPlan.Roles[s]));
            if(EntityManager.BlindPractice)BlindCue(targets+(_p.Marked[me]?" · 你有红标":" · 你无标"));
            else GuideEcho(targets+"，"+axis+"起跑。"+
                (UseMoogleGuide ? "整组换位，BD 双标不换。踩塔按陨石、输出、坦奶优先。" : "每个正点一坦奶一输出。"),targets);
            if(Guidance==1 && !EntityManager.BlindPractice)
            {
                string first=_p.Inner[me]?"顺时针内塔":_p.Lane[me]==0?"正点外塔":_p.Lane[me]>0?"顺时针外塔":"逆时针外塔";
                string finish=_p.Inner[me]?"靠场心对准顺时针斜点，借击退进塔":_p.Marked[me]?"顺时针沿外圈放七颗陨石，防击退进对面正点塔":
                    _p.CardinalTower(me)?"防击退留本侧正点塔":"防击退去顺时针斜点塔";
                string swap=UseMoogleGuide ? (_p.StartSector(me)==_p.Sector[me] ? "原组留在" : "整组换到") : "";
                GameChat.SendEcho("［本人］"+swap+P2MeteorPlan.Cardinals[_p.Sector[me]]+"侧分冰，首轮"+first+"。随后"+finish+"。");
                if (UseMoogleGuide && _p.Marked[me])
                {
                    int arc=_p.MeteorArc(me);
                    GameChat.SendEcho("［莫古力·陨石］两座起跑塔间隔 "+arc+"°。"+
                        (arc<180 ? "短线，适当停步，注意与对面第一颗拉开距离。" : "贴边顺时针跑，最后进对面正点塔。"));
                }
            }
            for(int s=0;s<8;s++)Move(s,_p.Ice(s),P2MeteorPlan.IceHit-0.5,P2MeteorPlan.IceHit+0.2);
        }
        private void Fire()
        {
            var shapes=new List<SimMechanic>();
            for(int q=0;q<4;q++)
            {
                int i=q; var p=P2MeteorPlan.Fire(q);
                shapes.Add(new AreaMechanic("斜点火圈",ActionArea.Circle(7),p) {
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("斜点火圈"),
                    MaxPlayers=0,Visual=r=>_h[8+i].ExecuteActionEffectAt(28591,V(p),0,hitTargets:r.HitActors) });
            }
            shapes.Add(new AreaMechanic("外圈火环",ActionArea.Donut(15,30),P2MeteorPlan.Center){
                FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("外圈火环"),
                MaxPlayers=0,Visual=r=>_h[12].ExecuteActionEffect(28592,_h[12],hitTargets:r.HitActors) });
            EntityManager.RunMechanic(new MechanicGroup(shapes){Name="苍穹火刑"});
        }
        private void Ice()
        {
            var snap=PartySnapshot.Capture(Party);
            var checks=new List<SimMechanic>();
            for(int q=0;q<4;q++)
            {
                int quadrant=q;
                var expected=Enumerable.Range(0,8).Where(s=>_p.Sector[s]==quadrant).ToArray();
                int target=expected.First(s=>!_p.MeteorRole(s));
                var p=snap.Get(target).Position; _ices[q]=p;
                checks.Add(new AreaMechanic("严冬风暴双人分摊",ActionArea.Circle(7),p){
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("严冬风暴双人分摊",expected),
                    LockedSnapshot=snap,RequiredPlayers=2,Check=h=>AreaMechanic.CheckPartyAssignment(h,expected),
                    Visual=r=>_ice.ExecuteActionEffectAt(25575,V(p),0,hitTargets:r.HitActors)
                });
                _pools[q]=EntityManager.SpawnEObj((ushort)q,0x1EB686,V(P2MeteorPlan.Fire(q)));
                _pools[q+4]=EntityManager.SpawnEObj((ushort)(q+4),0x1EB682,V(p));
            }
            EntityManager.RunMechanic(new MechanicGroup(checks){Name="四组严冬风暴"});
        }
        private void ShowTowers(bool last)
        {
            for(int s=0;s<8;s++)
            {
                var p=last?_p.Tower2(s):_p.Tower1(s);
                _h[s].ActorSetPos(V(p),0);
                _h[s].Cast(last?28651u:29564u,omenPosition:V(p),castTime:last?11:12,executeOnFinish:false);
            }
        }
        private void ResolveTowers(bool last)
        {
            var rules=new List<SimMechanic>();
            for(int s=0;s<8;s++)
            {
                int slot=s;var p=last?_p.Tower2(s):_p.Tower1(s);var helper=_h[s];
                rules.Add(new AreaMechanic(P2MeteorPlan.Roles[s]+(last?"末塔":"首塔"),ActionArea.Circle(3),p){
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure(last?"末轮八塔":"首轮八塔",slot),
                    RequiredPlayers=1,Check=h=>AreaMechanic.CheckPartyAssignment(h,new[]{slot}),
                    Visual=r=>helper.ExecuteActionEffectAt(r.Success?(last?28651u:29564u):25568u,V(p),0,hitTargets:r.Success?r.HitActors:Party)
                });
            }
            EntityManager.RunMechanic(new MechanicGroup(rules){Name=last?"第二轮八塔":"第一轮八塔"});
        }
        private void BeginMeteors()
        {
            for(int s=0;s<8;s++)
            {
                if(_p.Marked[s]) Move(s,_p.Drop(s,0),P2MeteorPlan.Drops[0]-(UseMoogleGuide?_p.DropLead(s):.03),P2MeteorPlan.Drops[0]+0.1);
                else Move(s,_p.BeforeKnock(s),P2MeteorPlan.Knock-0.65,P2MeteorPlan.SecondHit+0.6,
                    _p.Inner[s]?null:_p.OuterRoute(s));
            }
        }
        private void Drop(int n)
        {
            var snap=PartySnapshot.Capture(Party);
            foreach(int s in Enumerable.Range(0,8).Where(slot=>_p.Marked[slot]))
            {
                var p=snap.Get(s).Position;
                if(_dropped.Any(old=>P2MeteorPlan.Linked(p,old))){
                    _meteor.ExecuteActionEffectAt(25578,V(p),0,hitTargets:Party);
                    ReportPracticeMistake(new[]{s},"神圣陨石：第"+(n+1)+"次落点与已有陨石间距不足。");
                }
                _dropped.Add(p);
                EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec{BNpcBaseId=0x312F,BNpcNameId=11321,
                    Level=90,Targetable=false,Pos=V(p)},a=>{
                        if(_cometsCleared) { EntityManager.Delete(a); return; }
                        if(UseMoogleGuide) _comets.Add(a);
                        a.ExecuteActionEffect(25577,a);
                    });
                if(n<6) Move(s,_p.Drop(s,n+1),P2MeteorPlan.Drops[n+1]-_p.DropLead(s),P2MeteorPlan.Drops[n+1]+0.1);
                else { Party[s].RemoveStatus(562,_meteor);Move(s,_p.BeforeKnock(s),P2MeteorPlan.SecondHit-0.12,P2MeteorPlan.SecondHit+0.5,_p.FinishRoute(s)); }
            }
        }
        private void Observe()
        {
            var inPools = new List<int>();
            var outside = new List<int>();
            foreach(var member in PartySnapshot.Capture(Party).Members)
            {
                var p=member.Position;
                if(Vector2.DistanceSquared(p,P2MeteorPlan.Center)>=21*21) outside.Add(member.Slot);
                if(Enumerable.Range(0,4).Any(q=>(q!=_p.Sector[member.Slot] || Scheduler.ElapsedSeconds-_origin>P2MeteorPlan.IceHit+1.9) && P2MeteorPlan.InPool(p,_ices[q])) || Enumerable.Range(0,4).Any(q=>P2MeteorPlan.InPool(p,P2MeteorPlan.Fire(q))))
                    inPools.Add(member.Slot);
            }
            ReportPracticeEntries("圣杖场边", outside);
            ReportPracticeEntries("进入冰火地面", inPools);
        }
        private void Knock()
        {
            foreach(var pool in _pools) if(pool!=null) EntityManager.Delete(pool);
            _knock.ExecuteActionEffect(25308,_knock,hitTargets:Party);
            foreach(var m in PartySnapshot.Capture(Party).Members)
            {
                var v=m.Position-P2MeteorPlan.Center;
                if(!Party[m.Slot].IsKnockbackImmune && (v.Length()<0.1f||v.Length()+16>=21)){
                    ReportPracticeMistake(new[]{m.Slot},"坚定信仰："+P2MeteorPlan.Roles[m.Slot]+"会被击退出场。");
                }
            }
            SimKnockback.Resolve(Scheduler,Party,KnockbackEffect.Radial(P2MeteorPlan.Center,16,0.6f));
            // Once displaced, hold network teammates at their legal landing. The real player retains control.
            Scheduler.ScheduleAfter(0.8,()=>{for(int s=0;s<8;s++) if(_p.Inner[s])
                Move(s,_p.Tower2(s),P2MeteorPlan.SecondHit-0.3,P2MeteorPlan.SecondHit+0.4);},"内侧队友稳住击退落点");
        }
    }
}
