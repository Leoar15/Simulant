using Simulant.Core;
using Simulant.Core.Entity;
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
    internal abstract partial class P7ExerciseLogic : DsrGuideLogic
    {
        protected static readonly Vector2 Center = new Vector2(100, 100);
        private static readonly Vector2 North = new Vector2(0, -1);
        private static readonly string[] Roles = { "MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4" };
        protected static readonly int[] Slots = Enumerable.Range(0, 8).ToArray();
        private const uint BossName = 11319;
        protected const uint BossMaxHp = 12_178_508;
        private int _self;
        private bool _restoreArena;
        private byte? _priorWeather;

        [SimOption] public int PlayerSlot { get; set; }
        [SimOption] public TrinityOrder BaitOrder { get; set; }

        protected SimActor Boss { get; private set; }
        protected SimActor[] Helpers { get; }
        protected double Origin { get; private set; }
        protected virtual Vector2 InitialBossPosition => Center;
        protected virtual bool InitialBossTargetable => true;

        protected P7ExerciseLogic(PluginHost host, SimPresetBase preset, int helperCount) : base(host, preset)
        {
            Helpers = new SimActor[helperCount];
        }

        protected override List<AutoRole> PartyRoles() => Session?.OptionsSnapshot is P2Sheet sheet
            ? sheet.Jobs.Select(AutoRole.Fixed).ToList() : base.PartyRoles();

        protected sealed override void BuildTimeline(SimTimeline timeline)
        {
            var me = _host.EntityProvider.GetMyself();
            if (me == null || !me.IsAlive)
                throw new InvalidOperationException("未找到可参与绝龙诗 P7 练习的本机角色。");

            if(Session.OptionsSnapshot is P2Sheet sheet){
                PlayerSlot=sheet.Player;
                EntityManager.SupportRun=new P2SupportRun(sheet,PlayerSlot-1,EntityManager,Scheduler){Link=Session.LinkedRound};
            }
            var jobRole = JobsByRole.FirstOrDefault(entry => entry.Value.Contains(me.Job)).Key;
            _self = PlayerSlot != 0 ? PlayerSlot - 1 : DefaultSlot(jobRole);
            timeline.At(0, () => GeneratePartyMembers(_self + 1, PrepareEnemies), "准备绝龙诗 P7 小队");
        }

        private static int DefaultSlot(JobRole role)
        {
            switch (role)
            {
                case JobRole.Tank:
                    return 0;
                case JobRole.Healer:
                    return 2;
                case JobRole.PhysicalRanged:
                    return 6;
                case JobRole.MagicalRanged:
                    return 7;
                default:
                    return 4;
            }
        }

        private int _pendingArenaSlots;

        // 缺失的槽等地图切换后再试；已成功的槽不重复播放。
        internal static int ApplyArenaFlags(int pending, Func<uint,ushort,bool> restore)
        {
            var flags = U6a.P7.MapEffectFlags;
            for (int i=0; i<flags.Count; ++i)
                if ((pending & (1<<i))!=0 && (!(flags[i] is ushort flag) || restore((uint)i,flag)))
                    pending &= ~(1<<i);
            return pending;
        }

        private void PrepareEnemies()
        {
            // 地图与最终布局分两次切换，沿用实体就绪前后的两秒间隔。
            // 从 P7 直接开始的减奶预设已由 SimSession 应用过九个槽位。
            if (IsStage && Session.OptionsSnapshot is DsrRouteProgress route && route.ThroughP7 &&
                (route.Course == null || Session.InitialPhase != U6a.P7))
                _pendingArenaSlots = (1 << U6a.P7.MapEffectFlags.Count) - 1;
            UpdateArena(ArenaStep.Map);
            var ready = WhenAllActorsReady(Helpers.Length + 1, () =>
                Scheduler.ScheduleAfter(2, Begin, "龙威骑神与演出实体就绪"));
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec
            {
                BNpcBaseId = 12616,
                BNpcNameId = BossName,
                Level = 90,
                MaxHealthPoints = BossMaxHp,
                Pos = new Vector3(InitialBossPosition, 0),
                Heading = Heading(InitialBossPosition == Center ? North : Center - InitialBossPosition),
                Targetable = InitialBossTargetable
            }, actor =>
            {
                Boss = actor;
                Boss.FollowTopEnmity = EnmityFollowMode.FacingOnly;
                ready();
            });
            SpawnHelpers(Helpers, new Vector3(Center, 0), ready, BossName);
        }

        private void Begin()
        {
            UpdateArena(ArenaStep.Layout);
            EntityManager.SetPartyEnmity(Boss, 100, 92, 3, 3, 5, 5, 4, 4);
            EntityManager.SetCombatTarget(Boss);
            var route=Session.OptionsSnapshot as DsrRouteProgress;
            var sheet=route?.Course?.Plans[7] ?? Session.OptionsSnapshot as P2Sheet;
            bool fromDragons=IsStage && route?.ThroughP7==true && Session.InitialPhase!=U6a.P7;
            if (!fromDragons) PositionParty(false);
            if (sheet!=null || route?.ThroughP7==true)
                Play(BuildIntro(sheet, route?.ThroughP7==true, fromDragons));
            else StartExerciseClock();
        }

        private void PositionParty(bool walk)
        {
            var now=Scheduler.ElapsedSeconds;
            for (int slot=0;slot<Party.Count;++slot)
            {
                // 每端消耗相同的随机数，即使该职能由真人操作。
                var point=SimPosition.Ellipse(TrinityPoint(North,slot,-1),.3f).Sample(Random);
                var member=Party[slot];
                if (member.IsRemoteParticipant || (walk && slot==_self)) continue;
                if (walk) member.MoveForMechanic(point,now+4.7,now+5,urgent:true);
                else
                {
                    member.Pos=point;
                    member.Heading=Heading(Center-point);
                }
            }
        }

        private SimTimeline BuildIntro(P2Sheet sheet, bool fullRoute, bool fromDragons)
        {
            var intro=new SimTimeline();
            bool transition=fullRoute || sheet.Items.Any(i=>i.Row<11) || sheet.Floors.Keys.Any(i=>i<11);
            double delay=transition?38:6;
            if (sheet!=null && transition) EntityManager.SupportRun.Append(intro,8,10,Boss,this);
            intro.At(0,()=>GameChat.SendEcho(sheet==null ? "［P7］38 秒后异史终结。" :
                "［P7 减奶］"+delay+" 秒后异史终结，转场按表检查。"),"转场开始");
            intro.At(delay-5,()=>{
                if(fromDragons)PositionParty(true);
                GameChat.SendEcho((sheet==null?"［P7］":"［P7 减奶］")+"异史终结还有 5 秒。");
            },"开场准备");
            if(transition){
                intro.At(5,()=>Helpers[0].ExecuteActionEffectAt(0x717Au,new Vector3(Center,0),0,hitTargets:Party,damageHits:false),"苦闷咆哮");
                intro.At(22,()=>Helpers[1].ExecuteActionEffectAt(0x71E4u,new Vector3(Center,0),0,hitTargets:Party,damageHits:false),"冲击波");
            }
            if (sheet!=null) EntityManager.SupportRun.Append(intro,11,11,Boss,this,shift:delay);
            intro.At(delay,StartExerciseClock,"异史终结");
            return intro;
        }

        private void StartExerciseClock()
        {
            var timeline = BuildExercise();
            if(EntityManager.SupportRun!=null&&this is P7完整Logic full)
                EntityManager.SupportRun.Append(timeline,12,full.PlayEnrage?99:96,Boss,this,full.PlayEnrage?237.93:223.9);
            Origin = Scheduler.ElapsedSeconds;
            Scheduler.PlayAt(timeline, Origin, Origin);
        }

        private enum ArenaStep { Map, Layout, Restore }

        private void UpdateArena(ArenaStep step)
        {
            var restoring = step == ArenaStep.Restore;
            if (!Session.IsCurrentWorld || Session.Result == SimSessionResult.ZoneChanged)
                return;
            try
            {
                GameInterop.Connection.RunInFrame(() =>
                {
                    var director = _host.ZoneService.ContentDirectorId;
                    if (!DsrStageScenery.CanApply(_host.ZoneService.IsInSimulatedTerritory, _host.FirewallEnabled,
                        Session.IsCurrentWorld && Session.Result != SimSessionResult.ZoneChanged, director))
                        return;
                    if (!restoring && (!Session.IsCurrentAttempt(Scheduler) || Session.Result.HasValue))
                        return;
                    if (_self < 0 || _self >= Party.Count || !Party[_self].IsActive)
                        return;

                    void Apply(uint command, uint first, uint second) =>
                        Party[_self].ActorControlSelf(ActorControlCategory.DirectorUpdate, director, command, first, second);

                    var environment = _host.EnvironmentService;
                    if (restoring)
                    {
                        try { DsrStageScenery.Knights.Show(Apply); }
                        finally
                        {
                            if (_priorWeather.HasValue && environment.TryReadCurrent(out var live) &&
                                live.TerritoryId == 968 && live.WeatherId == U6a.P7.Weather)
                                environment.SetWeather(_priorWeather.Value, 0);
                        }
                        return;
                    }

                    if (_pendingArenaSlots!=0)
                    {
                        if (environment.TryReadCurrent(out var scene) && scene.TerritoryId==968)
                            _pendingArenaSlots=ApplyArenaFlags(_pendingArenaSlots,
                                (index,mask)=>environment.RestoreMapEffect(scene.Director,index,mask));
                        if (step==ArenaStep.Layout && _pendingArenaSlots!=0)
                            _host.LogWarning("P7 部分场地效果尚未加载，继续练习。");
                    }
                    if (!_restoreArena)
                    {
                        if (environment.TryReadCurrent(out var current) && current.TerritoryId == 968 &&
                            current.WeatherId != U6a.P7.Weather)
                            _priorWeather = current.WeatherId;
                        DsrStageScenery.DragonKing.ShowMap(Apply);
                        _restoreArena = true;
                        environment.SetWeather(U6a.P7.Weather, 0);
                    }
                    if (step == ArenaStep.Layout)
                        DsrStageScenery.DragonKing.ShowLayout(Apply);
                });
            }
            catch (Exception error)
            {
                _host.LogWarning($"绝龙诗 P7 布景切换失败（{step}），走位判定不受影响。{error.Message}");
            }
        }

        internal override bool HasPendingCleanup => _restoreArena || _gigaflareNumbers?.Active == true;

        protected override void OnStop()
        {
            RestoreGigaflareNumbers();
            if (_restoreArena)
                UpdateArena(ArenaStep.Restore);
            _restoreArena = false;
            _priorWeather = null;
            base.OnStop();
        }

        protected abstract SimTimeline BuildExercise();

        protected void Finish(SimTimeline timeline, double at)
        {
            if(Session?.LinkedRound!=null && (Session.OptionsSnapshot is P2Sheet || (Session.OptionsSnapshot as DsrRouteProgress)?.Course!=null))at+=1.2;
            timeline.At(at, () =>
            {
                var summary = PracticeCompletion($"［绝龙诗］{_preset.Name}练习完成，全队无失误。");
                _host.LogSim(summary);
                GameChat.SendEcho(summary);
                if (PracticePersonalMistakes == 0)
                    VfxManager.ShowLockOn(Party[_self].Address, "m0489trg_a0c");
            }, "完成练习");
            timeline.At(at + 3, () =>
            {
                if (!IsStage)
                    Session.TrySetResult(SimSessionResult.Cleared);
                FinishTimeline();
            }, "回收绝龙诗 P7 模拟实体");
        }

        protected Vector2 MainTankDirection
        {
            get
            {
                // Independent enmity lists and late movement samples must not rotate the arena differently.
                if (Session.LinkedRound != null) return North;
                var center = Boss.Pos;
                var tank = EntityManager.GetPartyEnmityOrder(Boss).FirstOrDefault();
                var direction = (tank?.Pos ?? center) - center;
                return direction.LengthSquared() < 0.01f ? Direction(Boss.Heading) : Vector2.Normalize(direction);
            }
        }
        private static Vector2 Direction(double angle) => new Vector2((float)Math.Sin(angle), (float)Math.Cos(angle));
        private static float Heading(Vector2 direction) => (float)Math.Atan2(direction.X, direction.Y);
        private static Vector2 Relative(Vector2 front, float right, float forward)
            => Center + new Vector2(-front.Y, front.X) * right + front * forward;

        protected void Move(int slot, Vector2 position, double arrive, double hold, float tolerance = 0.22f, bool urgent = false)
        {
            if (slot != _self)
                Party[slot].MoveForMechanic(SimPosition.Ellipse(position, tolerance), Origin + arrive, Origin + hold, urgent);
        }

        private bool Ice() => Random.Next(2) == 0;

        protected void CastBoss(ActionId action, float duration, Vector2 front)
            => Boss.Cast(action, target: Boss, castTime: duration, omenHeading: Heading(front), executeOnFinish: false);

        private void InOut(SimTimeline timeline, double at, double hit, bool ice, Vector2 front, string name)
        {
            var action = ice ? ActionId.阿斯卡隆之冰 : ActionId.阿斯卡隆之焰;
            var heading = Heading(front);
            timeline.At(at, () =>
            {
                Boss.SetStatus(StatusId.冰火武器特效, 0, ice ? (ushort)0x12B : (ushort)0x12A, Boss);
                BlindCue(ice ? "［龙威骑神］武器附冰" : "［龙威骑神］武器附火");
            }, "龙威骑神武器亮起冰火特效");
            timeline.At(hit - 0.04, () => Boss.RemoveStatus(StatusId.冰火武器特效), "移除武器冰火特效");
            timeline.At(hit, () => Resolve(new[]
            {
                Avoid(name + (ice ? "／阿斯卡隆之冰（月环）" : "／阿斯卡隆之焰（钢铁）"),
                    ActionArea.FromAction(action, innerRadius: ice ? 8 : (float?)null), Center,
                    result => PointEffect(3, action, Center, result.HitActors, heading))
            }), "钢铁或月环结算");
        }

        private SimActor Helper(int index, Vector2 position, float heading = 0)
        {
            var actor = Helpers[index];
            actor.ActorSetPos(new Vector3(position, 0), heading);
            return actor;
        }

        protected void CastAt(int helper, ActionId action, Vector2 point, float heading, float seconds, float omenDelay = 0)
        {
            var actor = Helper(helper, point, heading);
            actor.Cast(action, omenDelay: omenDelay, target: actor, omenPosition: new Vector3(point, 0), omenHeading: heading,
                castTime: seconds, executeOnFinish: false);
        }

        protected void PointEffect(int helper, ActionId action, Vector2 point, IEnumerable<SimActor> actors, float heading = 0)
        {
            var source = Helper(helper, point, heading);
            source.ExecuteActionEffect(action, source, heading, actors, 8);
        }

        protected void BossEffect(ActionId action, Vector2? castDirection = null)
            => Boss.ExecuteActionEffect(action, Boss, castDirection.HasValue ? Heading(castDirection.Value) : (float?)null);

        private AreaMechanic Avoid(string name, ActionArea area, Vector2 center, Action<MechanicResult> visual)
            => new AreaMechanic(name, area, center)
            {
                MaxPlayers = 0,
                FailureSeverity = MechanicFailureSeverity.Warning,
                Visual = visual,
                Failed = result => Report(result.DescribeFailure(name, Array.Empty<int>()).WithAttribution(
                    result.Participants.Select(member => member.Slot)), result)
            };

        private void Resolve(IEnumerable<SimMechanic> group)
            => EntityManager.RunMechanic(new MechanicGroup(group) { Name = "绝龙诗 P7" });

        internal static int[] OffendingSlots(MechanicError error)
        {
            var slots = new HashSet<int>(error.Offenders.Concat(error.Missing).Concat(error.Extra));
            if (error.ExpectedTarget != error.ActualTarget)
            {
                if (error.ExpectedTarget.HasValue) slots.Add(error.ExpectedTarget.Value);
                if (error.ActualTarget.HasValue) slots.Add(error.ActualTarget.Value);
            }
            return slots.OrderBy(slot => slot).ToArray();
        }

        protected void Report(MechanicError error, MechanicResult result = null)
        {
            var slots = OffendingSlots(error);
            ReportPracticeMistake(slots, error.WithAttribution(slots).Format(_self, slot => Roles[slot]));
            if (result != null)
                result.FailureReported = true;
        }
    }
}
