using Simulant.Content.U6a.Presets;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Job=Simulant.Game.FFCS.Client.Game.Character.Job;

namespace Simulant.Multiplayer
{
    // Only send the selected phase and numeric assignments. Never send file paths, workbook text or game actor IDs.
    internal static class SupportPlan
    {
        // Display the template mechanic name on guests even when they have no local workbook.
        static readonly string[][] Labels={
            null,
            // P1
            ("战斗开始|格里诺_平A|阿代尔斐尔_平A|格里诺_平A|阿代尔斐尔_平A|格里诺_平A|至圣|格里诺_平A|阿代尔斐尔_平A|格里诺_平A|" +
             "阿代尔斐尔_平A|格里诺_平A|无维空间|圣盾猛击|圣光剑舞|圣光剑舞|格里诺_平A|圣光剑舞|圣光剑舞|苍穹炽焰|" +
             "圣光剑舞|格里诺_平A|阿代尔斐尔_平A|格里诺_平A|阿代尔斐尔_平A|格里诺_平A|阿代尔斐尔_平A|多维空间斩|多维空间斩|坚定信仰|" +
             "至圣|格里诺_平A|明光散裂|格里诺_平A|光芒剑|处刑|格里诺_平A|阿代尔斐尔_平A|格里诺_平A|阿代尔斐尔_平A|" +
             "格里诺_平A|阿代尔斐尔_平A|格里诺_平A|阿代尔斐尔_平A|坚定信仰|阿代尔斐尔_平A|天火|格里诺_平A|格里诺_平A|阿代尔斐尔_平A|" +
             "格里诺_平A|至圣|全维/无维空间|阿代尔斐尔_平A|格里诺_平A|阿代尔斐尔_平A|格里诺_平A|格里诺_平A|至圣|全维/无维空间|" +
             "战争狂的决意|光辉剑的决意|空间牢狱|冲击波|冲击波|冲击波|冲击波|光翼闪|冲击波|冲击波|" +
             "冲击波|光翼闪|苍穹刻印|光翼闪|苍穹刻印|光翼闪|苍穹刻印|纯洁心灵|苍穹刻印").Split('|'),
            // P2
            ("战斗开始|平A*2|阿斯卡隆之仁·隐秘|阿斯卡隆之威|阿斯卡隆之威|阿斯卡隆之威|苍穹之阵：雷枪|百雷|阿斯卡隆之仁·隐秘|沉重冲击|" +
             "空间破碎|邪龙魔炎|穿天|圣盾猛击|圣光剑舞|圣光剑舞|圣光剑舞|信仰|圣光剑舞|圣光剑舞|" +
             "圣光剑舞|古代爆震|平A|天踵|阿斯卡隆之威|阿斯卡隆之威|阿斯卡隆之威|苍穹之阵：圣杖|龙眼之邪/邪龙目光|神圣裂斩|" +
             "神圣裂斩|神圣裂斩|神圣裂斩|严冬风暴|信仰|神圣彗星|神圣彗星|神圣彗星|神圣彗星|神圣彗星|" +
             "神圣彗星|神圣彗星|坚定信仰|信仰|万物终结|奋力一挥|奋力一挥|以太爆发").Split('|'),
            // P3
            ("托尔丹消失|灭绝之诗|平A*3|堕天龙炎冲|牙尾连旋/尾牙连旋|黑暗破碎冲/后跳/高跳|暴君之瞳|牙尾连旋/尾牙连旋|黑暗龙炎冲|牙尾连旋/尾牙连旋|" +
             "黑暗破碎冲/回避跳跃/高跳|武神枪|黑暗龙炎冲|牙尾连旋/尾牙连旋|黑暗破碎冲/回避跳跃/高跳|暴君之瞳|武神枪|锐牙/邪尾大回旋|黑暗龙炎冲|锐牙/邪尾大回旋|" +
             "平A|武神枪|平A|腾龙枪|黑暗龙炎冲|追魂炮|武神枪|平A*5|腾龙枪|绝命怒嚎|" +
             "平A|苦闷怒嚎|平A|平A|核爆灾祸|平A|耀星|平A|幻象冲|平A|" +
             "幻象冲|平A|幻象冲|平A|幻象冲|平A|愤怒波动|平A|绝命怒嚎").Split('|'),
            // P4
            ("龙眼消失|空间牢狱|战女神之枪|冲击波|冲击波|冲击波|冲击波|光翼闪|冲击波|冲击波|" +
             "冲击波|冲击波|冲击波|光翼闪|冲击波|冲击波|冲击波|苍穹刻印|冲击波|冲击波|" +
             "苍穹刻印|冲击波|冲击波|冲击波|苍穹刻印|冲击波|苍穹刻印|冲击波|冲击波|冲击波|" +
             "苍穹刻印|冲击波|纯洁心灵|冲击波|冲击波|苍穹刻印|冲击波|冲击波").Split('|'),
            // P5
            ("奥尔什方救出|圣徒洗礼|龙眼之光|平A*2|至天之阵：风枪|雷光链|旋风冲|穿天|螺旋枪|旋风|" +
             "阿斯卡隆之仁·揭示|苍天火液|苍天火液|苍天火液|天火|苍天火液|苍天火液|天火|洁白俯冲/漆黑俯冲|天火|" +
             "无维空间|天火|古代爆震|平A|天踵|阿斯卡隆之威|阿斯卡隆之威|阿斯卡隆之威|至天之阵：死刻|死亡宣告|" +
             "沉重冲击|百雷|战女神之枪|旋风冲|洁白俯冲|沉重冲击|救世之翼|坚定信仰|龙眼之邪|邪龙目光|" +
             "天火|陨石圣星|古代爆震|平A|天踵|阿斯卡隆之威|阿斯卡隆之威|阿斯卡隆之威|以太爆发").Split('|'),
            // P6
            ("托尔丹消失|尼德霍格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|尼德霍格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|邪龙的吐息|圣龙的吐息|冰结环|交错吐息|神圣球|" +
             "暗天球|寒冰吐息|火焰吐息|尼德霍格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|灭杀的誓言|无尽轮回|神圣之翼|神圣之羽|" +
             "邪炎俯冲|尼德霍格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|尼德霍格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|灭杀的誓言|赫拉斯瓦尔格_平A（真龙爪击）|邪念之炎|死亡轮回|圣力俯冲|" +
             "死亡轮回|死亡轮回|死亡轮回|赫拉斯瓦尔格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|燃烧之尾/翼|同归于尽之炎|复仇之炎|尼德霍格_平A（真龙爪击）|" +
             "赫拉斯瓦尔格_平A（真龙爪击）|灭杀的誓言|尼德霍格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|无尽轮回|神圣之翼|神圣之羽|燃烧之尾/翼|尼德霍格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|" +
             "灭杀的誓言|尼德霍格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|邪龙的吐息|圣龙的吐息|冰结环|交错吐息|神圣球|暗天球|寒冰吐息|" +
             "火焰吐息|尼德霍格_平A（真龙爪击）|赫拉斯瓦尔格_平A（真龙爪击）|圣力俯冲/邪炎俯冲|空降|绝命怒嚎").Split('|'),
            // P7
            ("双龙消失|苦闷咆哮|冲击波|异史终结|百京核爆剑|月环或钢铁|三剑一体（DPS）|三剑一体（坦克）|三剑一体（DPS）|三剑一体（坦克）|" +
             "死亡轮回剑（DPS）|死亡轮回剑（坦克）|月环或钢铁|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|" +
             "死亡轮回剑（坦克）|三剑一体（DPS）|三剑一体（坦克）|三剑一体（DPS）|三剑一体（坦克）|十亿核爆剑|月环或钢铁|十亿核爆剑|十亿核爆剑|三剑一体（DPS）|" +
             "三剑一体（坦克）|三剑一体（DPS）|三剑一体（坦克）|百京核爆剑|月环或钢铁|三剑一体（DPS）|三剑一体（坦克）|三剑一体（DPS）|三剑一体（坦克）|死亡轮回剑（DPS）|" +
             "死亡轮回剑（坦克）|月环或钢铁|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|死亡轮回剑（坦克）|" +
             "死亡轮回剑（DPS）|死亡轮回剑（坦克）|三剑一体（DPS）|三剑一体（坦克）|三剑一体（DPS）|三剑一体（坦克）|十亿核爆剑|月环或钢铁|十亿核爆剑|十亿核爆剑|" +
             "三剑一体（DPS）|三剑一体（坦克）|三剑一体（DPS）|三剑一体（坦克）|百京核爆剑|月环或钢铁|三剑一体（DPS）|三剑一体（坦克）|三剑一体（DPS）|三剑一体（坦克）|" +
             "死亡轮回剑（DPS）|死亡轮回剑（坦克）|月环或钢铁|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|" +
             "死亡轮回剑（坦克）|死亡轮回剑（DPS）|死亡轮回剑（坦克）|死亡轮回剑（DPS）|死亡轮回剑（坦克）|三剑一体（DPS）|三剑一体（坦克）|三剑一体（DPS）|三剑一体（坦克）|无尽顿悟剑|" +
             "无尽顿悟剑|无尽顿悟剑").Split('|'),
        };
        // The relay allows 24 preparation frames. Reserve the first for AI settings
        // and keep the full original 12,000-byte workbook budget in the remaining 23.
        const int MaxItems=2304, MaxPlanBytes=12000, MaxParts=23;
        const int ChunkSize=(MaxPlanBytes+MaxParts-1)/MaxParts;

        static void Require(bool ok){if(!ok)throw new InvalidDataException("房主减奶安排无效或版本不一致。");}
        internal static byte[] Encode(P2Sheet p)
        {
            Require(p.Phase>=1 && p.Phase<=7 && !p.Sample);
            if(p.Items.Count>MaxItems)throw new InvalidDataException("单阶段技能安排超过 "+MaxItems+" 项。");
            Require(p.Items.All(e=>DsrSupportClock.IsRow(p.Phase,e.Row)) &&
                    p.Floors.Keys.All(key=>DsrSupportClock.IsRow(p.Phase,key)));
            using(var s=new MemoryStream())
            using(var w=new BinaryWriter(s)){
                w.Write((byte)p.Phase);
                foreach(var j in p.Jobs)w.Write((byte)j);
                w.Write((byte)p.Minimum);
                w.Write((ushort)p.Items.Count);
                foreach(var e in p.Items){w.Write((byte)e.Row);w.Write((byte)e.Slot);w.Write(checked((ushort)e.Id));}
                w.Write((byte)p.Floors.Count);
                foreach(var f in p.Floors){w.Write((byte)f.Key);w.Write(p.Damage[f.Key]=="魔法");w.Write(f.Value);}
                return s.ToArray();
            }
        }
        internal static P2Sheet Decode(byte[] bytes,int slot,int phase) => ReadPhase(bytes,slot,phase,false);

        static P2Sheet ReadPhase(byte[] bytes,int slot,int phase,bool allowEmpty)
        {
            using(var r=new BinaryReader(new MemoryStream(bytes))){
                Require(slot>=1&&slot<=8&&phase>=1&&phase<=7&&r.ReadByte()==phase);
                var p=new P2Sheet{Phase=phase,Player=slot,Jobs=new Job[8]};
                for(int i=0;i<8;i++){
                    p.Jobs[i]=(Job)r.ReadByte();
                    Require(DsrSupportPreset.Groups[Math.Min(2,i/2)].Split(' ').Contains(p.Jobs[i].ToString()));
                }
                p.Minimum=r.ReadByte();
                Require(p.Jobs.Distinct().Count()==8 && p.Minimum>=1 && p.Minimum<=8);
                int count=r.ReadUInt16();
                Require(count<=MaxItems);
                for(int i=0;i<count;i++){
                    int row=r.ReadByte(),index=r.ReadByte();
                    uint id=r.ReadUInt16();
                    var name=P2Sheet.Ids.FirstOrDefault(x=>x.Value==id).Key;
                    Require(DsrSupportClock.IsRow(phase,row)&&index<8&&name!=null);
                    p.Items.Add(new P2Sheet.Entry{Row=row,Slot=index,Name=name,Event=Labels[row>=100?3:phase][row%100-8]});
                }
                int floors=r.ReadByte();
                Require(allowEmpty||floors+count>0);
                for(int i=0;i<floors;i++){
                    int row=r.ReadByte();
                    bool magic=r.ReadBoolean();
                    double value=r.ReadDouble();
                    Require(DsrSupportClock.IsRow(phase,row)&&value>0&&value<=1&&!p.Floors.ContainsKey(row));
                    p.Floors.Add(row,value);
                    p.Damage.Add(row,magic?"魔法":"物理");
                }
                Require(r.BaseStream.Position==bytes.Length);
                return p;
            }
        }
        // Keep the existing relay's 24-frame preparation budget. Encode everything
        // before sending so a failed import can never start a partial course.
        internal static byte[] EncodeCourse(DsrSupportCourse course)
        {
            using(var stream=new MemoryStream())
            using(var w=new BinaryWriter(stream)){
                w.Write((byte)0xC6);
                w.Write((byte)course.Start);
                w.Write(course.ResetCooldowns);
                w.Write((byte)course.Scenery);
                for(int phase=course.Start;phase<=7;phase++){
                    var bytes=Encode(course.Plans[phase]);
                    w.Write(checked((ushort)bytes.Length));
                    w.Write(bytes);
                }
                if(stream.Length>MaxPlanBytes)
                    throw new InvalidDataException("全程安排超过联机容量，请减少安排或选择较晚的起始阶段。");
                return stream.ToArray();
            }
        }

        internal static DsrSupportCourse DecodeCourse(byte[] bytes,int slot)
        {
            Require(bytes.Length<=MaxPlanBytes);
            using(var r=new BinaryReader(new MemoryStream(bytes))){
                Require(r.ReadByte()==0xC6);
                int start=r.ReadByte(),reset=r.ReadByte(),scenery=r.ReadByte();
                Require(start>=1&&start<=7&&reset<=1&&scenery<=1);
                var plans=new P2Sheet[8];
                for(int phase=start;phase<=7;phase++){
                    int length=r.ReadUInt16();
                    Require(length>0&&length<=bytes.Length-r.BaseStream.Position);
                    plans[phase]=ReadPhase(r.ReadBytes(length),slot,phase,true);
                }
                Require(r.BaseStream.Position==bytes.Length);
                return new DsrSupportCourse(plans,start,reset==1,scenery);
            }
        }

        internal static void PublishCourse(DsrRound round,DsrSupportCourse course) => PublishBytes(round,EncodeCourse(course));
        internal static void Publish(DsrRound round,P2Sheet plan) => PublishBytes(round,Encode(plan));

        static void PublishBytes(DsrRound round,byte[] bytes)
        {
            Require(bytes.Length<=MaxPlanBytes);
            for(int i=0;i<bytes.Length;i+=ChunkSize){
                int n=Math.Min(ChunkSize,bytes.Length-i);
                var part=new byte[n+2];
                part[0]=(byte)(i/ChunkSize);part[1]=(byte)(i+n==bytes.Length?1:0);
                Array.Copy(bytes,i,part,2,n);
                round.Send(15,part);
            }
        }
        internal static async Task<P2Sheet> Receive(DsrRound round,int phase,Func<bool> active)
            => Decode(await ReceiveBytes(round,active),round.Slot,phase);
        internal static async Task<DsrSupportCourse> ReceiveCourse(DsrRound round,Func<bool> active)
            => DecodeCourse(await ReceiveBytes(round,active),round.Slot);

        static async Task<byte[]> ReceiveBytes(DsrRound round,Func<bool> active)
        {
            using(var data=new MemoryStream()){
                int part=0;
                var timer=System.Diagnostics.Stopwatch.StartNew();
                while(active()&&timer.Elapsed.TotalSeconds<25){
                    var packet=round.Take();
                    if(packet==null){await Task.Delay(25);continue;}
                    Require(packet.Length>=5&&packet.Length<=ChunkSize+4&&data.Length+packet.Length-4<=MaxPlanBytes&&
                        packet[0]==15&&packet[2]==part++&&part<=MaxParts&&packet[3]<=1);
                    data.Write(packet,4,packet.Length-4);
                    if(packet[3]==1)return data.ToArray();
                }
                throw new InvalidOperationException("未收到房主减奶表，请检查房主导入结果。");
            }
        }
    }
}
