using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Simulation.Options;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using Job = Simulant.Game.FFCS.Client.Game.Character.Job;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(1.02)]
    internal sealed class P1减伤奶轴 : DsrSupportPreset
    {
        public P1减伤奶轴():base(1) {}
        public override PhaseData Phase => U6a.P1;
    }
    [PhaseSelectionOrder(2.02)]
    internal sealed class P2减伤奶轴 : DsrSupportPreset
    {
        public P2减伤奶轴():base(2) {}
        public override PhaseData Phase => U6a.P2;
    }
    [PhaseSelectionOrder(3.02)]
    internal sealed class P3减伤奶轴 : DsrSupportPreset
    {
        public P3减伤奶轴():base(3) {}
        public override PhaseData Phase => U6a.P3;
    }
    [PhaseSelectionOrder(4.02)]
    internal sealed class P4减伤奶轴 : DsrSupportPreset
    {
        public P4减伤奶轴():base(4) {}
        public override PhaseData Phase => U6a.P4;
    }
    [PhaseSelectionOrder(5.02)]
    internal sealed class P5减伤奶轴 : DsrSupportPreset
    {
        public P5减伤奶轴():base(5) {}
        public override PhaseData Phase => U6a.P5;
    }
    [PhaseSelectionOrder(6.02)]
    internal sealed class P6减伤奶轴 : DsrSupportPreset
    {
        public P6减伤奶轴():base(6) {}
        public override PhaseData Phase => U6a.P6;
    }
    [PhaseSelectionOrder(7.02)]
    internal sealed class P7减伤奶轴 : DsrSupportPreset
    {
        public P7减伤奶轴():base(7) {}
        public override PhaseData Phase => U6a.P7;
        public override Type SimLogicType => typeof(P7完整Logic);
    }

    internal abstract class DsrSupportPreset : 单阶段连练
    {
        public override string Name => $"P{PhaseNumber} 减伤与奶轴（单人 / 联机）";
        public override string Description => (PhaseNumber==4?"自动读取 P3 页龙眼和 P4 页回溯。":"读取对应阶段页。")+"联机请点「绝龙诗联机」，房主选择 Excel、阵容和覆盖人数。真人按本人职业施放，空位由 AI 按表释放。每轮重读纯净版 v2.01，DY 列可填最低团减（如 20%）。单奶默认给当前主坦。单人可留空使用示例。";
        internal static readonly string[] Roles="MT ST H1 H2 D1 D2 D3 D4".Split(' ');
        internal static readonly string[] Groups={"PLD WAR DRK GNB","WHM AST SCH SGE","MNK DRG NIN SAM RPR VPR BRD MCH DNC BLM SMN RDM PCT"};
        protected DsrSupportPreset(int phase):base(phase)
        {
            if(phase==7){
                Options.RemoveAll(o=>o.PropertyName=="Scenery");
                Options.AddRange(new P7完整().Options.Where(o=>o.PropertyName!="PlayerSlot" && o.PropertyName!="UseMoogleGuide" && o.PropertyName!="PlayEnrage"));
                Options.Add(new CheckBoxOption("PlayEnrage","练至无尽顿悟剑（含末段减奶）",true));
            }
            Options.Add(new FilePathOption("SupportPath","减伤表（联机房主必选）","","Excel (*.xlsx)|*.xlsx"));
            var counts=new Map<int>();
            for(int i=1;i<=8;i++)counts[i]=i+" 人";
            Options.Add(new ComboBoxOption<int>("Coverage","群体最低覆盖",8,counts));
            var defaults=new[]{21,32,24,28,22,34,23,35};
            for(int i=0;i<8;i++){
                var jobs=new Map<int>();
                foreach(var j in Groups[Math.Min(2,i/2)].Split(' ')) jobs[(int)(Job)Enum.Parse(typeof(Job),j)]=j;
                Options.Add(new ComboBoxOption<int>("Job"+i,Roles[i]+" 模拟职业",defaults[i],jobs));
            }
        }
        internal override object CaptureOptions(PluginHost host) => CreateSnapshot(ReadSheet(host));

        protected Job[] ReadJobs(PluginHost host,int slot)
        {
            var jobs=Enumerable.Range(0,8).Select(i=>(Job)Read("Job"+i)).ToArray();
            var player=host.EntityProvider.GetMyself()??throw new InvalidOperationException("请先进入游戏选择本人职业。");
            int duplicate=Array.IndexOf(jobs,player.Job);
            if(duplicate>=0&&duplicate!=slot-1&&Math.Min(2,duplicate/2)==Math.Min(2,(slot-1)/2)&&jobs.Count(j=>j==player.Job)==1)
                jobs[duplicate]=jobs[slot-1];
            jobs[slot-1]=player.Job;
            if(!Groups[Math.Min(2,(slot-1)/2)].Split(' ').Contains(jobs[slot-1].ToString()) || jobs.Distinct().Count()!=8)
                throw new InvalidOperationException("本人以当前职业为准，请检查职能和重复职业（同职业共用一列）。");
            return jobs;
        }
        internal P2Sheet ReadSheet(PluginHost host)
        {
            int slot=Read("PlayerSlot");
            var path=Options.OfType<FilePathOption>().Single().GetValue();
            var sheet=P2Sheet.LoadPhase(path,ReadJobs(host,slot),Read("Coverage"),PhaseNumber);
            sheet.Player=slot;
            return sheet;
        }

        // Guests use the host's jobs and thresholds without reading any local workbook.
        internal object CreateSnapshot(P2Sheet sheet)
        {
            if(sheet.Phase!=PhaseNumber||sheet.Player!=Read("PlayerSlot"))
                throw new InvalidOperationException("减奶安排与当前阶段或位置不一致，请重新入房。");
            if(PhaseNumber==7)return sheet;
            return new DsrRouteProgress(sheet.Player,PhaseNumber,1,1,Read("Scenery"),true){Support=sheet};
        }
    }

    internal sealed class P2Sheet
    {
        internal Job[] Jobs;
        internal int Phase,Player;
        internal int Minimum;
        internal bool Sample;
        internal readonly Dictionary<int,double> Floors=new Dictionary<int,double>();
        internal readonly Dictionary<int,string> Damage=new Dictionary<int,string>();
        internal readonly List<Entry> Items=new List<Entry>();
        internal sealed class Entry
        {
            internal int Row,Slot;
            internal string Name,Event;
            internal uint Id=>Ids[Name];
        }
        internal static readonly Dictionary<string,uint> Ids=new Dictionary<string,uint>{
            {"血仇",7535},{"武装戍卫",7385},{"暗黑布道",16471},{"光之心",16160},{"节制",16536},
            {"异想的幻光",16538},{"野战治疗阵",188},{"疾风怒涛之计",25868},{"命运之轮",3613},{"整体论",24310},
            {"坚角清汁",24298},{"牵制",7549},{"行吟",7405},{"策动",16889},{"防守之桑巴",16012},
            {"昏乱",7560},{"抗死",25857},{"预警",17},{"铁壁",7531},{"圣盾阵",25746},
            {"神圣领域",30},{"暗影墙",3636},{"弃明投暗",3634},{"献奉",25754},{"至黑之夜",7393},
            {"活死人",3638},{"复仇",44},{"原初的血气",25751},{"战栗",40},{"死斗",43},
            {"星云",16148},{"伪装",16140},{"刚玉之心",25758},{"超火流星",16152},{"圣光幕帘",3540},
            {"摆脱",7388},{"即兴表演结束",25789},{"真言",65},{"吉星",3594},{"阳星",3600},
            {"先天禀赋",3614},{"福星",3610},{"吉星相位",3595},{"阳星相位",3601},{"天星冲日",16553},
            {"地星",7439},{"天星交错",16556},{"天宫图",16557},{"中间学派",16559},{"擢升",25873},
            {"大宇宙",25874},{"诊断",24284},{"预后",24286},{"自生II",24302},{"均衡诊断",24291},
            {"均衡预后",24292},{"灵橡清汁",24296},{"寄生清汁",24299},{"活化",24300},{"消化",24301},
            {"白牛清汁",24303},{"输血",24305},{"泛输血",24311},{"魂灵风息",24318},{"治疗",120},
            {"医治",124},{"救疗",135},{"再生",137},{"愈疗",131},{"医济",133},
            {"天赐祝福",140},{"安慰之心",16531},{"庇护所",3569},{"法令",3571},{"神名",3570},
            {"神祝祷",7432},{"全大赦",7433},{"狂喜之心",16534},{"礼仪之铃",25862},{"医术",190},
            {"仙光的低语",16537},{"鼓舞激励之策",185},{"士气高扬之策",186},{"生命活性法",189},{"不屈不挠之策",3583},
            {"转化",3587},{"深谋远虑之策",7434},{"异想的祥光",16543},{"慰藉",16546},{"异想的融光",7438}
        };
        static XElement Read(ZipArchive z,string part)
        {
            var e=z.GetEntry(part);
            if(e==null||e.Length>24000000)throw new InvalidDataException("缺失或过大的 Excel 数据："+part);
            using(var stream=e.Open())
            using(var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=24000000}))
                return XElement.Load(reader);
        }
        static string Text(XElement e)=>string.Concat(e.Descendants().Where(x=>x.Name.LocalName=="t").Select(x=>x.Value));
        internal static P2Sheet Load(string path,Job[] jobs,int minimum)=>LoadPhase(path,jobs,minimum,2);
        internal static P2Sheet LoadPhase(string path,Job[] jobs,int minimum,int phase)
        {
            var plan=new P2Sheet{Phase=phase,Jobs=jobs,Minimum=minimum,Sample=string.IsNullOrWhiteSpace(path)};
            if(plan.Sample){
                if(phase!=2){
                    DsrSupportClock.Example(phase,plan.Add);
                    if(plan.Items.Count==0)throw new InvalidDataException("示例阵容为战黑白学龙武诗赤，请选择相应职业或导入自己的表格。");
                    return plan;
                }
                foreach(var job in jobs){
                    var group=P2减伤奶轴.Groups[0].Split(' ').Contains(job.ToString())?"血仇":
                        "MNK DRG NIN SAM RPR VPR".Split(' ').Contains(job.ToString())?"牵制":
                        "BLM SMN RDM PCT".Split(' ').Contains(job.ToString())?"昏乱":
                        new Dictionary<Job,string>{{Job.WHM,"医济"},{Job.SCH,"士气高扬之策"},{Job.AST,"阳星相位"},{Job.SGE,"均衡预后"},{Job.BRD,"行吟"},{Job.DNC,"防守之桑巴"},{Job.MCH,"策动"}}[job];
                    plan.Add(job,job==jobs[1]?11:52,group,job==jobs[1]?"开场顺劈":"万物终结");
                }
                return plan;
            }
            var selected=new P2Sheet[8];
            selected[phase]=plan;
            ReadPages(path,selected);
            if(plan.Items.Count==0&&plan.Floors.Count==0)throw new InvalidDataException("当前阵容没有安排。请先在对应阶段页勾选技能并保存，或清空路径试用示例。");
            return plan;
        }

        // One file handle and one pass over the participating sheets. The eyes live
        // on the P3 worksheet but belong to the P4 simulation.
        internal static void ReadPages(string path,P2Sheet[] selected)
        {
            using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite))
            using(var z=new ZipArchive(file,ZipArchiveMode.Read)){
                XNamespace ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                var book=Read(z,"xl/workbook.xml");
                var rels=Read(z,"xl/_rels/workbook.xml.rels");
                var strings=z.GetEntry("xl/sharedStrings.xml")==null?new string[0]:Read(z,"xl/sharedStrings.xml").Elements(ns+"si").Select(Text).ToArray();
                for(int page=1;page<=7;page++){
                    if(selected[page]==null && !(page==3 && selected[4]!=null))continue;
                    string prefix="P"+page+"_";
                    var tab=book.Descendants(ns+"sheet").SingleOrDefault(x=>((string)x.Attribute("name")??"").StartsWith(prefix,StringComparison.Ordinal));
                    if(tab==null)throw new InvalidDataException("找不到工作表 "+prefix);
                    var rel=tab.Attributes().Single(x=>x.Name.LocalName=="id").Value;
                    var target=rels.Elements().Single(x=>(string)x.Attribute("Id")==rel).Attribute("Target").Value;
                    var cells=new Dictionary<string,string>();
                    foreach(var c in Read(z,target.StartsWith("/")?target.Substring(1):"xl/"+target).Descendants(ns+"c")){
                        var v=(string)c.Element(ns+"v")??"";
                        var t=(string)c.Attribute("t");
                        cells[(string)c.Attribute("r")]=(t=="s"?strings[int.Parse(v)]:t=="inlineStr"?Text(c):v).Trim();
                    }
                    string Get(string key)=>cells.TryGetValue(key,out var v)?v:"";
                    DsrSupportClock.Validate(page,Get);
                    if(page==2 && (Get("F15")!="百雷"||Get("F31")!="天踵"||Get("F52")!="万物终结"))
                        throw new InvalidDataException("P2 行号与纯净版 v2.01 不一致，请保持机制行顺序。");
                    var cols="J K L M N O P Q R S T U V W X Y Z AA AB AC AD AE AF AG AH AI AK AL AM AN AP AQ AR AS AT AU AW AX AY AZ BA BC BD BE BF BG BI BL BM BN BO BQ BU".Split(' ');
                    var owners="PLD PLD WAR DRK DRK GNB GNB WHM SCH SCH SCH AST SGE SGE MNK DRG NIN SAM RPR BRD MCH DNC BLM SMN RDM RDM PLD PLD PLD PLD DRK DRK DRK DRK DRK DRK WAR WAR WAR WAR WAR GNB GNB GNB GNB GNB PLD WAR WAR WAR WAR DNC MNK".Split(' ');
                    var heals="BW BY CA CC CE CJ CL CN CP CR CW CY DA DC DE DJ DL DN DP DR".Split(' ');
                    for(int row=8;row<=DsrSupportClock.Last[page];row++){
                        bool eyes=page==3 && row>=38;
                        var plan=selected[eyes?4:page];
                        if(plan==null)continue;
                        int key=eyes?row+100:row;
                        string label=Get("F"+row);
                        string raw=Get("DY"+row);
                        if(raw!=""&&raw!="0"){
                            if(!double.TryParse(raw.TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out var percent)||double.IsNaN(percent)||percent<=0||percent>100)
                                throw new InvalidDataException("DY"+row+" 应填写 0% 到 100% 之间的比例。");
                            var type=Get("H"+row);
                            if(type!="物理"&&type!="魔法")throw new InvalidDataException("DY"+row+" 仅支持标明物理或魔法的行。");
                            plan.Floors[key]=percent>1||raw.EndsWith("%")?percent/100:percent;
                            plan.Damage[key]=type;
                        }
                        for(int i=0;i<cols.Length;i++){
                            string col=cols[i],v=Get(col+row);
                            if(v==""||v=="0"||v=="FALSE")continue;
                            if(v!="1"&&v!="TRUE"&&v!="√"&&v!="✓")throw new InvalidDataException(col+row+" 请勾选或填 1");
                            plan.Add((Job)Enum.Parse(typeof(Job),owners[i]),key,col=="BC"?"星云":Get(col+"6"),label);
                        }
                        for(int i=0;i<heals.Length;i++){
                            var name=Get(heals[i]+row);
                            if(name!=""&&name!="无"&&name!="0")plan.Add(new[]{Job.WHM,Job.SCH,Job.AST,Job.SGE}[i/5],key,name,label);
                        }
                    }
                }
            }
        }
        void Add(Job job,int row,string name,string label)
        {
            int slot=Array.IndexOf(Jobs,job);
            if(slot<0)return;
            name=name.Split('（','(')[0].Trim();
            if(name=="阳星天宫图")name="天宫图";
            if(!Ids.ContainsKey(name))throw new InvalidDataException("第 "+row+" 行无法识别技能 "+name);
            if(!Items.Any(i=>i.Row==row&&i.Slot==slot&&i.Name==name))
                Items.Add(new Entry{Row=row,Slot=slot,Name=name,Event=label});
        }
    }
}

