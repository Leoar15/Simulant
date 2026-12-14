using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.M12s
{
    [SimTerritory(1327)]
    public static class Heavyweight
    {
        // 2/14 ACT 21:21:51.437 本体转场，80000001 4F12、8000001F 491。
        [PhaseSelectionOrder(2)]
        public static readonly PhaseData Body = new PhaseData("本体 · 林德布鲁姆",2,0x4F12,Array.Empty<ushort?>());
        internal static readonly WaymarkLayout Marks = WaymarkLayout.Center(100,100)
            .At("A",0,-11).At("B",11,0).At("C",0,11).At("D",-11,0)
            .At("1",8,-8).At("2",8,8).At("3",-8,8).At("4",-8,-8);
    }

    // 站位依据 https://docs.qq.com/doc/DUEVnSkFnU0hqdHRt
    [PhaseSelectionOrder(1)]
    internal sealed class M12Practice : SimPresetBase
    {
        public override string Name => "M12S 本体（一运传统式 · 四运盗火改）";
        public override string Author => "本地练习";
        public override int TerritoryId => 1327;
        public override int Level => 100;
        public override DateTime LastUpdated => new DateTime(2026,12,14);
        public override PhaseData Phase => Heavyweight.Body;
        public override WaymarkLayout Waymarks => Heavyweight.Marks;
        public override bool RestartOnWipe => true;
        public override Type SimLogicType => typeof(M12Logic);
        public override string Description => "4A1 标点，北为 A。一运传统看刀法，4 点 MT/D3、1 点 H2/D2、2 点 ST/D4、3 点 H1/D1。二运记影子，三运按红蓝换组，四运用盗火改。只练走位、引导和分工，部分步骤按指定站位判定。蓝圈提示本人的建议位置。失误打叉后继续，不考输出和减伤。";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            new ComboBoxOption<int>(nameof(M12Logic.Section),"练习段落",0,new Map<int>
            {
                [0]="本体全程 · 约 9 分 15 秒", [1]="一运 · 传统看刀与双重飞踢",
                [2]="二运 · 模仿细胞与时空重现", [3]="三运 · 变异细胞与魔力球",
                [4]="四运 · 盗火改到狂暴", [5]="四运后半 · 回岛踩塔到狂暴"
            }),
            new ComboBoxOption<int>(nameof(M12Logic.PlayerSlot),"本人位置",1,new Map<int>
            {
                [1]="MT", [2]="ST", [3]="H1", [4]="H2", [5]="D1", [6]="D2", [7]="D3", [8]="D4"
            }),
            new ComboBoxOption<int>(nameof(M12Logic.Guidance),"走位提示",2,new Map<int>
            {
                [2]="个人落点 + 横幅 + 聊天", [1]="横幅 + 聊天", [0]="仅聊天"
            },"所有模式都保留机制演出、判定和失误叉号。")
        };
    }

    internal sealed partial class M12Plan
    {
        internal static double Start(int section)
        {
            switch (section)
            {
                case 0: case 1: return 0;
                case 2: return 82;
                case 3: return 176;
                case 4: return 260;
                case 5: return 388.5;
                default: throw new ArgumentOutOfRangeException(nameof(section));
            }
        }
        internal static double End(int section) => section>=1 && section<=3 ? Start(section+1) : 556;
        internal static M12Plan Build(Random random,int self,int section)
        {
            var plan = new M12Plan(random,self) { LateStart = section==5 };
            double from=Start(section), until=End(section);
            if (section==0 || section==1) plan.Opening();
            if (section==0 || section==2) plan.Second();
            if (section==0 || section==3) plan.Third();
            if (section==0 || section==4 || section==5) plan.Finale();
            // 四运后半仍按整轮抽取早期点名，只跳过前半段的演出。
            plan.Nodes.RemoveAll(n=>n.Time<from || n.Time>until);
            return plan;
        }
    }

    internal sealed partial class M12Logic : SimLogicBase
    {
        [SimOption] public int PlayerSlot { get; set; }
        [SimOption] public int Section { get; set; }
        [SimOption] public int Guidance { get; set; }
        private readonly SimActor[] _actors = new SimActor[42];
        private SimActor _boss;
        private LiveView _view;
        private int Self => PlayerSlot-1;
        private static readonly Vector3 Offstage = new Vector3(100,200,0);
        public M12Logic(PluginHost host, SimPresetBase preset) : base(host,preset) {}

        internal static NetworkNpcSpawnSpec ActorSpec(int id)
        {
            bool boss=id==-1, helper=id>=8 && id<24, sphere=id>=24 && id<34;
            return new NetworkNpcSpawnSpec
            {
                BNpcBaseId=boss ? 19202u : helper ? 9020u : sphere ? (uint)(19205+(id-24)/2) : 19204u,
                BNpcNameId=boss || helper ? 14379u : sphere ? 14382u : 14380u,
                MaxHealthPoints=boss ? 131936161u : 18830000u,
                Level=100, Targetable=boss, EnemyListVisibility=boss, Heading=0,
                Pos=boss ? new Vector3(100,92.5f,0) : Offstage
            };
        }

        internal static int[] ActorIds(int section)
            => Enumerable.Range(0,42).Where(i=>i<24 || (i<34 ? section==0 || section==3 : section!=1 && section!=3)).ToArray();

        protected override void BuildTimeline(SimTimeline timeline)
        {
            var plan=M12Plan.Build(Random,Self,Section);
            timeline.At(0,()=>GeneratePartyMembers(PlayerSlot,()=>
            {
                var ids=ActorIds(Section);
                EnterArena();
                var ready=WhenAllActorsReady(ids.Length+1,()=>Scheduler.ScheduleAfter(1,()=>Begin(plan),"等待本体布景就绪"));
                EntityManager.SpawnNetworkBNpc(ActorSpec(-1),a=>{_boss=a; ready();},10);
                foreach (int id in ids)
                    EntityManager.SpawnNetworkBNpc(ActorSpec(id),a=>{_actors[id]=a; ready();},10);
            }),"准备本体小队与场地");
        }

        private void Begin(M12Plan plan)
        {
            EntityManager.SetPartyEnmity(_boss,100,92,3,3,5,5,4,4);
            EntityManager.SetCombatTarget(_boss);
            for (int slot=0;slot<8;slot++)
            {
                var p=M12Plan.P((slot%4-1.5f)*.85f,Section<=1 ? 2.5f+slot/4 : slot/4-.5f);
                Party[slot].Pos3D=new Vector3(p,0);
                Party[slot].Heading=(float)Math.PI;
            }
            double from=M12Plan.Start(Section), origin=Scheduler.ElapsedSeconds;
            _view=new LiveView(this,origin-from);
            _view.Say("M12S 本体　"+M12Plan.Roles[Self]+"　4A1 · 传统看刀 · 盗火改");
            var run=new SimTimeline();
            // LINQ 的稳定排序保留同一时刻的记忆、判定和清场顺序。
            foreach (var node in plan.Nodes.OrderBy(n=>n.Time))
                run.At(node.Time-from,()=>_view.Dispatch(node),node.Label);
            double finish=M12Plan.End(Section)-from;
            run.At(finish,()=>{
                if (Session.TrySetResult(SimSessionResult.Cleared))
                {
                    var text=PracticeCompletion("［M12S 本体］练习完成，本人无失误。");
                    _host.LogSim(text);
                    GameChat.SendEcho(text);
                }
            },"本体练习结算");
            run.At(finish+1.8,()=>FinishTimeline(),"收回本体布景");
            Scheduler.PlayAt(run,origin,origin);
        }

        protected override void OnStop()
        {
            try { _view?.Cleanup(); }
            finally { LeaveArena(); }
        }
        internal override bool HasPendingCleanup => _view!=null && VfxManager.HasEffect(_view);
    }
}
