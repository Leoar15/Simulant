using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(6.4)]
    internal sealed class P6双龙全程 : DsrPracticePreset
    {
        public override PhaseData Phase => U6a.P6;
        public override string Name => "P6 完整阶段（双龙全程或分段）";
        public override Type SimLogicType => typeof(P6双龙逻辑);
        public override string Description => "第一次冰火线换位消冰火，第二次保留属性吃反色俯冲。首毒 DPS → MT → ST → D1/D2 → 另一近战。前三传场中，四传北墙。";
        protected override string MoogleDescription => Description +
            "死亡顿悟时 MT 组北，ST 组南。可选切目标模拟修血。全程含邪念之炎、狂暴读条与转场三次伤害提示，不考实际输出、治疗或减伤。失误标叉后按原定分工继续。";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            new ComboBoxOption<bool>(nameof(DsrGuideLogic.UseMoogleGuide), "攻略", true,
                new Map<bool> { [true] = "莫古力" }),
            new ComboBoxOption<int>(nameof(P6双龙逻辑.PlayerSlot), "本人位置", 1, new Map<int> {
                [1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4" }),
            new ComboBoxOption<int>(nameof(P6双龙逻辑.Section), "练习段落", 0, new Map<int> {
                [0]="双龙全程至转场", [1]="一冰火线至一传", [2]="一传、邪念之炎至三传",
                [3]="三传、二冰火线至四传", [4]="四次传毒专项（压缩间隔）", [5]="转场三次全屏伤害提示" }),
            new ComboBoxOption<int>(nameof(P6双龙逻辑.FirstDps), "首毒", 0, new Map<int> {
                [0]="随机 DPS", [1]="D1", [2]="D2", [3]="D3", [4]="D4" }),
            new ComboBoxOption<int>(nameof(P6双龙逻辑.Balance), "死亡顿悟修血", 0, new Map<int> {
                [0]="队友自动修血", [1]="本人切目标协助修血" }, "手动时读条结束前选中血量较高的龙。按目标选择模拟，不计算伤害。")
        };
    }

    internal sealed partial class P6双龙逻辑 : P6DragonLogic
    {
        [SimOption] public int PlayerSlot { get; set; }
        [SimOption] public int Section { get; set; }
        [SimOption] public int FirstDps { get; set; }
        [SimOption] public int Balance { get; set; }
        private static readonly Vector2 Center = P6VowPlan.Center;
        private static readonly string[] Roles = { "MT", "ST", "H1", "H2", "D1", "D2", "D3", "D4" };
        private const float East = (float)(Math.PI / 2);
        private static Vector3 V(Vector2 p) => new Vector3(p, 0);
        private SimActor _white, _dark;
        private readonly SimActor[] _helpers = new SimActor[7];
        private readonly SimActor[] _orbs = new SimActor[9];
        private double _origin;
        private P6VowPlan _vow;
        private P6邪念之炎全程Logic _fire;
        private P6神圣之翼Logic _wings;
        private const ushort Vow = 0xB50, Immunity = 0xB51;
        private bool HasFire => Section == 0 || Section == 2;
        public P6双龙逻辑(PluginHost host, SimPresetBase preset) : base(host, preset) { }

        protected override void BuildTimeline(SimTimeline t) =>
            t.At(0, () => PrepareDragonParty(PlayerSlot, SpawnScene), "准备双龙全程小队");

        private void SpawnScene()
        {
            var ready = WhenAllActorsReady(2 + _helpers.Length + (HasFire ? _orbs.Length : 0),
                () => Scheduler.ScheduleAfter(.5, Begin, "双龙全程就绪"));
            void Spawn(uint id, uint name, Vector2 point, float heading, bool targetable, Action<SimActor> put)
            {
                EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec {
                    BNpcBaseId=id, BNpcNameId=name, Pos=V(point), Heading=heading,
                    Targetable=targetable, Level=90, MaxHealthPoints=10000000
                }, actor => { put(actor); ready(); });
            }
            Spawn(12612, 3458, new Vector2(78,100), East, true, a => _dark = a);
            Spawn(12613, 4954, new Vector2(122,100), -East, true, a => _white = a);
            if (HasFire)
                for (int i=0; i<_orbs.Length; ++i)
                {
                    int n=i;
                    Spawn(0x33B6, 3459, new Vector2(180,180), 0, false, a => _orbs[n]=a);
                }
            SpawnHelpers(_helpers, V(Center), ready);
        }

        private bool ContinueToP7 => (Session?.OptionsSnapshot as DsrRouteProgress)?.Course!=null;

        private void Begin()
        {
            _origin = Scheduler.ElapsedSeconds;
            if (Section <= 3)
            {
                P6WingCue.ShowPair(_dark,_white);
                EntityManager.SetPartyEnmity(_dark, false, 100, 60, 6, 3, 10, 3, 10, 3);
                EntityManager.SetPartyEnmity(_white, false, 60, 100, 3, 6, 3, 10, 3, 10);
            }
            for (int i=0; i<8; ++i)
                if (!IsStage || (i != PlayerSlot - 1 && !Party[i].IsRemoteParticipant))
                    Party[i].Pos = Center + new Vector2((i%4 - 1.5f)*.65f, i<4 ? -.8f : .8f);
            var tl = new SimTimeline();
            Append(tl);
            EntityManager.SupportRun?.Append(tl,8,73,_dark,this,179.95,_white);
            if(EntityManager.SupportRun!=null && !ContinueToP7)
                tl.At(180.2,()=>GameChat.SendEcho("［减奶］P6 评分已结束，转场三次伤害在 P7 减奶预设中检查。"),"转场说明");
            Scheduler.PlayAt(tl, _origin, _origin);
        }

        private T Share<T>(T part) where T : DsrGuideLogic
        {
            part.IsStage = true;
            part.PracticeOwner = this;
            part.Session = Session;
            part.Scheduler = Scheduler;
            part.EntityManager = EntityManager;
            part.Random = Random;
            part.UseMoogleGuide = true;
            return part;
        }

        // 共用场地和队员。以双龙出现为零点，分段截入时保留同一时间轴的相对间隔及疫苗剩余时间。
        internal void Append(SimTimeline tl)
        {
            _vow = new P6VowPlan(FirstDps == 0 ? Random.Next(4, 8) : FirstDps + 3);
            if (Section == 5)
            {
                AddTransition(tl, 0);
                return;
            }
            if (Section == 4)
            {
                AddRelayDrill(tl);
                return;
            }
            double offset = Section == 2 ? 56 : Section == 3 ? 124 : 0;
            double[] times = { 29, 62.97, 97.03, 131.06, 165.10 };
            for (int i=0; i<times.Length; ++i) times[i] -= offset;
            _wings = Share(new P6神圣之翼Logic(_host, _preset) { PlayerSlot=PlayerSlot });
            _wings.Attach(_white, _dark, _helpers);
            if (Section <= 1)
            {
                tl.At(0, () =>
                {
                    MoveTeam(i => Center + new Vector2((i%2 == 0 ? -1 : 1)*(i<2 ? 12 : 8), i/2-1.5f), 8);
                    GameChat.SendEcho("［双龙］MT、H1、D1、D3 打西侧邪龙，ST、H2、D2、D4 打东侧圣龙。双龙血差控制在 3% 以内。");
                }, "双龙分组");
                AddTankAttacks(tl, 8.47, 11.58, 24.82, 27.94);
                AddBreaths(tl, 14.65, false);
                AddInitial(tl, times, 22.05);
                AddStacks(tl, 32.17, true);
                tl.At(41.5, () =>
                {
                    _dark.SetTargetable(false);
                    _dark.Entity.DisableDraw();
                }, "邪龙起飞");
                _wings.AddRound(tl, 45.98, true);
            }
            else
            {
                int previous = Section == 2 ? 0 : 2;
                tl.At(0, () => RestoreRelay(previous, times), "还原截入时的毒和疫苗");
            }
            if (Section != 3)
            {
                AddTankAttacks(tl, 59.8-offset, 62.92-offset);
                AddPass(tl, 1, times, Math.Max(.15, 54.85 - offset));
            }
            if (Section == 1)
            {
                FinishAt(tl, times[1] + 1);
                return;
            }
            if (HasFire)
            {
                double start = 66.08 - offset;
                tl.At(times[1] + .1, () => MoveTeam(i => Center + new Vector2((i%4-1.5f)*.6f, i<4 ? -.6f : .6f), start),
                    "一传后集合");
                _fire = Share(new P6邪念之炎全程Logic(_host, _preset) { PlayerSlot=PlayerSlot, Guidance=1 });
                _fire.Attach(_white, _dark, _helpers, _orbs, _origin + start);
                _vow.SecondSide = _fire.ReturnSide;
                var fire = new SimTimeline();
                _fire.Append(fire);
                tl.At(start, fire);
                AddTankAttacks(tl, 95.09-offset, 98.21-offset);
                AddPass(tl, 2, times, start + P6WrothPlan.Flames + .02);
                AddStacks(tl, 101.37 - offset, false);
                _wings.AddRound(tl, 114.05 - offset, false);
            }
            AddPass(tl, 3, times, Math.Max(.15, 122.75 - offset));
            if (Section == 2)
            {
                FinishAt(tl, times[3] + 1);
                return;
            }
            AddTankAttacks(tl, 132.1-offset);
            AddBreaths(tl, 135 - offset, true);
            AddPass(tl, 4, times, 161.80 - offset);
            if (Section == 3)
            {
                FinishAt(tl, times[4] + 1);
                return;
            }
            tl.At(162.94, () =>
            {
                foreach (var dragon in new[] { _dark, _white })
                    dragon.Cast(0x6D21, target:dragon, castTime:24.7f, executeOnFinish:false);
                GameChat.SendEcho("［绝命怒嚎］D1、D2 四传后再向南集合。准备击破双龙。");
            }, "绝命怒嚎读条");
            tl.At(165.35, () => MoveTeam(i => Center + new Vector2(i%4-1.5f, 11+i/4), 172), "四传后南侧集合");
            AddTransition(tl, 180, ContinueToP7);
        }

        // 只在两龙同时在场且不读条的空档播放普攻。准备二冰火前的一组按攻略顺序插入。
        private void AddTankAttacks(SimTimeline tl, params double[] times)
        {
            foreach (var time in times)
            {
                tl.At(time, () => _dark.ExecuteActionEffect(0x6D2Au, Party[0], East, new[]{Party[0]}, 1, 0, false), "邪龙普攻");
                tl.At(time+.04, () => _white.ExecuteActionEffect(0x6D22u, Party[1], -East, new[]{Party[1]}, 1, 0, false), "圣龙普攻");
            }
        }

        private void MoveTeam(Func<int,Vector2> point, double hit)
        {
            for (int i=0; i<8; ++i)
                if (i != PlayerSlot-1)
                    Party[i].MoveForMechanic(SimPosition.Ellipse(point(i), .04f), _origin+hit-.03, _origin+hit+.2, urgent:true);
        }

        private void FinishAt(SimTimeline tl, double at)
        {
            if (Section != 5)
                tl.Repeat(.2, .2, (int)(Math.Min(at,180)*5)-1, _ =>
                    ReportPracticeEntries("双龙场界", P6BreathPlan.Slots.Where(i => P6BreathPlan.Outside(Party[i].JudgementPosition))),
                    "检查双龙场界");
            tl.At(at, () =>
            {
                if (Section != 0 && Section != 5) ClearRelay();
                if (!IsStage) Session.TrySetResult(SimSessionResult.Cleared);
                GameChat.SendEcho(PracticeCompletion("［双龙］所选段落练习完成。"));
            }, "双龙练习计分");
            tl.At(at+1.5, () => FinishTimeline(), "结束双龙练习");
        }

        protected override bool HasDragonEffects => _fire?.HasPendingCleanup == true || _wings?.HasPendingCleanup == true;
        protected override void ClearDragonEffects()
        {
            try { _fire?.ExitStage(); }
            finally
            {
                try { _wings?.ExitStage(); }
                finally { ClearBreaths(); }
            }
        }
    }
}
