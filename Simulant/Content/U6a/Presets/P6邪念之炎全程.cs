using Simulant.Core;
using Simulant.Core.Entity;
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
    [PhaseSelectionOrder(6.3)]
    internal sealed class P6邪念之炎全程 : DsrPracticePreset
    {
        public override PhaseData Phase=>U6a.P6;
        public override string Name=>"P6 邪念之炎全程（火球、四次轮回、翼尾散摊）";
        internal const string RouteHint = "以黑龙为画面上方，横向靠场中、纵向靠场边起跑。前三下在同一安全角内斜跑，第四下出角分摊，再回中。";
        protected override string MoogleDescription => RouteHint + "每次分摊命中时锁定地火，看到火圈前就可以动。" + FlameInstructions;
        public override string Description=>"白龙在北或南，按俯冲选东西侧，再去远离第二批球的角。" + RouteHint + "最后西散东摊，龙尾取远离地火的一侧。连续踩同一处地火 2.3 秒算作失误。此练习省略减伤、治疗和后续传毒。";
        public override Type SimLogicType=>typeof(P6邪念之炎全程Logic);
        public override List<SimOptionBase> Options{get;}=new List<SimOptionBase>{
            GuideOption(),
            new ComboBoxOption<int>(nameof(P6邪念之炎全程Logic.PlayerSlot),"本人位置",1,new Map<int>{
                [1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"}),
            new ComboBoxOption<int>(nameof(P6邪念之炎全程Logic.Duty),"本人末段分工",0,new Map<int>{
                [0]="随机",[1]="分散",[2]="分摊标记",[3]="无标分摊"}),
            new ComboBoxOption<int>(nameof(P6邪念之炎全程Logic.WingTail),"翼尾",0,new Map<int>{
                [0]="随机",[1]="燃烧之翼",[2]="燃烧之尾"}),
            new ComboBoxOption<int>(nameof(P6邪念之炎全程Logic.Guidance),"站位提示",1,new Map<int>{
                [0]="仅告知末段队内优先位",[1]="提示起跑角，翼尾判定时复盘站位"})};
    }
    internal sealed class P6邪念之炎全程Logic : P6DragonLogic
    {
        [SimOption]public int PlayerSlot{get;set;} [SimOption]public int WingTail{get;set;}
        [SimOption]public int Duty{get;set;} [SimOption]public int Guidance{get;set;}
        private P6WrothPlan _p;
        internal int ReturnSide => -_p.StartZ;
        private readonly P6MoogleMarks _marks = new P6MoogleMarks();
        protected override void ClearDragonEffects() => _marks.Clear(EntityManager);
        protected override bool HasDragonEffects => _marks.HasPending;
        private SimActor _black,_white;
        private readonly SimActor[] _orb=new SimActor[9],_h=new SimActor[2];
        private readonly EventObject[] _fires=new EventObject[4];
        private readonly bool[] _placed=new bool[4];
        private readonly Vector2[] _firepos=new Vector2[4];
        private readonly double[,] _since=new double[4,8];
        private readonly int[] _target=new int[4];
        private int[] _order;
        private double _origin;
        private static readonly Vector2 Off=new Vector2(180,180);
        private static readonly string[] Roles={"MT","ST","H1","H2","D1","D2","D3","D4"};
        private const float East=(float)(Math.PI/2);
        private static Vector3 V(Vector2 p)=>new Vector3(p,0);
        public P6邪念之炎全程Logic(PluginHost host,SimPresetBase preset):base(host,preset){}
        protected override void BuildTimeline(SimTimeline t)=>t.At(0,()=>PrepareDragonParty(PlayerSlot,PrepareScene),"准备邪念全程小队");
        private void Draw()
        {
            bool wing=WingTail==0?Random.Next(2)==0:WingTail==1;
            _p=new P6WrothPlan(Random,Random.Next(3)-1,Sign(),Sign(),Sign(),wing) { Moogle = UseMoogleGuide };
            _order=P6邪念之炎Logic.DrawSlots(Random,PlayerSlot-1,Duty);
            for(int i=0;i<4;i++){_target[i]=Random.Next(8);for(int s=0;s<8;s++)_since[i,s]=-1;}
        }
        internal void Attach(SimActor white,SimActor dark,SimActor[] helpers,SimActor[] orbs,double origin)
        {
            _white=white; _black=dark; _origin=origin;
            Array.Copy(helpers,_h,_h.Length);
            Array.Copy(orbs,_orb,_orb.Length);
            Draw();
        }
        private void PrepareScene()
        {
            Draw();
            var ready=WhenAllActorsReady(13,()=>Scheduler.ScheduleAfter(.2,Begin,"双龙与火球就绪"));
            Spawn(12612,3458,new Vector2(78,100),East,a=>_black=a,ready);
            Spawn(12613,4954,new Vector2(122,100),-East,a=>_white=a,ready);
            for(int i=0;i<9;i++){int n=i;Spawn(0x33B6,3459,Off,0,a=>_orb[n]=a,ready);}
            SpawnHelpers(_h,V(P6WrothPlan.C),ready);
        }
        private int Sign()=>Random.Next(2)==0?-1:1;
        private void Spawn(uint id,uint name,Vector2 p,float face,Action<SimActor> set,Action ready)
        {
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec{
                BNpcBaseId=id,BNpcNameId=name,Pos=V(p),Heading=face,Targetable=id==12612||id==12613,
                MaxHealthPoints=id==0x33B6 ? 1000000u : 10000000u,Level=90
            },a=>{set(a);ready();});
        }
        private void Move(Func<int,Vector2> dest,double until)
        {
            for(int s=0;s<8;s++)if(s!=PlayerSlot-1)
                Party[s].MoveForMechanic(SimPosition.Ellipse(dest(s),.025f),_origin+until,_origin+until+.2,urgent:true);
        }
        private void Group(Vector2 p,double until)=>Move(s=>_p.Cluster(p,s),until);
        private void Begin()
        {
            _origin=Scheduler.ElapsedSeconds;
            for(int s=0;s<8;s++)if(!IsStage || (s!=PlayerSlot-1 && !Party[s].IsRemoteParticipant))Party[s].Pos=_p.Cluster(P6WrothPlan.C,s);
            var tl=new SimTimeline();
            Append(tl);
            Scheduler.PlayAt(tl,_origin,_origin);
        }
        // A pure timeline definition lets regression tests inspect actual scheduled cast/hit nodes.
        internal void Append(SimTimeline tl)
        {
            tl.At(0,()=>{
                P6WingCue.ShowPair(_black,_white);
                _black.Cast(27973,target:_black,castTime:2.5f);
            },"邪念之炎");
            tl.At(2.7,()=>{
                _white.SetTargetable(false);
                _white.Entity.DisableDraw();
            },"圣龙起飞");
            tl.At(4.01,Mark,"四散两摊点名");
            tl.At(4.25,()=>{
                P6WingCue.ShowAt(_white,_p.White,_p.WhiteHeading);
                Group(_p.Side,12.7);
            },"白龙出现，选东西侧");
            for(int j=0;j<3;j++){
                int w=j;
                tl.At(P6WrothPlan.Spawn[w],()=>Show(w),"第"+(w+1)+"批火球出现");
                tl.At(P6WrothPlan.Blast[w]-5,()=>CastOrb(w),"第"+(w+1)+"批火球读条");
                tl.At(P6WrothPlan.Blast[w],()=>Blast(w),"第"+(w+1)+"批十字爆炸");
                tl.At(P6WrothPlan.Blast[w]+.9,()=>{for(int i=0;i<3;i++)_orb[3*w+i].ActorSetPos(V(Off),0);},"火球消散"+w);
            }
            tl.At(P6WrothPlan.Spawn[1]+.03,()=>{
                Group(_p.Route(0),P6WrothPlan.Stack[0]-.3);
                if(Guidance==1)GuideEcho("［邪念］到"+(_p.StartX<0?"西":"东")+(_p.StartZ<0?"北":"南")+"角集合。"+P6邪念之炎全程.RouteHint);
            },"读第二批火球，整队选角");
            tl.At(P6WrothPlan.Stack[0]-8,()=>{
                _black.Cast(27974,target:Party[_target[0]],castTime:8,executeOnFinish:false);
                CueStack(0);
            },"死亡轮回读条");
            tl.At(P6WrothPlan.Dive-5,()=>_white.Cast(27967,target:_white,omenHeading:_p.WhiteHeading,castTime:5,executeOnFinish:false),"圣力俯冲读条");
            tl.At(P6WrothPlan.Dive,Dive,"圣力俯冲");
            tl.At(P6WrothPlan.Dive+.3,()=>{
                _white.SetTargetable(false);
                _white.ActorSetPos(V(Off),0);
            },"白龙飞离");
            tl.At(19.05,()=>P6WingCue.ShowPair(_black,_white),"白龙归位");
            tl.At(19.15,()=>P6WingCue.Land(_white),"圣龙俯冲后显形");
            for(int j=0;j<4;j++){
                int w=j; double t=P6WrothPlan.Stack[w];
                tl.At(t,()=>Stack(w),"死亡轮回"+(w+1));
                tl.At(t+.03,()=>Group(_p.Route(w+1),w<3?P6WrothPlan.Stack[w+1]-.02:P6WrothPlan.Blast[2]-.1),"全队带地火"+w);
                tl.At(t+P6WrothPlan.PoolDelay,()=>Drop(w),"第"+(w+1)+"处地火显现");
            }
            tl.At(P6WrothPlan.LaneVisual-5.5,CastLane,"燃烧之翼或尾读条");
            tl.At(P6WrothPlan.Blast[2]+.03,()=>{
                Move(s=>_p.Final(Array.IndexOf(_order,s)),P6WrothPlan.Lane-.12);
            },UseMoogleGuide ? "回中朝向左散右摊" : "从安全区跑入西散东摊");
            tl.At(P6WrothPlan.LaneVisual,()=>_black.ExecuteActionEffect(_p.Wing?27947u:27949u,_black),"翼尾源动作");
            tl.At(P6WrothPlan.Lane,ResolveLane,"翼尾命中");
            tl.At(P6WrothPlan.Flames,ResolveFlames,"四散两摊");
            tl.Repeat(.2,.10,270,_=>Observe(),"检查场界与持续地火");
            tl.At(P6WrothPlan.Flames+.5,()=>{
                foreach(var f in _fires)if(f!=null)EntityManager.Delete(f);
                if(PracticeOwner!=null){_marks.Clear(EntityManager);return;}
                if(!IsStage)Session.TrySetResult(SimSessionResult.Cleared);
                GameChat.SendEcho(PracticeCompletion("［邪念之炎］完成三批火球、四次八人分摊与翼尾散摊。")); FinishTimeline();
            },"邪念全程完成");
        }
        private void Mark()
        {
            for(int i=0;i<6;i++)Party[_order[i]].SetStatus((ushort)(i<4?2758:2759),23.1f,source:_black);
            int ix=Array.IndexOf(_order,PlayerSlot-1);
            BlindCue(P6MoogleMarks.Identity(ix, UseMoogleGuide));
            if (UseMoogleGuide)
            {
                _marks.Apply(EntityManager, _order);
                GuideEcho(P6MoogleMarks.Hint(ix, _p.StartZ));
                return;
            }
            GuideEcho("［邪念末段分工］"+(ix<4?"西散，从西往东第"+(ix+1)+"位":(ix<6?"分摊标记":"无标协助")+"，东侧"+(ix%2==0?"近中组":"靠墙组"))+"。");
        }
        private void Show(int w)
        {
            for(int i=0;i<3;i++)_orb[3*w+i].ActorSetPos(V(_p.Orb[w,i]),0);
        }
        private void CastOrb(int w)
        {
            for(int i=0;i<3;i++){var a=_orb[3*w+i];a.Cast(26409,target:a,omenHeading:0,castTime:5,executeOnFinish:false);}
        }
        private void Blast(int w)
        {
            var rules=new List<SimMechanic>();
            for(int i=0;i<3;i++){var a=_orb[3*w+i];
                rules.Add(new AreaMechanic("火球十字",ActionArea.Cross(44,6),_p.Orb[w,i]){
                    FailureSeverity=MechanicFailureSeverity.Warning,Failed=PracticeAreaFailure("火球十字"),MaxPlayers=0,Visual=r=>a.ExecuteActionEffect(26409,a,0,hitTargets:r.HitActors)});
            }
            EntityManager.RunMechanic(new MechanicGroup(rules){Name="第"+(w+1)+"批火球"});
        }
        private void Dive()=>EntityManager.RunMechanic(new AreaMechanic("圣力俯冲",ActionArea.Rectangle(80,22),_p.White){
            FailureSeverity=MechanicFailureSeverity.Warning,Failed=PracticeAreaFailure("圣力俯冲"),Heading=_p.WhiteHeading,MaxPlayers=0,Visual=r=>_white.ExecuteActionEffect(27967,_white,_p.WhiteHeading,hitTargets:r.HitActors)});
        private void CueStack(int wave)
        {
            bool mine = _target[wave] == PlayerSlot - 1;
            BlindCue($"［死亡轮回］第 {wave+1} 次分摊　{Roles[_target[wave]]}{(mine ? "（你）" : "")}", banner:mine);
        }

        private void Stack(int w)
        {
            // 只有第一轮读条提前给出目标，其余各轮在实际命中时才知道锁定了谁。
            EntityManager.RunMechanic(LockStack(w,PartySnapshot.Capture(Party)));
            if (w > 0) CueStack(w);
        }

        private AreaMechanic LockStack(int w,PartySnapshot snapshot)
        {
            // 队伍在命中后 0.03 秒就动身。分摊和地火共用命中帧，显现时不再追踪点名者。
            int target=_target[w];
            string name="第"+(w+1)+"次死亡轮回";
            _firepos[w]=snapshot.Get(target).Position;
            return new AreaMechanic(name,ActionArea.Circle(6),_firepos[w]){
                LockedSnapshot=snapshot,RequiredPlayers=8,FailureSeverity=MechanicFailureSeverity.Warning,
                Failed=PracticeAreaFailure(name,Enumerable.Range(0,8).ToArray()),
                Visual=r=>_black.ExecuteActionEffect(w==0?27974u:27975u,Party[target],hitTargets:r.HitActors)
            };
        }
        private void Drop(int w)
        {
            _fires[w]=EntityManager.SpawnEObj((ushort)w,0x1EB683,V(_firepos[w]));
            _fires[w]?.SetSharedTimelineState(1);
            _placed[w]=true;
        }
        private void Observe()
        {
            double now=Scheduler.ElapsedSeconds-_origin;
            var members=PartySnapshot.Capture(Party).Members;
            if(PracticeOwner==null)
                ReportPracticeEntries("邪念场界",members.Where(m=>Math.Abs(m.Position.X-100)>21||Math.Abs(m.Position.Y-100)>21).Select(m=>m.Slot));
            var scorched=Enumerable.Range(0,4).Select(i=>new List<int>()).ToArray();
            foreach(var m in members){
                var p=m.Position;
                for(int i=0;i<4;i++)
                {
                    bool active=_placed[i] && now<=P6WrothPlan.Stack[i]+P6WrothPlan.PoolDelay+P6WrothPlan.PoolLife;
                    if(!active||!P6WrothPlan.InFire(p,_firepos[i])){_since[i,m.Slot]=-1;continue;}
                    if(_since[i,m.Slot]<0)_since[i,m.Slot]=now;
                    else if(P6WrothPlan.StayedTooLong(_since[i,m.Slot],now))scorched[i].Add(m.Slot);
                }
            }
            for(int i=0;i<4;i++)ReportPracticeEntries("死亡轮回·第"+(i+1)+"处地火",scorched[i]);
        }
        private void CastLane()
        {
            P6WingCue.CastWingTail(_black,_p.Wing,false);
            BlindCue(P6WingCue.CastName(_p.Wing));
            P6WingCue.PrepareLanes(_h, 0, _p.Wing, 6.5f);
        }
        private void ResolveLane()
        {
            var rules=new List<SimMechanic>();
            for(int i=0;i<(_p.Wing?2:1);i++){
                var h=_h[i];rules.Add(new AreaMechanic(_p.Wing?"燃烧之翼":"燃烧之尾",ActionArea.Rectangle(50,_p.Wing?21:16),P6WingCue.LaneOrigin(_p.Wing, i)){
                    FailureSeverity=MechanicFailureSeverity.Warning,Failed=PracticeAreaFailure("燃烧翼尾"),MaxPlayers=0,Heading=East,Visual=r=>h.ExecuteActionEffect(_p.Wing?27948u:27950u,h,East,hitTargets:r.HitActors)});
            }
            EntityManager.RunMechanic(new MechanicGroup(rules){Name="燃烧翼尾"});
            P6WingCue.FlashLanes(this, _p.Wing);
            if(Guidance==1)P6WingCue.Announce(this, P6WingCue.Attack(_p.Wing) + "　" + P6WingCue.Formation(_p.Wing, _p.StartZ));
        }
        private void ResolveFlames()
        {
            var pos=Party.Select(a=>a.JudgementPosition).ToArray();
            var groups=P6邪念之炎Logic.FlameGroups(pos,_order);
            for(int i=0;i<6;i++){
                _h[i%2].ExecuteActionEffectAt(i<4?29739u:29740u,V(pos[_order[i]]),0,hitTargets:groups[i].Select(s=>Party[s]),damageHits:false);
                Party[_order[i]].RemoveStatus((ushort)(i<4?2758:2759),_black);
            }
            if(!P6邪念之炎Logic.ValidGroups(groups,_order))ReportPracticeMistake(P6邪念之炎Logic.FlameMistakes(groups,_order,pos,_p.Final),"四散两摊：四名分散需各自独站，两处分摊需各有一名不同的无标队员。");
        }
    }
}
