using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Game;
using Simulant.Core.Environment;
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
    [PhaseSelectionOrder(2.3)]
    internal sealed class P2圣杖全程:DsrPracticePreset
    {
        public override string Name=>"P2 圣杖全程（双剑双眼、光球、冰火陨石与双塔）";
        protected override string MoogleDescription => "双剑由 D1、D2 补位，二刀组在暗骑脚下，一刀组在对侧。" + MeteorInstructions +
            "末塔后去 A 点，接万物终结与两轮奋力一挥。先到背后，再走进第一刀。";
        public override string Description=>"双剑组交替由四人接跳，躲双骑六次光芒剑与十八个光球，两组从暗骑相对侧起步。双眼读取本人朝向。随后自行跑去冰火分组，沿用南北顺时针陨石及双塔。练习要求跳至对侧，不模拟按距离变化的伤害。后半保留五或六外塔、正南北起跑的布局限制。";
        public override PhaseData Phase=>U6a.P2; public override Type SimLogicType=>typeof(P2圣杖全程逻辑);
        public override List<SimOptionBase> Options{get;}=new List<SimOptionBase>{
            GuideOption(),
            new ComboBoxOption<int>(nameof(P2圣杖全程逻辑.PlayerSlot),"本人位置",1,new Map<int>{
                [1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"}),
            new ComboBoxOption<int>(nameof(P2圣杖全程逻辑.SwordDuty),"本人前半分工",0,new Map<int>{
                [0]="随机",[1]="一剑",[2]="二剑",[3]="无剑"}),
            new ComboBoxOption<int>(nameof(P2圣杖全程逻辑.MyDuty),"本人后半分工",0,new Map<int>{
                [0]="随机",[1]="陨石点名",[2]="同组无标",[3]="异组内塔",[4]="异组外塔"}),
            new ComboBoxOption<int>(nameof(P2圣杖全程逻辑.Guidance),"分工提示",1,new Map<int>{[0]="仅读点名",[1]="提示本人分工"})};
    }
    internal sealed partial class P2圣杖全程逻辑:P2圣杖陨石逻辑
    {
        [SimOption]public int SwordDuty{get;set;}
        private P2SanctityPlan _front;
        private SimActor _boss,_dark;
        private readonly SimActor[] _riders=new SimActor[2],_eyes=new SimActor[1],_spheres=new SimActor[18];
        private static readonly Vector2 Off=new Vector2(180,180);
        private static readonly string[] Roles={"MT","ST","H1","H2","D1","D2","D3","D4"};
        private double _start;
        private bool _eyeOpen;
        private Vector2 _lastJump;
        public P2圣杖全程逻辑(PluginHost host,SimPresetBase preset):base(host,preset){}
        protected override string MeteorCompletion=>"［圣杖全程］通过双眼、四次双剑分摊、六次骑士冲锋、光球与冰火陨石双塔。";
        private static Vector3 V(Vector2 p)=>new Vector3(p,0);
        protected override void BuildTimeline(SimTimeline tl)=>tl.At(0,()=>GeneratePartyMembers(PlayerSlot,()=>PrepareMeteorActors(PrepareFront)),"准备圣杖全程小队");
        private void PrepareFront()
        {
            SetMeteorActorsVisible(false);
            _front=P2SanctityPlan.Draw(Random,PlayerSlot-1,SwordDuty);_lastJump=_front.Dark;
            if (UseMoogleGuide) _front.UseMoogleGroups();
            var ready=WhenAllActorsReady(23,()=>Scheduler.ScheduleAfter(.2,BeginFront,"圣杖双骑就绪"));
            Spawn(12604,3632,P2SanctityPlan.C,a=>_boss=a,ready);
            Spawn(12592,3633,Off,a=>_dark=a,ready);
            Spawn(12601,3634,Off,a=>_riders[0]=a,ready);
            Spawn(12632,3635,Off,a=>_riders[1]=a,ready);
            SpawnHelpers(_eyes,V(_front.Eye),ready);
            for(int i=0;i<18;i++){int ix=i;Spawn(13070,4385,Off,a=>_spheres[ix]=a,ready);}
        }
        private void Spawn(uint id,uint name,Vector2 p,Action<SimActor> set,Action ready)
        {
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec{BNpcBaseId=id,BNpcNameId=name,Level=90,Targetable=false,
                MaxHealthPoints=1000000,Pos=V(p)},a=>{set(a);ready();});
        }
        private void BeginFront()
        {
            _start=Scheduler.ElapsedSeconds;
            if(!IsStage)for(int s=0;s<8;s++)Party[s].Pos=P2SanctityPlan.C+new Vector2((s%4-1.5f)*.4f,s<4?1:-1);
            var tl=new SimTimeline(); AppendFront(tl);
            EntityManager.SupportRun?.Append(tl,35,40,_boss,this);
            Scheduler.PlayAt(tl,_start,_start);
        }
        internal void AppendFront(SimTimeline tl)
        {
            tl.At(0,()=>_boss.Cast(25569,target:_boss,castTime:4,executeOnFinish:false),"圣杖读条");
            if (UseMoogleGuide)
                tl.At(.05,()=>{
                    MoveFront(slot=>P2SanctityPlan.At(slot%2==0?270:90,13.2f),7.5);
                    GuideEcho("［莫古力·圣杖］MT 组先到 D，ST 组先到 B。一刀远离黑骑，二刀靠近，同组双点由无点组 D1 或 D2 补位。");
                },"双剑两组预站位");
            tl.At(4,()=>_boss.ExecuteActionEffect(25569,_boss),"苍穹之阵·圣杖");
            tl.At(7.9,()=>{
                _boss.ActorSetPos(V(_front.Boss),P2SanctityPlan.Face(_front.Boss,P2SanctityPlan.C));
                _dark.ActorSetPos(V(_front.Dark),P2SanctityPlan.Face(_front.Dark,P2SanctityPlan.C));
                for(int i=0;i<2;i++)_riders[i].ActorSetPos(V(_front.Path(i,0)),i==0?0:(float)Math.PI);
            },"暗骑与双骑出现");
            tl.At(8.3,()=>{_eyeOpen=true;PlayMapEffect((uint)(_front.EyeDeg/45),2,1);},"场外龙眼开启");
            tl.At(9.5,MarkSword,"双剑点名");
            tl.At(P2SanctityPlan.GazeCast-4,()=>_boss.Cast(25552,target:_boss,castTime:4,executeOnFinish:false),"骑神凝视读条");
            tl.At(P2SanctityPlan.GazeCast,()=>_boss.ExecuteActionEffect(25552,_boss),"龙眼之邪源");
            tl.At(P2SanctityPlan.Gaze-.65,()=>FaceParty(false),"七名队友背对双眼");
            tl.At(P2SanctityPlan.Gaze-.14,()=>FaceParty(true),"确认网络队友已转身");
            tl.At(P2SanctityPlan.Gaze-.04,()=>PlayMapEffect((uint)(_front.EyeDeg/45),0x10,1),"龙眼闪光");
            tl.At(P2SanctityPlan.Gaze,Gazes,"双眼同时判定");
            tl.At(P2SanctityPlan.Gaze+.9,CloseEye,"龙眼关闭");
            for(int j=0;j<4;j++){int w=j;tl.At(P2SanctityPlan.Jump[w],()=>Jump(w),"神圣裂斩"+(w+1));}
            for(int j=0;j<3;j++){
                int w=j;
                tl.At(P2SanctityPlan.Charge[w],()=>Charge(w),"双骑光芒剑"+(w+1));
                tl.At(P2SanctityPlan.Charge[w]+.35,()=>{
                    for(int k=0;k<2;k++)_riders[k].ActorSetPos(V(_front.Path(k,w+1)),P2SanctityPlan.Face(_front.Path(k,w),_front.Path(k,w+1)));
                },"双骑抵达"+(w+1));
                for(int n=0;n<3;n++){
                    int i=n;
                    tl.At(P2SanctityPlan.Show(w,i),()=>OrbShow(w,i),"第"+(w+1)+"轮光球出现"+(i+1));
                    tl.At(P2SanctityPlan.Flare(w,i)-.98,()=>OrbCast(w,i),"第"+(w+1)+"轮光球读条"+(i+1));
                    tl.At(P2SanctityPlan.Flare(w,i),()=>OrbHit(w,i),"第"+(w+1)+"轮双光球爆炸"+(i+1));
                }
            }
            // Both legal branch nodes are defined even when inspecting the timeline without game actors.
            tl.At(P2SanctityPlan.Charge[0]+3.08,()=>{if(!_front.Late)Rotate();},"早转躲光球");
            tl.At(P2SanctityPlan.Charge[0]+4.33,()=>{if(_front.Late)Rotate();},"晚转躲光球");
            tl.At(P2SanctityPlan.Flare(2,2)+.08,()=>{
                _dark.ActorSetPos(V(Off),0);_boss.ActorSetPos(V(Off),0);foreach(var a in _riders)a.ActorSetPos(V(Off),0);
                MoveFront(MeteorBase,P2SanctityPlan.Handoff+2);
                GuideEcho(UseMoogleGuide ? "［莫古力·冰火］A 组 MT、D1，B 组 H2、D4，C 组 ST、D2，D 组 H1、D3。看红标整组换位。" :
                    "［圣杖］光球结束，跑往冰火分组的正点，留意后续红标调整。");
            },"向冰火正点移动");
            tl.Repeat(1,.15,161,_=>{
                ReportPracticeEntries("圣杖场边", PartySnapshot.Capture(Party).Members
                    .Where(m => Vector2.DistanceSquared(m.Position, P2SanctityPlan.C) >= 441).Select(m => m.Slot));
            },"检查圣杖场边");
            tl.At(P2SanctityPlan.Handoff,()=>{SetMeteorActorsVisible(true);BeginMeteor(false);},"接入冰火陨石双塔");
        }
        private void MoveFront(Func<int,Vector2> dest,double until)
        {
            for(int s=0;s<8;s++)if(s!=PlayerSlot-1)
                Party[s].MoveForMechanic(SimPosition.Ellipse(dest(s),.025f),_start+until,_start+until+.2,urgent:true);
        }
        private void MarkSword()
        {
            for(int i=0;i<2;i++){int s=_front.Mark[i];Party[s].ActorControl(ActorControlCategory.TargetIcon,(uint)(0x32+i),Party[s].Id);}
            var marks="［双剑］一剑 "+Roles[_front.Mark[0]]+"，二剑 "+Roles[_front.Mark[1]]+"。";
            if(EntityManager.BlindPractice)
            {
                int me=PlayerSlot-1;
                BlindCue(marks+"你是"+(me==_front.Mark[0]?"一剑点名":me==_front.Mark[1]?"二剑点名":_front.Away[me]?"一剑组":"二剑组"));
            }
            else GameChat.SendEcho(marks);
            if(Guidance==1)GuideEcho("［本人］"+(_front.Away[PlayerSlot-1]?"一剑组，去暗骑对面":"二剑组，去暗骑同侧")+"，从斜点往"+(_front.Turn>0?"顺时针":"逆时针")+"偏一点；先背对双眼。");
            // 首次背对双眼会中断网络移动。允许等人先跑时，必须在这次转身前到位。
            bool teaching=EntityManager.PlayerBehavior.MovementMode==AiMovementMode.Teaching;
            MoveFront(s=>_front.Place(s,false),P2SanctityPlan.Gaze + (teaching ? .55 : -.7));
        }
        private void Rotate()
        {
            MoveFront(s=>_front.Place(s,true),P2SanctityPlan.Flare(2,1)-.1);
        }
        private void FaceParty(bool onlyIfNeeded)
        {
            for(int s=0;s<8;s++)if(s!=PlayerSlot-1){
                var a=Party[s];var p=a.Pos;
                if(!onlyIfNeeded||P2SanctityPlan.Sees(p,a.Heading,_front.Boss)||P2SanctityPlan.Sees(p,a.Heading,_front.Eye))
                    a.FaceNetwork(_front.SafeFace(p));
            }
        }
        private void Gazes()
        {
            var snap=PartySnapshot.Capture(Party);
            var failures=new HashSet<int>();
            for(int i=0;i<2;i++){
                var p=i==0?_front.Boss:_front.Eye;var a=i==0?_boss:_eyes[0];
                var hits=snap.Members.Where(m=>P2SanctityPlan.Sees(m.Position,Party[m.Slot].JudgementHeading,p)).Select(m=>m.Slot).ToArray();
                a.ExecuteActionEffect(i==0?25553u:25554u,a,0,hits.Select(s=>Party[s]),8);foreach(int s in hits)failures.Add(s);
            }
            if(failures.Count!=0)ReportPracticeMistake(failures,"双眼："+string.Join("、",failures.Select(s=>Roles[s]))+"面对骑神或场外龙眼。");
        }
        private void Jump(int w)
        {
            int s=_front.Mark[w%2];var snap=PartySnapshot.Capture(Party);var pos=snap.Get(s).Position;
            if(!P2SanctityPlan.SwitchedSide(_lastJump,pos))
                ReportPracticeMistake(new[]{s},"神圣裂斩：需要在场地对侧接下一跳。");
            _dark.ActorSetPos(V(pos),P2SanctityPlan.Face(_lastJump,pos));_lastJump=pos;
            var exp=Enumerable.Range(0,8).Where(slot=>_front.Away[slot]==(w%2==0)).ToArray();
            EntityManager.RunMechanic(new AreaMechanic("神圣裂斩"+(w+1),ActionArea.Circle(6),pos){
                FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("神圣裂斩分摊",exp),
                LockedSnapshot=snap,RequiredPlayers=4,Check=h=>AreaMechanic.CheckPartyAssignment(h,exp),
                Visual=r=>{_dark.ExecuteActionEffect(25571,Party[s],hitTargets:r.HitActors);foreach(var h in r.HitActors)h.SetStatus(0xB7C,2,source:_dark);}
            });
        }
        private void Charge(int w)
        {
            var rules=new List<SimMechanic>();
            for(int i=0;i<2;i++){
                var from=_front.Path(i,w);var to=_front.Path(i,w+1);float face=P2SanctityPlan.Face(from,to);var a=_riders[i];
                rules.Add(new AreaMechanic("光芒剑冲锋",ActionArea.Rectangle(Vector2.Distance(from,to),6),from){
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("光芒剑冲锋"),
                    Heading=face,MaxPlayers=0,Visual=r=>a.ExecuteActionEffectAt(25570,V(to),face,hitTargets:r.HitActors)});
            }
            EntityManager.RunMechanic(new MechanicGroup(rules){Name="第"+(w+1)+"次双骑冲锋"});
        }
        private void OrbShow(int w,int i)
        {
            for(int k=0;k<2;k++)_spheres[k*9+w*3+i].ActorSetPos(V(_front.Orb(k,w,i)),0);
        }
        private void OrbCast(int w,int i)
        {
            for(int k=0;k<2;k++){var a=_spheres[k*9+w*3+i];a.Cast(25295,target:a,castTime:.98f,executeOnFinish:false);}
        }
        private void OrbHit(int w,int i)
        {
            var rules=new List<SimMechanic>();
            for(int k=0;k<2;k++){
                var a=_spheres[k*9+w*3+i];
                rules.Add(new AreaMechanic("光球爆炸",ActionArea.Circle(9),_front.Orb(k,w,i)){
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("光球爆炸"),
                    MaxPlayers=0,Visual=r=>a.ExecuteActionEffect(25295,a,hitTargets:r.HitActors)});
            }
            EntityManager.RunMechanic(new MechanicGroup(rules){Name="白光球"});
            Scheduler.ScheduleAfter(.8,()=>{for(int k=0;k<2;k++)_spheres[k*9+w*3+i].ActorSetPos(V(Off),0);},"光球消失");
        }
        private void CloseEye(){if(_eyeOpen){PlayMapEffect((uint)(_front.EyeDeg/45),0x40,0x20);_eyeOpen=false;}}
        internal override bool HasPendingCleanup=>_eyeOpen;
        protected override void OnStop(){CloseEye();base.OnStop();}
        internal override void OnTerminalFailure(){CloseEye();base.OnTerminalFailure();}
    }
}
