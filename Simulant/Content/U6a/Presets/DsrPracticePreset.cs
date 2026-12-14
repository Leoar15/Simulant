using System;
using Simulant.Core.Environment;
using Simulant.Simulation;

namespace Simulant.Content.U6a.Presets
{
    internal abstract class DsrPracticePreset : DsrGuidePreset
    {
        // Stationary compass marks for these drills. A/B/C/D are N/E/S/W.
        // 1/2/3/4 are NE/SE/SW/NW; the diagonal marks coincide with the P3 towers.
        private static readonly WaymarkLayout PracticeMarks = WaymarkLayout.Center(100, 100)
            .Circle("A4D3C2B1", true, 10, 9 * Math.Sqrt(2));

        public override WaymarkLayout Waymarks => PracticeMarks;
        public override int TerritoryId => 968;
        public override int Level => 90;
        public override string Author => "本地练习";
        public override DateTime LastUpdated => new DateTime(2026, 12, 10);
        public override bool RestartOnWipe => true;
    }
}
