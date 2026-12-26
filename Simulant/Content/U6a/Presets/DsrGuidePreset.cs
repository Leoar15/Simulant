using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Simulation;
using Simulant.Simulation.Options;
using System.Linq;

namespace Simulant.Content.U6a.Presets
{
    // 作者攻略 https://docs.qq.com/doc/DUnhlTUhLSG9qU2h1
    // 站位宏及标点 https://docs.qq.com/doc/DSkpLTVNTT2doT2Rz
    internal abstract class DsrGuidePreset : SimPresetBase
    {
        protected static ComboBoxOption<bool> GuideOption()
            => new ComboBoxOption<bool>(nameof(DsrGuideLogic.UseMoogleGuide), "攻略", false,
                new Map<bool> { [false] = "原版", [true] = "莫古力" },
                "切换本预设的标点、队友走位和分工。连练时所选攻略适用于全部小节。");

        internal SimOptionBase GuideSelector => Options.Single(o => o.PropertyName == nameof(DsrGuideLogic.UseMoogleGuide));
        protected bool MoogleSelected => GuideSelector.GetValue<bool>();
        internal override object CaptureOptions(PluginHost host) => MoogleSelected;

        // 宏文件中的 X、Z 对应模拟器平面的 X、Y。这里保留原文给出的千分位。
        internal static readonly WaymarkLayout Knights = WaymarkLayout.Center(100, 100)
            .At("A", -5.735, -9.943).At("B", 5.559, -10.056)
            .At("C", 5.687, 9.950).At("D", -5.637, 9.892)
            .At("1", -10.006, -5.769).At("2", 10.130, -5.640)
            .At("3", 10.003, 5.871).At("4", -9.951, 5.510);
        internal static readonly WaymarkLayout MainArena = WaymarkLayout.Center(100, 100)
            .At("A", 0, -13.200).At("B", 13.199, 0).At("C", 0, 13.199).At("D", -13.200, 0)
            .At("1", 9.333, -9.334).At("2", 9.333, 9.333)
            .At("3", -9.334, 9.333).At("4", -9.334, -9.334);

        internal override WaymarkLayout GetInitialWaymarks(object snapshot)
        {
            bool useMoogle = snapshot as bool? ?? MoogleSelected;
            if (!useMoogle) return Waymarks;
            return Phase == U6a.P1 ? Knights : MainArena;
        }

        internal override string CurrentDescription => MoogleSelected ? "【莫古力】" + MoogleDescription : Description;
        protected abstract string MoogleDescription { get; }

        protected const string HeartInstructions = "以沙里贝尔为 12 点。治疗、远程、近战、坦克依次引导光翼闪，刻印依次放在 3 点、9 点、后退一步和原地。";
        protected const string KnightsInstructions = "门神使用场内八标，先北后南放线。以剑骑为 12 点，在下半场躲白球冲锋。";
        protected const string StrengthInstructions = "雷枪按 4、D、3、C 归 MT 组，A、1、B、2 归 ST 组。治疗贴标，坦克靠外。背靠电网面向场中，近战左、远程右。";
        protected const string MeteorInstructions = "MT 与 D1 北、ST 与 D2 南、H1 与 D3 西、H2 与 D4 东。陨石整组换到 A、C，双标正好在 B、D 时原地处理。";
        protected const string DiveInstructions = "麻将组内预站位，一号和三号按 B 上 D 下，二号按 1 上 4 下。";
        protected const string TowerInstructions = "四方塔西北 MT、D3，东北 ST、D4，西南 H1、D1，东南 H2、D2。奶远站数字标，坦近贴塔内缘。单人塔面向场中依次看左、右、对角补位。";
        protected const string FlameInstructions = "以从场边回中的方向为准，左侧分散、右侧两人分摊。";
        protected const string TrinityInstructions = "三剑一体按 D1、D2 → D3、D4 → H1、H2 轮流接刀。";
    }

    internal abstract class DsrGuideLogic : SimLogicBase
    {
        [SimOption] public bool UseMoogleGuide { get; set; }

        // 仅切换提示文本，不改变分工、判定、队友走位或保存的攻略选项。
        internal void GuideEcho(string instruction, string cue = null)
        {
            var text = EntityManager.BlindPractice ? cue : instruction;
            if (!string.IsNullOrEmpty(text)) GameChat.SendEcho(text);
        }

        protected DsrGuideLogic(PluginHost host, SimPresetBase preset) : base(host, preset) { }

        protected override void LoadOptions()
        {
            base.LoadOptions();
            if (Session?.OptionsSnapshot is bool moogle)
                UseMoogleGuide = moogle;
        }
    }
}
