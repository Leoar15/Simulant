using Simulant.Core.Environment;

namespace Simulant.Content.U6a
{
    [SimTerritory(968)]
    public static class U6a
    {
        [PhaseSelectionOrder(1)]
        public static readonly PhaseData P1 = new PhaseData("P1 苍穹骑士", 2, 920, System.Array.Empty<ushort?>());

        [PhaseSelectionOrder(2)]
        public static readonly PhaseData P2 = new PhaseData("P2 骑神托尔丹", 45, 921, System.Array.Empty<ushort?>());

        [PhaseSelectionOrder(3)]
        public static readonly PhaseData P3 = new PhaseData("P3 尼德霍格", 3, 922, System.Array.Empty<ushort?>());

        // The publicly documented eyes phase retains P3's weather; the music changes.
        [PhaseSelectionOrder(4)]
        public static readonly PhaseData P4 = new PhaseData("P4 龙眼", 3, 923, System.Array.Empty<ushort?>());

        [PhaseSelectionOrder(5)]
        public static readonly PhaseData P5 = new PhaseData("P5 再战骑神托尔丹", 46, 925, System.Array.Empty<ushort?>());

        [PhaseSelectionOrder(6)]
        public static readonly PhaseData P6 = new PhaseData("P6 尼德霍格与赫拉斯瓦尔格", 3, 926, System.Array.Empty<ushort?>());

        // ContentDirectorManagedSG 76 以正北龙眼为槽 0，顺时针到槽 7，槽 8 是尼德霍格场景组。
        [PhaseSelectionOrder(7)]
        public static readonly PhaseData P7 = new PhaseData("P7 龙威骑神托尔丹", 47, 907,
            new ushort?[] { 4, 4, 4, 4, 4, 4, 4, 4, 4 });
    }
}
