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

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(5.19)]
    internal sealed class P5死刻全程 : DsrPracticePreset
    {
        public override PhaseData Phase => U6a.P5;
        public override string Name => "P5 死刻全程（排位引圈至双眼击退）";
        protected override string MoogleDescription => "以斧骑为北，从左到右排 MT、ST、H1、H2、D1、D2、D3、D4。死宣向前，无标向后。击退时避开骑神与场边龙眼的双凝视。断链、踩白圈后接八陨石转火、古代爆震、天踵和三次顺劈，直至骑神求饶。检查走位及目标，血量按时间演示。";
        public override string Description => "从死刻读条练到断链、分散和死亡宣告解除。采用 Mana 的 Komazou 解法，斧骑为北，自西向东排 MT ST D1 D2 D3 D4 H1 H2。无死宣引四圈，有死宣回收实际留下的圈。练习三道固定冲锋、五震、百雷、旋风、双眼和手柄击退。圆点名要求两名外侧死宣成功引导。凝视失误标记后继续，省略后续陨石和输出。";
        public override Type SimLogicType => typeof(P5死刻全程逻辑);
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase> {
            GuideOption(),
            new ComboBoxOption<int>(nameof(P5死刻全程逻辑.PlayerSlot),"自身岗位",1,new Map<int>{
                [1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"}),
            new ComboBoxOption<int>(nameof(P5死刻全程逻辑.MyDoom),"自身死宣",0,new Map<int>{
                [0]="随机",[1]="有死亡宣告",[2]="无死亡宣告"}),
            new ComboBoxOption<int>(nameof(P5死刻全程逻辑.ShowDirection),"个人站位提示",0,new Map<int>{
                [0]="关闭，自行排位读标",[1]="开启，提示分组及后半方向"})
        };
    }

    internal sealed class P5死刻全程逻辑 : P5死刻锁链逻辑
    {
        public P5死刻全程逻辑(PluginHost host, SimPresetBase preset) : base(host,preset) {}
        protected override bool Full => true;
        [SimOption] public int MyDoom { get; set; }
        protected override int ForceDoom => MyDoom;
    }

    internal partial class P5死刻锁链逻辑
    {
        protected virtual bool Full => false;
        protected virtual int ForceDoom => 0;
        private int _quarter,_bossOctant,_eyeOctant;
        private bool _eyeOpen;
        private SimActor _warrior,_thordan,_wings,_eyeSource;
        private readonly SimActor[] _lines=new SimActor[3];
        private readonly Vector2[] _twist=new Vector2[8],_captured=new Vector2[4];
        private readonly EventObject[] _winds=new EventObject[8];
        private static readonly string[] Cardinals={"北","东","南","西"};
        private int Rank(int t) => UseMoogleGuide ? FullDothPlan.MoogleLane(_slots,t) : FullDothPlan.Lane(_slots,t);
        private Vector2 QueueSpot(int t) => UseMoogleGuide ? FullDothPlan.MoogleConga(_quarter,_slots[t]) : FullDothPlan.Conga(_quarter,_slots[t]);
        private Vector2 CircleBaitSpot(int t) => UseMoogleGuide ? FullDothPlan.MoogleBait(_quarter,t<4,Rank(t)) : FullDothPlan.Bait(_quarter,t<4,Rank(t));
        private Vector2 SpreadSpot(int t)
        {
            int lane=Rank(t);
            return FullDothPlan.Spread(_quarter,FullDothPlan.UsesSouthRoute(t<4,lane,UseMoogleGuide),lane);
        }
        private Vector2 SourceEye => FullDothPlan.Bearing(45*_eyeOctant,40);
        private Vector2 SourceBoss => FullDothPlan.Bearing(45*_bossOctant,25);
        // 968 的八个 sgbg_r1fz_a2_gimk2 场地组从正北顺时针排列，眼在场地平面上方 6.5 米。
        private const uint FirstEyeLayout = 8600159;
        private uint EyeLayout => FirstEyeLayout+(uint)_eyeOctant;
        private Vector3 EyePosition => new Vector3(SourceEye,6.5f);
        private float EyeHeading => FullDothPlan.Heading(DothPlan.Center-SourceEye);
        private void ChooseGazeSources()
        {
            _bossOctant=Random.Next(8);
            _eyeOctant=(_bossOctant+3+Random.Next(3))%8;
        }
        private void PrepareEyeSource(Action ready)
        {
            // 预先清除上次练习的眼，避免同一帧对选中的组先隐藏再显示。
            try
            {
                GameInterop.Connection.RunInFrame(() => {
                    var env=_host.EnvironmentService;
                    if(!CanShowDoth || !env.TryReadCurrent(out var scene) || scene.TerritoryId!=968)return;
                    for(int i=0;i<scene.SlotCount;i++)
                    {
                        uint layout=scene.MapEffects.GetItem(i).LayoutId;
                        if(layout>=FirstEyeLayout && layout<FirstEyeLayout+8)
                            env.RestoreMapEffect(scene.Director,(uint)i,4);
                    }
                });
            }
            catch(Exception ex){_host.LogWarning("死刻龙眼初始状态设置失败："+ex.Message);}
            Dummy(EyePosition,EyeHeading,a=>{_eyeSource=a;ready();});
        }

        private void PrepareFullActors()
        {
            _quarter=Random.Next(4);
            ChooseGazeSources();
            _slots=UseMoogleGuide ? FullDothPlan.AssignMoogle(Random,PlayerSlot-1,ForceDoom) :
                FullDothPlan.Assign(Random,PlayerSlot-1,ForceDoom);
            _mirror=UseMoogleGuide || Random.Next(2)==0;
            var ready=WhenAllActorsReady(UseMoogleGuide ? 18 : 9,()=>Scheduler.ScheduleAfter(0.4,BeginFull,"死刻演员就绪"));
            var waiting=new Vector2(100,150);
            if(UseMoogleGuide) PrepareMeteors(waiting,ready);
            Spawn(12602,3639,waiting,a=>_knight=a,ready);Spawn(12603,3642,waiting,a=>_mage=a,ready);
            Spawn(12611,3632,DothPlan.Center,a=>_thordan=a,ready);Spawn(12637,3641,waiting,a=>_warrior=a,ready);
            Spawn(12630,3983,waiting,a=>_lines[0]=a,ready);Spawn(12592,3633,waiting,a=>_lines[1]=a,ready);
            Spawn(12646,3984,waiting,a=>_lines[2]=a,ready);Spawn(12631,11314,waiting,a=>_wings=a,ready);
            PrepareEyeSource(ready);
        }
        private static void PlaceFullNpc(SimActor actor,Vector2 p)
        {
            actor.Pos=p; actor.FaceNetwork(FullDothPlan.Heading(DothPlan.Center-p));
        }
        private void BeginFull()
        {
            // A shared stage starts where the last stage ended. Give the player time to reach the conga;
            // no player teleport after entry, including at the PlayStation transition.
            if(!IsStage) for(int t=0;t<8;t++) Actor(t).Pos=DothPlan.Center;
            GuideEcho(UseMoogleGuide ? "［莫古力死刻］以第一名斧骑为北，横排 MT ST H1 H2 D1 D2 D3 D4。死宣往北一步，白圈往南一步。" :
                "［死刻］斧骑为北，往其面前东西排队。左起 MT ST D1 D2 D3 D4 H1 H2；死宣靠南，无死宣靠北。");
            var tl=new SimTimeline();
            tl.At(0,()=>_thordan.Cast(0x6B92u,target:_thordan,castTime:3.7f,executeOnFinish:false),"死刻读条");
            tl.At(FullDothPlan.Death,()=>_thordan.ExecuteActionEffect(0x6B92u,_thordan),"死刻");
            tl.At(8.60,()=>{
                PlaceFullNpc(_thordan,SourceBoss);PlaceFullNpc(_warrior,FullDothPlan.At(_quarter,0,-9));
                PlaceFullNpc(_wings,FullDothPlan.Bearing(90*_quarter+270,23));
                for(int i=0;i<3;i++)PlaceFullNpc(_lines[i],FullDothPlan.Bearing(90*_quarter+60*i,23));
                for(int t=0;t<8;t++)MoveBot(t,QueueSpot(t),2,3.15);
                BlindCue("［死刻］斧骑出现在地图"+Cardinals[_quarter]+"侧");
                if(ShowDirection!=0)GuideEcho("［死刻］本次以地图"+Cardinals[_quarter]+"为北。");
            },"斧骑与冲锋阵形");
            tl.At(FullDothPlan.Storm,()=>_thordan.ExecuteActionEffect(0x6B94u,_thordan,0,Enumerable.Range(0,4).Select(Actor),8),"死亡风暴");
            tl.At(FullDothPlan.Dooms,()=>{
                for(int t=0;t<8;t++){
                    if(t<4)Actor(t).SetStatus((ushort)2976,26,source:_knight);
                    var p=QueueSpot(t)+FullDothPlan.Turn(new Vector2(0,(t<4)==UseMoogleGuide?-1.6f:1.6f),_quarter);
                    MoveBot(t,p,.55,1.0);
                }
                int me=Array.IndexOf(_slots,PlayerSlot-1);
                BlindCue(DsrBlindIdentity.Doom(_slots,PlayerSlot-1,UseMoogleGuide));
                if(ShowDirection!=0)GuideEcho("［死刻］你在"+(me<4?"死宣":"无死宣")+"组，从相对西向东数第"+(Rank(me)+1)+"人。");
            },"四人死亡宣告");
            tl.At(12.85,()=>RouteFull(0,4,9),"八人分散引导");
            tl.At(13.14,()=>_warrior.Cast(0x63D5u,target:_warrior,castTime:4.0f,executeOnFinish:false),"地震起手");
            tl.At(15.01,()=>{
                for(int i=0;i<3;i++)_lines[i].Cast(FullDothPlan.LinesId[i],target:_lines[i],omenHeading:_lines[i].Heading,castTime:5.7f,executeOnFinish:false);
                _wings.Cast(0x6B95u,target:_wings,castTime:5f,executeOnFinish:false);
                _thordan.Cast(0x63CCu,target:_thordan,castTime:5.4f,executeOnFinish:false);
            },"三条固定冲锋与百雷读条");
            tl.At(20.712,()=>_thordan.ExecuteActionEffect(0x63CCu,_thordan),"百雷源");
            for(int i=0;i<5;i++){int wave=i;tl.At(FullDothPlan.Quakes[i],()=>FullQuake(wave),"地震第"+(i+1)+"圈");}
            tl.At(FullDothPlan.Lines,FullLines,"三线与旋风位置快照");
            tl.At(FullDothPlan.White,FullWhite,"四名无死宣白圈位置快照");
            tl.At(FullDothPlan.Thunder,FullThunder,"八人百雷判定");
            tl.At(21.26,()=>RouteFull(1,1.35,1.8),"收一步避旋风和三震");
            tl.At(22.08,()=>{
                for(int t=0;t<8;t++)_winds[t]=EntityManager.SpawnEObj((ushort)(20+t),0x1E8910u,new Vector3(_twist[t],0));
            },"显示旋风");
            tl.At(22.68,()=>{foreach(var e in _winds)e?.SetSharedTimelineState(1);},"旋风效果");
            tl.Repeat(FullDothPlan.TwistArm,.08,55,_=>TouchFullWinds(),"旋风触碰");
            tl.At(22.96,()=>RouteFull(2,1.6,1.90),"避第四震");
            AddDoubleGaze(tl);
            tl.At(24.85,()=>RouteFull(3,3.8,4.4),"外侧死宣引圆，内侧与无死宣回场心");
            tl.At(FullDothPlan.TwistEnd,()=>{for(int i=0;i<_winds.Length;i++)if(_winds[i]!=null){EntityManager.Delete(_winds[i]);_winds[i]=null;}},"旋风散去");
            tl.At(FullDothPlan.Tail,StartTail,"接入锁链后半，沿用同批队员与实放白圈");
            tl.At(27.50,()=>{PlaceFullNpc(_knight,DothPlan.Center); PlaceFullNpc(_mage,FullDothPlan.Bearing(90*_quarter+90,9));},"击退骑士入场");
            tl.Repeat(0.5,.1,310,_=>CheckDothBoundary(),"前段场边检测");
            if(UseMoogleGuide) AddMoogleMeteors(tl);
            EntityManager.SupportRun?.Append(tl,36,56,_thordan,this,91.6);
            Play(tl);
        }
        private void RouteFull(int step,double arrive,double hold)
        {
            for(int t=0;t<8;t++){
                int lane=Rank(t);
                bool south=FullDothPlan.UsesSouthRoute(t<4,lane,UseMoogleGuide);
                var target=step==0?SpreadSpot(t):step==3?CircleBaitSpot(t):FullDothPlan.Evade(_quarter,south,lane,step-1);
                MoveBot(t,target,arrive,hold);
            }
        }
        private void FullQuake(int wave)
        {
            var hits=Enumerable.Range(0,8).Where(t=>FullDothPlan.QuakeHits(_quarter,wave,Actor(t).JudgementPosition)).ToArray();
            _warrior.ExecuteActionEffect(0x63D6u+(uint)wave,_warrior,0,hits.Select(Actor),8);
            if(hits.Length>0)Report("五连震",string.Join("、",hits.Select(t=>Slots[_slots[t]]))+"踩中第"+(wave+1)+"震。",hits);
        }
        private void FullLines()
        {
            for(int t=0;t<8;t++)_twist[t]=Actor(t).JudgementPosition;
            for(int i=0;i<3;i++){
                var hits=Enumerable.Range(0,8).Where(t=>FullDothPlan.LineHits(_quarter,i,_twist[t])).ToArray();
                _lines[i].ExecuteActionEffect(FullDothPlan.LinesId[i],_lines[i],_lines[i].Heading,hits.Select(Actor),8);
                if(hits.Length>0)Report("冲锋",string.Join("、",hits.Select(t=>Slots[_slots[t]]))+"站在冲锋范围内。",hits);
            }
        }
        private void FullWhite()
        {
            _wings.ExecuteActionEffect(0x6B95u,_wings);
            for(int t=4;t<8;t++){
                int pool=FullDothPlan.LaneTask[Rank(t)];var at=Actor(t).JudgementPosition;
                _captured[pool]=at;
                Dummy(new Vector3(at,0),0,a=>{a.Cast(0x6B96u,target:a,omenPosition:new Vector3(at,0),castTime:9.7f);
                    Scheduler.ScheduleAfter(10.2,()=>EntityManager.Delete(a),"回收白圈读条实体");});
            }
        }
        private void FullThunder()
        {
            var offenders=new HashSet<int>();
            for(int t=0;t<8;t++){
                var hit=Enumerable.Range(0,8).Where(k=>FullDothPlan.ThunderHits(Actor(t).JudgementPosition,Actor(k).JudgementPosition)).ToArray();
                _thordan.ExecuteActionEffect(0x63CDu,Actor(t),0,hit.Select(Actor),8);
                foreach(int k in hit.Where(k=>k>t)) {
                    float a=Vector2.Distance(Actor(t).JudgementPosition,SpreadSpot(t));
                    float b=Vector2.Distance(Actor(k).JudgementPosition,SpreadSpot(k));
                    if(a>=b-.25f)offenders.Add(t); if(b>=a-.25f)offenders.Add(k);
                }
            }
            if(offenders.Count>0)Report("百雷","队员的百雷范围重叠。",offenders);
        }
        private void TouchFullWinds()
        {
            ReportPracticeEntries("死刻·旋风",Enumerable.Range(0,8).Where(t=>Enumerable.Range(0,8).Any(w=>_winds[w]!=null && FullDothPlan.TwistHits(Actor(t).JudgementPosition,_twist[w]))).Select(t=>_slots[t]));
        }
        private void AddDoubleGaze(SimTimeline tl)
        {
            double start = Full ? 0 : FullDothPlan.Tail;
            void Add(double time,Action action,string name) => tl.At(Math.Max(0,time-start),action,name);
            Add(24.81,OpenFullEye,"龙眼出现");
            Add(29.14,()=>_thordan.Cast(0x63D0u,target:_thordan,castTime:3.7f,executeOnFinish:false),"双眼读条");
            Add(FullDothPlan.GazeSource,()=>_thordan.ExecuteActionEffect(0x63D0u,_thordan),"龙眼之邪源");
            Add(33.82,()=>{for(int t=0;t<8;t++)if(_slots[t]!=PlayerSlot-1)Actor(t).FaceNetwork(FullDothPlan.SafeHeading(Actor(t).Pos,SourceBoss,SourceEye));},"队友避开双眼");
            Add(34.22,FlashFullEye,"龙眼闪光");
            Add(FullDothPlan.Gaze,FullGazes,"骑神与场外龙眼双凝视");
            Add(35.16,CloseFullEye,"龙眼消退");
        }
        private void FullGazes()
        {
            for(int i=0;i<2;i++){
                var pos=i==0?SourceBoss:SourceEye;var source=i==0?_thordan:_eyeSource;
                var hit=Enumerable.Range(0,8).Where(t=>FullDothPlan.Sees(Actor(t).JudgementPosition,Actor(t).JudgementHeading,pos)).ToArray();
                source.ExecuteActionEffect(i==0?0x63D1u:0x63D2u,source,0,hit.Select(Actor),8);
                if(hit.Length>0)Report("双凝视",string.Join("、",hit.Select(t=>Slots[_slots[t]]))+"看向了"+(i==0?"骑神":"场外龙眼")+"。",hit);
            }
        }
        private bool _restoreEyeScene, _eyeVfx;
        private readonly object _eyeOwner = new object();
        private static readonly string[] EyeDirections={"北","东北","东","东南","南","西南","西","西北"};
        private bool CanShowDoth => DsrStageScenery.CanApply(_host.ZoneService.IsInSimulatedTerritory,
            _host.FirewallEnabled,Session.IsCurrentWorld && Session.Result!=SimSessionResult.ZoneChanged,
            _host.ZoneService.ContentDirectorId);

        private void SetDothScenery(DsrStageScenery scene)
        {
            if (!CanShowDoth || Party.Count<8 || !Party[PlayerSlot-1].IsActive) return;
            try
            {
                GameInterop.Connection.RunInFrame(() => {
                    if (!CanShowDoth) return;
                    var director=_host.ZoneService.ContentDirectorId;
                    _restoreEyeScene=scene==DsrStageScenery.Wrath;
                    scene.Show((cmd,a,b)=>Party[PlayerSlot-1].ActorControlSelf(ActorControlCategory.DirectorUpdate,director,cmd,a,b));
                });
            }
            catch(Exception ex){_host.LogWarning("死刻布景切换失败："+ex.Message);}
        }

        // 场地槽位随场景变化。只向对应眼的槽位发包，缺槽或客户端未播放时直接按布局 ID 驱动同一组。
        private bool PlayEyeTimeline(ushort mask, Action playPacket)
        {
            bool played=false;
            try
            {
                GameInterop.Connection.RunInFrame(() => {
                    var env=_host.EnvironmentService;
                    if(!CanShowDoth || !env.TryReadCurrent(out var scene) || scene.TerritoryId!=968)return;
                    if(_eyeOctant<scene.SlotCount && scene.MapEffects.GetItem(_eyeOctant).LayoutId==EyeLayout)
                    {
                        playPacket();
                        var state=env.ReadSceneAnimationPlayback(scene,new (int? Index,uint LayoutId)[]{(_eyeOctant,EyeLayout)})?[0];
                        played=(state?.Playing & mask)>0 || state?.LastStarted==mask;
                    }
                    if(!played) played=env.ApplySceneAnimation(scene,null,EyeLayout,mask);
                });
            }
            catch(Exception ex){_host.LogWarning("死刻龙眼场地动画失败："+ex.Message);}
            return played;
        }
        private void ShowEyeVfx(string file)
        {
            try
            {
                _eyeVfx=true;
                VfxManager.ShowGroundEffect("bg/ffxiv/roc_r1/common/vfx/eff/"+file,EyePosition,EyeHeading,_eyeOwner);
            }
            catch(Exception ex){_host.LogWarning("死刻龙眼特效失败："+ex.Message);}
        }
        private void OpenFullEye()
        {
            bool native=false;
            if(CanShowDoth){
                _eyeOpen=true;
                native=PlayEyeTimeline(0x2,()=>PlayMapEffect((uint)_eyeOctant,0x2,0x1));
                if(!native)ShowEyeVfx("b2418eyen_h1.avfx");
            }else if(!EntityManager.BlindPractice)return;
            var cue="［死刻双凝视］按地图方向，场边龙眼在"+EyeDirections[_eyeOctant]+"，骑神在"+EyeDirections[_bossOctant]+"。";
            if(EntityManager.BlindPractice)
            {
                // 单练锁链从龙眼已出现的时刻开始，把初始状态与两处凝视合到同一条横幅。
                var status=Full?"":DsrBlindIdentity.DoomGroup(Array.IndexOf(_slots,PlayerSlot-1))+" · ";
                BlindCue($"［死刻］{status}场边龙眼在{EyeDirections[_eyeOctant]} · 骑神在{EyeDirections[_bossOctant]}（地图方向）");
            }
            else if(!native || ShowDirection!=0)GameChat.SendEcho(cue);
        }
        private void FlashFullEye()
        {
            if(!_eyeOpen || !CanShowDoth)return;
            if(!PlayEyeTimeline(0x10,()=>PlayMapEffect((uint)_eyeOctant,0x10,0x1)))
                ShowEyeVfx("b2418eyen1_h1.avfx");
        }
        private void CloseFullEye()
        {
            if(_eyeOpen && CanShowDoth) PlayEyeTimeline(0x40,()=>PlayMapEffect((uint)_eyeOctant,0x40,0x20));
            _eyeOpen=false;
            if(_eyeVfx)
            {
                try { VfxManager.Remove(_eyeOwner); _eyeVfx=false; }
                catch(Exception ex){_host.LogWarning("死刻龙眼特效回收失败："+ex.Message);}
            }
        }
        internal override bool HasPendingCleanup => _eyeOpen || _eyeVfx || _restoreEyeScene || _meteorGauge;
        protected override void OnStop()
        {
            CloseFullEye();
            if(_restoreEyeScene)
            {
                // 退场后小队会被释放，跨世界或失去演员时也不能持有无从重试的布景。
                _restoreEyeScene=false;
                SetDothScenery(DsrStageScenery.Knights);
            }
            ReleaseMeteorGauge();
            base.OnStop();
        }
        internal override void OnTerminalFailure(){CloseFullEye();ReleaseMeteorGauge();base.OnTerminalFailure();}
    }
}
