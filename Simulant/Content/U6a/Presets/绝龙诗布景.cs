using System;
namespace Simulant.Content.U6a.Presets
{
    // Layout and map choices are public DSR scenario data (AsuMech eba3767, DsrConstants).
    // No timing is inferred from a cast-only report. This optional presentation does not affect scoring.
    internal sealed class DsrStageScenery
    {
        internal readonly uint Bank,Layout,Map;
        private DsrStageScenery(uint bank,uint layout,uint map){Bank=bank; Layout=layout; Map=map;}
        internal static readonly DsrStageScenery Knights=new DsrStageScenery(0,0x01,758),
            Prison=new DsrStageScenery(0,0x14,758),Strength=new DsrStageScenery(0,0x25,765),
            Sanctity=new DsrStageScenery(0,0x2F,765),Nidhogg=new DsrStageScenery(0,0x48,758),
            Eyes=new DsrStageScenery(0,0x5A,758),Wrath=new DsrStageScenery(0,0x64,765),
            Dragons=new DsrStageScenery(1,0x2D,758),DragonKing=new DsrStageScenery(1,0x50,765);
        internal static DsrStageScenery For(int chapter)
        {
            switch(chapter){
                case 0:return Knights;case 1:return Strength;case 2:return Sanctity;
                case 3:return Nidhogg;case 4:return Eyes;case 5:return Prison;
                case 6:case 7:return Wrath;case 8:case 9:case 10:return Dragons;
                default:throw new ArgumentOutOfRangeException(nameof(chapter));
            }
        }
        internal static bool CanApply(bool simulated,bool offline,bool current,uint director)
            =>simulated&&offline&&current&&director==(0x80030000u|30106u);
        internal void ShowMap(Action<uint,uint,uint> apply) => apply(0x8000001F,Map,0);
        internal void ShowLayout(Action<uint,uint,uint> apply) => apply(0x80000016,Bank,Layout);
        internal void Show(Action<uint,uint,uint> apply)
        {
            ShowLayout(apply);
            ShowMap(apply);
        }
    }
}
