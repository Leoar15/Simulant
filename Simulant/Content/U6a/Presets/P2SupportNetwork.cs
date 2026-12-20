using Simulant.Core;
using Simulant.Multiplayer;
using Simulant.Simulation;
using Simulant.Simulation.Runtime;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal sealed partial class P2SupportRun
    {
        internal DsrRound Link;
        // Use the origin of each actual scene, never wall-clock time on another PC.
        readonly Dictionary<int,double> origins=new Dictionary<int,double>();
        readonly Queue<byte[]> pending=new Queue<byte[]>();
        volatile int segment;
        SimLogicBase activeLogic;
        bool Judge=>Link==null||Link.Owner;
        bool Human(int index)=>index==self||Link?.IsRemote(index+1)==true;
        static byte Bits(IEnumerable<int> slots)=>(byte)slots.Aggregate(0,(m,s)=>m|(1<<s));
        static int[] Slots(int mask)=>Enumerable.Range(0,8).Where(i=>(mask&(1<<i))!=0).ToArray();

        void Announce(Cast c)
        {
            if(Link==null||segment==0)return;
            int part=segment;
            double origin;
            lock(gate)if(!origins.TryGetValue(part,out origin))return;
            using(var s=new MemoryStream())
            using(var w=new BinaryWriter(s)){
                w.Write((byte)c.Slot);w.Write((byte)part);w.Write((ushort)c.Id);
                w.Write((float)(c.Time-origin));w.Write(Bits(c.Hits));
                w.Write(c.Ground.HasValue);
                w.Write(c.Ground?.X??0);w.Write(c.Ground?.Y??0);
                Link.Send(Link.Owner?(byte)17:(byte)16,s.ToArray());
            }
        }

        internal void Pump()
        {
            if(Link==null)return;
            for(int n=0;n<64;n++){
                byte[] packet=Link.Take();
                if(packet==null)break;
                if(pending.Count>=128)throw new InvalidDataException("减奶事件积压");
                pending.Enqueue(packet);
            }
            int count=pending.Count;
            while(count-->0){
                var packet=pending.Dequeue();
                if(packet[0]==18){
                    if(activeLogic==null){pending.Enqueue(packet);continue;}
                    if(packet.Length!=7||Link.Owner)throw new InvalidDataException("减奶结果无效");
                    ShowResult(BitConverter.ToInt16(packet,2),packet[4],packet[5],packet[6]);
                    continue;
                }
                if(packet.Length!=20||packet[0]!=(Link.Owner?16:17))throw new InvalidDataException("技能事件无效");
                int part=packet[3];
                if(part!=8&&part!=14&&part!=35&&part!=41)throw new InvalidDataException("减奶阶段无效");
                if(!origins.TryGetValue(part,out double origin)){pending.Enqueue(packet);continue;}
                var c=new Cast{Slot=packet[2],Id=BitConverter.ToUInt16(packet,4),
                    Time=origin+BitConverter.ToSingle(packet,6),Hits=Slots(packet[10])};
                if(c.Slot>=8||!P2Sheet.Ids.ContainsValue(c.Id)||
                    (Link.Owner&&(packet[1]!=c.Slot+1||!Link.IsRemote(c.Slot+1))))
                    throw new InvalidDataException("技能来源无效");
                if(c.Slot==self)continue;
                if(packet[11]!=0){
                    var pos=new Vector2(BitConverter.ToSingle(packet,12),BitConverter.ToSingle(packet,16));
                    if(!Field(c.Id)||!(Vector2.Distance(pos,new Vector2(100,100))<=55))continue;
                    c.Ground=pos;
                }
                double age=scheduler.ElapsedSeconds-c.Time;
                if(!(age>=-2&&age<=4))continue;
                if(Link.Owner){
                    lock(gate)history.Add(c);
                    Link.Send(17,packet.Skip(2).ToArray());
                }
                if(part==segment)Replay(c);
            }
        }

        void Replay(Cast c)
        {
            SimActor actor=Party[c.Slot];
            if(!actor.IsActive)return;
            var targets=c.Hits.Select(i=>Party[i]).Where(p=>p.IsActive).ToArray();
            if(c.Ground.HasValue){
                actor.ExecuteActionEffectAt(c.Id,new Vector3(c.Ground.Value,actor.Pos3D.Z),actor.Heading,0,targets,8,false);
                return;
            }
            var target=Enemy(c.Id)?currentBoss:Single(c.Id)?targets.FirstOrDefault():actor;
            if(target!=null&&target.IsActive)
                actor.ExecuteActionEffect(c.Id,target,null,Enemy(c.Id)?new[]{target}:targets,8,0,false);
        }

        // The host takes a position snapshot at judgement time and allows a short transit window.
        void Settle(Action<double,Vector2[]> check)
        {
            double at=scheduler.ElapsedSeconds;
            if(Link==null){check(at,null);return;}
            var points=Party.Select(a=>a.Pos).ToArray();
            scheduler.ScheduleAfter(.30,()=>{Pump();check(at,points);},"联机减奶判定");
        }

        void PublishResult(int index,bool pass,int[] offenders,int coverage)
        {
            if(Link==null)return;
            byte[] data=new byte[5];
            BitConverter.GetBytes((short)index).CopyTo(data,0);
            data[2]=(byte)(pass?1:0);data[3]=Bits(offenders);data[4]=(byte)coverage;
            Link.Send(18,data);
        }
        void ShowResult(int index,int pass,int mask,int coverage)
        {
            if(index==short.MinValue){
                GameChat.SendEcho($"［房主减奶汇总］通过 {ok}，失误 {failed}。");return;
            }
            if(index>=plan.Items.Count||index< -55||coverage>8)throw new InvalidDataException("无效的减奶判定");
            var e=index>=0?plan.Items[index]:null;
            string label=e==null?"第 "+(-index)+" 行团减":e.Event+" · "+DsrSupportPreset.Roles[e.Slot]+" "+e.Name;
            if(pass==1){ok++;GameChat.SendEcho("［房主减奶 ✓］"+label+" 覆盖 "+coverage+" 人");}
            else{failed++;activeLogic.ReportPracticeMistake(Slots(mask),"［房主减奶］"+label+" 未达标，覆盖 "+coverage+" 人");}
        }
    }
}
