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
    [PhaseSelectionOrder(2.1)]
    internal class P2苍穹雷枪 : DsrPracticePreset
    {
        public override string Name => "P2 雷枪前半（三骑、五震与八向扇）";
        protected override string MoogleDescription => StrengthInstructions;
        public override string Description => "读三名骑士找对穿安全侧，八人雷散，穿过五道地震，向两侧诱导八扇后横移。一队取西至东北侧，二队相反；近场心是奶，最外是坦，朝外看左近战、右远程。实际技能范围与各人站位决定成败。练习震源半径近似，不含后半蓝标、双圣盾和六塔。";
        public override PhaseData Phase => U6a.P2;
        public override Type SimLogicType => typeof(P2苍穹雷枪逻辑);
        public override List<SimOptionBase> Options {get;}=new List<SimOptionBase>{
            GuideOption(),
            new ComboBoxOption<int>(nameof(P2苍穹雷枪逻辑.PlayerSlot),"本人位置",1,new Map<int>{
                [1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"}),
            new ComboBoxOption<int>(nameof(P2苍穹雷枪逻辑.ArenaAxis),"安全轴",0,new Map<int>{
                [0]="随机",[1]="南北",[2]="东北／西南",[3]="东西",[4]="西北／东南"}),
            new ComboBoxOption<int>(nameof(P2苍穹雷枪逻辑.Guidance),"方位提示",1,new Map<int>{[0]="自己读场",[1]="提示本人安全侧"})};
    }

    internal sealed partial class P2苍穹雷枪逻辑 : DsrGuideLogic
    {
        [SimOption] public int PlayerSlot {get;set;}
        [SimOption] public int ArenaAxis {get;set;}
        [SimOption] public int Guidance {get;set;}
        private P2StrengthPlan _p;
        private SimActor _boss,_axe;
        private readonly SimActor[] _riders=new SimActor[3],_helper=new SimActor[9];
        private readonly float[] _locked=new float[8];
        private double _origin;
        private static Vector3 V(Vector2 p)=>new Vector3(p,0);
        public P2苍穹雷枪逻辑(PluginHost host,SimPresetBase preset):base(host,preset){}
        protected override void BuildTimeline(SimTimeline timeline)=>timeline.At(0,()=>GeneratePartyMembers(PlayerSlot,PrepareScene),"准备雷枪小队");
        private void PrepareScene()
        {
            _p=new P2StrengthPlan(ArenaAxis==0?Random.Next(4):ArenaAxis-1,Random.Next(8),Random.Next(8));
            if (UseMoogleGuide) _p.UseMoogleSplit();
            var ready=WhenAllActorsReady(Full?24:14,()=>Scheduler.ScheduleAfter(.15,Begin,"雷枪骑士就绪"));
            Spawn(0x313C,3632,P2StrengthPlan.Center,0,a=>_boss=a,ready);
            Spawn(0x315D,3641,_p.Quake,P2StrengthPlan.Face(_p.Quake,P2StrengthPlan.Center),a=>_axe=a,ready);
            for(int j=0;j<3;j++){
                int i=j;Spawn((uint)(0x3159+i),(uint)(3636+i),_p.Knight[i],P2StrengthPlan.Face(_p.Knight[i],P2StrengthPlan.Center),a=>_riders[i]=a,ready);
            }
            SpawnHelpers(_helper,V(P2StrengthPlan.Center),ready);
            if(Full) MakeSecondActors(ready);
        }
        private void Spawn(uint id,uint name,Vector2 p,float face,Action<SimActor> set,Action ready)
        {
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec{
                BNpcBaseId=id,BNpcNameId=name,Level=90,MaxHealthPoints=1000000,Targetable=false,Pos=V(p),Heading=face
            },a=>{set(a);ready();});
        }
        private void Move(Func<int,Vector2> point,double arrive,double hold)
        {
            for(int s=0;s<8;s++)if(s!=PlayerSlot-1)
                Party[s].MoveForMechanic(SimPosition.Ellipse(point(s),.025f),_origin+arrive,_origin+hold,urgent:true);
        }
        private void Begin()
        {
            _origin=Scheduler.ElapsedSeconds;
            if (UseMoogleGuide && Full)
            {
                var opening = new SimTimeline();
                AddThordanOpening(opening);
                EntityManager.SupportRun?.Append(opening,8,13,_boss,this);
                Scheduler.PlayAt(opening,_origin,_origin);
            }
            else
            {
                for(int s=0;s<8;s++)Party[s].Pos=P2StrengthPlan.Center+new Vector2((s-3.5f)*.2f,1.5f);
                BeginStrength();
            }
        }
        private void BeginStrength()
        {
            _origin=Scheduler.ElapsedSeconds;
            var tl=new SimTimeline(); double first=P2StrengthPlan.First;
            tl.At(0,()=>_boss.Cast(25555,target:_boss,castTime:4),"苍穹之阵·雷枪");
            tl.At(4,()=>{
                int s=PlayerSlot-1;
                BlindCue("［雷枪］"+P2StrengthPlan.Roles[s]+" · "+(_p.Group(s)==_p.Group(0)?"MT 组":"ST 组"));
                GuideEcho(UseMoogleGuide ? "［莫古力·雷枪］MT 组找 4、D、3、C，ST 组找 A、1、B、2。奶内坦外，背靠电网面向场中，近左远右。雷散后穿地震，向中间引扇。" :
                    "［雷枪］看三骑找相对两侧，奶内坦外；雷散后看斧骑震源，向场心诱导八扇。");
                if(Guidance==1 && !EntityManager.BlindPractice){
                    var other=new[]{"南","西南","东","东南"};
                    string where=_p.Group(s)>0?P2StrengthPlan.Rose[_p.Axis]:other[_p.Axis];
                    string facing = UseMoogleGuide ? "面向场中看" : "朝外看";
                    string place = s<2 ? "最外侧" : s<4 ? "靠内侧" : facing + (s<6 ? "左侧" : "右侧");
                    string dodge = UseMoogleGuide ? "诱导后全组顺时针横移。" : "诱导后全组朝外看向右躲。";
                    GameChat.SendEcho("［本人］"+P2StrengthPlan.Roles[s]+"去"+where+"。"+place+"分散；"+dodge);
                }
                Move(_p.Spread,first-1,P2StrengthPlan.Storm+.1);
            },"辨认安全轴、八人分开");
            tl.At(16.377-5.7,()=>_boss.Cast(25548,target:_boss,castTime:5.7f,executeOnFinish:false),"百雷读条");
            tl.At(first-6,()=>{
                for(int i=0;i<3;i++)_riders[i].Cast(25556,target:_riders[i],omenHeading:P2StrengthPlan.Face(_p.Knight[i],P2StrengthPlan.Center),castTime:6,executeOnFinish:false);
                _helper[8].ActorSetPos(V(_p.Quake),0); _helper[8].Cast(25558,target:_helper[8],castTime:6,executeOnFinish:false);
            },"三骑螺旋刺与首震预兆");
            tl.At(first-1.7-4.3,()=>_axe.Cast(25557,target:_axe,castTime:4.3f),"地震斧骑读条");
            tl.At(16.377,()=>_boss.ExecuteActionEffect(25548,_boss),"百雷读条完成");
            tl.At(first,Spiral,"三条螺旋刺");
            for(int i=0;i<5;i++){
                int wave=i;tl.At(P2StrengthPlan.Ring(i),()=>Quake(wave),"第"+(i+1)+"震");
            }
            tl.At(P2StrengthPlan.Storm,Storm,"八人百雷分散");
            tl.At(P2StrengthPlan.Storm+.025,()=>Move(s=>_p.Mid[s],P2StrengthPlan.Ring(1)-.03,P2StrengthPlan.Ring(1)+.04),"第一步避震");
            tl.At(P2StrengthPlan.Ring(1)+.02,()=>Move(s=>_p.Third[s],P2StrengthPlan.Ring(2)-.03,P2StrengthPlan.Ring(2)+.04),"第二步避震");
            tl.At(P2StrengthPlan.Ring(2)+.02,()=>Move(_p.Bait,P2StrengthPlan.MercyLock-.04,P2StrengthPlan.MercyLock+.05),"两组向内诱导");
            tl.At(P2StrengthPlan.MercyLock-3,()=>_boss.Cast(25544,target:_boss,castTime:3,executeOnFinish:false),"阿斯卡隆之仁·隐秘读条");
            tl.At(P2StrengthPlan.MercyLock,Lock,"八向扇按八人实站锁定");
            tl.At(P2StrengthPlan.MercyLock+.02,()=>Move(_p.Dodge,P2StrengthPlan.MercyHit-.08,P2StrengthPlan.Ring(4)+.8),"诱导后侧移");
            tl.At(P2StrengthPlan.MercyHit,Mercy,"八向扇判定");
            tl.Repeat(1,.12,196,_=>CheckEdge(),"检查雷枪场边");
            if(Full) AttachSecond(tl); else tl.At(P2StrengthPlan.Ring(4)+.6,()=>{
                if(!IsStage)Session.TrySetResult(SimSessionResult.Cleared);
                GameChat.SendEcho(PracticeCompletion("［雷枪前半］通过三骑、八雷、五震与八向扇。"));FinishTimeline();
            },"完成雷枪前半");
            EntityManager.SupportRun?.Append(tl,14,34,_boss,this);
            Scheduler.PlayAt(tl,_origin,_origin);
        }
        private void Spiral()
        {
            var rules=new List<SimMechanic>();
            for(int j=0;j<3;j++)
            {
                int i=j;float face=P2StrengthPlan.Face(_p.Knight[i],P2StrengthPlan.Center);
                rules.Add(new AreaMechanic("螺旋刺",ActionArea.Rectangle(52,16),_p.Knight[i]){
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("螺旋刺"),
                    Heading=face,MaxPlayers=0,Visual=r=>_riders[i].ExecuteActionEffect(25556,_riders[i],face,hitTargets:r.HitActors)});
            }
            EntityManager.RunMechanic(new MechanicGroup(rules){Name="三骑穿场"});
        }
        private void Storm()
        {
            var rules=new List<SimMechanic>();
            for(int j=0;j<8;j++){
                int i=j;rules.Add(new AreaMechanic(P2StrengthPlan.Roles[i]+"百雷",ActionArea.Circle(5),i){
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("百雷分散",i),
                    RequiredPlayers=1,Visual=r=>_helper[i].ExecuteActionEffect(25549,Party[i],hitTargets:r.HitActors)});
            }
            EntityManager.RunMechanic(new MechanicGroup(rules){Name="八人雷散"});
        }
        private void Quake(int wave)
        {
            var area=wave==0?ActionArea.Circle(6):ActionArea.Donut(6*wave,6*(wave+1));
            EntityManager.RunMechanic(new AreaMechanic("地震第"+(wave+1)+"圈",area,_p.Quake){
                FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("地震第"+(wave+1)+"圈"),
                MaxPlayers=0,Visual=r=>_helper[8].ExecuteActionEffect((uint)(25558+wave),_helper[8],hitTargets:r.HitActors)});
        }
        private void Lock()
        {
            var snap=PartySnapshot.Capture(Party);
            _boss.ExecuteActionEffect(25544,_boss);
            for(int s=0;s<8;s++){
                var d=snap.Get(s).Position;
                _locked[s]=P2StrengthPlan.Face(P2StrengthPlan.Center,d);
                _helper[s].ActorSetPos(V(P2StrengthPlan.Center),_locked[s]);
                _helper[s].Cast(25545,target:_helper[s],omenHeading:_locked[s],castTime:1.5f,executeOnFinish:false);
            }
        }
        private void Mercy()
        {
            var rules=new List<SimMechanic>();
            for(int j=0;j<8;j++){
                int i=j;rules.Add(new AreaMechanic(P2StrengthPlan.Roles[i]+"诱导的隐秘扇",ActionArea.Cone(50,30),P2StrengthPlan.Center){
                    FailureSeverity=MechanicFailureSeverity.Warning, Failed=PracticeAreaFailure("八向扇"),
                    Heading=_locked[i],MaxPlayers=0,Visual=r=>_helper[i].ExecuteActionEffect(25545,_helper[i],_locked[i],hitTargets:r.HitActors)});
            }
            EntityManager.RunMechanic(new MechanicGroup(rules){Name="八向扇"});
        }
        private void CheckEdge()
        {
            ReportPracticeEntries("雷枪场边", PartySnapshot.Capture(Party).Members
                .Where(m => Vector2.DistanceSquared(m.Position, P2StrengthPlan.Center) >= 441).Select(m => m.Slot));
        }
    }
}
