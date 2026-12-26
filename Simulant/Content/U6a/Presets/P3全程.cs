using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(3.3)]
    internal sealed class P3末段追魂炮 : P3练习
    {
        public override string Name => "P3 末段（四塔、武神枪与双追魂炮）";
        protected override string MoogleDescription => TowerInstructions;
        public override string Description => "从第一次腾龙枪到狂暴读条结束。奶远留塔向外引三条武神枪，MT 接本体线、ST 接分身线，其他人躲枪和两处五米死刑。实际走到线或发线者旁可接线，两个坦克互换也可通过。末段南向腾龙枪需躲开。只考走位，不考减伤与输出。";
        public override Type SimLogicType => typeof(P3末段追魂炮逻辑);
    }

    [PhaseSelectionOrder(3.4)]
    internal sealed class P3尼德霍格全程 : P3练习
    {
        public override string Name => "P3 完整阶段（尼德霍格）";
        protected override string MoogleDescription => DiveInstructions + "第三轮龙炮锁向后 MT 朝北引两次直线普攻，其他人让开。" + TowerInstructions;
        public override string Description => "约两分钟，从灭绝之诗、三轮堕天、两次内外、四方人数塔一路练到武神枪、双追魂炮、南向腾龙枪和狂暴读条结束。Westhogg；奶远留塔，坦克与近战补位。开场及末段按 MT 判直线普攻，末轮堕天重叠的两次普攻仅演出。无真实伤害、仇恨变化、减伤或输出门槛；不含转 P4。";
        public override Type SimLogicType => typeof(P3尼德霍格全程逻辑);
        public P3尼德霍格全程()
        {
            Options.Add(new ComboBoxOption<int>(nameof(P3尼德霍格全程逻辑.MyNumber),"堕天本人顺位",0,
                new Map<int> { [0]="随机", [1]="一号", [2]="二号", [3]="三号" }));
        }
    }
    internal sealed class P3尼德霍格全程逻辑 : P3阶段末段逻辑
    {
        [SimOption] public int MyNumber { get; set; }
        public P3尼德霍格全程逻辑(PluginHost host,SimPresetBase preset) : base(host,preset) {}
        protected override void Arrange(SimTimeline tl)
        {
            EntityManager.SupportRun?.Append(tl,10,37,Boss,this,120.8);
            Attach(tl,true,MyNumber);
        }
    }
    internal sealed class P3末段追魂炮逻辑 : P3阶段末段逻辑
    {
        public P3末段追魂炮逻辑(PluginHost host,SimPresetBase preset) : base(host,preset,4) {}
        protected override void Arrange(SimTimeline tl) => Attach(tl,false);
    }

    internal abstract class P3阶段末段逻辑 : P3练习逻辑
    {
        private static readonly string[] Roles={"MT","ST","H1","H2","D1","D2","D3","D4"};
        private static readonly string[] Corners={"西北","东北","东南","西南"};
        private readonly float[] _lines=new float[4];
        private readonly int[] _holders=new int[2], _botGoal={-1,-1};
        private int[] _need,_dest;
        private int[] TowerAnchors => UseMoogleGuide ? P3分工.MoogleAnchors : P3LatePlan.Anchors;
        private int _quiet;
        private bool _tracking;
        private double _shift;
        private float _cleave;
        protected P3阶段末段逻辑(PluginHost host,SimPresetBase preset,int divers=8):base(host,preset,divers) {}
        protected void Attach(SimTimeline tl,bool full,int number=0)
        {
            _quiet=Random.Next(4);
            _need=P3LatePlan.Counts(Random);
            _dest=P3分工.AssignTowers(_need);
            _shift=full ? 0 : 2-P3LatePlan.Lance;
            for (int slot=0;slot<8;slot++)
            {
                Vector2 start=Home(slot);
                Party[slot].Pos=start;
                MoveBot(slot,start,0.25,full ? P3LatePlan.Dive : 2);
            }
            if (full) P3LatePlan.ScheduleWhole(tl,new P3ThreeDiveSequence(this,Boss,Divers,PlayerSlot-1,number,0),Step);
            else P3LatePlan.Schedule(tl,false,Step);
        }
        private static Vector2 Home(int slot) => slot==0 ? Center+new Vector2(0,-5):
            Center+new Vector2(slot%2==0 ? 4+(slot%3)*0.3f : -4-(slot%3)*0.3f, 3.5f+slot*0.1f);
        private SimActor Caster(int corner) => Divers[corner];
        private SimActor Source(int index) => index==0 ? Boss : Caster(_quiet);
        private Vector2 SourcePos(int index) => index==0 ? Center : P3LatePlan.Towers[_quiet];
        private void Walk(int slot,Vector2 pt,double arrive,double hold) => MoveBot(slot,pt,arrive+_shift,hold+_shift);
        private void Fail(string mechanic,string detail,IEnumerable<int> slots) => ReportPracticeMistake(slots,mechanic+"："+detail);

        private void Step(string name)
        {
            switch(name)
            {
                case "Arrival": Boss.ExecuteActionEffect(26376u,Boss); break;
                case "Chorus": LanceHelper.ExecuteActionEffect(26377u,LanceHelper,0,Party,8); break;
                case "OpeningAuto": case "FinalAuto": Auto(true); break;
                case "MidAuto": Auto(UseMoogleGuide); break;
                case "PrepareFour": PrepareFour(); break;
                case "LanceCast": StartLance(false); break;
                case "SouthLance": StartLance(true); break;
                case "LanceVisual": case "SouthVisual": Boss.ExecuteActionEffect(26379u,Boss,_cleave); break;
                case "SouthHit": FinishLance(); break;
                case "LanceHit":
                    FinishLance();
                    if (UseMoogleGuide)
                        for (int i=0;i<4;i++)
                        {
                            Walk(TowerAnchors[i],P3LatePlan.MoogleTowerPoint(i,true),P3LatePlan.TowersOpen+.8,P3LatePlan.TowersOpen+1);
                            Walk(P3LatePlan.Flex[i],P3LatePlan.MoogleTowerPoint(i,false),P3LatePlan.TowersOpen-.1,P3LatePlan.TowersOpen+.1);
                        }
                    break;
                case "TowersOpen": OpenTowers(); break;
                case "FourTowers": Soak(); break;
                case "StartTethers": BeginTethers(); break;
                case "TetherPickup": PollTethers(); break;
                case "LockThreeLines": AimLines(); break;
                case "SoulsAndLines": ResolveSouls(); break;
                case "RetireFour":
                    for (int i=0;i<4;i++) Park(Caster(i));
                    for (int i=0;i<8;i++) Walk(i,Home(i),P3LatePlan.SoulsHit+4,P3LatePlan.SouthLance+0.1);
                    break;
                case "EnrageCast":
                    Speak("狂暴读条。走位练习到读条结束，不检验输出。");
                    Boss.Cast(29750u,target:Boss,castTime:11,executeOnFinish:false); break;
                case "PracticeComplete":
                    if(!IsStage && Session.TrySetResult(SimSessionResult.Cleared)) Speak(PracticeCompletion("通过："+_preset.Name));
                    FinishTimeline(); break;
                default: throw new InvalidOperationException(name);
            }
        }

        private void Auto(bool judge)
        {
            var target=Party[0]; var d=target.JudgementPosition-Center;
            float h=d.LengthSquared()>0.0001f ? P3LatePlan.Bearing(d) : (float)Math.PI;
            var area=ActionArea.Rectangle(60,3);
            var hit=Enumerable.Range(0,8).Where(i=>i==0 || area.Contains(Party[i].JudgementPosition,Center,h)).ToArray();
            Boss.Heading=h;
            Boss.ExecuteActionEffect(26416u,target,h,hit.Select(i=>Party[i]),8);
            if(judge && hit.Length>1) Fail("尼德霍格直线普攻",string.Join("、",hit.Where(i=>i!=0).Select(i=>Roles[i]))+"站在 MT 身后。",hit.Where(i=>i!=0));
        }
        private void PrepareFour()
        {
            if (UseMoogleGuide)
                Guide("［莫古力］西北 MT/D3，东北 ST/D4，西南 H1/D1，东南 H2/D2。坦近贴塔内缘，面向场中看左、右、对角补位。奶远站数字标引枪。MT 本体、ST 分身接线。");
        }
        private void StartLance(bool south)
        {
            Vector2 direction=south ? new Vector2(0,1) : Party[Random.Next(8)].JudgementPosition-Center;
            if(direction.LengthSquared()<0.01f) direction=new Vector2(0,1);
            direction=Vector2.Normalize(direction);
            _cleave=P3LatePlan.Bearing(direction);
            Boss.Heading=_cleave;
            Boss.Cast(26379u,target:Boss,castTime:2.9f,executeOnFinish:false);
            var source=LanceHelper;
            source.ActorSetPos(new Vector3(Center,0),_cleave);
            source.Cast(26380u,target:source,omenPosition:new Vector3(Center,0),omenHeading:_cleave,castTime:3.5f,executeOnFinish:false);

            for(int i=0;i<8;i++)
            {
                var current=Party[i].Pos;
                // A safe actor holds their position. A targeted actor sidesteps to the closest side.
                var safe=P3LatePlan.DodgeLance(current,_cleave);
                double end=south ? P3LatePlan.SouthCone : P3LatePlan.Cone;
                Walk(i,safe,end-0.18,end+0.08);
            }
        }
        private void FinishLance()
        {
            var area=ActionArea.Cone(13,90);
            var hit=Enumerable.Range(0,8).Where(i=>area.Contains(Party[i].JudgementPosition,Center,_cleave)).ToArray();
            LanceHelper.ExecuteActionEffect(26380u,LanceHelper,_cleave,hit.Select(i=>Party[i]),8);
            if(hit.Length>0) Fail("腾龙枪",string.Join("、",hit.Select(i=>Roles[i]))+"进入正面扇形。",hit);
        }
        private void OpenTowers()
        {
            for(int i=0;i<4;i++)
            {
                var c=Caster(i); var pt=P3LatePlan.Towers[i];
                ShowTower(c,pt,_need[i],(float)(P3LatePlan.TowersHit-P3LatePlan.TowersOpen),false);
                Walk(TowerAnchors[i],UseMoogleGuide ? P3LatePlan.MoogleTowerPoint(i,true) : P3LatePlan.Outward(i,.8f),P3LatePlan.TowersHit-0.5,P3LatePlan.Bait+0.1);
                Walk(P3LatePlan.Flex[i],UseMoogleGuide ? P3LatePlan.MoogleTowerPoint(_dest[i],false) : P3LatePlan.Outward(_dest[i],-.9f),P3LatePlan.TowersHit-0.5,P3LatePlan.TowersHit+0.1);
            }
            Speak("四方塔："+string.Join("，",Enumerable.Range(0,4).Select(i=>Corners[i]+_need[i]+"人"))+"。");
        }
        private void Soak()
        {
            ClearTowers();
            EntityManager.RunMechanic(new MechanicGroup(Enumerable.Range(0,4).Select(i=>
                new AreaMechanic(Corners[i]+"人数塔",ActionArea.Circle(TowerRadius),P3LatePlan.Towers[i]) {
                    RequiredPlayers=_need[i], FailureSeverity=MechanicFailureSeverity.Warning,
                    Failed=PracticeAreaFailure(Corners[i]+"人数塔",new[]{TowerAnchors[i]}.Concat(P3LatePlan.Flex.Where((slot,group)=>_dest[group]==i)).ToArray()),
                    Visual=r=>Caster(i).ExecuteActionEffect(r.Success ? TowerAction(_need[i],false) : 26395u,Caster(i),
                        hitTargets:r.Success ? r.HitActors : Party,packetTargetCapacity:8)
                })) {Name="末段四方塔"});
        }
        private void BeginTethers()
        {
            var untanked=Enumerable.Range(2,6).OrderBy(i=>Random.Next()).ToArray();
            _holders[0]=untanked[0]; _holders[1]=untanked[1]; _tracking=true;
            for(int j=0;j<2;j++) Source(j).TetherTo(Party[_holders[j]],84);
            if(PlayerSlot<=2 || _holders.Contains(PlayerSlot-1))
                BlindCue("［追魂炮］本体线 "+Roles[_holders[0]]+" · 分身线 "+Roles[_holders[1]]);
            for(int i=0;i<4;i++)
            {
                if(i!=_quiet) Walk(TowerAnchors[i],UseMoogleGuide ? P3LatePlan.MoogleTowerPoint(i,true) : P3LatePlan.Outward(i,1.4f),P3LatePlan.Bait-0.3,P3LatePlan.Bait+0.05);
                else Walk(TowerAnchors[i],Rest(TowerAnchors[i]),P3LatePlan.Bait+0.3,P3LatePlan.SoulsHit+0.3);
            }
            Walk(4,Rest(4),P3LatePlan.Bait-0.2,P3LatePlan.SoulsHit+0.3);
            Walk(5,Rest(5),P3LatePlan.Bait-0.2,P3LatePlan.SoulsHit+0.3);
            PollTethers();
        }
        private Vector2 Rest(int slot) => UseMoogleGuide ? P3LatePlan.MoogleAfterBait(slot) :
            Center+new Vector2(slot==2 || slot==4 || slot==6 ? -7.4f : 7.4f, 0);
        private void PollTethers()
        {
            if(!_tracking) return;
            // A tank's bot walks to the actual source. If the human tank takes the other
            // tether first, the bot picks up whichever beam is still unclaimed.
            for(int tank=0;tank<2;tank++)
            {
                int held=Array.IndexOf(_holders,tank), other=Array.IndexOf(_holders,1-tank);
                int job=held>=0 ? held : other>=0 ? 1-other : tank;
                var pos=SourcePos(job);
                if(_botGoal[tank]!=job)
                {
                    _botGoal[tank]=job;
                    if(tank!=PlayerSlot-1 && !Party[tank].IsRemoteParticipant)
                        Party[tank].FollowForMechanic(()=>SimPosition.Ellipse(pos,0.05f),Origin+_shift+P3LatePlan.SoulsHit+0.2);
                }
                if(held>=0) continue;
                if(tank!=PlayerSlot-1 && !Party[tank].IsRemoteParticipant)
                {
                    if(_holders[job]>=2 && P3LatePlan.TouchesTether(Party[tank].Pos,SourcePos(job),Party[_holders[job]].Pos))
                        TakeTether(job,tank);
                }
                else
                {
                    int first=Enumerable.Range(0,2).Where(j=>_holders[j]>=2 && P3LatePlan.TouchesTether(Party[tank].Pos,SourcePos(j),Party[_holders[j]].Pos))
                        .OrderBy(j=>Vector2.DistanceSquared(Party[tank].Pos,SourcePos(j))).DefaultIfEmpty(-1).First();
                    if(first>=0) TakeTether(first,tank);
                }
            }
        }
        private void TakeTether(int j,int tank)
        {
            Source(j).CancelTether(0,84); _holders[j]=tank; Source(j).TetherTo(Party[tank],84);
            if(tank==PlayerSlot-1)BlindCue("［追魂炮］你已接"+(j==0?"本体线":"分身线"));
        }
        private void AimLines()
        {
            var pos=Party.Select(p=>p.JudgementPosition).ToArray();
            if (UseMoogleGuide) Guide("武神枪锁向。D3 去 D、D4 去 B，治疗和近战去 C。双坦在本体和分身脚下接线。");
            for(int i=0;i<4;i++)
            {
                if(i==_quiet) continue;
                var c=Caster(i); var at=P3LatePlan.Towers[i]; int bait=P3LatePlan.Baiter(at,pos);
                var dir=pos[bait]-at;
                if(dir.LengthSquared()<0.001f) dir=at-Center;
                _lines[i]=P3LatePlan.Bearing(dir);
                AimAt(c,at,_lines[i]);
            }
            for(int slot=2;slot<8;slot++) Walk(slot,Rest(slot),P3LatePlan.SoulsHit-0.6,P3LatePlan.SoulsHit+0.2);
        }
        private void ResolveSouls()
        {
            PollTethers(); _tracking=false;
            var pos=Party.Select(p=>p.JudgementPosition).ToArray();
            var errors=new List<string>();
            var offenders=new HashSet<int>();
            for(int j=0;j<2;j++)
            {
                var src=Source(j); int slot=_holders[j]; int[] hits=P3LatePlan.BlastHits(pos,slot);
                src.CancelTether(0,84);
                src.ExecuteActionEffect(26396u,Party[slot],hitTargets:hits.Select(i=>Party[i]),packetTargetCapacity:8);
                if(slot>=2) offenders.UnionWith(Enumerable.Range(0,2).Except(_holders));
                offenders.UnionWith(hits.Where(i=>i!=slot));
                if(slot>=2) errors.Add((j==0?"本体":"分身")+"线仍在"+Roles[slot]+"身上");
                if(hits.Length>1) errors.Add(Roles[slot]+"的追魂炮波及"+string.Join("、",hits.Where(i=>i!=slot).Select(i=>Roles[i])));
            }
            var rect=ActionArea.Rectangle(62,8);
            for(int i=0;i<4;i++)
            {
                if(i==_quiet) continue;
                var c=Caster(i);
                var hit=Enumerable.Range(0,8).Where(s=>rect.Contains(pos[s],P3LatePlan.Towers[i],_lines[i])).ToArray();
                c.ExecuteActionEffect(26378u,c,_lines[i],hit.Select(s=>Party[s]),8);
                offenders.UnionWith(hit);
                if(hit.Length>0) errors.Add(Corners[i]+"武神枪击中"+string.Join("、",hit.Select(s=>Roles[s])));
            }
            if(!P3LatePlan.SafeSoulPair(pos,_holders[0],_holders[1]) || errors.Count>0)
                Fail("双追魂炮与武神枪",errors.Count>0 ? string.Join("；",errors) : "须由两个坦克分别接线。",offenders);
        }
    }
}
