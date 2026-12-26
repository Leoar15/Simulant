using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Environment;
using Simulant.Core.Party;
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
    [PhaseSelectionOrder(4.1)]
    internal sealed class P4龙眼 : DsrPracticePreset
    {
        public override PhaseData Phase=>U6a.P4;
        public override string Name=>"P4 龙眼（接球换线与四轮幻象冲）";
        protected override string MoogleDescription => "KK 式换线。D1、D2 撞西黄球，D3、D4 撞东黄球。幻象冲按 D1、D2 → D3、D4 → 第一轮点名换线。第四冲后转火东侧红眼，练到愤怒波动。检查选中目标，双眼按时间退场。";
        public override string Description=>"南侧集合取双增益，T/H 红线两人吃黄，DPS 接红各吃一个蓝，再去西眼。四轮幻象冲之间依次由双奶、双坦、首轮被点的 DPS 接线。训练仅在对应任务双方之间判接触换线（1.5 米，锁 3 秒）。结束于第四轮，不模拟双眼血量、输出检查和回溯。";
        public override Type SimLogicType=>typeof(P4龙眼逻辑);
        public override List<SimOptionBase> Options {get;}=new List<SimOptionBase>{
            GuideOption(),
            new ComboBoxOption<int>(nameof(P4龙眼逻辑.PlayerSlot),"本人岗位",1,new Map<int>{
                [1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"}),
            new ComboBoxOption<int>(nameof(P4龙眼逻辑.ShowHints),"本人换线提示",1,new Map<int>{[0]="仅显示点名与公共口令",[1]="显示自己的分工"})
        };
    }

    internal sealed class P4龙眼逻辑 : DsrGuideLogic
    {
        [SimOption] public int PlayerSlot {get;set;}
        [SimOption] public int ShowHints {get;set;}
        private static readonly string[] Roles={"MT","ST","H1","H2","D1","D2","D3","D4"}, Corners={"西北","西南","东南","东北"};
        private static readonly Vector2 Park=new Vector2(100,180);
        private readonly SimActor[] _eyes=new SimActor[2],_orbs=new SimActor[6],_divers=new SimActor[2];
        private SimActor _alphinaud,_haurchefant,_ysayle,_estinien;
        private readonly bool[] _popped=new bool[6],_afterTrade=new bool[8];
        private readonly int[] _corner=new int[8];
        private readonly float[] _scale=new float[6];
        private int[] _from=new int[0],_to=new int[0],_first=new int[0];
        private readonly bool[] _swapped=new bool[2];
        private P4EyeState _state;
        private double _origin;
        private int _marked,_stage;
        private bool _orbsLive,_blueOpen;
        private double Now=>Scheduler.ElapsedSeconds-_origin;
        private int Self=>PlayerSlot-1;
        private int OrbRole(int slot)=>P4EyePlan.OrbRole(slot,UseMoogleGuide);
        private int OrbPlayer(int role)=>P4EyePlan.OrbPlayer(role,UseMoogleGuide);
        public P4龙眼逻辑(PluginHost host,SimPresetBase preset):base(host,preset){}
        protected override void BuildTimeline(SimTimeline t)=>t.At(0,()=>GeneratePartyMembers(PlayerSlot,CreateActors),"准备龙眼与小队");

        private void CreateActors()
        {
            _state=new P4EyeState(P4EyeState.RandomMask(Random));_marked=Random.Next(8);
            var ready=WhenAllActorsReady(14,()=>Scheduler.ScheduleAfter(0.3,StartExercise,"龙眼登场"));
            void Spawn(uint id,uint name,Vector2 pt,Action<SimActor> set,bool target=false)
            {
                EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec{BNpcBaseId=id,BNpcNameId=name,Level=90,MaxHealthPoints=4900000,
                    Targetable=target,Pos=new Vector3(pt,0),Heading=0}, a=>{set(a);ready();});
            }
            Spawn(12609,11317,P4EyePlan.East,a=>_eyes[0]=a,true);Spawn(12610,11318,P4EyePlan.West,a=>_eyes[1]=a,true);
            Spawn(13769,4130,P4EyePlan.Ally,a=>_alphinaud=a);
            Spawn(13117,1455,P4EyePlan.Center+new Vector2(-3,8),a=>_haurchefant=a);
            Spawn(13118,11313,P4EyePlan.Center+new Vector2(3,8),a=>_ysayle=a);
            Spawn(13119,11312,P4EyePlan.Center,a=>_estinien=a);
            for(int i=0;i<6;i++){int k=i;Spawn(i<2?12608u:12607u,i<2?11316u:11315u,Park,a=>_orbs[k]=a);}
            for(int i=0;i<2;i++){int k=i;Spawn(12606,3458,Park,a=>_divers[k]=a);}
        }
        private void Say(string s){_host.LogSim(s);GameChat.SendEcho("［龙眼］"+s);}
        private void Fail(string mech,string why,IEnumerable<int> slots)=>ReportPracticeMistake(slots,"龙眼·"+mech+"："+why);
        private void Move(int slot,Vector2 dest,double seconds)
        {
            if(slot==Self)return;
            var now=Scheduler.ElapsedSeconds;
            Party[slot].MoveForMechanic(SimPosition.Ellipse(dest,0.06f),now+seconds,now+Math.Max(seconds+0.5,65-Now),urgent:true);
        }
        private void StartExercise()
        {
            _origin=Scheduler.ElapsedSeconds;
            _eyes[0].TetherTo(_estinien,0xB2);_eyes[1].TetherTo(_estinien,0xB3);
            _haurchefant.TetherTo(Party[_marked],12);_ysayle.TetherTo(_alphinaud,12);
            Party[_marked].ActorControl(ActorControlCategory.TargetIcon,286,Party[_marked].Id);
            BlindCue("［友人之魂］"+(_marked==Self?"你被点名":"点名 "+Roles[_marked]));
            _alphinaud.ActorControl(ActorControlCategory.TargetIcon,287,_alphinaud.Id);
            for(int i=0;i<8;i++){Party[i].Pos=P4EyePlan.Center+new Vector2(i%4-1.5f,i/4);Move(i,P4EyePlan.Ally,2.7);}
            if (!EntityManager.BlindPractice) Say(UseMoogleGuide ? "莫古力 KK 式，先在阿尔菲诺处集合。西黄 D1/D2、东黄 D3/D4。西北 MT、东北 ST、西南 H1、东南 H2 各接一颗蓝球。" :
                "南侧阿尔菲诺处集合取得双增益。黄球西侧 MT/H1、东侧 ST/H2；蓝球西北 D1、西南 D3、东南 D4、东北 D2。");
            var t=new SimTimeline();
            t.At(3,Souls,"双增益");t.At(10.244,()=>_estinien.ExecuteActionEffect(0x68BAu,_estinien,0,Party,8),"苦闷怒嚎");
            t.At(P4EyePlan.Bind-3,()=>{foreach(var eye in _eyes)eye.Cast(0x68BEu,target:eye,castTime:3,executeOnFinish:false);},"邪龙爪牙读条");
            t.At(P4EyePlan.Bind,BindParty,"邪龙爪牙");
            t.At(P4EyePlan.Spawn,()=>{_orbsLive=true;for(int i=0;i<6;i++){_orbs[i].ActorSetPos(new Vector3(Orb(i),0),0);_orbs[i].Entity.Scale=_scale[i]=0.5f;}},"两金四蓝出现");
            t.At(P4EyePlan.Spawn+P4EyePlan.YellowRipe,StartGold,"黄金之珠成熟");
            t.At(P4EyePlan.Spawn+P4EyePlan.BlueRipe,()=>{_blueOpen=true;for(int i=4;i<8;i++)OrbPosition(OrbPlayer(i));Say(EntityManager.BlindPractice?"苍穹之珠已成熟。":UseMoogleGuide?"蓝球已成熟，坦奶带红线各碰自己的球。":"苍穹之珠已成熟，DPS 带红线分别碰自己的球。");},"苍穹之珠成熟");
            t.At(P4EyePlan.Spawn+P4EyePlan.YellowBurst,()=>Expire(true),"黄球最晚处理");
            t.At(P4EyePlan.Spawn+P4EyePlan.BlueBurst,()=>Expire(false),"蓝球最晚处理");
            t.At(41.676,()=>{foreach(var e in _eyes)e.Cast(0x68C3u,target:e,castTime:3,executeOnFinish:false);},"幻象冲读条");
            t.At(44.676,()=>{foreach(var e in _eyes)e.ExecuteActionEffect(0x68C3u,e);},"双眼幻象冲");
            for(int i=0;i<4;i++){int wave=i;t.At(P4EyePlan.Dives[i],()=>Dive(wave),"第"+(i+1)+"轮幻象冲");}
            t.Repeat(P4EyePlan.Bind+0.01,0.10,424,i=>Tick(),"碰球与接触换线");
            if (UseMoogleGuide) AddRage(t);
            else t.At(62.2,Finish,"结束第四轮");
            EntityManager.SupportRun?.Append(t,138,156,_eyes[0],this,0,_eyes[1]);
            Play(t);
        }
        // 采用先击破蓝眼的固定进度。仇恨和队友的战斗目标不代替本人的转火操作。
        private void AddRage(SimTimeline t)
        {
            bool focused = false;
            t.At(61.6,()=>{
                DefeatEye(1);
                EntityManager.SetCombatTarget(_eyes[0]);
                Say("蓝眼已破，请选中东侧红眼，准备愤怒波动减伤。");
                for (int slot=0;slot<8;slot++) Move(slot,P4EyePlan.East+new Vector2(-3,slot*.4f-1.4f),4.3);
            },"第四冲结束，蓝眼退场");
            t.Repeat(61.65,.1,101,_=>{
                if (!focused) focused=P4RewindPlan.TargetSeen(false,_eyes[0].Address,
                    SimPartyService.GetSelectedTarget(),SimPartyService.GetSelectedTarget(preferSoftTarget:true));
            },"转火东侧红眼");
            t.At(64.7,()=>_eyes[0].Cast(0x68BDu,target:_eyes[0],castTime:5.7f,executeOnFinish:false),"愤怒波动读条");
            t.At(70.65,()=>_eyes[0].ExecuteActionEffect(0x68BDu,_eyes[0],0,Party,8),"愤怒波动结算");
            t.At(71.9,()=>{
                if (!focused) Fail("愤怒波动","第四冲后没有选中东侧红眼。",new[]{Self});
                EntityManager.SetCombatTarget(null);
                DefeatEye(0);
            },"转火检查与红眼退场");
            t.At(74.8,Finish,"解除双眼连线");
        }
        private void DefeatEye(int index)
        {
            var eye=_eyes[index];
            eye.Entity.SetNetworkVitals(0);
            eye.ActorControl(ActorControlCategory.DeathAnimation);
            eye.ActorControl(ActorControlCategory.SetStatus,2);
            eye.SetTargetable(false);
            EntityManager.SetEnemyListVisibility(eye,false);
        }
        private void Souls()
        {
            var p=Party.Select(a=>a.JudgementPosition).ToArray();
            var friend=P4EyePlan.Splash(p,p[_marked],5);var devotion=P4EyePlan.Splash(p,P4EyePlan.Ally,5);
            _haurchefant.ExecuteActionEffect(0x68C5u,Party[_marked],0,friend.Select(i=>Party[i]),8);
            _ysayle.ExecuteActionEffect(0x68C6u,_alphinaud,0,devotion.Select(i=>Party[i]),8);
            _haurchefant.CancelTether(0,12);_ysayle.CancelTether(0,12);
            foreach(int i in friend)Party[i].SetStatus((ushort)0xABC,65,source:_haurchefant);
            foreach(int i in devotion)Party[i].SetStatus((ushort)0xABD,65,source:_ysayle);
            var miss=Enumerable.Range(0,8).Except(friend.Intersect(devotion)).ToArray();
            if(miss.Length>0)Fail("友人之魂",string.Join("、",miss.Select(i=>Roles[i]))+"未吃到两种增益。",miss);
            for(int i=0;i<8;i++)Move(i,P4EyePlan.Starting(OrbRole(i)),4);
            Scheduler.ScheduleAfter(1,()=>{_haurchefant.ActorSetPos(new Vector3(Park,0),0);_ysayle.ActorSetPos(new Vector3(Park,0),0);},"友方退场");
            EntityManager.SetCombatTarget(_eyes[1]);
        }
        private void BindParty()
        {
            _stage=1;foreach(var e in _eyes)e.ExecuteActionEffect(0x68BEu,e);
            for(int i=0;i<8;i++){Color(i,false);OrbPosition(i);}
            if (!EntityManager.BlindPractice) Say(UseMoogleGuide?"初始配色：DPS 红、坦奶蓝。颜色不对去场中交换。":"初始配色：T/H 红、DPS 蓝；颜色不对的在场心接触对调。");
            if(ShowHints!=0 && !EntityManager.BlindPractice)Say(_state.Red[Self]==(OrbRole(Self)<4)?"你的初始颜色正确，去本组球旁等待。":"你的初始颜色不对，去场心与另一位异色队友换线。");
        }
        private void Color(int slot,bool swap)
        {
            bool red=_state.Red[slot];var a=Party[slot];uint line=red?52u:51u;
            if(swap){
                a.CancelTether(0,red?51u:52u);
                a.RemoveStatus((ushort)(red?2776:2775),_eyes[red?1:0]);
                a.SetStatus((ushort)2777,3);
            }
            a.SetStatus((ushort)(red?2775:2776),65,source:_eyes[red?0:1]);
            a.TetherTo(_eyes[red?0:1],line);
            if(slot==Self)BlindCue("［龙眼］"+(swap?"你已换为":"初始为")+(red?"红线":"蓝线"));
        }
        private void OrbPosition(int slot)
        {
            int role=OrbRole(slot);
            double seconds=_stage==1?2:_stage==2?1.5:!_afterTrade[slot]?2:role<4?2.5:1.2;
            Move(slot,P4EyePlan.OrbDestination(_stage,role,_state.Red[slot],_afterTrade[slot],_blueOpen),seconds);
        }
        private static Vector2 Orb(int i)=>i<2?P4EyePlan.Gold(i):P4EyePlan.Blue(i-2);
        private void StartGold()
        {
            var bad=Enumerable.Range(0,8).Where(i=>_state.Red[i]!=(OrbRole(i)<4)).ToArray();
            if(bad.Length>0)Fail("初始换线",string.Join("、",bad.Select(i=>Roles[i]))+"未换到本轮颜色。",bad);
            _stage=2;for(int i=0;i<8;i++)OrbPosition(i);
            Say(EntityManager.BlindPractice?"黄金之珠已成熟。":UseMoogleGuide?"黄球成熟，D1/D2 西侧，D3/D4 东侧，两人一起碰黄。":"黄金之珠已成熟，T/H 带红线两人一组碰黄。");
        }
        private void Tick()
        {
            double now=Now;
            if(_stage==1)
            {
                foreach(int a in Enumerable.Range(0,4).Select(OrbPlayer)) if(!_state.Red[a])
                    foreach(int b in Enumerable.Range(4,4).Select(OrbPlayer).Where(i=>_state.Red[i]).OrderBy(i=>Vector2.DistanceSquared(Party[a].Pos,Party[i].Pos)))
                        if(Trade(a,b,now)){OrbPosition(a);OrbPosition(b);break;}
            }
            else if(_stage==3)
            {
                for(int role=0;role<4;role++)
                {
                    int a=OrbPlayer(role),b=OrbPlayer(role+4);
                    if(!_afterTrade[a]&&_state.Red[a]&&!_state.Red[b]&&Trade(a,b,now))
                    {_afterTrade[a]=_afterTrade[b]=true;OrbPosition(a);OrbPosition(b);}
                }
            }
            else if(_stage==4)
            {
                for(int k=0;k<_from.Length;k++)
                {
                    int old=_from[k],next=_to[k];
                    if(_swapped[k]||!_state.Red[old]||_state.Red[next]||!Trade(old,next,now))continue;
                    _swapped[k]=true;_corner[next]=_corner[old];_corner[old]=-1;
                    Move(old,P4EyePlan.West,1.7);Move(next,P4EyePlan.Spread(_corner[next]),1);
                }
            }
            if(!_orbsLive)return;
            var positions=Party.Select(a=>a.Pos).ToArray();
            for(int i=0;i<6;i++)
            {
                if(_popped[i])continue;bool gold=i<2;double age=now-P4EyePlan.Spawn;float scale=P4EyePlan.OrbScale(gold,age);
                if(scale!=_scale[i]){_scale[i]=scale;_orbs[i].Entity.Scale=scale;}
                if(positions.Any(p=>P4EyePlan.TouchOrb(gold,age,Orb(i),p)))Pop(i,positions,age);
            }
            AdvanceOrbs();
        }
        private bool Trade(int a,int b,double now)
        {
            if(!_state.Trade(a,b,Party[a].Pos,Party[b].Pos,now))return false;
            Color(a,true);Color(b,true);
            if(!EntityManager.BlindPractice && (a==Self||b==Self))Say("你已换为"+(_state.Red[Self]?"红线。":"蓝线。"));return true;
        }
        private void Pop(int i,Vector2[] pos,double age)
        {
            bool gold=i<2;_popped[i]=true;var hit=P4EyePlan.Splash(pos,Orb(i),6);
            _orbs[i].ExecuteActionEffect(gold?0x68C1u:0x68BFu,_orbs[i],0,hit.Select(s=>Party[s]),8);
            var issues=new List<string>();
            var offending=new HashSet<int>();
            var expected=OrbSlots(i);
            if(!P4EyePlan.Ripe(gold,age)){issues.Add("过早碰球");offending.UnionWith(hit.Where(s=>P4EyePlan.TouchOrb(gold,age,Orb(i),pos[s])));}
            if(!P4EyePlan.ValidSoak(gold,hit,_state.Red)){
                issues.Add(gold?"需要两人红线分摊":"需要一人红线单吃");
                offending.UnionWith(hit.Where(s=>!_state.Red[s]).Concat(expected.Except(hit)).Concat(hit.Except(expected)));
            }
            foreach(int s in hit)
            {
                if(!_state.TakeOrb(s,Now)){issues.Add(Roles[s]+"带火耐降低重复碰球");offending.Add(s);}
                Party[s].SetStatus((ushort)0xB56,12);
            }
            RetireOrb(i);
            if(issues.Count>0)Fail(gold?"黄金之珠":"苍穹之珠",string.Join("，",issues)+"。范围内："+string.Join("、",hit.Select(s=>Roles[s]))+"。",offending);
        }
        private void RetireOrb(int i)=>Scheduler.ScheduleAfter(0.9,()=>_orbs[i].ActorSetPos(new Vector3(Park,0),0),"珠子演出后退场");
        private IEnumerable<int> OrbSlots(int i)=>Enumerable.Range(i<2?0:4,4).Where(s=>i<2?(P4EyePlan.Corner(s)<2)==(i==0):P4EyePlan.Corner(s)==i-2).Select(OrbPlayer);
        private void Expire(bool gold)
        {
            var missed=Enumerable.Range(gold?0:2,gold?2:4).Where(i=>!_popped[i]).ToArray();
            foreach(int i in missed){_popped[i]=true;_orbs[i].ExecuteActionEffect(gold?0x68C2u:0x68C0u,_orbs[i],0,Party,8);RetireOrb(i);}
            if(missed.Length>0)Fail("漏球",missed.Length+" 个"+(gold?"黄金":"苍穹")+"之珠到时未碰。",missed.SelectMany(OrbSlots));
            AdvanceOrbs();
        }
        private void AdvanceOrbs()
        {
            if(_stage==2&&_popped[0]&&_popped[1]){
                _stage=3;for(int i=0;i<8;i++)OrbPosition(i);
                if (!EntityManager.BlindPractice) Say(UseMoogleGuide?"碰黄后交换红线：西北 MT/D1，西南 H1/D2，东北 ST/D3，东南 H2/D4。":"碰黄后四对换线：MT/D1 西北，H1/D3 西南，H2/D4 东南，ST/D2 东北。接红再碰蓝。");
            }
            if(_stage!=3||!_popped.All(p=>p))return;
            _orbsLive=false;_stage=4;
            var incorrect=Enumerable.Range(0,8).Where(i=>_state.Red[i]!=(OrbRole(i)>=4)).ToArray();
            if(incorrect.Length>0)Fail("转入幻象冲",string.Join("、",incorrect.Select(i=>Roles[i]))+"未完成黄蓝球之间的对位换线。",incorrect);
            for(int i=0;i<8;i++){
                _corner[i]=OrbRole(i)<4?-1:P4EyePlan.DiveCorner(i,UseMoogleGuide);
                Move(i,_corner[i]<0?P4EyePlan.West:P4EyePlan.Spread(_corner[i]),6);
            }
            if (!EntityManager.BlindPractice) Say(UseMoogleGuide?"蓝眼西北起顺时针 MT、ST、H1、H2。DPS 眼中集合，依次由 D1/D2、D3/D4、首轮两人接红。":"集合西侧蓝眼：蓝线在眼中心，四名红线在西眼斜角分散。");
        }
        private void Dive(int wave)
        {
            if(_stage!=4)return;
            if(_from.Length>0&&_swapped.Any(s=>!s))
                Fail("幻象冲换线","上一轮被点的红线尚未与指定蓝线接触交换。",Enumerable.Range(0,_from.Length).Where(k=>!_swapped[k]).SelectMany(k=>new[]{_from[k],_to[k]}));
            var picks=Enumerable.Range(0,4).OrderBy(i=>Random.Next()).Take(2).ToArray();
            var targets=_state.Pick(picks[0],picks[1]); var pos=Party.Select(a=>a.JudgementPosition).ToArray();
            var hits=new int[8];var errors=new List<string>();var offenders=new HashSet<int>();
            for(int k=0;k<2;k++){
                int target=targets[k];var caught=P4EyePlan.Splash(pos,pos[target],4);
                foreach(int s in caught)hits[s]++;
                var d=_divers[k];d.ActorSetPos(new Vector3(pos[target],0),Party[target].Heading);
                d.ExecuteActionEffect(0x68C4u,Party[target],hitTargets:caught.Select(s=>Party[s]),packetTargetCapacity:8);
                Scheduler.ScheduleAfter(0.9,()=>d.ActorSetPos(new Vector3(Park,0),0),"幻象冲分身退场");
                if(caught.Length>1)offenders.UnionWith(caught.Where(s=>s!=target));
                if(caught.Length>1)errors.Add(Roles[target]+"的幻象冲卷入"+string.Join("、",caught.Where(s=>s!=target).Select(s=>Roles[s])));
            }
            for(int i=0;i<8;i++)if(hits[i]>0){
                if(!_state.TakeDive(i,Now)||hits[i]>1){errors.Add(Roles[i]+"重复受击");offenders.Add(i);}
                Party[i].SetStatus((ushort)3131,13);
            }
            Say("第"+(wave+1)+"轮幻象冲点 "+string.Join("、",targets.Select(i=>Roles[i]))+"。");
            if(errors.Count>0)Fail("幻象冲",string.Join("，",errors)+"。",offenders);
            _from=new int[0];
            if(wave==3)return;
            _from=targets.OrderBy(i=>P4EyePlan.DivePriority(_corner[i],UseMoogleGuide)).ToArray();
            if(wave==0)_first=UseMoogleGuide?(int[])_from.Clone():(int[])targets.Clone();
            _to=UseMoogleGuide?P4EyePlan.MoogleReplacements(wave,_first):P4EyePlan.Replacements(wave,_first);
            for(int k=0;k<2;k++){
                int old=_from[k],next=_to[k];
                if(_corner[old]<0){Fail("幻象冲站位","红线未进入四角分工。",new[]{old});_corner[old]=P4EyePlan.DiveCorner(old,UseMoogleGuide);}
                _swapped[k]=false;Move(next,P4EyePlan.Spread(_corner[old]),2.0);
                if(old==Self || next==Self)BlindCue("［幻象冲］红线交接 "+Roles[old]+" → "+Roles[next]);
                if(ShowHints!=0 && !EntityManager.BlindPractice&&(old==Self||next==Self))
                    Say(next==Self?"你去西眼的"+Corners[_corner[old]]+"接 "+Roles[old]+" 的红线。":"原地等 "+Roles[next]+" 接线，变蓝后回眼中心。");
            }
        }
        private void Finish()
        {
            for(int i=0;i<8;i++){
                Party[i].CancelTether(0,_state.Red[i]?52u:51u);
                foreach(ushort st in new ushort[]{2775,2776,2777,3131,0xB56,0xABC,0xABD})Party[i].RemoveStatus(st);
            }
            _eyes[0].CancelTether(0,0xB2);_eyes[1].CancelTether(0,0xB3);
            if(!IsStage){Session.TrySetResult(SimSessionResult.Cleared);Say(PracticeCompletion("龙眼练习通过。"));}
            FinishTimeline();
        }
    }
}
