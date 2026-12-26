using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Core.Party;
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
    [PhaseSelectionOrder(4.2)]
    internal sealed class P4回溯救援 : DsrPracticePreset
    {
        public override PhaseData Phase=>U6a.P4;
        public override string Name=>"P4 回溯救援（坦克 LB3、光翼闪与转火）";
        protected override string MoogleDescription => "奥尔什方出现后由 MT 开 LB3。纯洁心灵后还有三次余波，注意最后的刻印，转火长枪。" + HeartInstructions;
        public override string Description=>"奥尔什方出现后开坦克三级极限技，练习以坦克身上的三级减伤首次生效为准。非坦克职业由模拟坦克开。奶、近战、远程、坦克依次引四轮光翼闪，放下苍穹刻印后离开，最后在贯穿结束前选中战女神之枪。此项验证保护时机、走位和切目标，不模拟奥尔什方的真实治疗量、长枪血量或转阶段。";
        public override Type SimLogicType=>typeof(P4回溯救援逻辑);
        public override List<SimOptionBase> Options {get;}=new List<SimOptionBase>{
            GuideOption(),
            new ComboBoxOption<int>(nameof(P4回溯救援逻辑.PlayerSlot),"本人岗位",1,new Map<int>{
                [1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"})
        };
    }
    internal sealed class P4回溯救援逻辑 : DsrGuideLogic
    {
        [SimOption] public int PlayerSlot {get;set;}
        private static readonly string[] Names={"MT","ST","H1","H2","D1","D2","D3","D4"};
        private static readonly ushort[] TankBuffs={196,863,864,1931};
        private static readonly Vector2 Park=new Vector2(100,175);
        private readonly SimActor[] _markers=new SimActor[8];
        private readonly int[][] _hit=new int[4][];
        private readonly Vector2[][] _drops={new Vector2[2],new Vector2[2],new Vector2[2],new Vector2[2]};
        private readonly bool[] _wingHit=new bool[8];
        private SimActor _caster,_zephirin,_guard,_spear,_prisonKnight;
        private EventObject _prison;
        private double _origin,_lbFirst=double.PositiveInfinity;
        private bool _covered,_requested,_focused,_ownsGauge;
        private bool OwnLimitBreak=>P4RewindPlan.OwnLimitBreak(UseMoogleGuide,PlayerSlot-1,SimEntityManager.IsTankJob(Party[PlayerSlot-1].Job));
        private SimActor LimitBreakTank=>OwnLimitBreak ? Party[PlayerSlot-1] :
            Party.FirstOrDefault(a=>a!=Party[PlayerSlot-1] && SimEntityManager.IsTankJob(a.Job));
        private double Now=>Scheduler.ElapsedSeconds-_origin;

        public P4回溯救援逻辑(PluginHost host,SimPresetBase preset):base(host,preset){}
        protected override void BuildTimeline(SimTimeline t)=>t.At(0,()=>GeneratePartyMembers(PlayerSlot,CreateActors),"准备回溯阵容");
        private void CreateActors()
        {
            var ready=WhenAllActorsReady(13,()=>Scheduler.ScheduleAfter(0.3,Begin,"回溯实体就绪"));
            void Spawn(uint id,uint name,Vector2 p,Action<SimActor> bind,bool target=false){
                EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec{BNpcBaseId=id,BNpcNameId=name,Level=90,MaxHealthPoints=1000000,
                    Pos=new Vector3(p,0),Targetable=target, Heading=0},a=>{bind(a);ready();});
            }
            Spawn(12603,3642,P4RewindPlan.Caster,a=>_caster=a,true);
            Spawn(12592,3633,new Vector2(121,100),a=>_zephirin=a);
            Spawn(13117,1455,Park,a=>_guard=a);Spawn(11810,11320,Park,a=>_spear=a);
            Spawn(12602,3639,P4RewindPlan.Prison,a=>_prisonKnight=a);
            SpawnHelpers(_markers,new Vector3(P4RewindPlan.Caster,0),ready,3642);
        }
        private void Move(int s,Vector2 p,double seconds){
            if(s==PlayerSlot-1)return;
            double now=Scheduler.ElapsedSeconds;
            Party[s].MoveForMechanic(SimPosition.Ellipse(p,0.06f),now+seconds,_origin+P4RewindPlan.End+1,urgent:true);
        }
        private void Speak(string m){_host.LogSim(m);GameChat.SendEcho("［回溯］"+m);}
        private void Fail(string mech,string why,IEnumerable<int> slots)=>ReportPracticeMistake(slots,"回溯·"+mech+"："+why);

        private void Begin()
        {
            _origin=Scheduler.ElapsedSeconds;
            for(int i=0;i<8;i++){Party[i].Pos=P4RewindPlan.Wait(i);Move(i,P4RewindPlan.Wait(i),0.5);}
            EntityManager.SetCombatTarget(_caster);
            _ownsGauge=true;
            EntityManager.ShowLimitBreakGauge(Party[PlayerSlot-1],3,30000);
            _prison=EntityManager.SpawnEObj(0,0x1EB681u,new Vector3(P4RewindPlan.Prison,0));
            _prisonKnight.ExecuteActionEffect(25313u,_prisonKnight,0,Party,8);
            if (!EntityManager.BlindPractice) Speak(UseMoogleGuide ? "奥尔什方出现后由 MT 开 LB3。以沙里贝尔为 12 点，奶、远、近、坦依次引导光翼闪。" :
                "等奥尔什方出现，再开坦克 LB3。光翼闪按奶、近战、远程、坦克引导；先点名的两人向两侧放刻印。");
            var t=new SimTimeline();
            t.At(P4RewindPlan.Start,()=>{_caster.Cast(25316u,target:_caster,castTime:35.46f,executeOnFinish:false);
                _zephirin.Cast(25314u,target:_zephirin,omenHeading:-(float)Math.PI/2,castTime:9.44f,executeOnFinish:false);},"纯洁心灵读条");
            t.At(P4RewindPlan.Appear,()=>{_guard.ActorSetPos(new Vector3(P4RewindPlan.Guard,0),(float)Math.PI/2);
                Speak(OwnLimitBreak?"奥尔什方出现，现在使用三级极限技。":"奥尔什方出现，模拟坦克负责三级极限技。");},"奥尔什方登场");
            t.Repeat(0.05,0.05,199,i=>ObserveLb(),"检测真实三级极限技状态");
            t.At(P4RewindPlan.Impact,BlockSpear,"战女神之枪命中");
            t.Repeat(P4RewindPlan.Pulses,1.07,P4RewindPlan.PulseCount(UseMoogleGuide),k=>{
                _spear.ExecuteActionEffect(_covered?25368u:25315u,_spear,0,Party,8);
            },"长枪冲击波");
            for(int k=0;k<4;k++){
                int w=k;double wing=P4RewindPlan.Wings[w],mark=P4RewindPlan.Marks[w];
                t.At(wing-2.15,()=>{
                    var pair=P1HeartPlan.WingPair(w,UseMoogleGuide);
                    if(pair.Contains(PlayerSlot-1))BlindCue("［光翼闪］第 "+(w+1)+" 组");
                    if(UseMoogleGuide && !EntityManager.BlindPractice && pair.Contains(PlayerSlot-1))
                        Speak("轮到你引导光翼闪。刻印落点为"+P1HeartPlan.MoogleDropHint(w)+"。");
                    for(int j=0;j<2;j++)Move(pair[j],P1HeartPlan.WingBait(j,UseMoogleGuide),1.8);
                },"第"+(w+1)+"组近身");
                t.At(wing,()=>Wings(w),"第"+(w+1)+"轮光翼闪");
                t.At(mark-2.5,()=>LockMarks(w),"第"+(w+1)+"轮刻印锁位");
                t.At(mark,()=>Marks(w),"第"+(w+1)+"轮刻印命中");
            }
            t.Repeat(1,0.16,214,k=>CheckPrison(),"空间牢狱边界");
            t.At(P4RewindPlan.Raidwide,()=>{_caster.ExecuteActionEffect(25316u,_caster,0,Party,8);if(_prison!=null){EntityManager.Delete(_prison);_prison=null;}
                Speak(UseMoogleGuide ? "纯洁心灵结束，还有三次余波和最后一轮刻印。准备转火长枪。" : "纯洁心灵结束，注意最后一轮刻印。即将转火长枪。");},"纯洁心灵结算");
            t.At(P4RewindPlan.Targetable,()=>{_spear.SetTargetable(true);EntityManager.SetEnemyListVisibility(_spear,true);
                Speak("战女神之枪可选中，请自行切换到长枪目标。");},"长枪可选中");
            t.At(P4RewindPlan.Pierce,()=>_spear.Cast(26971u,target:_guard,castTime:11,executeOnFinish:false),"贯穿读条");
            t.Repeat(P4RewindPlan.Targetable+0.03,0.12,112,k=>ObserveTarget(),"观察玩家转火");
            t.At(P4RewindPlan.End,EndExercise,"转火检查结束");
            EntityManager.SupportRun?.Append(t,8,45,_caster,this,49,_spear);
            Play(t);
        }
        private bool TankHasLevelThree()
        {
            foreach(var actor in Party)
                foreach(var id in TankBuffs)
                    if(actor.Entity.TryGetStatus(id,out var entry,actor.Entity)&&entry.RemainingTime>0)return true;
            return false;
        }
        private void ObserveLb()
        {
            double now=Now;
            if(!OwnLimitBreak&&!_requested&&now>=P4RewindPlan.Appear+0.05&&now<P4RewindPlan.Impact){
                var tank=LimitBreakTank;
                if(tank!=null)_requested=EntityManager.UsePartyLimitBreak(tank,3);
            }
            if(double.IsPositiveInfinity(_lbFirst)&&TankHasLevelThree())_lbFirst=now;
        }
        private void BlockSpear()
        {
            ObserveLb();
            _covered=P4RewindPlan.Covered(_lbFirst,TankHasLevelThree());
            _spear.ActorSetPos(new Vector3(P4RewindPlan.Spear,0),-(float)Math.PI/2);
            _zephirin.ExecuteActionEffect(25314u,_guard,-(float)Math.PI/2,new[]{_guard},1);
            if(!_covered)Fail("坦克三级极限技",double.IsPositiveInfinity(_lbFirst)?"长枪命中时未检测到坦克三级减伤。":"减伤生效过早，或在长枪命中时已经失效。",new[]{Party.IndexOf(LimitBreakTank)});
            else Speak("三级减伤赶上战女神之枪。继续处理光翼闪。");
        }
        private void CheckPrison(){
            ReportPracticeEntries("回溯·空间牢狱",Enumerable.Range(0,8).Where(i=>!P4RewindPlan.Inside(Party[i].Pos)));
        }
        private void Wings(int w)
        {
            var p=Party.Select(a=>a.JudgementPosition).ToArray();
            var targets=P4RewindPlan.Nearest(p);_hit[w]=targets;
            var issues=new List<string>();
            var pair=P1HeartPlan.WingPair(w,UseMoogleGuide);
            var offenders=new HashSet<int>(pair.Except(targets).Concat(targets.Except(pair)));
            if(offenders.Count>0)
                issues.Add("应由"+string.Join("/",pair.Select(i=>Names[i]))+"靠近，实际为"+string.Join("/",targets.Select(i=>Names[i])));
            var all=new HashSet<int>();
            for(int j=0;j<2;j++){
                int slot=targets[j];var struck=P4RewindPlan.WingHits(p,slot);
                var src=_markers[w*2+j];var d=p[slot]-P4RewindPlan.Caster;float h=(float)Math.Atan2(d.X,d.Y);
                src.ActorSetPos(new Vector3(P4RewindPlan.Caster,0),h);src.ExecuteActionEffect(25369u,Party[slot],h,struck.Select(i=>Party[i]),8);
                foreach(int who in struck){if(!all.Add(who)||_wingHit[who]){issues.Add(Names[who]+"重复吃光翼闪");offenders.Add(who);}}
                offenders.UnionWith(struck.Where(i=>i!=slot));
                if(struck.Any(i=>i!=slot))issues.Add(Names[slot]+"卷入其他队员");
            }
            foreach(int i in all){_wingHit[i]=true;Party[i].SetStatus((ushort)2661,5.4f,source:_caster);Party[i].SetStatus((ushort)0x8E6,30,source:_caster);}
            if(all.Contains(PlayerSlot-1))BlindCue("［光翼闪］你获得刻印");
            for(int j=0;j<2;j++){
                int slot=targets[j],side=Array.IndexOf(pair,slot);
                Move(slot,P1HeartPlan.WingDrop(w,side<0?j:side,UseMoogleGuide),2);
            }
            if(issues.Count>0)Fail("光翼闪",string.Join("，",issues)+"。",offenders);
        }
        private void LockMarks(int w)
        {
            if(_hit[w]==null)return;
            for(int j=0;j<2;j++){
                int slot=_hit[w][j];var at=Party[slot].JudgementPosition;_drops[w][j]=at;
                var c=_markers[w*2+j];c.ActorSetPos(new Vector3(at,0),0);
                c.Cast(25370u,target:c,omenPosition:new Vector3(at,0),castTime:2.5f,executeOnFinish:false);
                Party[slot].RemoveStatus((ushort)2661,_caster);
                Move(slot,P4RewindPlan.Wait(slot),1.8);
            }
        }
        private void Marks(int w)
        {
            var p=Party.Select(a=>a.JudgementPosition).ToArray();var fail=new HashSet<int>();
            for(int j=0;j<2;j++){
                var c=_markers[w*2+j];var at=_drops[w][j];var hit=P4RewindPlan.MarkHits(p,at);
                c.ExecuteActionEffectAt(25370u,new Vector3(at,0),0,hitTargets:hit.Select(i=>Party[i]),packetTargetCapacity:8);
                foreach(int slot in hit)fail.Add(slot);
            }
            if(fail.Count>0)Fail("苍穹刻印",string.Join("、",fail.Select(i=>Names[i]))+"仍在落地圈内。",fail);
        }
        private void ObserveTarget()
        {
            _focused=P4RewindPlan.TargetSeen(_focused,_spear.Address,SimPartyService.GetSelectedTarget(),SimPartyService.GetSelectedTarget(preferSoftTarget:true));
        }
        internal override bool HasPendingCleanup => _ownsGauge;
        private void ReleaseGauge()
        {
            if(!_ownsGauge)return;
            EntityManager.ClearLimitBreakGauge();
            _ownsGauge=false;
        }
        protected override void OnStop(){ReleaseGauge();base.OnStop();}
        internal override void OnTerminalFailure(){ReleaseGauge();base.OnTerminalFailure();}
        private void EndExercise()
        {
            ObserveTarget();
            if(!_focused)Fail("转火长枪","贯穿读条期间未检测到选中战女神之枪。",new[]{PlayerSlot-1});
            foreach(var a in Party){a.RemoveStatus((ushort)2661,_caster);a.RemoveStatus((ushort)0x8E6,_caster);}
            Speak(PracticeCompletion("护卫走位练习通过。"));
            ReleaseGauge();
            if(!IsStage)Session.TrySetResult(SimSessionResult.Cleared);
            FinishTimeline();
        }
    }
}
