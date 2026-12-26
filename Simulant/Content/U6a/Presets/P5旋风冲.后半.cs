using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal sealed partial class P5旋风冲Logic
    {
        private WrathTailPlan _tail;
        private SimActor _tailKing,_tailWarrior,_tailMage,_tailDark,_tailWing;
        private readonly SimActor[] _pyreCaster=new SimActor[4];
        private readonly Vector2[] _pyreCenter=new Vector2[4],_liquidCenter=new Vector2[5];
        private readonly EventObject[] _liquidFloor=new EventObject[5];
        private Vector2 _diveAim;
        private SimActor TailActor(int t)=>Party[_partyOrder[t]];
        private Vector2 Sample(int t)=>TailActor(t).JudgementPosition;
        private Vector2 FromWarrior(Vector2 p)=>World(_tail.DragonLocal(p));
        private Vector2 Warrior => FromWarrior(new Vector2(0,-9));
        private static readonly Vector2 Park=new Vector2(100,170);
        private void BeginIncarnation()
        {
            var king=new P5ThordanSequence(this,_tailKing,PlayerSlot-1,new Vector2(0,-1));
            var riders=new[]{_knights[0],_knights[1],_jumper,_dragon,_tailDark,_tailWing};
            var entry=riders.Select(a=>a.Pos).ToArray();
            foreach(var a in riders) a.ActorSetPos(new Vector3(Park,0),0);
            if(!IsStage) for(int i=0;i<8;i++) Party[i].Pos=P5ThordanSequence.Position(i,0,new Vector2(0,-1),false);
            king.Engage();
            king.MoveGroup(0,false);
            GuideEcho("［莫古力·伪典骑神］MT 拉北，ST 侧面，其他人站南侧，避开两次正面普攻。风枪读条后回场中。");
            var t=new SimTimeline();
            t.At(4.27,()=>_tailKing.Cast(0x6B86u,target:_tailKing,castTime:3.7f,executeOnFinish:false),"圣徒化读条");
            t.At(8.26,()=>_tailKing.ExecuteActionEffect(0x6B86u,_tailKing),"圣徒化");
            t.At(11.41,()=>_tailKing.Cast(0x6B87u,target:_tailKing,castTime:2.7f,executeOnFinish:false),"真相大白读条");
            t.At(14.41,()=>_tailKing.ExecuteActionEffect(0x6B87u,_tailKing),"真相大白");
            t.At(18.55,()=>king.Strike(true),"风枪前范围普攻一");
            t.At(21.68,()=>king.Strike(true),"风枪前范围普攻二");
            t.At(25.97,()=>_tailKing.ExecuteActionEffect(0x63EDu,_tailKing),"圆桌骑士");
            t.At(29.1,()=>_tailKing.Cast(0x6B89u,target:_tailKing,castTime:3.7f,executeOnFinish:false),"至天之阵风枪读条");
            t.At(33.08,()=>{
                _tailKing.ExecuteActionEffect(0x6B89u,_tailKing,0,Party,8,0,false);
                for(int task=0;task<8;task++) MoveBot(task,Center,3,6);
            },"风枪全屏伤害与场中集合");
            t.At(36.17,()=>{
                _tailKing.SetTargetable(false);
                EntityManager.SetEnemyListVisibility(_tailKing,false);
                EntityManager.SetCombatTarget(null);
                _tailKing.ActorSetPos(new Vector3(Park,0),0);
            },"风枪骑神离场");
            t.At(37.97,()=>{
                for(int i=0;i<riders.Length;i++) riders[i].ActorSetPos(new Vector3(entry[i],0),Bearing(Center-entry[i]));
                BeginWrath();
            },"白龙与双枪登场");
            t.Repeat(.1,.15,252,_=>CheckBoundary(Party.Select(p=>p.Pos).ToArray()),"风枪前场边检测");
            EntityManager.SupportRun?.Append(t,8,12,_tailKing,this);
            Play(t);
        }
        private void PrepareTail(Action ready)
        {
            Spawn(12611,3632,new Vector2(0,48),a=>_tailKing=a,ready);
            Spawn(12602,3639,new Vector2(0,48),a=>_tailWarrior=a,ready);
            Spawn(12603,3642,new Vector2(0,48),a=>_tailMage=a,ready);
            Spawn(12630,3983,new Vector2(23,0),a=>_tailDark=a,ready);
            Spawn(12631,11314,new Vector2(-23,0),a=>_tailWing=a,ready);
        }
        private void ClearFirstWinds()
        {
            for(int i=0;i<_mines.Length;i++)if(_mines[i]!=null){EntityManager.Delete(_mines[i]);_mines[i]=null;}
        }
        private void AddTail(SimTimeline tl)
        {
            tl.At(WrathTailPlan.ThunderMark,()=>{
                int mine=Array.IndexOf(_partyOrder,PlayerSlot-1);
                if(_tail.IsThunder(mine)){
                    int other=mine==_tail.ThunderA?_tail.ThunderB:_tail.ThunderA;
                    BlindCue("［雷光链］你被点名 · 同组 "+Slots[_partyOrder[other]]);
                }
                if(UseMoogleGuide){
                    int left=_tail.Side==1?_tail.ThunderA:_tail.ThunderB;
                    int right=_tail.Side==1?_tail.ThunderB:_tail.ThunderA;
                    GuideEcho("［莫古力雷光链］面朝斧骑身后场外，"+Slots[_partyOrder[left]]+" 左，"+Slots[_partyOrder[right]]+" 右。");
                }
                foreach(int t in new[]{_tail.ThunderA,_tail.ThunderB}){
                    _tailDark.ExecuteActionEffect(0x6B8Fu,TailActor(t),0,new[]{TailActor(t)},1);
                    TailActor(t).SetStatus((ushort)0xB11,(float)(WrathTailPlan.Thunder-WrathTailPlan.ThunderMark+.04),source:_tailDark);
                }
            },"雷光链两名点名");
            tl.At(5.56,()=>{
                _tailWarrior.Pos=Warrior;_tailWarrior.FaceNetwork(Bearing(Center-Warrior));
                _tailMage.Pos=FromWarrior(new Vector2(0,9));_tailMage.FaceNetwork(Bearing(Center-_tailMage.Pos));
                if(EntityManager.BlindPractice){
                    int axe=(_rotation+(_tail.Side==1?0:2))%4;
                    BlindCue("［风枪］斧骑在地图"+MapSides[axe]+"侧，法骑在"+MapSides[(axe+2)%4]+"侧",banner:false);
                }
            },"斧骑和法骑南北现身");
            tl.At(7.05,()=>{
                _tailKing.Pos=Center;var green=TailActor(_tail.Green);
                green.ActorControl(ActorControlCategory.TargetIcon,0x14,green.Id);
                var cue=DsrBlindIdentity.Green(_partyOrder,PlayerSlot-1,_tail.Green);
                if(cue!=null)BlindCue(cue+(_tail.IsThunder(Array.IndexOf(_partyOrder,PlayerSlot-1))?" · 雷光链":""));
                GuideEcho("［一运后半］绿标去法骑身后场边引双龙；枪线与蓝点沿西侧展开，另外四人沿东侧。八人扇形后再动。"+
                    (_partyOrder[_tail.Green]==PlayerSlot-1?"你是绿标。":""));
            },"绿标俯冲点名");
            tl.At(8.44,()=>{for(int t=0;t<8;t++)MoveBot(t,FromWarrior(_tail.Protean(t)),5,5.3);},"远离旋风并散开八向扇形");
            tl.At(9.48,()=>_tailKing.Cast(0x63CAu,target:_tailKing,castTime:3.0f,executeOnFinish:false),"扇形读条");
            tl.At(WrathTailPlan.MercyCast,()=>_tailKing.ExecuteActionEffect(0x63CAu,_tailKing),"扇形主读条完成");
            tl.At(WrathTailPlan.Mercy,SpreadCones,"八个正义之光扇形");
            tl.At(13.34,()=>_tailMage.Cast(0x63E4u,target:_tailMage,castTime:3.2f,executeOnFinish:false),"圣坛核爆主读条");
            for(int i=0;i<4;i++){
                int k=i;
                tl.At(WrathTailPlan.Fire[i]-WrathTailPlan.EruptionDelay,()=>CapturePyre(k),"圣坛核爆第"+(i+1)+"次锁定地面");
                tl.At(WrathTailPlan.Fire[i],()=>Erupt(k),"圣坛核爆第"+(i+1)+"次爆发");
            }
            for(int i=0;i<5;i++){int k=i;tl.At(WrathTailPlan.Liquid[i],()=>LiquidHeaven(k),"苍天火液第"+(i+1)+"次");}
            tl.At(WrathTailPlan.DiveLock,()=>{_diveAim=Sample(_tail.Green);CastTwin(_tailDark,0x6B8Du);CastTwin(_tailWing,0x6B8Eu);},"双龙锁定绿标实际位置");
            tl.At(15.40,()=>_tailWarrior.Cast(0x62DAu,target:_tailWarrior,castTime:4.7f,executeOnFinish:false),"无维空间读条");
            tl.At(16.807,()=>_tailMage.ExecuteActionEffect(0x63E4u,_tailMage),"圣坛核爆主读条完成");
            for(int t=0;t<8;t++){int actor=t;foreach(var node in _tail.Route(t)){
                // 火液、核爆与俯冲在途中取样，6 秒是移动规划上限，不能把连续折返当作新的起跑机会。
                var step=node;tl.At(step.At,()=>MoveBot(actor,FromWarrior(step.Point),6,6.5,maxReaction:0),"队友连续走位");
            }}
            tl.At(WrathTailPlan.Dive,()=>{ResolveTwin(_tailDark,0x6B8Du);ResolveTwin(_tailWing,0x6B8Eu);},"双龙俯冲");
            tl.At(WrathTailPlan.Empty,()=>{
                var bad=Enumerable.Range(0,8).Where(t=>!WrathTailPlan.InCircle(Sample(t),Warrior,6)).ToArray();
                _tailWarrior.ExecuteActionEffect(0x62DAu,_tailWarrior,0,bad.Select(TailActor),8);
                FailSlots(bad.Select(t=>_partyOrder[t]),"未进入斧骑脚下躲避无维空间");
            },"无维空间内圈");
            tl.At(WrathTailPlan.Thunder,BurstThunder,"两人雷光链结算");
            tl.Repeat(12.57,.1,97,_=>CheckBoundary(Party.Select(p=>p.Pos).ToArray()),"后半场边检测");
            if(UseMoogleGuide)
            {
                new P5ThordanSequence(this,_tailKing,PlayerSlot-1,Center-Warrior).AddTankSequence(tl,21.38,false);
                tl.At(24.13,()=>{
                    foreach(var a in new[]{_knights[0],_knights[1],_jumper,_dragon,_tailDark,_tailWing,_tailMage,_tailWarrior})
                        a.ActorSetPos(new Vector3(Park,0),0);
                },"风枪场地清空");
                tl.Repeat(22.27,.12,224,_=>CheckBoundary(Party.Select(p=>p.Pos).ToArray()),"风枪天踵场边检测");
                tl.At(47.1,()=>_tailKing.ExecuteActionEffectAt(0x63C4u,new Vector3(Center,0),_tailKing.Heading),"骑神归位");
                tl.At(48.23,()=>_tailKing.ExecuteActionEffect(0x63EDu,_tailKing),"死刻前圆桌骑士");
                tl.At(49.2,()=>{
                    EntityManager.SetCombatTarget(null);
                    if(!IsStage) Session.TrySetResult(SimSessionResult.Cleared);
                    GameChat.SendEcho(PracticeCompletion("［一运风枪］古代爆震、天踵与三次顺劈通过。"));
                    FinishTimeline();
                },"完成风枪与天踵");
            }
            tl.At(WrathTailPlan.End,()=>{
                foreach(var e in _liquidFloor)if(e!=null)EntityManager.Delete(e);
                if(UseMoogleGuide) return;
                if(!IsStage)Session.TrySetResult(SimSessionResult.Cleared);
                GameChat.SendEcho(PracticeCompletion("［一运风枪］全队通过双龙、雷和最后一发圣坛核爆。"));FinishTimeline();
            },"风枪后半结束");
        }
        private void SpreadCones()
        {
            var p=Enumerable.Range(0,8).Select(Sample).ToArray();
            var offenders=new HashSet<int>();
            for(int t=0;t<8;t++){
                var aim=p[t];float h=Bearing(aim-Center);
                var hit=Enumerable.Range(0,8).Where(k=>WrathTailPlan.InCone(p[k],Center,aim)).ToArray();
                Dummy(new Vector3(Center,0),h,a=>{a.ExecuteActionEffectAt(0x63CBu,new Vector3(Center,0),h,hitTargets:hit.Select(TailActor),packetTargetCapacity:8);
                    Scheduler.ScheduleAfter(1.2,()=>EntityManager.Delete(a),"回收扇形表现");});
                foreach(int k in hit.Where(k=>k!=t)) {
                    float aError=Vector2.Distance(p[t],FromWarrior(_tail.Protean(t)));
                    float bError=Vector2.Distance(p[k],FromWarrior(_tail.Protean(k)));
                    if(aError>=bError-.25f)offenders.Add(_partyOrder[t]);
                    if(bError>=aError-.25f)offenders.Add(_partyOrder[k]);
                }
            }
            FailSlots(offenders,"重叠了另一名队友的扇形");
        }
        private void CapturePyre(int k)
        {
            var p=_pyreCenter[k]=Sample(_tail.Pyre);
            if(k==0 && _partyOrder[_tail.Pyre]==PlayerSlot-1)BlindCue("［风枪］圣坛核爆点名");
            Dummy(new Vector3(p,0),0,a=>{_pyreCaster[k]=a;a.Cast(0x63E5u,target:a,omenPosition:new Vector3(p,0),castTime:3.7f,executeOnFinish:false);});
        }
        private void Erupt(int k)
        {
            var p=_pyreCenter[k];var hit=Enumerable.Range(0,8).Where(t=>WrathTailPlan.InCircle(Sample(t),p,8)).ToArray();
            var a=_pyreCaster[k]??_tailMage;a.ExecuteActionEffectAt(0x63E5u,new Vector3(p,0),0,hitTargets:hit.Select(TailActor),packetTargetCapacity:8);
            FailSlots(hit.Select(t=>_partyOrder[t]),"被第"+(k+1)+"次圣坛核爆命中");
            if(_pyreCaster[k]!=null)Scheduler.ScheduleAfter(1,()=>EntityManager.Delete(a),"回收地火表现");
        }
        private void LiquidHeaven(int k)
        {
            var p=_liquidCenter[k]=Sample(_tail.LiquidTask);
            if(k==0 && _partyOrder[_tail.LiquidTask]==PlayerSlot-1)BlindCue("［风枪］苍天火液点名");
            var hit=Enumerable.Range(0,8).Where(t=>WrathTailPlan.InCircle(Sample(t),p,6)).ToArray();
            _dragon.ExecuteActionEffectAt(0x6B91u,new Vector3(p,0),0,hitTargets:hit.Select(TailActor),packetTargetCapacity:8);
            FailSlots(hit.Where(t=>t!=_tail.LiquidTask).Select(t=>_partyOrder[t]),"被队友的苍天火液波及");
            // Training checks a stationary bait rather than inventing damage-over-time ticks.
            if(k>0 && WrathTailPlan.InCircle(p,_liquidCenter[k-1],2))Fail(_partyOrder[_tail.LiquidTask],"两次苍天火液的落点相距未超过练习要求的 2 米");
            Scheduler.ScheduleAfter(.8,()=>{var e=EntityManager.SpawnEObj((ushort)(20+k),0x1EB684u,new Vector3(p,0));_liquidFloor[k]=e;
                Scheduler.ScheduleAfter(.7,()=>e?.SetSharedTimelineState(1),"火液地面效果");},"实际火液落点");
        }
        private void CastTwin(SimActor dragon,uint id)
        {
            float h=Bearing(_diveAim-dragon.Pos);dragon.FaceNetwork(h);
            dragon.Cast(id,target:dragon,omenHeading:h,castTime:5.7f,executeOnFinish:false);
        }
        private void ResolveTwin(SimActor dragon,uint id)
        {
            var hit=Enumerable.Range(0,8).Where(t=>WrathTailPlan.InDive(Sample(t),dragon.Pos,_diveAim)).ToArray();
            dragon.ExecuteActionEffect(id,dragon,Bearing(_diveAim-dragon.Pos),hit.Select(TailActor),8);
            FailSlots(hit.Select(t=>_partyOrder[t]),"被引向绿标锁定位置的双龙俯冲命中");
        }
        private void BurstThunder()
        {
            var count=new int[8];foreach(int t in new[]{_tail.ThunderA,_tail.ThunderB}){
                var p=Sample(t);var hit=Enumerable.Range(0,8).Where(i=>WrathTailPlan.InCircle(Sample(i),p,5)).ToArray();
                foreach(int i in hit)count[i]++;
                _tailDark.ExecuteActionEffect(0x6B90u,TailActor(t),0,hit.Select(TailActor),8);
                TailActor(t).RemoveStatus((ushort)0xB11,_tailDark);
            }
            FailSlots(Enumerable.Range(0,8).Where(t=>count[t]>1).Select(t=>_partyOrder[t]),"同时吃到两道雷光链");
        }
    }
}
