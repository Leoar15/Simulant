using Simulant.Content.U5a.Presets;
using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Globalization;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.UltimateRoutes
{
    internal sealed partial class UltimateLogic : SimLogicBase
    {
        private readonly UltimatePreset _course;
        private RouteSettings _options;
        private Stage[] _stages;
        private int _end, _previousTeam, _previousSelf, _team, _personal;
        private SimScheduleScope _scope;
        private SimLogicBase _embedded;
        private int Self => _options.Slot-1;

        public UltimateLogic(PluginHost host,SimPresetBase preset) : base(host,preset)
            => _course=(UltimatePreset)preset;

        protected override void LoadOptions()
        {
            _options=(RouteSettings)Session.OptionsSnapshot;
            // These drills have tightly timed soaks. Do not let optional random
            // idle steps or delayed AI arrivals move a partner out of a tower.
            EntityManager.PlayerBehavior=new SimActorBehaviorOptions {
                AttackTarget=false, IdleRadius=0, RouteAngleDegrees=0, DelayArrival=false,
                MovementMode=EntityManager.PlayerBehavior.MovementMode
            };
            _stages=_course.Build(Random);
            _end=_options.End(_stages);
        }

        protected override void BuildTimeline(SimTimeline timeline)
            => timeline.At(0,()=>GeneratePartyMembers(_options.Slot,()=>Queue(_options.Start)),"连练小队就位");

        private void Say(string text) => GameChat.SendEcho("［"+_course.ShortName+"］"+text);

        private void Queue(int index)
        {
            if(Session.Result.HasValue)return;
            var stage=_stages[index];
            var scheduler=Scheduler;
            var scope=_scope=scheduler.CreateScope(()=>Session.IsCurrentAttempt(scheduler) && !Session.Result.HasValue);
            bool first=index==_options.Start;
            if(!first)Say("3 秒后进入 "+stage.Title);
            scheduler.ScheduleAfter(first?0:3,()=>
            {
                if(scope!=_scope || Session.Result.HasValue)return;
                if(!first && _course.TerritoryId==887 && stage.Phase!=_stages[index-1].Phase)
                {
                    var env=_course.EnvironmentFor(stage.Phase);
                    SetPhaseWeather(env.Weather,1);
                    for(int slot=0;slot<env.MapEffectFlags.Count;slot++)
                        if(env.MapEffectFlags[slot] is ushort mask && Session.IsCurrentWorld)
                            _host.EnvironmentService.RestoreMapEffect((uint)slot,mask);
                }
                Say($"{index-_options.Start+1}/{_end-_options.Start+1}　{stage.Title}　{Layout.Role(Self)}");
                if(stage.Legacy!=0)
                    StartEmbedded(index,scope);
                else
                    Spawn(index,scope);
            },"准备"+stage.Title,false,scope);
        }

        // The original TEA encounters own their movement, visual cues and completion
        // signal, but borrow this session's party. Never start a second session.
        internal static SimPresetBase Mahjong(int number,RouteSettings options)
        {
            SimPresetBase preset;
            switch(number)
            {
                case 15: preset=new P15限界突破(); break;
                case 32: preset=new P32次元断绝阵列(); break;
                default: throw new ArgumentOutOfRangeException(nameof(number));
            }
            void Set(string key,int n) => preset.Options.Single(o=>o.PropertyName==key)
                .RestoreValue(n.ToString(CultureInfo.InvariantCulture));
            Set("PlayerSlot",options.Slot);
            Set("Guidance",Math.Min(1,options.Guidance));
            return preset;
        }

        private void StartEmbedded(int index,SimScheduleScope scope)
        {
            var preset=Mahjong(_stages[index].Legacy,_options);
            var child=_embedded=(SimLogicBase)Activator.CreateInstance(preset.SimLogicType,_host,preset);
            child.Session=Session;
            child.Scheduler=Scheduler;
            child.EntityManager=EntityManager;
            child.IsStage=true;
            child.Random=new Random(unchecked(Session.RandomSeed*397^index));
            child.FinishTimeline=()=>RequestFinish(index,scope);
            child.LoadOptionsFrom(preset.Options);
            child.Start();
        }

        private void Spawn(int index,SimScheduleScope scope)
        {
            var stage=_stages[index];
            var actors=new SimActor[stage.Actors.Count];
            var effects=new RouteEffects(stage);
            var ready=WhenAllActorsReady(actors.Length+effects.Helpers.Length,()=>Scheduler.ScheduleAfter(.3,()=>
            {
                if(scope==_scope && !Session.Result.HasValue) Begin(index,scope,actors,effects);
            },"全员就绪",false,scope));
            foreach(var pose in stage.Actors)
            {
                EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec {
                    BNpcBaseId=pose.BaseId, BNpcNameId=pose.NameId, Level=(byte)_course.Level,
                    Pos=new Vector3(pose.Pos,0), Heading=pose.Heading, Targetable=pose.Visible && !pose.Helper,
                    EnemyListVisibility=pose.Helper ? false : (bool?)null,
                    MaxHealthPoints=10000000
                },actor=>{
                    actors[pose.Index]=actor;
                    if(!pose.Visible && !pose.Helper)actor.Entity.DisableDraw();
                    ready();
                });
            }
            SpawnHelpers(effects.Helpers,new Vector3(_course.Center,0),ready);
        }

        private void RequestFinish(int index,SimScheduleScope scope)
            => Scheduler.ScheduleAfter(.25,()=>Finish(index,scope),"该段练习结束",false,Scheduler.RootScope);

        private void Finish(int index,SimScheduleScope scope)
        {
            if(scope!=_scope || scope.IsCancelled || Session.Result.HasValue)return;
            int group=PracticeMistakes-_previousTeam;
            int personal=PracticePersonalMistakes-_previousSelf;
            _previousTeam=PracticeMistakes;
            _previousSelf=PracticePersonalMistakes;
            var child=_embedded;
            if(child is P15限界突破逻辑 cut)
            {
                group+=cut.GroupMistakes;
                personal+=cut.PersonalMistakes;
            }
            else if(child!=null)
            {
                group+=child.PracticeMistakes;
                personal+=child.PracticePersonalMistakes;
            }
            _team+=group;
            _personal+=personal;
            ClearLinks();
            EntityManager.RetireStage(scope,Scheduler.RootScope,()=>child?.ExitStage(),Array.Empty<SimActor>());
            _scope=null;
            _embedded=null;
            EntityManager.ClearStageMarkers();
            if(!EntityManager.BlindPractice && _options.Guidance==2 && child==null)GameMarkers.PlaceWaymarks(_course.Waymarks);
            if(child==null)Say($"{_stages[index].Title} 结束。全队失误 {group} 次，本人 {personal} 次。");
            if(index<_end)
            {
                Queue(index+1);
                return;
            }
            if(!Session.TrySetResult(SimSessionResult.Cleared))return;
            Say($"已练完 {_end-_options.Start+1} 段。合计全队失误 {_team} 次，本人 {_personal} 次。");
            FinishTimeline();
        }

        internal override bool HasPendingCleanup => (EntityManager?.HasStageMarkers??false) ||
            (_embedded?.HasPendingCleanup??false);
        protected override void OnStop()
        {
            _scope=null;
            try { ClearLinks(); _embedded?.ExitStage(); _embedded=null; }
            finally { EntityManager?.ClearStageMarkers(); }
        }
    }
}
