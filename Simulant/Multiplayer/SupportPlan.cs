using Simulant.Content.U6a.Presets;
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Job=Simulant.Game.FFCS.Client.Game.Character.Job;

namespace Simulant.Multiplayer
{
    // Only transmit typed P2 assignments. Never send file paths, workbook text or game actor IDs.
    internal static class SupportPlan
    {
        static readonly string[] Labels=("开场|平A|阿斯卡隆之仁|阿斯卡隆之威|阿斯卡隆之威|阿斯卡隆之威|雷枪|百雷|阿斯卡隆之仁|沉重冲击|空间破碎|邪龙魔炎|穿天|圣盾猛击|圣光剑舞|圣光剑舞|圣光剑舞|信仰|圣光剑舞|圣光剑舞|圣光剑舞|古代爆震|平A|天踵|阿斯卡隆之威|阿斯卡隆之威|阿斯卡隆之威|圣杖|双眼|神圣裂斩|神圣裂斩|神圣裂斩|神圣裂斩|严冬风暴|信仰|神圣彗星|神圣彗星|神圣彗星|神圣彗星|神圣彗星|神圣彗星|神圣彗星|坚定信仰|信仰|万物终结|奋力一挥|奋力一挥|以太爆发").Split('|');
        static void Require(bool ok){if(!ok)throw new InvalidDataException("房主减奶安排无效或版本不一致。");}
        internal static byte[] Encode(P2Sheet p)
        {
            Require(p.Phase==2 && p.Items.Count<=2304);
            using(var s=new MemoryStream())
            using(var w=new BinaryWriter(s)){
                foreach(var j in p.Jobs)w.Write((byte)j);
                w.Write((byte)p.Minimum);
                w.Write((ushort)p.Items.Count);
                foreach(var e in p.Items){w.Write((byte)e.Row);w.Write((byte)e.Slot);w.Write(checked((ushort)e.Id));}
                w.Write((byte)p.Floors.Count);
                foreach(var f in p.Floors){w.Write((byte)f.Key);w.Write(p.Damage[f.Key]=="魔法");w.Write(f.Value);}
                return s.ToArray();
            }
        }
        internal static P2Sheet Decode(byte[] bytes,int slot)
        {
            using(var r=new BinaryReader(new MemoryStream(bytes))){
                var p=new P2Sheet{Phase=2,Player=slot,Jobs=new Job[8]};
                for(int i=0;i<8;i++){
                    p.Jobs[i]=(Job)r.ReadByte();
                    Require(DsrSupportPreset.Groups[Math.Min(2,i/2)].Split(' ').Contains(p.Jobs[i].ToString()));
                }
                p.Minimum=r.ReadByte();
                Require(p.Jobs.Distinct().Count()==8 && p.Minimum>=1 && p.Minimum<=8);
                int count=r.ReadUInt16();
                Require(count<=2304);
                for(int i=0;i<count;i++){
                    int row=r.ReadByte(),index=r.ReadByte();
                    uint id=r.ReadUInt16();
                    var name=P2Sheet.Ids.FirstOrDefault(x=>x.Value==id).Key;
                    Require(row>=8&&row<=55&&index<8&&name!=null);
                    p.Items.Add(new P2Sheet.Entry{Row=row,Slot=index,Name=name,Event=Labels[row-8]});
                }
                int floors=r.ReadByte();
                Require(floors<=48 && floors+count>0);
                for(int i=0;i<floors;i++){
                    int row=r.ReadByte();
                    bool magic=r.ReadBoolean();
                    double value=r.ReadDouble();
                    Require(row>=8&&row<=55&&value>0&&value<=1);
                    p.Floors.Add(row,value);
                    p.Damage.Add(row,magic?"魔法":"物理");
                }
                Require(r.BaseStream.Position==bytes.Length);
                return p;
            }
        }
        internal static void Publish(DsrRound round,P2Sheet plan)
        {
            var bytes=Encode(plan);
            for(int i=0;i<bytes.Length;i+=500){
                int n=Math.Min(500,bytes.Length-i);
                var part=new byte[n+2];
                part[0]=(byte)(i/500);part[1]=(byte)(i+n==bytes.Length?1:0);
                Array.Copy(bytes,i,part,2,n);
                round.Send(15,part);
            }
        }
        internal static async Task<P2Sheet> Receive(DsrRound round,Func<bool> active)
        {
            using(var data=new MemoryStream()){
                int part=0;
                var timer=System.Diagnostics.Stopwatch.StartNew();
                while(active()&&timer.Elapsed.TotalSeconds<25){
                    var packet=round.Take();
                    if(packet==null){await Task.Delay(25);continue;}
                    Require(packet.Length>=5&&packet.Length<=504&&packet[0]==15&&packet[2]==part++&&part<=20);
                    data.Write(packet,4,packet.Length-4);
                    if(packet[3]==1)return Decode(data.ToArray(),round.Slot);
                }
                throw new InvalidOperationException("未收到房主减奶表，请检查房主导入结果。");
            }
        }
    }
}
