using Simulant.Core;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal sealed partial class P2苍穹雷枪逻辑
    {
        // 以雷枪读条开始为分界。开场相对骑神出现，天踵段相对雷枪读条。
        // https://github.com/Asunnya/AsuMech/blob/master/AsuMech/Scenarios/Dsr/P2Thordan/DsrP2ThordanScenario.cs
        private int _heelTarget;
        private static readonly Vector2 Reserve = new Vector2(100,165);
        internal static Vector2 OpeningPoint(int slot,bool dodge)
        {
            var offset=new Vector2(slot==0 ? 0 : (slot-4)*.12f,slot==0 ? -6 : 6);
            if(dodge) offset.X+=slot==0 ? 4 : -4;
            return P2StrengthPlan.Center+offset;
        }

        private void AddThordanOpening(SimTimeline timeline)
        {
            timeline.At(0,()=>{
                _axe.ActorSetPos(V(Reserve),0);
                foreach(var rider in _riders) rider.ActorSetPos(V(Reserve),0);
                _boss.SetTargetable(true);
                _boss.FaceNetwork((float)Math.PI);
                EntityManager.SetPartyEnmity(_boss,100,85,4,4,6,6,6,6);
                for(int s=0;s<8;s++) Party[s].Pos=OpeningPoint(s,false);
                Move(s=>OpeningPoint(s,false),1,14);
                GuideEcho("［莫古力·骑神］MT 北，其余七人南。隐慈读条结束后顺时针躲扇，再由 MT 单接三次顺劈。");
            },"骑神开场南北分组");
            timeline.At(6.08,()=>ResolveTankCleave(true,false),"骑神开场范围普攻一");
            timeline.At(9.20,()=>ResolveTankCleave(true,false),"骑神开场范围普攻二");
            timeline.At(11.25,()=>_boss.Cast(25544u,target:_boss,castTime:3f,executeOnFinish:false),"开场阿斯卡隆之隐慈");
            timeline.At(14.25,Lock,"开场八扇锁向");
            timeline.At(14.27,()=>Move(s=>OpeningPoint(s,true),15.54,15.9),"开场顺时针避剑");
            timeline.At(15.80,Mercy,"开场八扇结算");
            timeline.At(15.85,()=>Move(s=>OpeningPoint(s,false),17.1,21),"回正引导顺劈");
            AddMight(timeline,17.36,false);
            timeline.At(24.50,()=>{
                _boss.ExecuteActionEffectAt(0x63C4u,V(P2StrengthPlan.Center),(float)Math.PI);
                Move(s=>P2StrengthPlan.Center+new Vector2((s-3.5f)*.2f,1.5f),27.6,29);
            },"骑神跳回中心");
            timeline.At(25.61,()=>_boss.ExecuteActionEffect(0x63EDu,_boss),"圆桌骑士");
            timeline.At(28.73,()=>{
                _boss.SetTargetable(false);
                EntityManager.SetCombatTarget(null);
                _axe.ActorSetPos(V(_p.Quake),P2StrengthPlan.Face(_p.Quake,P2StrengthPlan.Center));
                for(int i=0;i<_riders.Length;i++)
                    _riders[i].ActorSetPos(V(_p.Knight[i]),P2StrengthPlan.Face(_p.Knight[i],P2StrengthPlan.Center));
                BeginStrength();
            },"开场接雷枪");
            timeline.Repeat(.3,.15,189,_=>CheckEdge(),"骑神开场场边");
        }

        private int CurrentTank()
        {
            var first=EntityManager.GetPartyEnmityOrder(_boss).FirstOrDefault();
            int slot=Party.IndexOf(first);
            return slot>=0 ? slot : 0;
        }

        private void AddMight(SimTimeline timeline,double first,bool afterHeel)
        {
            var offsets=afterHeel ? new[]{0,1.66,3.32} : new[]{0,1.68,3.34};
            for(int i=0;i<offsets.Length;i++)
                timeline.At(first+offsets[i],()=>ResolveTankCleave(false,afterHeel),
                    (afterHeel?"天踵后":"开场")+"三连顺劈"+(i+1));
        }

        internal static int[] TankCleaveHits(Vector2[] positions,int tank,bool auto)
        {
            var center=P2StrengthPlan.Center;
            float heading=P2StrengthPlan.Face(center,positions[tank]);
            var cone=auto ? ActionArea.Cone(10,90) : ActionArea.Cone(50,60);
            return Enumerable.Range(0,8).Where(s=>s==tank || cone.Contains(positions[s],center,heading)).ToArray();
        }

        internal static int HeelNextTank(int target,int leader,bool invulnerable)
            => target<2 && target==leader && invulnerable ? target : target==0 ? 1 : 0;

        internal static bool UnsafeTank(int tank,int heelTarget,bool invulnerable)
            => tank>=2 || (tank==heelTarget && !invulnerable);

        private void ResolveTankCleave(bool auto,bool afterHeel)
        {
            int tank=CurrentTank();
            var positions=Positions();
            float heading=P2StrengthPlan.Face(P2StrengthPlan.Center,positions[tank]);
            var hits=TankCleaveHits(positions,tank,auto);
            _boss.FaceNetwork(heading);
            _boss.ExecuteActionEffect(auto?0x63BBu:0x63C5u,Party[tank],heading,hits.Select(s=>Party[s]),8,0,false);
            var wrong=hits.Where(s=>s!=tank).ToList();
            if(tank==PlayerSlot-1 && wrong.Count>0) wrong.Add(tank);
            bool unsafeTank=UnsafeTank(tank,afterHeel?_heelTarget:-1,Party[tank].JudgementInvulnerable);
            if(unsafeTank) wrong.Add(tank);
            if(afterHeel && unsafeTank && _heelTarget<2 && PlayerSlot-1==1-_heelTarget)
                wrong.Add(PlayerSlot-1);
            if(wrong.Count>0)
            {
                string who=P2StrengthPlan.Roles[tank];
                string reason=unsafeTank ? who+" 当前一仇，需要换坦或无敌。" : who+" 的正面扫到队友。";
                ReportPracticeMistake(wrong,(auto?"骑神范围普攻：":"阿斯卡隆之威：")+reason);
            }
        }

        private void AddThordanHeel(SimTimeline timeline)
        {
            timeline.At(39.8,()=>{
                _boss.SetTargetable(true);
                EntityManager.SetPartyEnmity(_boss,100,85,4,4,6,6,6,6);
                foreach(var rider in _riders.Concat(_shields)) rider.ActorSetPos(V(Reserve),0);
                _grinnaux.ActorSetPos(V(Reserve),0);
                _hermenost.ActorSetPos(V(Reserve),0);
                _axe.ActorSetPos(V(Reserve),0);
                Move(s=>s==1 ? P2StrengthPlan.Center+new Vector2(-5,0) : OpeningPoint(s,false),46,54.5);
                GuideEcho("［莫古力·天踵］MT 朝北拉正，ST 等在西侧。天踵锁定一仇，读条中可挑衅，结算后交接正面。");
            },"六塔后回位");
            timeline.At(48.36,()=>ResolveTankCleave(true,false),"古代爆震后范围普攻");
            timeline.At(50.40,()=>{
                _heelTarget=CurrentTank();
                _boss.Cast(0x63C7u,target:Party[_heelTarget],castTime:4,executeOnFinish:false);
                BlindCue("［天踵］锁定 "+P2StrengthPlan.Roles[_heelTarget]);
                if(Guidance!=0 && !EntityManager.BlindPractice)
                    GameChat.SendEcho("［天踵］锁定 "+P2StrengthPlan.Roles[_heelTarget]+"。换坦后分开站位，或在天踵结算前开无敌覆盖三次顺劈。");
            },"天踵锁定一仇");
            timeline.At(54.40,()=>{
                var target=Party[_heelTarget];
                _boss.ExecuteActionEffect(0x63C7u,target,P2StrengthPlan.Face(P2StrengthPlan.Center,target.JudgementPosition),
                    new[]{target},1,0,false);
                target.SetStatus((ushort)0xC3A,15f,source:_boss);
                if(_heelTarget>=2) ReportPracticeMistake(new[]{_heelTarget},"天踵应由坦克承受。");
                int leader=CurrentTank();
                int replacement=HeelNextTank(_heelTarget,leader,target.JudgementInvulnerable);
                if(replacement!=PlayerSlot-1 && leader!=replacement)
                    EntityManager.UsePartyEnmityAction(Party[replacement],provoke:true,target:_boss);
                Move(s=>s==replacement ? OpeningPoint(0,false) : s<2 ?
                    P2StrengthPlan.Center+new Vector2(5,0) : OpeningPoint(s,false),57,61.4);
            },"天踵结算与换坦");
            AddMight(timeline,57.50,true);
            timeline.Repeat(44.1,.15,136,_=>CheckEdge(),"天踵段场边");
            timeline.At(63.28,()=>_boss.ExecuteActionEffectAt(0x63C4u,V(P2StrengthPlan.Center),(float)Math.PI),"天踵后跳回场中");
            timeline.At(64.38,()=>_boss.ExecuteActionEffect(0x63EDu,_boss),"圣杖前圆桌骑士");
            timeline.At(64.95,()=>{
                Party[_heelTarget].RemoveStatus((ushort)0xC3A,_boss);
                if(!IsStage) Session.TrySetResult(SimSessionResult.Cleared);
                GameChat.SendEcho(PracticeCompletion("［雷枪］开场、雷枪、天踵与两组三连全部通过。"));
                FinishTimeline();
            },"完成苍穹雷枪");
        }
    }
}
