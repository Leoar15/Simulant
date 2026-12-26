using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Game.FFCS.Client.Game.Character;
using Simulant.Simulation;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(1.2)]
    internal class P1纯洁心灵 : DsrPracticePreset
    {
        public override PhaseData Phase=>U6a.P1;
        public override string Name=>"P1 天火后至纯洁心灵";
        protected override string MoogleDescription => HeartInstructions;
        public override string Description=>"天火后截断至圣祥光、进入空间牢狱，奶/近战/远程/坦克四组依次进前方引光翼闪，放刻印后躲开。每轮两人分左右同时近身。P1 原时间线中奥尔什方被长枪击倒；不使用坦克 LB3，也不转火长枪。双骑按战报时间退场，省略双骑同步削血和沙里贝尔 30% 血量检查。";
        public override Type SimLogicType=>typeof(P1纯洁心灵逻辑);
        public override List<SimOptionBase> Options{get;}=new List<SimOptionBase>{
            GuideOption(),
            new ComboBoxOption<int>(nameof(P1门神走位Logic.PlayerSlot),"本人岗位",1,new Map<int>{[1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"}),
            new ComboBoxOption<int>(nameof(P1门神走位Logic.InterruptTask),"天火后打断",0,new Map<int>{[0]="物远 D3 本人打断，其他岗位由队友负责",[1]="本人练打断（坦克/物远职业）"}),
            new ComboBoxOption<int>(nameof(P1门神走位Logic.Hints),"个人站位提示",0,new Map<int>{[0]="显示",[1]="关闭"})
        };
    }

    [PhaseSelectionOrder(1.3)]
    internal sealed class P1苍穹骑士全程 : P1纯洁心灵
    {
        public override string Name=>"P1 完整阶段（苍穹骑士）";
        protected override string MoogleDescription => KnightsInstructions +
            "三次打断依次由 ST、D3 和 MT 负责。看斧骑读条躲钢铁或月环，最后至圣后双骑退场。" + HeartInstructions;
        public override string Description=>"同一支队伍从盾击、多维空间斩、冲锋和四对锁链，连续走到空间牢狱、四轮双光翼和最后两处刻印。仅空间牢狱拉人时重置站位。本练习不模拟双骑同步击杀、治疗量及纯洁心灵的血量门槛。";
        public override Type SimLogicType=>typeof(P1苍穹骑士全程逻辑);
        public P1苍穹骑士全程()
        {
            Options.Add(new ComboBoxOption<int>(nameof(P1门神走位Logic.Mark),"首轮劈砍分工",0,new Map<int>{[0]="随机",[1]="直线点名",[2]="扇形分摊"}));
        }
    }

    internal sealed class P1纯洁心灵逻辑 : P1门神走位Logic
    {
        protected override int HeartMode=>1;
        public P1纯洁心灵逻辑(PluginHost host,SimPresetBase preset):base(host,preset){}
    }
    internal sealed class P1苍穹骑士全程逻辑 : P1门神走位Logic
    {
        protected override int HeartMode=>2;
        public P1苍穹骑士全程逻辑(PluginHost host,SimPresetBase preset):base(host,preset){}
    }

    // Public fight 1, anchored at Brightwinged Flight (100.179s), with the initial
    // trial's established 2.906s alignment. Marks occur after the status expires;
    // the final two marks strike after Pure of Heart in the source fight.
    internal static class P1HeartPlan
    {
        internal const double PrisonInFull=97.273, PrisonAfterFlame=12.652;
        internal const double Heal=-11.005, Enrage=-3.706, Start=0.533, Raidwide=36.008, End=39.75;
        internal static readonly double[] Wings={15.874,20.906,25.936,30.980};
        internal static readonly double[] Marks={23.842,28.882,33.919,38.951};

        // 莫古力攻略文档的时钟以沙里贝尔为 12 点，其模型在场南。
        // https://docs.qq.com/doc/DUnhlTUhLSG9qU2h1 （P1.5、P4.5）
        private static readonly int[] MoogleWaves = { 0, 2, 1, 3 };
        internal static int[] WingPair(int wave, bool moogle)
            => P4RewindPlan.Pairs[moogle ? MoogleWaves[wave] : wave];

        internal static Vector2 WingBait(int index, bool moogle)
            => P4RewindPlan.Bait(moogle ? 1-index : index);

        internal static Vector2 WingDrop(int wave, int index, bool moogle)
        {
            if (!moogle) return P4RewindPlan.Drop(wave,index);
            switch (wave)
            {
                case 0: return P4RewindPlan.Prison + new Vector2(-6f,index == 0 ? 1.7f : -1.7f);
                case 1: return P4RewindPlan.Prison + new Vector2(6f,index == 0 ? 1.7f : -1.7f);
                case 2: return P4RewindPlan.Prison + new Vector2(index == 0 ? 3.6f : -3.6f,3.5f);
                default: return WingBait(index,true);
            }
        }

        internal static string MoogleDropHint(int wave)
            => new[]{"3 点（场西）","9 点（场东）","后退一步，分开落圈","原地落圈"}[wave];

        internal static bool LegitimateWing(int wave,int[] who,int[][] actual,bool[] already)
            => CheckWing(P4RewindPlan.Pairs[wave],who,actual,already);

        internal static bool CheckWing(int[] required,int[] who,int[][] actual,bool[] already)
        {
            return who.Length==2 && actual.Length==2 && who.Distinct().Count()==2 &&
                who.All(required.Contains) && !who.Any(i=>already[i]) &&
                Enumerable.Range(0,2).All(j=>actual[j].Length==1&&actual[j][0]==who[j]);
        }
    }

    internal partial class P1门神走位Logic
    {
        [SimOption(Optional=true)] public int InterruptTask{get;set;}
        protected virtual int HeartMode=>0;
        private SimActor _guard,_zephirin,_spear;
        private EventObject _prisonRing;
        private readonly bool[] _wingSeen=new bool[8];
        private readonly int[][] _wingSlots=new int[4][];
        private readonly Vector2[][] _markPoints={new Vector2[2],new Vector2[2],new Vector2[2],new Vector2[2]};
        private static readonly Vector2 HeartPark=new Vector2(102,165);
        private bool _watchKick,_sawHeal,_prisonActive;
        private void SpawnHeartActors(Action ready)
        {
            Spawn(12592,3633,HeartPark,a=>{_zephirin=a;ready();});
            Spawn(13117,1455,HeartPark,a=>{_guard=a;ready();});
            Spawn(11810,11320,HeartPark,a=>{_spear=a;ready();});
        }
        private bool CanInterrupt()
        {
            var j=Party[Me].Job;
            return SimEntityManager.IsTankJob(j)||j==Job.BRD||j==Job.MCH||j==Job.DNC;
        }
        private void AddHeart(SimTimeline t,double prison)
        {
            void At(double offset,Action action,string label)=>t.At(prison+offset,action,label);
            if(UseMoogleGuide && HeartMode==2)
                AddMoogleKnightsFinish(t);
            else
                AddOriginalKnightsFinish(t,prison);
            At(0,()=>EnterPrison(),"空间牢狱与苍穹光翼");
            AddPrisonMechanics(t,prison);
        }
        private void AddOriginalKnightsFinish(SimTimeline t,double prison)
        {
            void At(double offset,Action action,string label)=>t.At(prison+offset,action,label);
            At(P1HeartPlan.Heal-1,()=>{
                _sword.SetTargetable(true); EntityManager.SetCombatTarget(_sword);
                _watchKick=(InterruptTask==1||Me==6)&&CanInterrupt();
                Say(_watchKick?"请选阿代尔斐尔，用插言或伤头打断至圣祥光。":EntityManager.BlindPractice?"下一次至圣祥光由模拟队友打断。":"下一次至圣祥光由模拟队友打断。准备进入西侧牢狱。");
            },"天火后准备打断");
            At(P1HeartPlan.Heal,()=>{
                _sword.Cast(25296u,target:_axe,castTime:4,interruptible:true,executeOnFinish:false); _sawHeal=_sword.HasPendingAction;
            },"至圣祥光开始");

            At(P1HeartPlan.Heal+1.7,()=>{
                if(!_watchKick && _sword.StopActiveCast(true)){
                    int bot=Me!=6?6:0;
                    Party[bot].ExecuteActionEffect(bot==6?7551u:7538u,_sword,0,null,1,0,false);
                }
            },"模拟队友打断");
            At(P1HeartPlan.Heal+3.94,()=>{
                // No uninterruptible cast is canceled. The exercise samples the final animation frame.
                if(!_sawHeal) {Say("至圣祥光读条未建立，本轮无法检验打断。");return;}
                if(_sword.HasPendingAction || _sword.Entity.CastingActionId==25296u) Fail("至圣祥光","疗伤未打断。请对阿代尔斐尔使用插言或伤头。",new[]{_watchKick?Me:Me!=6?6:0});

            },"检验至圣祥光已取消");
            At(P1HeartPlan.Enrage,()=>{_sword.Cast(25292u,target:_sword,castTime:3,executeOnFinish:false);},"光辉剑的决意");
            At(P1HeartPlan.Enrage+1,()=>{_sword.StopCasting();_sword.SetTargetable(false);_axe.SetTargetable(false);},"双骑按样本退场");
        }
        private void AddPrisonMechanics(SimTimeline t,double prison)
        {
            void At(double offset,Action action,string label)=>t.At(prison+offset,action,label);
            At(1.3,()=>_prisonRing?.SetSharedTimelineState(1),"牢狱显现");
            At(P1HeartPlan.Start,()=>{
                _mage.Cast(25316u,target:_mage,castTime:(float)(P1HeartPlan.Raidwide-P1HeartPlan.Start),executeOnFinish:false);
                _zephirin.ActorSetPos(new Vector3(121,100,0),-(float)Math.PI/2);
                _zephirin.Cast(25314u,target:_zephirin,castTime:9.4f,executeOnFinish:false);
            },"纯洁心灵开始");
            At(8.7,()=>_guard.ActorSetPos(new Vector3(P4RewindPlan.Guard,0),(float)Math.PI/2),"奥尔什方挡枪");
            At(9.98,()=>{
                _spear.ActorSetPos(new Vector3(P4RewindPlan.Spear,0),-(float)Math.PI/2);
                _zephirin.ExecuteActionEffect(25314u,_guard,-(float)Math.PI/2,new[]{_guard},1,0,false);
            },"战女神之枪");
            t.Repeat(prison+11.8,1.07,7,_=>Effect(_spear,25315u,_spear,0,Enumerable.Range(0,8)),"长枪七次冲击波");
            At(24.5,()=>{_guard.TakeDamage(_guard.Entity.HP);Say("奥尔什方倒下。继续处理光翼与刻印。");},"原时间线奥尔什方倒下");
            t.Repeat(prison+1,0.12,290,_=>{
                ReportPracticeEntries("空间牢狱",Enumerable.Range(0,8).Where(i=>_prisonActive&&!P4RewindPlan.Inside(Party[i].Pos)));
            },"空间牢狱边界");
            for(int wave=0;wave<4;wave++){
                int w=wave;double wing=P1HeartPlan.Wings[w],mark=P1HeartPlan.Marks[w];
                At(wing-2.5,()=>{for(int j=0;j<2;j++){
                    int s=P1HeartPlan.WingPair(w,UseMoogleGuide)[j];
                    var point=P1HeartPlan.WingBait(j,UseMoogleGuide);
                    MoveBot(s,point,2.15,9);
                    if(s==Me)BlindCue("［光翼闪］第 "+(w+1)+" 组");
                    if(s==Me && ShowHints)Say("第 "+(w+1)+" 组靠近沙里贝尔，站他南侧偏"+(point.X<P4RewindPlan.Caster.X?"西":"东")+"。");
                }},"第"+(w+1)+"组引导");
                At(wing,()=>HeartWing(w),"双光翼"+(w+1));
                At(mark-2.5,()=>HeartLock(w),"刻印锁位"+(w+1));
                At(mark,()=>HeartMarks(w),"双刻印"+(w+1));
            }
            At(P1HeartPlan.Raidwide,()=>{
                _prisonActive=false;
                Effect(_mage,25316u,_mage,0,Enumerable.Range(0,8));
                if(_prisonRing!=null){EntityManager.Delete(_prisonRing);_prisonRing=null;}
                for(int s=0;s<8;s++)Party[s].RemoveStatus((ushort)0xA66,_axe);
                Say("纯洁心灵结算，留意最后两处刻印。");
            },"纯洁心灵结算");
            End(t,prison+P1HeartPlan.End);
        }
        internal Action PrisonScene {get;set;}
        private void EnterPrison()
        {
            PrisonScene?.Invoke();_prisonActive=true;
            _axe.ActorSetPos(new Vector3(P4RewindPlan.Prison,0),(float)Math.PI/2);
            _mage.ActorSetPos(new Vector3(P4RewindPlan.Caster,0),(float)Math.PI);
            _mage.SetTargetable(true);EntityManager.SetCombatTarget(_mage);
            Effect(_axe,25313u,_axe,0,Enumerable.Range(0,8));
            _sword.ExecuteActionEffect(25366u,_mage,0,new[]{_mage},1,0,false);
            _sword.ActorSetPos(new Vector3(HeartPark,0),0);
            _prisonRing=EntityManager.SpawnEObj(0,0x1EB681u,new Vector3(P4RewindPlan.Prison,0));
            for(int i=0;i<8;i++){
                Party[i].Pos=P4RewindPlan.Wait(i);MoveBot(i,P4RewindPlan.Wait(i),0.3,45);
                Party[i].SetStatus((ushort)0xA66,36,source:_axe);
            }
            Guide(UseMoogleGuide ? "以沙里贝尔为 12 点。双奶、双远、双近、双坦依次引光翼。刻印分别放 3 点、9 点、后退一步和原地。" :
                "西侧空间牢狱。奶、近战、远程、坦克依次两人靠近引光翼，刻印读条开始后离开落点。非当轮队员在牢狱中心偏北集合。");
        }
        private void HeartWing(int w)
        {
            var p=Snapshot();var slots=P4RewindPlan.Nearest(p);var hits=new int[2][];
            _wingSlots[w]=slots;
            for(int j=0;j<2;j++){
                int s=slots[j];hits[j]=P4RewindPlan.WingHits(p,s);
                var helper=_helpers[(w%2)*2+j];float h=Heading(P4RewindPlan.Caster,p[s]);
                helper.ActorSetPos(new Vector3(P4RewindPlan.Caster,0),h);
                Effect(helper,25369u,Party[s],h,hits[j]);
            }
            var expected=P1HeartPlan.WingPair(w,UseMoogleGuide);
            if(!P1HeartPlan.CheckWing(expected,slots,hits,_wingSeen)) {
                var wrong=expected.Except(slots).Concat(slots.Except(expected))
                    .Concat(slots.Where(s=>_wingSeen[s])).Concat(hits.SelectMany((group,j)=>group.Where(s=>s!=slots[j])));
                Fail("光翼闪","第 "+(w+1)+" 轮需由 "+Names(expected)+" 各单独引一道。最近的是 "+Names(slots)+"。",wrong);
            }
            for(int j=0;j<2;j++){
                int s=slots[j],index=Array.IndexOf(expected,s);_wingSeen[s]=true;
                Party[s].SetStatus((ushort)2661,(float)(P1HeartPlan.Marks[w]-2.5-P1HeartPlan.Wings[w]),source:_mage);
                Party[s].SetStatus((ushort)0x8E6,18,source:_mage);
                if(s==Me)BlindCue("［光翼闪］你获得刻印");
                MoveBot(s,P1HeartPlan.WingDrop(w,index<0?j:index,UseMoogleGuide),3.4,6);
                if(s==Me && ShowHints)Say(UseMoogleGuide ? "刻印："+P1HeartPlan.MoogleDropHint(w)+"，锁定后回人群。" :
                    "将刻印带到牢狱"+(index==0?"西":"东")+"侧，等落点锁定再回集合处。");
            }
        }
        private void HeartLock(int w)
        {
            if(_wingSlots[w]==null)return;
            for(int j=0;j<2;j++){
                int s=_wingSlots[w][j];var at=Party[s].JudgementPosition;_markPoints[w][j]=at;
                var h=_helpers[(w%2)*2+j];h.ActorSetPos(new Vector3(at,0),0);
                h.Cast(25370u,target:h,omenPosition:new Vector3(at,0),castTime:2.5f,executeOnFinish:false);
                Party[s].RemoveStatus((ushort)2661,_mage);
                MoveBot(s,P4RewindPlan.Wait(s),2.0,40);
                if(s==Me&&ShowHints) Say("刻印落点已定，离开圆圈。");
            }
        }
        private void HeartMarks(int w)
        {
            var p=Snapshot();var failed=new HashSet<int>();
            for(int j=0;j<2;j++){
                var at=_markPoints[w][j];var hits=P4RewindPlan.MarkHits(p,at);
                AtEffect(_helpers[(w%2)*2+j],25370u,at,0,hits);
                foreach(int s in hits)failed.Add(s);
            }
            if(failed.Count>0)Fail("苍穹刻印",Names(failed)+" 仍在第 "+(w+1)+" 轮落点内。",failed);
        }
    }
}
