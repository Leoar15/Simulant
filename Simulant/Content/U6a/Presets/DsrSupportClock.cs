using System;
using System.IO;
using Job = Simulant.Game.FFCS.Client.Game.Character.Job;

namespace Simulant.Content.U6a.Presets
{
    // Seconds from each scene's ready callback. P4 keys 138–156 belong to the eyes on page 3.
    internal static class DsrSupportClock
    {
        internal static readonly int[] Last={0,86,55,56,45,56,73,99};
        static readonly double[][] Seconds={
            null,
            // P1, beginning at row 8
            new double[]{0,0.3,0.3,2,2,5,6.2,8,9,11,12,14,
                20,19.25,23,23,23,24,25,24.3,25,26,27,29,
                30,32,33,40.8,47.9,56,57,59,61,62,63,65,
                65,67,71,74,74,77,77,80,82,84,85,85,
                91,92,94,98.17,100,102,106,106,112,112,118.2,118,
                118,118,127.63,139.1,140.1,141.1,142.1,142.974,143.1,145.1,146.1,148.006,
                150.942,153.036,155.982,158.08,161.019,163.108,166.05},
            P2SupportRun.Times,
            // P3, beginning at row 8
            new double[]{0,2.318,10.05,21,29,30.34,30.475,33.9,36.8,37,40.3,39.5,
                46.9,50,51.332,52,49.5,55.4,57.9,58.5,62.7,60.4,65.82,70.765,
                77.271,84.353,84.353,96,108.725,120.3,6,10.244,13,16,26,28,
                31.05,39,45.478,48,50.59,53,55.706,58,60.827,62,70.65,71.9,
                74},
            // P4, beginning at row 8
            new double[]{0,0.534,9.977,11.805,12,14,15,15.855,16,17,18,19,
                20,20.889,21,22,23,23.832,24,25,25.928,26,27,29,
                28.864,30,30.96,31,32,33,33.904,35,35.998,36,38,38.939,
                39,40},
            // P5, beginning at row 8
            new double[]{0,8.26,14.41,18.55,33.08,4.635,7,7,7,9,13.375,13,
                14,15,16,16,18,18,20.196,20,20,21,27.45,31.82,
                37.84,41.3,43,44,4,11.72,19,21.2,21,21,21,21,
                31,34,34,34,37,53.93,63.83,68.01,74.03,77.5,79.1,80.8,
                89},
            // P6, beginning at row 8
            new double[]{0,9,9,12,12,21.83,21.83,22,22,22,22,22,
                22,25,25,28,29,40.36,54.28,55,55,60,60,63,
                63,62.97,66,66.08,79.364,79.452,81.011,82.574,84.132,86,89,92,
                92.238,93.175,93.175,95,95,97.03,99,99,109.56,122.35,123,123,
                130,130,131.06,133,133,142.17,142.17,142,142,142,142,142,
                142,145,145,154.7,162.94,179},
            // P7, beginning at row 8
            new double[]{0,5,22,0,20,20,28,28,33,33,41.074,41.074,
                41.074,43.254,43.254,44.327,44.327,45.4,45.4,46.473,46.473,53,53,57,
                57,67.956,68,71.956,75.956,86,86,90,90,99,99,107,
                107,111,111,120.058,120.058,120.058,122.238,122.238,123.311,123.311,124.384,124.384,
                125.457,125.457,126.53,126.53,133,133,137,137,147.829,148,151.829,155.829,
                166,166,170,170,179,179,187,187,191,191,199.892,199.892,
                199.892,202.072,202.072,203.145,203.145,204.218,204.218,205.291,205.291,206.364,206.364,207.437,
                207.437,214,214,218,218,230.518,233.748,236.798},
        };
        // 138–156 are P3 sheet rows 38–56. They play only in the first half of P4.
        internal static bool IsRow(int phase,int key)
        {
            if(phase<1||phase>7)return false;
            if(phase==4&&key>=138&&key<=156)return true;
            return key>=8&&key<=(phase==3?37:Last[phase]);
        }

        internal static bool IsSegment(int phase,int first)
        {
            if(first==8)return phase>=1&&phase<=7;
            switch(phase){
                case 2:return first==14||first==35||first==41;
                case 3:return first==10;
                case 4:return first==138;
                case 5:return first==13||first==36;
                case 7:return first==11||first==12;
                default:return false;
            }
        }

        internal static string RowLabel(int phase,int key)
            => (key>=100?"P3 页龙眼":"P"+phase+" 页")+"第 "+(key%100)+" 行";

        internal static double At(int phase,int key)=>key>=100?Seconds[3][key-108]:Seconds[phase][key-8];
        internal static void Validate(int page,Func<string,string> get)
        {
            string[][] markers={null,
                new[]{"战斗开始","苍穹刻印"},
                null,
                new[]{"托尔丹消失","绝命怒嚎"},
                new[]{"龙眼消失","冲击波"},
                new[]{"奥尔什方救出","以太爆发"},
                new[]{"托尔丹消失","绝命怒嚎"},
                new[]{"双龙消失","无尽顿悟剑"},
            };
            if(page!=2&&(get("F8")!=markers[page][0]||get("F"+Last[page])!=markers[page][1]||
                page==3&&get("F39")!="苦闷怒嚎"))
                throw new InvalidDataException($"P{page} 机制行与纯净版 v2.01 不符，请勿插入、删除或移动行。");
        }
        internal static void Example(int phase,Action<Job,int,string,string> add)
        {
            switch(phase){

                case 1:
                    add(Job.WAR,14,"摆脱","至圣");
                    add(Job.BRD,14,"行吟","至圣");
                    add(Job.WHM,14,"医济","至圣");
                    add(Job.SCH,14,"士气高扬之策","至圣");
                    add(Job.DRK,21,"暗影墙","圣盾猛击");
                    add(Job.DRK,21,"至黑之夜","圣盾猛击");
                    add(Job.WAR,24,"原初的血气","格里诺_平A");
                    add(Job.WHM,27,"节制","苍穹炽焰");
                    add(Job.WHM,27,"狂喜之心","苍穹炽焰");
                    add(Job.SCH,27,"不屈不挠之策","苍穹炽焰");
                    add(Job.WAR,35,"铁壁","多维空间斩");
                    add(Job.DRK,35,"铁壁","多维空间斩");
                    add(Job.DRK,38,"暗黑布道","至圣");
                    add(Job.SCH,38,"野战治疗阵","至圣");
                    add(Job.WHM,38,"法令","至圣");
                    add(Job.DRK,43,"献奉","处刑");
                    add(Job.DRK,43,"至黑之夜","处刑");
                    add(Job.WHM,43,"神名","处刑");
                    add(Job.SCH,52,"士气高扬之策","坚定信仰");
                    add(Job.SCH,54,"疾风怒涛之计","天火");
                    add(Job.WHM,54,"狂喜之心","天火");
                    add(Job.WAR,59,"摆脱","至圣");
                    add(Job.BRD,59,"行吟","至圣");
                    add(Job.SCH,59,"野战治疗阵","至圣");
                    add(Job.WHM,59,"医济","至圣");
                    add(Job.WHM,66,"狂喜之心","至圣");
                    add(Job.SCH,66,"不屈不挠之策","至圣");
                    add(Job.SCH,71,"仙光的低语","冲击波");
                    add(Job.WHM,75,"医济","光翼闪");
                    add(Job.SCH,80,"野战治疗阵","苍穹刻印");
                    add(Job.SCH,83,"士气高扬之策","光翼闪");
                    add(Job.WHM,85,"节制","纯洁心灵");
                    add(Job.WHM,85,"法令","纯洁心灵");
                    add(Job.SCH,85,"不屈不挠之策","纯洁心灵");
                    add(Job.SCH,71,"异想的幻光","冲击波");
                    break;

                case 3:
                    add(Job.DRK,9,"暗黑布道","灭绝之诗");
                    add(Job.SCH,9,"野战治疗阵","灭绝之诗");
                    add(Job.BRD,9,"行吟","灭绝之诗");
                    add(Job.SCH,9,"疾风怒涛之计","灭绝之诗");
                    add(Job.WHM,9,"医济","灭绝之诗");
                    add(Job.SCH,9,"士气高扬之策","灭绝之诗");
                    add(Job.WAR,10,"原初的血气","平A*3");
                    add(Job.WHM,11,"再生","堕天龙炎冲");
                    add(Job.DRK,14,"血仇","暴君之瞳");
                    add(Job.RDM,14,"昏乱","暴君之瞳");
                    add(Job.WHM,14,"狂喜之心","暴君之瞳");
                    add(Job.SCH,14,"不屈不挠之策","暴君之瞳");
                    add(Job.WHM,16,"法令","黑暗龙炎冲");
                    add(Job.WAR,23,"血仇","暴君之瞳");
                    add(Job.SAM,23,"牵制","暴君之瞳");
                    add(Job.WHM,23,"节制","暴君之瞳");
                    add(Job.SCH,23,"野战治疗阵","暴君之瞳");
                    add(Job.WHM,23,"医济","暴君之瞳");
                    add(Job.WAR,28,"原初的血气","平A");
                    add(Job.WHM,31,"神祝祷","腾龙枪");
                    add(Job.SCH,31,"鼓舞激励之策","腾龙枪");
                    add(Job.WAR,33,"死斗","追魂炮");
                    add(Job.DRK,33,"活死人","追魂炮");
                    add(Job.WHM,33,"狂喜之心","追魂炮");
                    add(Job.SCH,35,"仙光的低语","平A*5");
                    add(Job.WHM,36,"神名","腾龙枪");
                    break;
                case 4:
                    add(Job.WAR,139,"摆脱","苦闷怒嚎");
                    add(Job.BRD,139,"行吟","苦闷怒嚎");
                    add(Job.SCH,139,"野战治疗阵","苦闷怒嚎");
                    add(Job.WHM,139,"医济","苦闷怒嚎");
                    add(Job.SCH,139,"士气高扬之策","苦闷怒嚎");
                    add(Job.WHM,142,"狂喜之心","核爆灾祸");
                    add(Job.SCH,142,"不屈不挠之策","核爆灾祸");
                    add(Job.WHM,146,"节制","幻象冲");
                    add(Job.SCH,146,"疾风怒涛之计","幻象冲");
                    add(Job.SCH,146,"仙光的低语","幻象冲");
                    add(Job.WHM,148,"医济","幻象冲");
                    add(Job.WHM,152,"狂喜之心","幻象冲");
                    add(Job.DRK,154,"暗黑布道","愤怒波动");
                    add(Job.SCH,154,"野战治疗阵","愤怒波动");
                    add(Job.WHM,154,"法令","愤怒波动");
                    add(Job.SCH,154,"士气高扬之策","愤怒波动");
                    add(Job.WHM,144,"愈疗","耀星");
                    add(Job.SCH,9,"士气高扬之策","空间牢狱");
                    add(Job.WHM,11,"医济","冲击波");
                    add(Job.WHM,15,"狂喜之心","光翼闪");
                    add(Job.SCH,15,"不屈不挠之策","光翼闪");
                    add(Job.WHM,21,"愈疗","光翼闪");
                    add(Job.SCH,32,"仙光的低语","苍穹刻印");
                    add(Job.WHM,28,"医济","苍穹刻印");
                    add(Job.SCH,32,"野战治疗阵","苍穹刻印");
                    add(Job.SCH,34,"士气高扬之策","苍穹刻印");
                    add(Job.WHM,40,"狂喜之心","纯洁心灵");
                    add(Job.WAR,32,"摆脱","苍穹刻印");
                    add(Job.BRD,32,"行吟","苍穹刻印");
                    break;
                case 5:
                    add(Job.SCH,9,"士气高扬之策","圣徒洗礼");
                    add(Job.WHM,10,"医济","龙眼之光");
                    add(Job.WAR,11,"原初的血气","平A*2");
                    add(Job.SCH,12,"疾风怒涛之计","至天之阵：风枪");
                    add(Job.WHM,13,"狂喜之心","雷光链");
                    add(Job.SCH,22,"仙光的低语","天火");
                    add(Job.WAR,30,"血仇","古代爆震");
                    add(Job.WAR,30,"摆脱","古代爆震");
                    add(Job.SCH,30,"野战治疗阵","古代爆震");
                    add(Job.DRG,30,"牵制","古代爆震");
                    add(Job.BRD,30,"行吟","古代爆震");
                    add(Job.WHM,30,"法令","古代爆震");
                    add(Job.SCH,30,"不屈不挠之策","古代爆震");
                    add(Job.WAR,32,"铁壁","天踵");
                    add(Job.WAR,32,"原初的血气","天踵");
                    add(Job.DRK,32,"血仇","天踵");
                    add(Job.SAM,32,"牵制","天踵");
                    add(Job.WHM,32,"神祝祷","天踵");
                    add(Job.DRK,33,"铁壁","阿斯卡隆之威");
                    add(Job.DRK,33,"至黑之夜","阿斯卡隆之威");
                    add(Job.WHM,33,"神名","阿斯卡隆之威");
                    add(Job.SCH,36,"士气高扬之策","至天之阵：死刻");
                    add(Job.WHM,37,"节制","死亡宣告");
                    add(Job.WHM,39,"狂喜之心","百雷");
                    add(Job.WHM,44,"医济","救世之翼");
                    add(Job.SCH,48,"不屈不挠之策","天火");
                    add(Job.WHM,49,"狂喜之心","陨石圣星");
                    add(Job.SCH,49,"士气高扬之策","陨石圣星");
                    add(Job.WAR,50,"血仇","古代爆震");
                    add(Job.DRK,50,"暗黑布道","古代爆震");
                    add(Job.SCH,50,"野战治疗阵","古代爆震");
                    add(Job.RDM,50,"昏乱","古代爆震");
                    add(Job.WHM,50,"法令","古代爆震");
                    add(Job.DRK,52,"血仇","天踵");
                    add(Job.DRG,52,"牵制","天踵");
                    add(Job.BRD,52,"行吟","天踵");
                    add(Job.WAR,52,"战栗","天踵");
                    add(Job.WAR,52,"原初的血气","天踵");
                    add(Job.WHM,52,"安慰之心","天踵");
                    add(Job.DRK,53,"献奉","阿斯卡隆之威");
                    add(Job.DRK,53,"至黑之夜","阿斯卡隆之威");
                    add(Job.SCH,53,"鼓舞激励之策","阿斯卡隆之威");
                    break;
                case 6:
                    add(Job.WAR,13,"复仇","邪龙的吐息");
                    add(Job.DRK,13,"暗影墙","邪龙的吐息");
                    add(Job.WAR,13,"原初的血气","邪龙的吐息");
                    add(Job.DRK,13,"至黑之夜","邪龙的吐息");
                    add(Job.WHM,13,"医济","邪龙的吐息");
                    add(Job.SCH,13,"士气高扬之策","邪龙的吐息");
                    add(Job.WHM,24,"狂喜之心","灭杀的誓言");
                    add(Job.SCH,25,"野战治疗阵","无尽轮回");
                    add(Job.WHM,25,"法令","无尽轮回");
                    add(Job.SCH,25,"不屈不挠之策","无尽轮回");
                    add(Job.WAR,26,"铁壁","神圣之翼");
                    add(Job.DRK,26,"铁壁","神圣之翼");
                    add(Job.WAR,26,"原初的血气","神圣之翼");
                    add(Job.DRK,26,"至黑之夜","神圣之翼");
                    add(Job.WHM,29,"神名","尼德霍格_平A（真龙爪击）");
                    add(Job.SCH,33,"仙光的低语","灭杀的誓言");
                    add(Job.WAR,33,"摆脱","灭杀的誓言");
                    add(Job.DRK,33,"暗黑布道","灭杀的誓言");
                    add(Job.WHM,35,"节制","邪念之炎");
                    add(Job.SCH,35,"疾风怒涛之计","邪念之炎");
                    add(Job.BRD,33,"行吟","灭杀的誓言");
                    add(Job.WHM,35,"医济","邪念之炎");
                    add(Job.SCH,36,"野战治疗阵","死亡轮回");
                    add(Job.WHM,36,"狂喜之心","死亡轮回");
                    add(Job.SCH,36,"士气高扬之策","死亡轮回");
                    add(Job.WHM,40,"愈疗","死亡轮回");
                    add(Job.WHM,44,"安慰之心","燃烧之尾/翼");
                    add(Job.SCH,44,"不屈不挠之策","燃烧之尾/翼");
                    add(Job.WHM,49,"医济","灭杀的誓言");
                    add(Job.SCH,52,"野战治疗阵","无尽轮回");
                    add(Job.WHM,52,"法令","无尽轮回");
                    add(Job.SCH,52,"士气高扬之策","无尽轮回");
                    add(Job.WAR,53,"战栗","神圣之翼");
                    add(Job.DRK,53,"献奉","神圣之翼");
                    add(Job.WAR,53,"原初的血气","神圣之翼");
                    add(Job.DRK,53,"至黑之夜","神圣之翼");
                    add(Job.WHM,58,"狂喜之心","灭杀的誓言");
                    add(Job.WAR,61,"复仇","邪龙的吐息");
                    add(Job.DRK,61,"暗影墙","邪龙的吐息");
                    add(Job.WHM,61,"医济","邪龙的吐息");
                    add(Job.SCH,61,"仙光的低语","邪龙的吐息");
                    add(Job.WAR,71,"摆脱","圣力俯冲/邪炎俯冲");
                    add(Job.DRK,71,"暗黑布道","圣力俯冲/邪炎俯冲");
                    add(Job.BRD,71,"行吟","圣力俯冲/邪炎俯冲");
                    add(Job.SCH,71,"野战治疗阵","圣力俯冲/邪炎俯冲");
                    add(Job.WHM,71,"法令","圣力俯冲/邪炎俯冲");
                    add(Job.SCH,71,"士气高扬之策","圣力俯冲/邪炎俯冲");
                    add(Job.WHM,72,"狂喜之心","空降");
                    break;
                case 7:
                    add(Job.WHM,9,"医济","苦闷咆哮");
                    add(Job.SCH,9,"士气高扬之策","苦闷咆哮");
                    add(Job.WHM,10,"狂喜之心","冲击波");
                    add(Job.WAR,11,"摆脱","异史终结");
                    add(Job.DRK,11,"暗黑布道","异史终结");
                    add(Job.SCH,11,"野战治疗阵","异史终结");
                    add(Job.SCH,11,"疾风怒涛之计","异史终结");
                    add(Job.BRD,11,"行吟","异史终结");
                    add(Job.WHM,11,"法令","异史终结");
                    add(Job.SCH,11,"士气高扬之策","异史终结");
                    add(Job.WAR,15,"原初的血气","三剑一体（坦克）");
                    add(Job.DRK,15,"至黑之夜","三剑一体（坦克）");
                    add(Job.SCH,16,"仙光的低语","三剑一体（DPS）");
                    add(Job.WAR,18,"血仇","死亡轮回剑（DPS）");
                    add(Job.WHM,18,"节制","死亡轮回剑（DPS）");
                    add(Job.SCH,18,"野战治疗阵","死亡轮回剑（DPS）");
                    add(Job.DRG,18,"牵制","死亡轮回剑（DPS）");
                    add(Job.WAR,18,"铁壁","死亡轮回剑（DPS）");
                    add(Job.DRK,18,"铁壁","死亡轮回剑（DPS）");
                    add(Job.WHM,18,"医济","死亡轮回剑（DPS）");
                    add(Job.SCH,18,"士气高扬之策","死亡轮回剑（DPS）");
                    add(Job.WAR,21,"战栗","死亡轮回剑（DPS）");
                    add(Job.DRK,21,"献奉","死亡轮回剑（DPS）");
                    add(Job.WHM,25,"狂喜之心","死亡轮回剑（DPS）");
                    add(Job.SCH,25,"不屈不挠之策","死亡轮回剑（DPS）");
                    add(Job.WAR,30,"原初的血气","三剑一体（坦克）");
                    add(Job.DRK,30,"至黑之夜","三剑一体（坦克）");
                    add(Job.DRK,33,"血仇","十亿核爆剑");
                    add(Job.SAM,33,"牵制","十亿核爆剑");
                    add(Job.RDM,33,"昏乱","十亿核爆剑");
                    add(Job.WHM,33,"医济","十亿核爆剑");
                    add(Job.SCH,33,"士气高扬之策","十亿核爆剑");
                    add(Job.WHM,35,"法令","十亿核爆剑");
                    add(Job.WHM,39,"神名","三剑一体（DPS）");
                    add(Job.WAR,44,"原初的血气","三剑一体（坦克）");
                    add(Job.DRK,44,"至黑之夜","三剑一体（坦克）");
                    add(Job.WAR,47,"血仇","死亡轮回剑（DPS）");
                    add(Job.WAR,47,"摆脱","死亡轮回剑（DPS）");
                    add(Job.DRK,47,"暗黑布道","死亡轮回剑（DPS）");
                    add(Job.SCH,47,"野战治疗阵","死亡轮回剑（DPS）");
                    add(Job.BRD,47,"行吟","死亡轮回剑（DPS）");
                    add(Job.WAR,47,"复仇","死亡轮回剑（DPS）");
                    add(Job.DRK,47,"暗影墙","死亡轮回剑（DPS）");
                    add(Job.WHM,47,"医济","死亡轮回剑（DPS）");
                    add(Job.SCH,47,"士气高扬之策","死亡轮回剑（DPS）");
                    add(Job.WHM,52,"狂喜之心","死亡轮回剑（DPS）");
                    add(Job.SCH,52,"不屈不挠之策","死亡轮回剑（DPS）");
                    add(Job.SCH,60,"仙光的低语","三剑一体（DPS）");
                    add(Job.DRK,64,"血仇","十亿核爆剑");
                    add(Job.DRG,64,"牵制","十亿核爆剑");
                    add(Job.SCH,64,"疾风怒涛之计","十亿核爆剑");
                    add(Job.SCH,66,"野战治疗阵","十亿核爆剑");
                    add(Job.WHM,64,"医济","十亿核爆剑");
                    add(Job.SCH,64,"士气高扬之策","十亿核爆剑");
                    add(Job.WHM,66,"法令","十亿核爆剑");
                    add(Job.WAR,69,"原初的血气","三剑一体（坦克）");
                    add(Job.DRK,69,"至黑之夜","三剑一体（坦克）");
                    add(Job.WHM,75,"神祝祷","三剑一体（坦克）");
                    add(Job.WAR,78,"血仇","死亡轮回剑（DPS）");
                    add(Job.SAM,78,"牵制","死亡轮回剑（DPS）");
                    add(Job.RDM,78,"昏乱","死亡轮回剑（DPS）");
                    add(Job.WHM,78,"节制","死亡轮回剑（DPS）");
                    add(Job.SCH,78,"野战治疗阵","死亡轮回剑（DPS）");
                    add(Job.WAR,78,"铁壁","死亡轮回剑（DPS）");
                    add(Job.DRK,78,"铁壁","死亡轮回剑（DPS）");
                    add(Job.WHM,78,"医济","死亡轮回剑（DPS）");
                    add(Job.SCH,78,"士气高扬之策","死亡轮回剑（DPS）");
                    add(Job.WAR,81,"战栗","死亡轮回剑（DPS）");
                    add(Job.DRK,81,"献奉","死亡轮回剑（DPS）");
                    add(Job.WHM,85,"狂喜之心","死亡轮回剑（DPS）");
                    add(Job.SCH,85,"不屈不挠之策","死亡轮回剑（DPS）");
                    add(Job.WHM,89,"愈疗","死亡轮回剑（DPS）");
                    add(Job.WAR,93,"摆脱","三剑一体（DPS）");
                    add(Job.DRK,93,"暗黑布道","三剑一体（DPS）");
                    add(Job.BRD,93,"行吟","三剑一体（DPS）");
                    add(Job.WHM,93,"法令","三剑一体（DPS）");
                    add(Job.WHM,97,"狂喜之心","无尽顿悟剑");
                    add(Job.SCH,97,"士气高扬之策","无尽顿悟剑");
                    add(Job.SCH,35,"野战治疗阵","十亿核爆剑");
                    break;
            }
        }
    }
}
