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
        const int Countdown=255;
        // Use the origin of each actual scene, never wall-clock time on another PC.
        readonly Dictionary<int,double> origins=new Dictionary<int,double>();
        readonly Queue<byte[]> pending=new Queue<byte[]>();
        volatile int segment;
        SimLogicBase activeLogic;
        bool Judge=>Link==null||Link.Owner;
        bool Human(int index)=>index==self||Link?.IsRemote(index+1)==true;
        static byte Bits(IEnumerable<int> slots)=>(byte)slots.Aggregate(0,(m,s)=>m|(1<<s));
        static int[] Slots(int mask)=>Enumerable.Range(0,8).Where(i=>(mask&(1<<i))!=0).ToArray();

        // Timelines may be built out of order (P3 pre-roll), or share one intro (P7).
        // Establish the clock when the segment starts, never when it is constructed.
        void BeginSegment(int first, SimLogicBase logic)
        {
            activeLogic=logic;
            lock(gate){
                origins[first]=scheduler.ElapsedSeconds;
                segment=first;
            }
        }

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
                // 0 normal, 1 ground, 2 second boss in P1, P4 eyes or P6. No actor identifiers.
                int target=c.Ground.HasValue?1:c.AlternateTarget?2:0;
                // Keep the relay's fixed cast length. The upper bits distinguish
                // identical segment numbers (e.g. row 8) in different phases.
                w.Write((byte)(target | (Course==null?0:Phase<<2)));
                w.Write(c.Ground?.X??0);w.Write(c.Ground?.Y??0);
                Link.Send(Link.Owner?(byte)17:(byte)16,s.ToArray());
            }
        }

        bool AcceptPhase(int phase,byte[] packet)
        {
            if(Course==null)return phase==0;
            if(phase<1||phase>7)throw new InvalidDataException("无效的减奶阶段");
            if(phase==Phase)return true;
            // The last peer may still be processing the chapter release.
            if(phase==Phase+1&&PhaseComplete)pending.Enqueue(packet);
            return false;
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
                    if(packet.Length!=(Course==null?7:8)||Link.Owner)throw new InvalidDataException("减奶结果无效");
                    if(Course!=null&&!AcceptPhase(packet[7],packet))continue;
                    if(activeLogic==null){pending.Enqueue(packet);continue;}
                    ShowResult(BitConverter.ToInt16(packet,2),packet[4],packet[5],packet[6]);
                    continue;
                }
                if(packet.Length!=20||packet[0]!=(Link.Owner?16:17))throw new InvalidDataException("技能事件无效");
                if(!AcceptPhase(packet[11]>>2,packet))continue;
                int targetType=packet[11]&3;
                int part=packet[3];
                if(!(Course!=null&&part==Countdown)&&!DsrSupportClock.IsSegment(plan.Phase,part))throw new InvalidDataException("减奶阶段无效");
                if(!origins.TryGetValue(part,out double origin)){pending.Enqueue(packet);continue;}
                var c=new Cast{Slot=packet[2],Id=BitConverter.ToUInt16(packet,4),
                    Time=origin+BitConverter.ToSingle(packet,6),Hits=Slots(packet[10])};
                if(c.Slot>=8||!P2Sheet.Ids.ContainsValue(c.Id)||
                    (Link.Owner&&(packet[1]!=c.Slot+1||!Link.IsRemote(c.Slot+1))))
                    throw new InvalidDataException("技能来源无效");
                if(c.Slot==self)continue;
                if(targetType>2)throw new InvalidDataException("未知技能目标类型");
                if(targetType==2){
                    if(!Enemy(c.Id))throw new InvalidDataException("目标与技能不匹配");
                    c.AlternateTarget=true;
                }
                if(targetType==1){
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
            var target=Enemy(c.Id)?(c.AlternateTarget?alternate:currentBoss):Single(c.Id)?targets.FirstOrDefault():actor;
            if(target!=null&&target.IsActive)
                actor.ExecuteActionEffect(c.Id,target,null,Enemy(c.Id)?new[]{target}:targets,8,0,false);
        }

        // The host takes a position snapshot at judgement time and allows a short transit window.
        int unsettled;
        void Settle(Action<double,Vector2[]> check)
        {
            double at=scheduler.ElapsedSeconds;
            if(Link==null){check(at,null);return;}
            var points=Party.Select(a=>a.Pos).ToArray();
            unsettled++;
            scheduler.ScheduleAfter(.30,()=>{
                Pump();
                check(at,points);
                unsettled--;
            },"联机减奶判定");
        }

        void Summarize()
        {
            if(unsettled>0){
                scheduler.ScheduleAfter(.05,Summarize,"等待减奶判定");
                return;
            }
            PublishResult(short.MinValue,true,Array.Empty<int>(),0);
            GameChat.SendEcho(FinishScore());
        }

        void PublishResult(int index,bool pass,int[] offenders,int coverage)
        {
            if(Link==null)return;
            byte[] data=new byte[Course==null?5:6];
            if(Course!=null)data[5]=(byte)Phase;
            BitConverter.GetBytes((short)index).CopyTo(data,0);
            data[2]=(byte)(pass?1:0);data[3]=Bits(offenders);data[4]=(byte)coverage;
            Link.Send(18,data);
        }
        void ShowResult(int index,int pass,int mask,int coverage)
        {
            if(index==short.MinValue){
                GameChat.SendEcho(FinishScore());return;
            }
            if(index>=plan.Items.Count||(index<0&&!plan.Floors.ContainsKey(-index))||coverage>8||pass>1)
                throw new InvalidDataException("无效的减奶判定");
            var e=index>=0?plan.Items[index]:null;
            string label=e==null?FloorLabel(-index):e.Event+" · "+DsrSupportPreset.Roles[e.Slot]+" "+e.Name;
            if(pass==1){ok++;GameChat.SendEcho("［房主减奶 ✓］"+label+" 覆盖 "+coverage+" 人");}
            else{failed++;activeLogic.ReportPracticeMistake(Slots(mask),"［房主减奶］"+label+" 未达标，覆盖 "+coverage+" 人");}
        }
    }
}
