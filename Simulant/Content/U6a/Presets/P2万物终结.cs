using Simulant.Core;
using Simulant.Game;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // AsuMech P2Thordan 的第二轮八塔在 149.91 秒。锚定已有实战末塔，保留后续事件间隔。
    internal static class P2BroadSwingPlan
    {
        internal static readonly Vector2 Boss = new Vector2(100,91);
        internal static readonly double[] Hits = {3.83,4.77,5.79};
        internal static float Heading(float facing,bool rightFirst,int cut)
        {
            if(cut==2) return facing+(float)Math.PI;
            bool right=rightFirst==(cut==0);
            return facing+(right ? -1 : 1)*(float)Math.PI/3;
        }
        internal static Vector2 Spot(float heading,int slot)
            => Boss+new Vector2((float)Math.Sin(heading),(float)Math.Cos(heading))*(3.25f+slot*.05f);
        internal static bool InSwing(Vector2 position,float facing,bool rightFirst,int cut)
            => ActionArea.Cone(40,120).Contains(position,Boss,Heading(facing,rightFirst,cut));
    }

    internal sealed partial class P2圣杖全程逻辑
    {
        private static readonly (uint Base,uint Name,int Bearing)[] EndLineup =
        {
            (12633,3636,27),(12602,3639,54),(12634,3637,81),(12637,3641,108),
            (12639,3644,135),(12635,3638,162),(12632,3635,198),(12636,3640,225),
            (12638,3643,252),(12601,3634,279),(12603,3642,306),(12592,3633,333)
        };
        private readonly List<SimActor> _circleKnights=new List<SimActor>();
        private bool _circleEnded;

        protected override void AppendMeteorEnd(SimTimeline timeline)
        {
            if(!UseMoogleGuide)
            {
                base.AppendMeteorEnd(timeline);
                return;
            }
            const double tower=P2MeteorPlan.SecondHit;
            EntityManager.SupportRun?.Append(timeline,41,55,_boss,this);
            timeline.At(tower+.25,()=>{
                SetMeteorActorsVisible(false);
                MoveAtEnd(slot=>P2SanctityPlan.At(0,13.2f)+new Vector2((slot-3.5f)*.14f,0),7.1,23);
                GuideEcho("［莫古力·万物终结］末塔结束，去 A 点集合，随后观察骑神面向。");
            },"末塔后集合 A 点");
            timeline.At(tower+4.46,()=>{
                _boss.ActorSetPos(V(P2SanctityPlan.At(0,19)),0);
                _boss.SetTargetable(true);
                EntityManager.SetPartyEnmity(_boss,100,85,4,4,6,6,6,6);
                _boss.ExecuteActionEffect(0x63BCu,_boss);
            },"万物终结骑神归位");
            timeline.At(tower+5.30,ClearComets,"清理十四颗陨石");
            timeline.At(tower+9.50,SpawnEndLineup,"万物终结十二骑士");
            timeline.At(tower+9.64,()=>_boss.ExecuteActionEffect(0x63BDu,_boss),"万物终结起手");
            timeline.At(tower+18.07,()=>_boss.ExecuteActionEffect(0x63BEu,_boss,0,Party,8,0,false),"万物终结伤害");
            timeline.At(tower+19.27,()=>{
                _circleEnded=true;
                foreach(var knight in _circleKnights)
                    if(knight.IsActive) EntityManager.Delete(knight);
                _circleKnights.Clear();
            },"十二骑士退场");
            timeline.At(tower+23.70,()=>{
                _boss.ActorSetPos(V(P2BroadSwingPlan.Boss),0);
                _boss.ExecuteActionEffect(0x63BFu,_boss);
                GuideEcho("［奋力一挥］骑神每轮随机转向一人。先站背后，第一刀落下后走进刚砍过的区域。");
            },"奋力一挥前移");
            AddBroadSwing(timeline,1,tower+27.33);
            AddBroadSwing(timeline,2,tower+35.73);
            timeline.Repeat(tower+.2,.15,332,_=>ReportPracticeEntries("万物终结场边",
                Enumerable.Range(0,8).Where(slot=>Vector2.DistanceSquared(Party[slot].JudgementPosition,P2SanctityPlan.C)>=441)),
                "末塔后场边");
            timeline.At(tower+44.16,()=>_boss.Cast(0x63C3u,target:_boss,castTime:6,executeOnFinish:false),"以太爆发狂暴读条");
            timeline.At(tower+50.06+(EntityManager.SupportRun?.Link==null?0:1.4),()=>{
                _boss.StopCasting();
                _boss.SetTargetable(false);
                EntityManager.SetCombatTarget(null);
                if(!IsStage) Session.TrySetResult(SimSessionResult.Cleared);
                GameChat.SendEcho(PracticeCompletion("［圣杖］双剑、双塔、万物终结和两轮奋力一挥全部通过。"));
                FinishTimeline();
            },"完成莫古力圣杖与骑神收尾");
        }

        private void SpawnEndLineup()
        {
            foreach(var member in EndLineup)
            {
                var pos=P2SanctityPlan.At(member.Bearing,19);
                Spawn(member.Base,member.Name,pos,actor=>{
                    if(_circleEnded) { EntityManager.Delete(actor); return; }
                    _circleKnights.Add(actor);
                    actor.FaceNetwork(P2SanctityPlan.Face(pos,P2SanctityPlan.C));
                    actor.ActorControl(ActorControlCategory.PlayActionTimeline,0x11D2);
                },()=>{});
            }
        }
        private void MoveAtEnd(Func<int,Vector2> destination,double arrive,double hold)
        {
            double now=Scheduler.ElapsedSeconds;
            for(int slot=0;slot<8;slot++)
                if(slot!=PlayerSlot-1)
                    Party[slot].MoveForMechanic(SimPosition.Ellipse(destination(slot),.04f),now+arrive,now+hold,urgent:true);
        }

        private void AddBroadSwing(SimTimeline timeline,int round,double start)
        {
            string label="第"+round+"轮奋力一挥";
            bool rightFirst=false;
            float facing=0;
            uint cast=0;
            timeline.At(start,()=>{
                var target=Party[Random.Next(8)].JudgementPosition;
                facing=P2SanctityPlan.Face(P2BroadSwingPlan.Boss,target);
                rightFirst=Random.Next(2)==0;
                cast=rightFirst?0x63C0u:0x63C1u;
                _boss.FaceNetwork(facing);
                _boss.Cast(cast,target:_boss,omenHeading:facing,castTime:3f,executeOnFinish:false);
                BlindCue("［"+label+"］"+(rightFirst?"右起手":"左起手"));
                MoveAtEnd(slot=>P2BroadSwingPlan.Spot(facing+(float)Math.PI,slot),3.3,4.3);
                if(Guidance!=0) GuideEcho("［"+label+"］"+(rightFirst?"右、左、后。":"左、右、后。"));
            },label+"锁定面向");
            timeline.At(start+3,()=>_boss.ExecuteActionEffect(cast,_boss,facing),label+"读条结束");
            for(int i=0;i<3;i++)
            {
                int cut=i;
                timeline.At(start+P2BroadSwingPlan.Hits[cut],()=>{
                    float heading=P2BroadSwingPlan.Heading(facing,rightFirst,cut);
                    var caster=MeteorHelper(cut);
                    caster.ActorSetPos(V(P2BroadSwingPlan.Boss),heading);
                    var hit=Enumerable.Range(0,8).Where(slot=>P2BroadSwingPlan.InSwing(
                        Party[slot].JudgementPosition,facing,rightFirst,cut)).ToArray();
                    caster.ExecuteActionEffect(0x63C2u,caster,heading,hit.Select(s=>Party[s]),8,0,false);
                    if(hit.Length>0)
                    {
                        ReportPracticeMistake(hit,label+"第"+(cut+1)+"刀命中。");
                        foreach(int slot in hit) Party[slot].SetStatus((ushort)0xC5E,180,source:_boss);
                        SimKnockback.Resolve(Scheduler,hit.Select(slot=>Party[slot]),KnockbackEffect.RadialFromRow(P2BroadSwingPlan.Boss,3));
                    }
                    if(cut==0) MoveAtEnd(slot=>P2BroadSwingPlan.Spot(heading,slot),1.62,3);
                },label+"第"+(cut+1)+"刀");
            }
        }
    }
}
