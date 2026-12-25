using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Tea = Simulant.Content.U5a.U5a;

namespace Simulant.Content.UltimateRoutes
{
    [SimTerritory(733)]
    [PhaseSelectionOrder(0.5)]
    internal sealed class CoilCourse : UltimatePreset
    {
        public CoilCourse() : base(733,"绝巴哈",Bahamut.Build,Vector2.Zero,22) { }
        protected override string Summary => "双塔尼亚、奈尔、巴哈六连、双体、金巴哈。三枚拘束器参考点依次在西北、东北和南。";
    }

    [SimTerritory(777)]
    [PhaseSelectionOrder(0.5)]
    internal sealed class UltimaCourse : UltimatePreset
    {
        public UltimaCourse() : base(777,"绝神兵",Ultima.Build,Layout.C,19.5f) { }
        protected override string Summary => "风神、火神、土神、极限技转场、究极神兵至狂暴。练习觉醒和极限技的顺序及走位。";
    }

    [PhaseSelectionOrder(0.5)]
    internal sealed class AlexanderCourse : UltimatePreset
    {
        public AlexanderCourse() : base(887,"绝亚",Alexander.Build,Layout.C,20) { }
        protected override string Summary => "活水、一运、双体、时停与时空潜行、二运、神圣审判和完美亚历山大。麻将沿用 1256 与 09STOP，强制移动按提示手动跑。";
    }

    internal sealed class RouteSettings
    {
        internal readonly int Slot, Start, Mode, Guidance;
        internal RouteSettings(int slot,int start,int mode,int guidance)
        {
            Slot=slot; Start=start; Mode=mode; Guidance=guidance;
        }

        internal int End(Stage[] stages)
        {
            if(Start<0 || Start>=stages.Length || Slot<1 || Slot>8 ||
                Mode<0 || Mode>2 || Guidance<0 || Guidance>2)
                throw new InvalidOperationException("连练选项失效，请重新选择。");
            if(Mode==0) return stages.Length-1;
            int end=Start;
            if(Mode==1)
                while(end+1<stages.Length && stages[end+1].Phase==stages[Start].Phase)end++;
            return end;
        }
    }

    internal abstract class UltimatePreset : SimPresetBase
    {
        public override int TerritoryId {get;}
        public override int Level => TerritoryId==887 ? 80 : 70;
        public override string Name => ShortName + " · 全程连练（可分段）";
        public override string Author => "仿生石 · 走位练习";
        public override DateTime LastUpdated => new DateTime(2026,12,25);
        public override Type SimLogicType => typeof(UltimateLogic);
        public override PhaseData Phase => TerritoryId==887 ? Tea.P1 : PhaseData.TerritoryDefaults;
        public override bool RestartOnWipe => false;
        public override WaymarkLayout Waymarks => Marks(null);
        protected abstract string Summary {get;}
        public override string Description => Summary +
            " 七位队友按分工跑位，失误标叉后继续。默认从开场练至狂暴，数字 4 标出你的下一站。"+
            (TerritoryId==887 ? "两段麻将请看号码和分工提示。" : "")+
            "按固定进度推进，不考核输出、治疗量、资源及过场操作。";
        internal readonly string ShortName;
        internal readonly Vector2 Center;
        internal readonly float Radius;
        internal readonly Func<Random,Stage[]> Build;
        private readonly ComboBoxOption<int> _slot, _start, _mode, _guidance;
        private readonly int[] _phases;
        public override List<SimOptionBase> Options {get;}

        protected UltimatePreset(int id,string label,Func<Random,Stage[]> build,Vector2 center,float radius)
        {
            TerritoryId=id; ShortName=label; Build=build; Center=center; Radius=radius;
            var roles=new Map<int>();
            for(int i=0;i<8;i++)roles[i+1]=Layout.Role(i);
            var entries=new Map<int>();
            var stages=build(new Random(0));
            _phases=stages.Select(s=>s.Phase).ToArray();
            for(int i=0;i<stages.Length;i++)entries[i]=stages[i].Title;
            _slot=new ComboBoxOption<int>("PlayerSlot","本人岗位",1,roles);
            _start=new ComboBoxOption<int>("StartChapter","从哪里开始",0,entries);
            _mode=new ComboBoxOption<int>("CourseMode","练到哪里",0,new Map<int> {
                [0]="一路练到最终狂暴",[1]="本阶段结束",[2]="仅当前片段"
            });
            _guidance=new ComboBoxOption<int>("Guidance","个人引导",2,new Map<int> {
                [2]="分工提示与 4 标落点",[1]="分工提示，不移动标点",[0]="只报机制与点名"
            });
            Options=new List<SimOptionBase>{_slot,_start,_mode,_guidance};
        }
        internal override object CaptureOptions(PluginHost host)
            => new RouteSettings(_slot.GetValue(),_start.GetValue(),_mode.GetValue(),_guidance.GetValue());
        internal PhaseData EnvironmentFor(int phase)
        {
            if(TerritoryId!=887)return PhaseData.TerritoryDefaults;
            switch(phase)
            {
                case 2: return Tea.P2;
                case 3: return Tea.P3;
                case 4: return Tea.P4;
                default: return Tea.P1;
            }
        }
        internal override PhaseData GetInitialPhase(object snapshot) =>
            snapshot is RouteSettings cfg ? EnvironmentFor(_phases[cfg.Start]) : Phase;
        internal override IReadOnlyList<ushort?> GetInitialMapEffects(object snapshot) =>
            GetInitialPhase(snapshot).MapEffectFlags;
        internal WaymarkLayout Marks(Vector2? guide)
        {
            var layout=WaymarkLayout.Center(Center.X,Center.Y);
            if(TerritoryId==887)
            {
                if(!guide.HasValue)return Tea.Waymarks;
                foreach(char key in "ABCD123")
                {
                    var p=Tea.Waymarks[key.ToString()].Value;
                    layout.At(key.ToString(),p.X-Center.X,p.Y-Center.Y);
                }
            }
            else
            {
                var r=TerritoryId==733?18:16;
                layout.At("A",0,-r).At("B",r,0).At("C",0,r).At("D",-r,0);
                if(TerritoryId==733)
                    layout.At("1",-8.66,-5).At("2",8.66,-5).At("3",0,10).At("4",0,0);
                else
                    layout.At("1",-10,-10).At("2",10,-10).At("3",10,10).At("4",-10,10);
            }
            if(guide.HasValue)layout.At("4",guide.Value.X-Center.X,guide.Value.Y-Center.Y);
            return layout;
        }
    }
}
