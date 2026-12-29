using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(0.9)]
    internal class 绝龙诗连练 : DsrPracticePreset
    {
        public override PhaseData Phase => U6a.P1;
        public override string Name => "绝龙诗 P1–P6 重点机制连练";
        protected override string MoogleDescription => "P1 用门神标点，从 P2 起用 4A1 标点。P2 陨石整组换位，P4 用 KK 式，P5 死刻横排。P6 双龙连续练两轮冰火线、四次传毒、死亡顿悟、圣翼、邪念之炎与俯冲，直至转场。邪念前三下留在安全角，第四下出角。失误标叉后继续。";
        public override string Description => "本人和七名模拟队员共用一支小队，进入下一项前提示五秒。失误时为对应队员标红叉，继续当前机制和后续阶段，结束时汇总全队与本人失误。可从任一阶段开始，也可只练该阶段。P1 门神至纯洁心灵、P2 雷枪与圣杖、P3 尼德霍格、P4 龙眼与回溯救援、P5 一运与死刻、P6 两轮圣翼与邪念之炎。省略未覆盖的机制及过场，不考实际输出和治疗量。";
        public override Type SimLogicType => typeof(绝龙诗连练逻辑);
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            GuideOption(),
            new ComboBoxOption<int>("PlayerSlot","本人位置",1,new Map<int> {
                [1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4" }),
            new ComboBoxOption<int>("StartPhase","从哪个阶段开始",1,new Map<int> {
                [1]="P1 门神",[2]="P2 骑神",[3]="P3 尼德霍格",[4]="P4 龙眼",[5]="P5 伪典骑神",[6]="P6 双龙" }),
            new ComboBoxOption<int>("SinglePhase","练到哪里",0,new Map<int> { [0]="接着练到 P6",[1]="仅选定阶段" }),
            new ComboBoxOption<int>("RetryMode","团灭后起点",0,new Map<int> { [0]="刚才失败的练习",[1]="最初选定的阶段" }),
            new ComboBoxOption<int>("Scenery","实机布景（待国服验证）",0,new Map<int>{[0]="维持原显示",[1]="按机制切换；停止后回门神布景"})
        };
        protected int Read(string property) => ((ComboBoxOption<int>)Options.Single(o => o.PropertyName == property)).GetValue();
        internal override object CaptureOptions(PluginHost host) => new DsrRouteProgress(Read("PlayerSlot"),Read("StartPhase"),Read("SinglePhase"),Read("RetryMode"),Read("Scenery"), MoogleSelected);
        internal override PhaseData GetInitialPhase(object snapshot) => snapshot is DsrRouteProgress state
            ? state.Chapter(state.AttemptStart).Phase : Phase;
        internal override WaymarkLayout GetInitialWaymarks(object snapshot)
        {
            if (!(snapshot is DsrRouteProgress state)) return base.GetInitialWaymarks(snapshot);
            if (!state.Moogle) return Waymarks;
            return DsrRoutePlan.PhaseOf(state.AttemptStart) == 1 ? Knights : MainArena;
        }
    }

    [PhaseSelectionOrder(2.0)]
    internal sealed class 骑神至龙威连练 : 绝龙诗连练
    {
        public override PhaseData Phase => U6a.P2;
        public override string Name => "绝龙诗 P2–P7 连续挑战";
        public override string Description => "从骑神开场练到龙威骑神狂暴，无需减伤表。九段共用小队，段间准备五秒，失误标叉继续。单人点「重复上场」可从当前段重练。联机停止本轮后，房主可在原房间重试当前段或从 P2 重开。同步走位和朝向，技能与转火由本机判定。";
        protected override string MoogleDescription => Description;
        public 骑神至龙威连练()
        {
            Options.RemoveAll(o => o.PropertyName=="StartPhase" || o.PropertyName=="SinglePhase");
            Options[0] = new ComboBoxOption<bool>("UseMoogleGuide", "攻略", true, new Map<bool>{[true]="莫古力"});
            Options[Options.FindIndex(o => o.PropertyName=="RetryMode")] =
                new ComboBoxOption<int>("RetryMode","单人重试起点",0,
                    new Map<int>{[0]="当前练习段",[1]="P2 开场"},
                    "同一职能点「重复上场」或单人团灭重试时生效。换职能、通关后或点「开始」均从 P2 开始。");
        }
        internal override object CaptureOptions(PluginHost host) =>
            new DsrRouteProgress(Read("PlayerSlot"), Read("RetryMode"), Read("Scenery"));
        internal DsrRouteProgress CaptureLinked(int chapter) =>
            new DsrRouteProgress(Read("PlayerSlot"), 1, Read("Scenery"), linkedChapter: chapter);
    }

    // Fixed-phase routes reuse the shared party, chapter barrier and score accumulator.
    internal abstract class 单阶段连练 : 绝龙诗连练
    {
        internal int PhaseNumber { get; }
        protected 单阶段连练(int number)
        {
            PhaseNumber = number;
            Options.RemoveAll(o => o.PropertyName == "StartPhase" || o.PropertyName == "SinglePhase" || o.PropertyName == "RetryMode");
            Options[0] = new ComboBoxOption<bool>("UseMoogleGuide", "攻略", true,
                new Map<bool> { [true] = "莫古力" });
        }
        internal override object CaptureOptions(PluginHost host) =>
            new DsrRouteProgress(Read("PlayerSlot"), PhaseNumber, 1, 1, Read("Scenery"), true);
        protected override string MoogleDescription => Description + " 共用小队，段间准备五秒。失误标叉继续，结束后汇总并停在本阶段。";
    }

    [PhaseSelectionOrder(2.01)]
    internal sealed class P2完整 : 单阶段连练
    {
        public P2完整() : base(2) {}
        public override PhaseData Phase => U6a.P2;
        public override string Name => "P2 完整阶段（骑神）";
        public override string Description => "雷枪前后半、天踵与顺劈、圣杖双剑双眼、冰火陨石、双塔及万物终结。";
    }

    [PhaseSelectionOrder(4.01)]
    internal sealed class P4完整 : 单阶段连练
    {
        public P4完整() : base(4) {}
        public override PhaseData Phase => U6a.P4;
        public override string Name => "P4 完整阶段（龙眼与回溯）";
        public override string Description => "接球换线、四轮幻象冲，接回溯救援、坦克 LB3、光翼闪与长枪转火。";
    }

    [PhaseSelectionOrder(5.01)]
    internal sealed class P5完整 : 单阶段连练
    {
        public P5完整() : base(5) {}
        public override PhaseData Phase => U6a.P5;
        public override string Name => "P5 完整阶段（伪典骑神）";
        public override string Description => "一运旋风冲、天踵与顺劈、二运死刻、双眼击退、八陨石与古代爆震至骑神求饶。";
    }

    internal static class DsrRoutePlan
    {
        private sealed class Entry
        {
            internal readonly int Phase, Wing;
            internal readonly Func<DsrPracticePreset> Create;
            internal Entry(int phase, Func<DsrPracticePreset> create, int wing=0) { Phase=phase; Create=create; Wing=wing; }
        }
        private static readonly Entry[] Entries = {
            new Entry(1,()=>new P1苍穹骑士全程()),new Entry(2,()=>new P2苍穹雷枪全程()),new Entry(2,()=>new P2圣杖全程()),
            new Entry(3,()=>new P3尼德霍格全程()),new Entry(4,()=>new P4龙眼()),new Entry(4,()=>new P4回溯救援()),
            new Entry(5,()=>new P5旋风冲()),new Entry(5,()=>new P5死刻全程()),
            new Entry(6,()=>new P6神圣之翼(),1),new Entry(6,()=>new P6邪念之炎全程()),new Entry(6,()=>new P6神圣之翼(),2)
        };
        internal static int Count => Entries.Length;
        // Full routes append P7 after the combined P6 chapter. Keep legacy chapter indices
        // (including the three alternate P6 drills) unchanged.
        internal static int Final => Entries.Length;
        internal static int Opening => First(2);
        // 联机只允许九个实际转场点。旧路线的门神和两个双龙分段不能作为起点。
        private static readonly Dictionary<int,string> ChallengeChapters = new Dictionary<int,string> {
            [Opening]="P2 雷枪", [Last(2)]="P2 圣杖", [First(3)]="P3 尼德霍格",
            [First(4)]="P4 龙眼", [Last(4)]="P4 回溯救援",
            [First(5)]="P5 旋风冲", [Last(5)]="P5 死刻", [First(6)]="P6 双龙", [Final]="P7 龙威骑神"
        };
        internal static string ChallengeName(int index) =>
            ChallengeChapters.TryGetValue(index, out var name) ? name : null;
        internal static int PhaseOf(int index) => index==Final?7:Entries[index].Phase;
        internal static int First(int phase) => Array.FindIndex(Entries,e=>e.Phase==phase);
        internal static int Last(int phase) => Array.FindLastIndex(Entries,e=>e.Phase==phase);
        internal static string Heading(int index, SimPresetBase preset)
            => index==Final || preset is P6双龙全程 || Entries[index].Wing==0 ? preset.Name : (Entries[index].Wing==1 ? "P6 第一次神圣之翼" : "P6 第二次神圣之翼");
        internal static SimPresetBase MakePreset(int index,int slot)
        {
            if(slot<1 || slot>8) throw new ArgumentOutOfRangeException(nameof(slot));
            var entry=Entries[index];
            var preset=entry.Create();
            void Set(string key,int value) => preset.Options.Single(o=>o.PropertyName==key).RestoreValue(value.ToString(CultureInfo.InvariantCulture));
            Set("PlayerSlot",slot);
            if(entry.Wing!=0) Set("Rounds",entry.Wing);
            return preset;
        }
    }

    // A snapshot belongs to one manual start and its automatic retries only.
    internal sealed class DsrRouteProgress
    {
        internal readonly int Slot, Phase, Single, Retry, First, Last, Scenery;
        internal readonly bool Moogle;
        internal P2Sheet Support;
        internal readonly DsrSupportCourse Course;
        private int _checkpoint;
        private readonly int[] _mistakes = new int[DsrRoutePlan.Count+1];
        private readonly int[] _personalMistakes = new int[DsrRoutePlan.Count+1];
        internal int AttemptStart => Retry==1 ? First : Volatile.Read(ref _checkpoint);
        public DsrRouteProgress(int slot,int phase,int single,int retry,int scenery=0,bool moogle=false)
        {
            if(slot<1||slot>8||phase<1||phase>6||single<0||single>1||retry<0||retry>1||scenery<0||scenery>1)
                throw new ArgumentOutOfRangeException("连练选项");
            Scenery=scenery;Slot=slot; Phase=phase; Single=single; Retry=retry;
            Moogle=moogle;
            _checkpoint=First=DsrRoutePlan.First(phase);
            Last=single==1 ? DsrRoutePlan.Last(phase) : DsrRoutePlan.Count-1;
            // 莫古力双龙在一个场景内完整传毒，保留原版三个独立片段的顺序和检查点。
            if(Moogle && Last>=DsrRoutePlan.First(6)) Last=DsrRoutePlan.First(6);
        }
        internal bool ThroughP7 => Last==DsrRoutePlan.Final;
        private bool _completed;

        // 普通连练与减奶共用完整双龙和最终阶段，不创建减奶计划。
        internal DsrRouteProgress(int slot,int retry,int scenery,int? linkedChapter=null) : this(slot,2,0,retry,scenery,true)
        {
            Last=DsrRoutePlan.Final;
            if (linkedChapter.HasValue)
            {
                if (DsrRoutePlan.ChallengeName(linkedChapter.Value) == null)
                    throw new ArgumentOutOfRangeException(nameof(linkedChapter));
                _checkpoint=First=linkedChapter.Value;
                Phase=DsrRoutePlan.PhaseOf(First);
            }
        }

        // 仅用于同一预设、同一区域中手动重复的单人练习。保留已完成段的统计，
        // 重新抽取当前段的机制；换职能或上一轮已打完时不沿用旧进度。
        internal void ResumeSolo(DsrRouteProgress previous)
        {
            if (Retry != 0 || !ThroughP7 || Course != null || previous == null ||
                !previous.ThroughP7 || previous.Course != null || previous.Slot != Slot || previous._completed)
                return;
            int next = Volatile.Read(ref previous._checkpoint);
            Array.Copy(previous._mistakes, _mistakes, next);
            Array.Copy(previous._personalMistakes, _personalMistakes, next);
            _checkpoint = next;
        }

        internal DsrRouteProgress(DsrSupportCourse course)
        {
            Course=course;
            Support=course.Initial;
            Slot=Support.Player;
            Phase=course.Start;
            Single=0; Retry=1; Scenery=course.Scenery; Moogle=true;
            Last=DsrRoutePlan.Final;
            _checkpoint=First=Phase==7?Last:DsrRoutePlan.First(Phase);
        }

        internal bool EndsPhase(int index) =>
            index==Last || index==DsrRoutePlan.First(6) && Moogle ||
            DsrRoutePlan.PhaseOf(index)!=DsrRoutePlan.PhaseOf(index+1);

        internal SimPresetBase Chapter(int index)
        {
            if(ThroughP7 && index==DsrRoutePlan.Final)
            {
                var final=new P7完整();
                final.GuideSelector.RestoreValue(bool.TrueString);
                final.Options.Single(o=>o.PropertyName=="PlayerSlot").RestoreValue(Slot.ToString(CultureInfo.InvariantCulture));
                final.Options.Single(o=>o.PropertyName=="PlayEnrage").RestoreValue(bool.TrueString);
                return final;
            }
            if (Moogle && index == DsrRoutePlan.First(6))
            {
                var full = new P6双龙全程();
                full.Options.Single(o=>o.PropertyName=="PlayerSlot").RestoreValue(Slot.ToString(CultureInfo.InvariantCulture));
                return full;
            }
            var preset = (DsrPracticePreset)DsrRoutePlan.MakePreset(index, Slot);
            preset.GuideSelector.RestoreValue(Moogle.ToString());
            return preset;
        }
        // Invoked only after successful stage cleanup. A wipe during the next intro retries the next stage.
        internal int Finish(int current)
        {
            if(current<First||current>Last) throw new ArgumentOutOfRangeException(nameof(current));
            if(current==Last) return -1;
            int next=ThroughP7 && current==DsrRoutePlan.First(6) ? DsrRoutePlan.Final : current+1;
            Volatile.Write(ref _checkpoint,next);
            return next;
        }

        internal void RecordCompleted(int index, int mistakes, int personal)
        {
            // A retried chapter replaces its own score; earlier retired chapters keep theirs.
            _mistakes[index] = mistakes;
            _personalMistakes[index] = personal;
            if (index == Last) _completed = true;
        }

        internal string Completion()
        {
            int mistakes = _mistakes.Sum();
            return mistakes == 0 ? "［绝龙诗连练］所选机制全部完成，全队无失误。" :
                $"［绝龙诗连练］所选机制全部完成。全队 {mistakes} 次失误，其中本人 {_personalMistakes.Sum()} 次。";
        }
    }

    // Only a successfully retired live chapter may advance. Duplicate notifications from a
    // retired scope, late callbacks after a wipe and cleanup failures are never progress.
    internal sealed class DsrRouteAttempt
    {
        private readonly DsrRouteProgress _progress;
        private int _next;
        private Ticket _active;
        public sealed class Ticket
        {
            internal readonly int Index;
            internal Ticket(int index) { Index=index; }
        }
        internal DsrRouteAttempt(DsrRouteProgress progress) { _progress=progress; _next=progress.AttemptStart; }
        internal Ticket Begin(int index)
        {
            if(_active!=null || index!=_next || index<0) throw new InvalidOperationException("连练起点与当前进度不符。");
            return _active=new Ticket(index);
        }
        internal int? Finish(Ticket ticket,bool halted,Action retire)
        {
            if(halted || ticket==null || !ReferenceEquals(ticket,_active)) return null;
            retire();
            _active=null;
            return _next=_progress.Finish(ticket.Index);
        }
    }
    internal sealed class 绝龙诗连练逻辑 : DsrGuideLogic
    {
        [SimOption] public int PlayerSlot {get;set;}
        [SimOption] public int Scenery {get;set;}
        [SimOption] public int StartPhase {get;set;}
        [SimOption] public int SinglePhase {get;set;}
        [SimOption] public int RetryMode {get;set;}
        private DsrRouteProgress _progress;
        protected override List<AutoRole> PartyRoles() => _progress?.Support?.Jobs.Select(AutoRole.Fixed).ToList() ?? base.PartyRoles();
        private DsrRouteAttempt _attempt;
        private SimScheduleScope _scope;
        private SimLogicBase _child;
        private int _recordedRouteMistakes, _recordedPersonalMistakes;
        private bool _restoreBgm,_restoreScenery,_sceneryUnavailable;
        private void ShowScenery(DsrStageScenery scenery,bool restoring=false)
        {
            if(_sceneryUnavailable && !restoring)return;
            var director=_host.ZoneService.ContentDirectorId;
            if(!DsrStageScenery.CanApply(_host.ZoneService.IsInSimulatedTerritory,_host.FirewallEnabled,Session.IsCurrentWorld && Session.Result!=SimSessionResult.ZoneChanged,director))return;
            if(Party.Count<8||PlayerSlot<1||PlayerSlot>8||!Party[PlayerSlot-1].IsActive)return;
            _restoreScenery=true;
            try{scenery.Show((cmd,a,b)=>Party[PlayerSlot-1].ActorControlSelf(ActorControlCategory.DirectorUpdate,director,cmd,a,b));}
            catch(Exception ex){
                if(!_sceneryUnavailable||restoring)_host.LogError("未能"+(restoring?"恢复":"显示")+"绝龙诗布景，走位判定不受影响。"+ex.Message);
                _sceneryUnavailable=true;
            }
        }
        private readonly object _musicGate=new object();
        public 绝龙诗连练逻辑(PluginHost host,SimPresetBase preset):base(host,preset){}
        protected override void LoadOptions()
        {
            _progress=(DsrRouteProgress)Session.OptionsSnapshot;
            UseMoogleGuide=_progress.Moogle;
            Scenery=_progress.Scenery;PlayerSlot=_progress.Slot; StartPhase=_progress.Phase; SinglePhase=_progress.Single; RetryMode=_progress.Retry;
        }
        protected override void BuildTimeline(SimTimeline timeline)
        {
            _attempt=new DsrRouteAttempt(_progress);
            if(_progress.Support!=null) EntityManager.SupportRun=new P2SupportRun(_progress.Support,PlayerSlot-1,EntityManager,Scheduler){Link=Session.LinkedRound,Course=_progress.Course};
            timeline.At(0,()=>GeneratePartyMembers(PlayerSlot,()=>{ Queue(_progress.AttemptStart,true); WatchPlayer(); }),"连练小队就位");
        }
        private void CheckPlayer()
        {
            var player=Party[PlayerSlot-1];
            ReportPracticeEntries("连练中本人倒地", player.IsActive && player.Entity.HP == 0
                ? new[] { PlayerSlot - 1 } : Array.Empty<int>());
        }
        private void WatchPlayer()
        {
            var scheduler=Scheduler;
            scheduler.ScheduleAfter(0.25,()=>
            {
                if(!Session.IsCurrentAttempt(scheduler)||Session.Result.HasValue) return;
                CheckPlayer();
                WatchPlayer();
            },"检查连练玩家是否倒地",false,scheduler.RootScope);
        }
        private void Queue(int index,bool first)
        {
            if(Session.Result.HasValue) return;
            var ticket=_attempt.Begin(index);
            int phase=DsrRoutePlan.PhaseOf(index);
            var support=EntityManager.SupportRun;
            if(_progress.Course!=null && (first||support.Phase!=phase)){
                bool reset=support.EnterPhase(phase);
                if(reset)_host.PlayerActions.ResetCooldowns();
                string mode=_progress.Course.ResetCooldowns?"换阶段重置冷却":"保留冷却";
                if(Session.LinkedRound!=null)Session.LinkedRound.CourseStatus=$"P{phase} / P7   ·   {mode}";
                GameChat.SendEcho($"［全程减奶 P{phase}］{mode}，本阶段 {_progress.Course.Plans[phase].Items.Count} 项技能安排。");
            }
            var preset=_progress.Chapter(index);
            var name=DsrRoutePlan.Heading(index,preset);
            if(_progress.ThroughP7 && _progress.Course==null && Session.LinkedRound!=null)
                Session.LinkedRound.CourseStatus=$"P{phase} / P7   ·   {name}";
            // 旧阶段退场会停止移动。等退场与联机同步完成，再用段间五秒让 AI 回中。
            if(!first && index==DsrRoutePlan.Final)
                P6双龙逻辑.RegroupForFinal(Party,PlayerSlot-1,Scheduler.ElapsedSeconds);
            var scheduler=Scheduler;
            var scope=_scope=scheduler.CreateScope(()=>Session.IsCurrentAttempt(scheduler)&&!Session.Result.HasValue);
            if(!first) GameChat.SendEcho("［绝龙诗连练］五秒后开始"+name+"，请留意本段起手提示。");
            scheduler.ScheduleAfter(first ? 0 : 5,()=>
            {
                if(_scope!=scope || Session.Result.HasValue) return;
                if (UseMoogleGuide && !first && index == DsrRoutePlan.First(2))
                    GameMarkers.PlaceWaymarks(DsrGuidePreset.MainArena);
                SetPhaseWeather(preset.Phase.Weather,1);
                GameInterop.Connection.RunInFrame(()=>
                {
                    lock(_musicGate)
                        if(Session.IsCurrentAttempt(scheduler)&&!Session.Result.HasValue&&_scope==scope)
                        {
                            if(Scenery==1 && phase!=7)ShowScenery(DsrStageScenery.For(index));
                            _restoreBgm=true;
                            _host.EnvironmentService.SetBgm(preset.Phase.BGM);
                        }
                });
                var child=_child=(SimLogicBase)Activator.CreateInstance(preset.SimLogicType,_host,preset);
                if(Scenery==1 && child is P1门神走位Logic knights)
                    knights.PrisonScene=()=>GameInterop.Connection.RunInFrame(()=>{
                        lock(_musicGate)if(_scope==scope && !scope.IsCancelled && Session.IsCurrentAttempt(scheduler) && !Session.Result.HasValue)
                            ShowScenery(DsrStageScenery.Prison);
                    });
                child.IsStage=true; child.Session=Session; child.Scheduler=scheduler; child.EntityManager=EntityManager;
                child.Random=new Random(unchecked(Session.RandomSeed*397^index));
                // Keep the chapter alive for late verdicts. The last eye row can have
                // two seconds of healing grace plus the transit window after the hit.
                double hold=EntityManager.SupportRun?.Link==null?0:
                    index==DsrRoutePlan.First(4)?2.5:_progress.EndsPhase(index)?1.2:0;
                child.FinishTimeline=()=>scheduler.ScheduleAfter(hold,()=>FinishSection(ticket,scope,child,scheduler.ElapsedSeconds),"结束"+name,false,scheduler.RootScope);
                child.LoadOptionsFrom(preset.Options);
                string progress=_progress.ThroughP7
                    ? $"P{phase} / P7" : $"第 {index-_progress.First+1}/{_progress.Last-_progress.First+1} 项";
                string attempt = Session.LinkedRound?.ChallengeStart != null
                    ? $"联机第 {Session.LinkedRound.Number} 轮" : $"第 {Session.AttemptNumber} 次";
                GameChat.SendEcho($"［绝龙诗连练 P{_progress.Phase} 起／{attempt}］{progress}　{name}");
                child.Start();
            },"准备"+name,false,scope);
        }
        private void FinishSection(DsrRouteAttempt.Ticket ticket,SimScheduleScope scope,SimLogicBase child,double since)
        {
            if(_scope!=scope || _child!=child || scope.IsCancelled || Session.Result.HasValue) return;
            // A late result must land on its own phase, before its actors are retired.
            if(_progress.Course!=null && _progress.EndsPhase(ticket.Index) && !EntityManager.SupportRun.PhaseComplete){
                if(Scheduler.ElapsedSeconds-since>8)
                    throw new InvalidOperationException("等待本阶段减奶汇总超时，请在房间内重开。");
                Scheduler.ScheduleAfter(.05,()=>FinishSection(ticket,scope,child,since),"等待减奶汇总",false,Scheduler.RootScope);
                return;
            }
            CheckPlayer();
            var next=_attempt.Finish(ticket,Session.Result.HasValue,()=>
            {
                EntityManager.RetireStage(scope,Scheduler.RootScope,child.ExitStage,Array.Empty<SimActor>());
                _scope=null; _child=null;
                EntityManager.ClearStageMarkers();
            });
            if(!next.HasValue) return;
            _progress.RecordCompleted(ticket.Index, child.PracticeMistakes + PracticeMistakes - _recordedRouteMistakes,
                child.PracticePersonalMistakes + PracticePersonalMistakes - _recordedPersonalMistakes);
            _recordedRouteMistakes = PracticeMistakes;
            _recordedPersonalMistakes = PracticePersonalMistakes;
            if(next.Value>=0)
            {
                if (Session.LinkedRound == null) Queue(next.Value,false);
                else Session.LinkedRound.WaitForChapter(Session,Scheduler,next.Value+1,()=>Queue(next.Value,false));
                return;
            }
            if(_progress.Course!=null)
                GameChat.SendEcho(EntityManager.SupportRun.CourseSummary());
            if(_progress.ThroughP7 && Session.LinkedRound!=null){
                // Wait for every machine to record P7 before the owner closes the round.
                Session.LinkedRound.WaitForChapter(Session,Scheduler,DsrRoutePlan.Final+2,CompleteRoute);
                return;
            }
            CompleteRoute();
        }

        private void CompleteRoute()
        {
            if(!Session.TrySetResult(SimSessionResult.Cleared)) return;
            GameChat.SendEcho(_progress.Completion());
            FinishTimeline();
        }
        internal override void OnTerminalFailure() => _child?.OnTerminalFailure();
        internal override bool HasPendingCleanup => _restoreBgm||_restoreScenery||EntityManager.HasStageMarkers||(_child?.HasPendingCleanup??false);
        protected override void OnStop()
        {
            var child=_child; _scope=null;
            try { child?.ExitStage(); _child=null; }
            finally
            {
                try { EntityManager.ClearStageMarkers(); }
                finally
                {
                    if((_restoreBgm||_restoreScenery) && Session.IsCurrentWorld && Session.Result!=SimSessionResult.ZoneChanged)
                        GameInterop.Connection.RunInFrame(()=>{
                            lock(_musicGate)
                            {
                                if(!Session.IsCurrentWorld || Session.Result==SimSessionResult.ZoneChanged || !_host.FirewallEnabled)return;
                                if(_restoreScenery)ShowScenery(DsrStageScenery.Knights,true);
                                if(_restoreBgm)_host.EnvironmentService.SetBgm(Session.InitialPhase.BGM);
                            }
                        });
                    _restoreScenery=false;_restoreBgm=false;
                }
            }
        }
    }
}
