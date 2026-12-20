using Simulant.Core;
using Simulant.Game.Data;
using Simulant.Simulation;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Runtime.PlayerActions;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Entry = Simulant.Content.U6a.Presets.P2Sheet.Entry;

namespace Simulant.Content.U6a.Presets
{
    // Each segment starts from its own scene-ready callback. Indices are worksheet rows.
    internal sealed partial class P2SupportRun
    {
        internal static readonly double[] Times={
            0,6.08,14.25,17.36,19.04,20.70,
            4,16.87,23.282,24,32.726,33.174,32.816,33.129,36.16,36.605,37.049,36.471,37.537,37.98,38.42,44.225,48.36,54.4,57.5,59.16,60.82,
            4,17.769,17.591,19.377,21.161,22.942,
            9.312,13.54,14.964,16.389,17.813,19.241,20.668,22.095,23.521,23.923,26.863,44.933,57.193,65.593,76.85};
        volatile P2Sheet plan;
        internal DsrSupportCourse Course;
        internal int Phase => plan.Phase;
        internal bool PhaseComplete {get;private set;}
        bool started;
        int totalOk,totalFailed;

        // Called on the encounter scheduler after all peers release the chapter.
        // Intra-phase changes (eyes -> rewind, etc.) never touch recasts.
        internal bool EnterPhase(int phase)
        {
            if(Course==null || (started ? !PhaseComplete || phase!=Phase+1 : phase!=Course.Start) ||
                phase>7 || unsettled!=0)throw new InvalidOperationException("全程减奶转场顺序异常。");
            bool reset=started && Course.ResetCooldowns;
            lock(gate){
                if(reset)history.Clear();
                else foreach(var cast in history){
                    // Debuffs on a retired enemy and retired ground effects cannot
                    // protect the next phase. Keep them for the AI recast check.
                    if(Enemy(cast.Id)||Field(cast.Id)||Duration(cast.Id)==0)cast.Expired=true;
                }
                plan=Course.Plans[phase];
                ok=failed=0;
                announced=PhaseComplete=false;
                activeLogic=null;
                currentBoss=alternate=null;
                origins.Clear();
                // Keep pre-casts during the countdown on the new phase clock.
                if(Link!=null)BeginSegment(Countdown,null);
                started=true;
            }
            return reset;
        }

        string FinishScore()
        {
            if(PhaseComplete)throw new InvalidOperationException("本阶段已汇总。");
            PhaseComplete=true;
            totalOk+=ok; totalFailed+=failed;
            string source=Judge?"":"房主";
            return $"［{source}P{Phase} 减奶汇总］通过 {ok}，失误 {failed}。";
        }

        internal string CourseSummary()
        {
            string span=Course.Start==7?"P7":$"P{Course.Start}～P7";
            return $"［全程减奶 {span}］共 {totalOk+totalFailed} 项判定，通过 {totalOk}，失误 {totalFailed}。";
        }
        readonly int self;
        readonly SimEntityManager manager;
        readonly SimScheduler scheduler;
        List<SimActor> Party=>manager.Party;
        readonly List<Cast> history=new List<Cast>();
        volatile SimActor currentBoss,alternate;
        readonly object gate=new object();
        int ok,failed;
        sealed class Cast
        {
            internal int Slot;
            internal uint Id;
            internal double Time;
            internal Vector2? Ground;
            internal int[] Hits;
            internal bool Used, AlternateTarget, Expired;
        }
        internal P2SupportRun(P2Sheet sheet,int player,SimEntityManager entities,SimScheduler clock)
        {
            plan=sheet;self=player;manager=entities;scheduler=clock;
        }
        static uint Canonical(uint id)
        {
            switch(id){
                case 36920:return 17; case 36927:return 3636; case 36923:return 44; case 36935:return 16148;
                case 37010:return 133; case 37034:return 24292; case 16558:return 16557;
                default:return id;
            }
        }
        internal void Record(PlayerActionResult result)
        {
            var phasePlan=plan;
            if(Link!=null&&segment==0)return;
            if(!P2Sheet.Ids.ContainsValue(Canonical(result.ActionId))||Party.Count!=8||!Party[self].IsActive||result.Source.Identity!=Party[self].Entity.Identity)return;
            var boss=currentBoss;
            var other=alternate;
            bool Hit(SimActor b)=>b!=null&&b.IsActive&&result.Targets.Any(t=>t.Identity==b.Entity.Identity);
            bool onOther=Enemy(result.ActionId)&&!Hit(boss);
            if(onOther&&!Hit(other))return;
            var p=result.Request.GroundPosition;
            var cast=new Cast{Slot=self,Id=Canonical(result.ActionId),Time=scheduler.ElapsedSeconds,
                AlternateTarget=onOther,
                Ground=Field(result.ActionId)&&p.HasValue?(Vector2?)new Vector2(p.Value.X,p.Value.Y):null,
                Hits=Enumerable.Range(0,8).Where(i=>result.Targets.Any(t=>t.Identity==Party[i].Entity.Identity)).ToArray()};
            if(cast.Id==7385)cast.Hits=Around(result.Source.Pos,cast.Id,result.Request.Facing);
            if(cast.Id==16537||cast.Id==16538||cast.Id==16543||cast.Id==16546){
                var pet=PluginHost.Instance.PlayerActions.Entities.GetPlayerPet(result.Source).Actor;
                if(pet!=null)cast.Hits=Around(pet.Pos,cast.Id,pet.Heading);
            }
            lock(gate){
                if(phasePlan!=plan)return;
                history.Add(cast);
                Announce(cast);
            }
        }
        static bool Enemy(uint id)=>id==7535||id==7549||id==7560;
        static bool Single(uint id)=>new uint[]{3594,3614,3610,3595,16556,25873,24284,24302,24291,24296,24299,24303,24305,120,135,137,140,16531,3570,7432,190,185,189,7434,7438}.Contains(id);
        static bool Personal(uint id)=>new uint[]{17,7531,25746,30,3636,3634,25754,7393,3638,44,25751,40,43,16148,16140,25758,16152,16559,3587}.Contains(id);
        static bool Field(uint id)=>id==188||id==3569||id==7439||id==25862;
        static double Duration(uint id)
        {
            switch(id){
                case 7535:case 7549:case 7560:return 10;
                case 16471:case 16160:case 7405:case 16889:case 16012:
                case 16538:case 25857:case 24298:case 17:case 3636:case 44:case 16148:return 15;
                case 188:return 15;
                case 16536:case 25868:case 7531:case 24310:case 3569:return 20;
                case 25746:case 25751:case 25758:return 8;
                case 7393:return 7;
                case 3540:case 7388:case 186:case 24292:case 24291:case 185:return 30;
                default:return Personal(id)||id==7385||id==3613?10:0;
            }
        }
        static float Radius(uint id)
        {
            switch(id){
                case 188:case 3569:return 15;
                case 16537:case 16538:case 16543:case 16546:return 30;
                case 7439:case 25862:return 20;
                case 7385:return 8;
                case 3613:return 8;
                default:var range=GameDataService.Instance.GetSheet<Lumina.Excel.Sheets.Action>().GetRow(id).EffectRange;
                    return range>0?range:15;
            }
        }
        internal static bool Inside(Vector2 point,Vector2 center,float radius,float facing,bool rear)
        {
            var d=point-center;
            return d.LengthSquared()<=radius*radius && (!rear||Vector2.Dot(d,new Vector2((float)Math.Sin(facing),(float)Math.Cos(facing)))<=-.5f*d.Length());
        }
        int[] Around(Vector2 origin,uint id,float facing)
        {
            float radius=Radius(id);
            return Enumerable.Range(0,8).Where(i=>Inside(Party[i].Pos,origin,radius,facing,id==7385)).ToArray();
        }
        int Tank(SimActor boss)
        {
            if(boss==null||!boss.IsActive)return 0;
            int i=Party.IndexOf(manager.GetPartyEnmityOrder(boss).FirstOrDefault());
            return i<0?0:i;
        }
        double RemainingCooldown(int slot,uint id,double now,double recast)
        {
            lock(gate){
                var last=history.LastOrDefault(c=>c.Slot==slot&&c.Id==id);
                return last==null?0:Math.Max(0,Math.Max(Duration(id),recast)-(now-last.Time));
            }
        }
        void Auto(Entry e,SimActor boss)
        {
            var actor=Party[e.Slot];
            if(!actor.IsActive||actor.Entity.HP==0)return;
            uint id=e.Id;
            double now=scheduler.ElapsedSeconds;
            var data=GameDataService.Instance.GetSheet<Lumina.Excel.Sheets.Action>().GetRow(id);
            double remaining=RemainingCooldown(e.Slot,id,now,data.Recast100ms*.1);
            if(remaining>.05){
                if(Course!=null && remaining>Duration(id))
                    GameChat.SendEcho($"［AI 冷却］{DsrSupportPreset.Roles[e.Slot]} {e.Name} 还需 {remaining:F1} 秒，未能按表施放。");
                return;
            }
            int target=Single(id)?Tank(boss):e.Slot;
            var origin=actor.Pos;
            var cast=new Cast{Slot=e.Slot,Time=now,Id=id};
            if(Enemy(id)){
                boss=new[]{boss,alternate}.Where(b=>b!=null&&b.IsActive&&b.Entity.IsTargetable)
                    .OrderBy(b=>Vector2.Distance(origin,b.Pos)-b.Entity.HitboxRadius).FirstOrDefault();
                if(boss==null||Vector2.Distance(origin,boss.Pos)>boss.Entity.HitboxRadius+(id==7535?5:id==7549?10:25))return;
                cast.AlternateTarget=boss==alternate;
                cast.Hits=Enumerable.Range(0,8).ToArray();
            }else if(Single(id)||Personal(id)){
                if(Vector2.Distance(origin,Party[target].Pos)>30)return;
                cast.Hits=new[]{target};
            }else{
                if(Field(id)){
                    origin=Party.Aggregate(Vector2.Zero,(sum,p)=>sum+p.Pos)/8;
                    if(Vector2.Distance(origin,actor.Pos)>30)origin=actor.Pos;
                    cast.Ground=origin;
                }
                cast.Hits=Around(origin,id,actor.Heading);
            }
            var hits=cast.Hits.Select(i=>Party[i]).ToArray();
            if(Field(id))actor.ExecuteActionEffectAt(id,new Vector3(origin,actor.Pos3D.Z),actor.Heading,0,hits,8,false);
            else actor.ExecuteActionEffect(id,Enemy(id)?boss:Party[target],null,Enemy(id)?new[]{boss}:hits,8,0,false);
            lock(gate)history.Add(cast);
            Announce(cast);
        }
        void Check(Entry e,SimActor boss,SimLogicBase logic,double grace,double now,Vector2[] points,int tank)
        {
            Cast cast;
            var duration=Duration(e.Id);
            lock(gate){
                cast=history.LastOrDefault(c=>c.Slot==e.Slot&&c.Id==e.Id&&!c.Expired&&!c.Used&&c.Time<=now&&now-c.Time< (duration>0?duration:3+grace)+.05);
                if(cast!=null&&duration==0)cast.Used=true;
            }
            string label=e.Event+" · "+P2减伤奶轴.Roles[e.Slot]+" "+e.Name;
            int[] hits=cast?.Hits??Array.Empty<int>();
            if(cast!=null&&Field(e.Id)&&cast.Ground.HasValue)hits=points==null?Around(cast.Ground.Value,e.Id,0):Enumerable.Range(0,8).Where(i=>Inside(points[i],cast.Ground.Value,Radius(e.Id),0,false)).ToArray();
            if(cast!=null&&Enemy(e.Id))hits=Enumerable.Range(0,8).ToArray();
            int required=Personal(e.Id)?e.Slot:Single(e.Id)?tank:-1;
            if(cast!=null&&(required>=0?hits.Contains(required):hits.Length>=plan.Minimum)){
                PublishResult(plan.Items.IndexOf(e),true,Array.Empty<int>(),hits.Length);
                ok++;
                GameChat.SendEcho("［减奶 ✓］"+label+(required<0?" 覆盖 "+hits.Length+"/8":""));
                return;
            }
            failed++;
            PublishResult(plan.Items.IndexOf(e),false,new[]{e.Slot},hits.Length);
            string reason=cast==null?"未生效或已过期":required>=0?"目标应为 "+P2减伤奶轴.Roles[required]:
                "仅覆盖 "+hits.Length+"/8，未覆盖 "+string.Join("、",Enumerable.Range(0,8).Except(hits).Select(i=>P2减伤奶轴.Roles[i]));
            logic.ReportPracticeMistake(new[]{e.Slot},label+" "+reason);
        }
        internal static double Rate(uint id,bool magic)
        {
            switch(id){
                case 7549:return magic?.05:.1;
                case 7560:return magic?.1:.05;
                case 16471:case 16160:case 25857:return magic?.1:0;
                case 16538:return magic?.05:0;
                case 7385:return .15;
                case 7535:case 16536:case 188:case 25868:case 3613:case 24310:case 24298:
                case 7405:case 16889:case 16012:return .1;
                default:return 0;
            }
        }
        static uint Family(uint id)=>id==16889||id==16012?7405u:id;
        internal static double Total(IEnumerable<uint> ids,bool magic)
            =>1-ids.GroupBy(Family).Aggregate(1d,(left,g)=>left*(1-g.Max(id=>Rate(id,magic))));
        string FloorLabel(int row)
            => $"{DsrSupportClock.RowLabel(plan.Phase,row)} {plan.Damage[row]}团减 ≥ {plan.Floors[row]:P1}";
        void CheckFloor(int row,SimLogicBase logic,double now,Vector2[] points)
        {
            bool magic=plan.Damage[row]=="魔法";
            Cast[] active;
            lock(gate)active=history.Where(c=>!c.Expired&&Rate(c.Id,magic)>0&&c.Time<=now&&now-c.Time<Duration(c.Id)).ToArray();
            var totals=Enumerable.Range(0,8).Select(i=>Total(active.Where(c=>Enemy(c.Id)||
                (c.Id==188&&c.Ground.HasValue?Inside(points==null?Party[i].Pos:points[i],c.Ground.Value,15,0,false):c.Hits.Contains(i))).Select(c=>c.Id),magic)).ToArray();
            var missed=Enumerable.Range(0,8).Where(i=>totals[i]+1e-8<plan.Floors[row]).ToArray();
            string label=$"{FloorLabel(row)}，达标 {8-missed.Length}/8";
            PublishResult(-row,8-missed.Length>=plan.Minimum,missed,8-missed.Length);
            if(8-missed.Length>=plan.Minimum){ok++;GameChat.SendEcho("［减奶 ✓］"+label);}
            else{
                failed++;
                logic.ReportPracticeMistake(missed,label+" "+string.Join("、",missed.Select(i=>P2减伤奶轴.Roles[i]+totals[i].ToString("P1"))));
            }
        }
        bool announced;
        internal void Append(SimTimeline tl,int first,int last,SimActor boss,SimLogicBase logic,double end=0,SimActor other=null,double shift=0)
        {
            if(Link!=null){
                if(!DsrSupportClock.IsSegment(plan.Phase,first))
                    throw new InvalidOperationException("减奶计划与当前场景不符。");
                double start=plan.Phase==7&&first==11&&shift>6?shift-5:0;
                tl.At(start,()=>BeginSegment(first,logic),"联机减奶开始");
            }
            currentBoss=boss;
            alternate=other;
            if(!announced)tl.At(.01,()=>GameChat.SendEcho("［P"+plan.Phase+" 减奶］"+(plan.Sample?"内置示例":"已导入")+" "+plan.Items.Count+" 项，本人 "+plan.Items.Count(e=>e.Slot==self)+" 项。"),"减奶计划");
            announced=true;
            if(plan.Phase==2)end=last==55?(Link==null?76.91:77.32):0;
            foreach(var e in plan.Items.Where(x=>x.Row>=first&&x.Row<=last)){
                double time=shift+DsrSupportClock.At(plan.Phase,e.Row);
                double grace=Duration(e.Id)==0?(end>0?Math.Max(0,Math.Min(2,end-time-(Link==null?.03:.36))):2):0;
                if(e.Slot==self)tl.At(Math.Max(0,time-5),()=>GameChat.SendEcho("［减奶准备］"+e.Event+" · "+e.Name),"本人减奶提示");
                else if(Judge&&!Human(e.Slot))tl.At(Math.Max(.01,time-(Duration(e.Id)>0?1:.1)),()=>Auto(e,boss),"队友 "+e.Name);
                if(!Judge)continue;
                if(plan.Floors.ContainsKey(e.Row)&&Rate(e.Id,true)>0)continue;
                tl.At(Math.Max(.03,time+grace),()=>{int tank=Single(e.Id)?Tank(boss):0;Settle((now,pos)=>Check(e,boss,logic,grace,now,pos,tank));},"检查 "+e.Name);
            }
            if(!Judge)return;
            foreach(int row in plan.Floors.Keys.Where(r=>r>=first&&r<=last))
                tl.At(Math.Max(.03,shift+DsrSupportClock.At(plan.Phase,row)),()=>Settle((now,pos)=>CheckFloor(row,logic,now,pos)),"最低团减");
            if(end>0)tl.At(end,Summarize,"减奶结果");
        }
    }
}
