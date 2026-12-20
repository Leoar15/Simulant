using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Simulation.Options;
using System;
using System.IO;
using System.Linq;
using Job = Simulant.Game.FFCS.Client.Game.Character.Job;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(0.91)]
    internal sealed class 全程减伤奶轴 : DsrSupportPreset
    {
        public override PhaseData Phase => U6a.P1;
        public override string Name => "绝龙诗 P1～P7 全程减伤与奶轴";
        public override string Description => "从指定阶段自动练到 P7 狂暴。联机时由房主选择全阶段 Excel、起点、冷却模式、布景和阵容，队员只需选择本人位置并匹配职业。全程只读一次表，换大阶段时同步进度。保留冷却时请检查跨阶段排轴，原分段表可选重置。";
        protected override string MoogleDescription => Description+" 失误标叉继续，阶段结束和全程结束均有统计。";

        public 全程减伤奶轴() : base(1)
        {
            var phases=new Map<int>();
            string[] names={"","门神","骑神","尼德霍格","龙眼与回溯","伪典骑神","双龙","转场与龙威骑神"};
            for(int i=1;i<=7;i++)phases[i]="P"+i+" "+names[i];
            Options.Insert(2,new ComboBoxOption<int>("StartPhase","从哪个阶段开始",1,phases));
            Options.Insert(3,new ComboBoxOption<int>("PhaseCooldown","跨阶段技能冷却",0,
                new Map<int>{[0]="保留（按实际经过时间）",[1]="重置（每个大阶段开始时）"},
                "重置仅在 P 数变化时生效，雷枪接圣杖等同一阶段内的转场不刷新。"));
        }

        internal DsrSupportCourse ReadCourse(PluginHost host)
        {
            int slot=Read("PlayerSlot");
            var path=Options.OfType<FilePathOption>().Single().GetValue();
            return DsrSupportCourse.Load(path,ReadJobs(host,slot),slot,Read("Coverage"),
                Read("StartPhase"),Read("PhaseCooldown")==1,Read("Scenery"));
        }
        internal override object CaptureOptions(PluginHost host) => new DsrRouteProgress(ReadCourse(host));
        internal override System.Collections.Generic.IReadOnlyList<ushort?> GetInitialMapEffects(object snapshot)
            => GetInitialPhase(snapshot).MapEffectFlags;
    }

    // Shared immutable selection for one attempt. No workbook or file path is sent.
    internal sealed class DsrSupportCourse
    {
        internal readonly int Start, Scenery;
        internal readonly bool ResetCooldowns;
        internal readonly P2Sheet[] Plans;
        internal P2Sheet Initial => Plans[Start];

        internal DsrSupportCourse(P2Sheet[] plans,int start,bool reset,int scenery)
        {
            if(start<1||start>7||scenery<0||scenery>1||plans.Length!=8||plans[start]==null)
                throw new InvalidDataException("全程减奶起点或布景无效。");
            Start=start; ResetCooldowns=reset; Scenery=scenery; Plans=plans;
            bool any=false;
            for(int i=start;i<=7;i++){
                var p=plans[i];
                if(p==null||p.Phase!=i||p.Sample||p.Player!=Initial.Player||p.Minimum!=Initial.Minimum||
                    !p.Jobs.SequenceEqual(Initial.Jobs))throw new InvalidDataException("P"+i+" 的阵容或减奶设置不一致。");
                any|=p.Items.Count+p.Floors.Count>0;
            }
            if(!any)throw new InvalidDataException("从 P"+start+" 到 P7 没有当前阵容的技能安排，请检查全阶段表。");
        }

        internal static DsrSupportCourse Load(string path, Job[] jobs,int player,int minimum,int start,bool reset,int scenery)
        {
            if(string.IsNullOrWhiteSpace(path))throw new InvalidDataException("请先选择全阶段减伤与奶轴 Excel。");
            if(start<1||start>7)throw new InvalidDataException("起始阶段必须是 P1～P7。");
            var plans=new P2Sheet[8];
            for(int i=start;i<=7;i++)
                plans[i]=new P2Sheet{Player=player,Phase=i,Minimum=minimum,Jobs=jobs};
            P2Sheet.ReadPages(path,plans);
            return new DsrSupportCourse(plans,start,reset,scenery);
        }
    }
}
