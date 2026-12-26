using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.UltimateRoutes
{
    internal sealed partial class UltimateLogic
    {
        private double _chapterOrigin;

        // Keep mutable samples out of the route definitions. Retry, stop and
        // stage changes must never reuse another pull's positions.
        private sealed class Sample
        {
            internal readonly Beat Beat;
            internal readonly Vector2[] Trails;
            internal Vector2 Previous, Midpoint;
            internal Sample(Beat beat)
            {
                Beat=beat;
                Trails=new Vector2[beat.Trails.Count];
            }
        }

        private void Begin(int index,SimScheduleScope scope,SimActor[] actors,RouteEffects effects)
        {
            var stage=_stages[index];
            var travel=new RouteTravel(stage,_course.Center);
            for(int i=0;i<8;i++)
            {
                if(i!=Self)Party[i].StopMoving();
                Party[i].Pos=travel.Opening[i];
            }
            ReportPracticeEntries("离开场地",Array.Empty<int>());
            var timeline=Compile(stage,travel,actors,effects,Self,EntityManager.BlindPractice ? 0 : _options.Guidance,()=>RequestFinish(index,scope));
            _chapterOrigin=Scheduler.ElapsedSeconds;
            Scheduler.PlayAt(timeline,_chapterOrigin,_chapterOrigin,scope);
        }

        // Build all timed nodes before play. Offsets are relative to this chapter,
        // including when the user starts midway through a phase.
        internal SimTimeline Compile(Stage stage,RouteTravel travel,SimActor[] actors,RouteEffects effects,int self,
            int guidance,Action complete)
        {
            var tl=new SimTimeline();
            var groups=stage.Beats.GroupBy(b=>b.At).OrderBy(g=>g.Key);
            double leadIn=Math.Max(1,stage.Beats.Max(b=>Math.Max(b.Cast,b.Lead)-b.At));
            double previous=0;
            var visible=stage.Actors.Select(p=>p.Visible).ToArray();
            foreach(var pose in stage.Moves.OrderBy(p=>p.Time))
            {
                bool wasVisible=visible[pose.Index];
                visible[pose.Index]=pose.Visible;
                var helper=stage.Actors[pose.Index].Helper;
                if(helper && !pose.Visible)continue; // invisible helpers still need draw enabled for later waves
                tl.At(leadIn+pose.Time,()=>Place(actors[pose.Index],pose,wasVisible || helper),"调整出场位置");
            }
            foreach(var group in groups)
            {
                double hit=leadIn+group.Key;
                var samples=group.Select(b=>new Sample(b)).ToArray();
                foreach(var sample in samples)
                {
                    var beat=sample.Beat;
                    double cue=Math.Max(0,hit-beat.Lead);
                    if(beat.Lead>0 || beat.Spots!=null || beat.Prompts.Count!=0 || beat.Icons.Count!=0 ||
                        !string.IsNullOrEmpty(beat.Hint) || !string.IsNullOrEmpty(beat.BlindCue))
                        tl.At(cue,()=>Announce(beat,self,guidance),beat.Name+" 提示");
                    if(beat.Links.Count>0)
                    {
                        tl.At(cue,()=>ShowLinks(beat,actors),beat.Name+" 连线");
                        tl.At(hit,()=>EndLinks(beat),beat.Name+" 收线");
                    }
                    for(int k=0;k<beat.Trails.Count;k++)
                    {
                        int j=k;
                        var t=beat.Trails[j];
                        tl.At(Math.Max(0,hit-t.Delay),
                            ()=>sample.Trails[j]=Party[t.Slot].JudgementPosition,
                            beat.Name+" 记忆落点");
                    }
                    if(beat.Action!=0 && beat.Cast>0)
                        tl.At(Math.Max(0,hit-beat.Cast),()=>{
                            var source=actors[beat.Source];
                            if(effects.Has(beat))
                                effects.ForEach(beat,sample.Trails,source.Heading,(helper,pos,angle)=>{
                                    if(effects.Offscreen(beat))Cast(helper,beat);
                                    else helper.Cast(beat.Action,omenPosition:new Vector3(pos,0),omenHeading:angle,
                                        castTime:(float)beat.Cast,executeOnFinish:false);
                                });
                            else Cast(source,beat);
                        },beat.Name+" 读条");
                    if(beat.Moving.HasValue)
                    {
                        tl.At(Math.Max(0,hit-.35),()=>sample.Previous=Party[self].JudgementPosition,beat.Name+" 记录动静");
                        tl.At(Math.Max(0,hit-.17),()=>sample.Midpoint=Party[self].JudgementPosition,beat.Name+" 复核动静");
                    }
                    foreach(var face in beat.Facing.Where(pair=>pair.Key!=self))
                    {
                        tl.At(Math.Max(0,hit-.06),()=>{
                            var member=Party[face.Key];
                            Vector2 dir=face.Value.Aim-member.Pos;
                            member.FaceNetwork(Layout.Heading(face.Value.Away?-dir:dir));
                        },"调整面向");
                    }
                }

                var step=group.FirstOrDefault(b=>b.Spots!=null);
                if(step!=null)
                {
                    // Never replace an unresolved target with a later mechanic's
                    // marker. Show the destination by the time the bots depart.
                    if(guidance==2)
                    {
                        double depart=travel.Legs.FirstOrDefault(l=>!l.Push && l.Slot==self && l.Deadline==step.At)?.Start
                            ?? step.At;
                        double show=Math.Max(previous,Math.Min(hit-step.Lead,leadIn+depart-.35));
                        tl.At(Math.Min(show,hit),()=>GameMarkers.PlaceWaymarks(_course.Marks(step.Spots[self])),"标出下一站");
                    }
                    previous=hit+.02;
                }
                tl.At(hit,()=>Resolve(samples,actors,effects,self),group.First().Name);
            }
            // 走动示范、途中有命中判定或记忆落点的路段必须保留原始轨迹。
            var checks=stage.Beats.Where(b=>b.Scored || b.PushOrigin.HasValue).Select(b=>b.At)
                .Concat(stage.Beats.Where(b=>b.Moving.HasValue).Select(b=>b.At-.35))
                .Concat(stage.Beats.Where(b=>b.Facing.Count>0).Select(b=>b.At-.06))
                .Concat(stage.Beats.SelectMany(b=>b.Trails.Select(t=>b.At-t.Delay))).ToArray();
            foreach(var leg in travel.Legs.Where(l=>!l.Push && l.Slot!=self))
            {
                bool fixedTiming=leg.Speed<60 || leg.End-leg.Start<=.5 || checks.Any(t=>t>leg.Start && t<leg.Deadline);
                tl.At(leadIn+leg.Start,()=>{
                    var member=Party[leg.Slot];
                    if(fixedTiming || EntityManager.PlayerBehavior.MovementMode==AiMovementMode.Teaching)
                    {
                        member.MoveNetworkTo(leg.To,leg.Speed);
                        return;
                    }
                    // 原计划通常只余 0.24 秒。仅在安全路段用短冲刺多留至多半秒给起跑反应。
                    double duration=leg.End-leg.Start;
                    byte speed=(byte)Math.Min(78,Math.Ceiling(leg.Speed*duration/(duration-.5)));
                    member.MoveNetworkForMechanic(leg.To,speed,_chapterOrigin+leadIn+leg.Deadline);
                },"队友移动");
            }
            tl.Repeat(leadIn,.15,(int)(stage.Duration/.15)+1,_=>CheckEdge(),"场地边界");
            tl.At(leadIn+stage.Duration+.65,complete,"完成 "+stage.Title);
            return tl;
        }

        private static void Place(SimActor actor,Stage.ActorPose pose,bool wasVisible)
        {
            if(!pose.Visible)
            {
                if(!wasVisible)return;
                actor.SetTargetable(false);
                actor.Entity.DisableDraw();
                return;
            }
            actor.Pos=pose.Pos;
            actor.Heading=pose.Heading;
            actor.ActorSetPos(new Vector3(pose.Pos,0),pose.Heading);
            if(wasVisible)return;
            actor.EnableDraw();
            actor.SetReadyToDraw();
            actor.SetTargetable(true);
        }

        private void Announce(Beat beat,int self,int guidance)
        {
            foreach(var icon in beat.Icons)
            {
                var actor=Party[icon.Key];
                actor.ActorControl(ActorControlCategory.TargetIcon,icon.Value,actor.Id);
            }
            string text=beat.Name;
            if(beat.Target>=0 && (!EntityManager.BlindPractice || beat.Target==self))
                text+=" → "+Layout.Role(beat.Target);
            if(EntityManager.BlindPractice && !string.IsNullOrEmpty(beat.BlindCue))text+="　"+beat.BlindCue;
            var prompts=EntityManager.BlindPractice ? beat.BlindPrompts : beat.Prompts;
            if(prompts.TryGetValue(self,out var personal))text+="　"+personal;
            if(guidance>0)
            {
                if(!string.IsNullOrEmpty(beat.Hint))text+="　"+beat.Hint;
                if(beat.Spots!=null)text+="　"+Layout.Bearing(beat.Spots[self]-_course.Center);
            }
            Say(text);
        }

        private void Cast(SimActor source,Beat beat)
        {
            var target=beat.Target>=0 ? Party[beat.Target] : null;
            var heading=target==null ? source.Heading : Layout.Heading(target.Pos-source.Pos);
            source.Cast(beat.Action,target:target,omenHeading:beat.Direction??heading,castTime:(float)beat.Cast,
                omenPosition:beat.Impact.HasValue ? new Vector3(beat.Impact.Value,0) : (Vector3?)null,
                executeOnFinish:false);
        }

        private void CheckEdge()
        {
            ReportPracticeEntries("离开场地",Enumerable.Range(0,8).Where(i=>
                Vector2.Distance(Party[i].JudgementPosition,_course.Center)>_course.Radius));
        }

        private readonly Dictionary<SimActor,Beat> _links=new Dictionary<SimActor,Beat>();
        private void ShowLinks(Beat beat,SimActor[] actors)
        {
            SimActor At(int i) => i<0 ? actors[-1-i] : Party[i];
            foreach(var link in beat.Links)
            {
                var source=At(link.From);
                if(_links.ContainsKey(source))source.CancelTether();
                source.TetherTo(At(link.To),link.Id);
                _links[source]=beat;
            }
        }

        private void EndLinks(Beat beat)
        {
            foreach(var entry in _links.Where(x=>beat==null || x.Value==beat).ToArray())
            {
                if(Session.IsCurrentWorld && entry.Key.IsActive)entry.Key.CancelTether();
                _links.Remove(entry.Key);
            }
        }
        private void ClearLinks() => EndLinks(null);

        private void Resolve(Sample[] samples,SimActor[] actors,RouteEffects effects,int self)
        {
            var positions=Layout.Slots(i=>Party[i].JudgementPosition);
            foreach(var sample in samples)
            {
                var beat=sample.Beat;
                var source=actors[beat.Source];
                if(beat.Action!=0 && !beat.SkipEffect)
                {
                    if(effects.Has(beat))
                        effects.ForEach(beat,sample.Trails,source.Heading,(helper,pos,angle)=>{
                            if(effects.Offscreen(beat))
                                helper.ExecuteActionEffect(beat.Action,beat.Target<0?helper:Party[beat.Target],angle,null,null,0,false);
                            else helper.ExecuteActionEffectAt(beat.Action,new Vector3(pos,0),angle,damageHits:false);
                        });
                    else if(beat.Impact.HasValue)
                        source.ExecuteActionEffectAt(beat.Action,new Vector3(beat.Impact.Value,0),beat.Direction??source.Heading,damageHits:false);
                    else
                    {
                        var target=beat.Target<0 ? source : Party[beat.Target];
                        float heading=source==target ? source.Heading : Layout.Heading(target.Pos-source.Pos);
                        source.ExecuteActionEffect(beat.Action,target,beat.Direction??heading,null,null,0,false);
                    }
                }
                if(!beat.Scored)continue;
                var misses=new List<int>();
                string reason=null;
                for(int i=0;i<8;i++)
                {
                    bool? moved=i==self && beat.Moving.HasValue
                        ? Vector2.Distance(sample.Midpoint,sample.Previous)+Vector2.Distance(positions[i],sample.Midpoint)>.08f
                        : (bool?)null;
                    var error=beat.Failure(positions,i,sample.Trails,Party[i].JudgementHeading,moved);
                    if(error==null)continue;
                    misses.Add(i);
                    if(reason==null || i==self)reason=error;
                }
                if(misses.Count>0)ReportPracticeMistake(misses,beat.Name+"　"+
                    string.Join("、",misses.Select(Layout.Role))+"　"+reason);
            }
            foreach(var sample in samples)
            {
                var beat=sample.Beat;
                if(beat.PushOrigin.HasValue)
                    SimKnockback.Resolve(Scheduler,Party,KnockbackEffect.Radial(beat.PushOrigin.Value,beat.Push,.5f),
                        ignoreImmunity:beat.IgnoreImmunity);
            }
        }
    }
}
