using Simulant.Core;
using Simulant.Core.Entity;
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

namespace Simulant.Content.U5a.Presets
{
    [PhaseSelectionOrder(3.2)]
    internal sealed class P32次元断绝阵列 : SimPresetBase
    {
        public override int TerritoryId => 887;
        public override int Level => 80;
        public override string Name => "P3 二运麻将（次元断绝阵列，09STOP）";
        public override string Author => "本地练习";
        public override DateTime LastUpdated => new DateTime(2026, 12, 11);
        public override PhaseData Phase => U5a.P3;
        public override WaymarkLayout Waymarks => U5a.Waymarks;
        public override bool RestartOnWipe => true;
        public override Type SimLogicType => typeof(P32次元断绝阵列逻辑);
        public override string Description =>
            "采用 09STOP。亚历山大在场南，奇数走西、偶数走东，先在中场引出两条战轮。" +
            "四组剑冲之间处理超级跳跃、末世宣言、三轮忏悔区与十字圣礼，最后集合分摊净化射线，再处理两个三人计数圈。失误时显示叉号，计数结束后汇总成绩。";
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            new ComboBoxOption<int>(nameof(P32次元断绝阵列逻辑.PlayerSlot),"本人岗位",1,
                new Map<int>{[1]="MT",[2]="ST",[3]="H1",[4]="H2",[5]="D1",[6]="D2",[7]="D3",[8]="D4"}),
            new ComboBoxOption<int>(nameof(P32次元断绝阵列逻辑.MyNumber),"本人号码",0,
                new Map<int>{[0]="随机",[1]="1",[2]="2",[3]="3",[4]="4",[5]="5",[6]="6",[7]="7",[8]="8"}),
            new ComboBoxOption<int>(nameof(P32次元断绝阵列逻辑.JusticeSide),"正义号出现位置",0,
                new Map<int>{[0]="随机",[1]="西北",[2]="东北"}),
            new ComboBoxOption<int>(nameof(P32次元断绝阵列逻辑.PuddleSide),"西侧忏悔区位置",0,
                new Map<int>{[0]="随机",[1]="西偏北",[2]="西偏南"}),
            new ComboBoxOption<int>(nameof(P32次元断绝阵列逻辑.Guidance),"个人提示",1,
                new Map<int>{[0]="自行读场",[1]="提示号码职责与接井次序"})
        };
    }

    internal sealed partial class P32次元断绝阵列逻辑 : SimLogicBase
    {
        [SimOption] public int PlayerSlot { get; set; }
        [SimOption] public int MyNumber { get; set; }
        [SimOption] public int JusticeSide { get; set; }
        [SimOption] public int PuddleSide { get; set; }
        [SimOption] public int Guidance { get; set; }
        private bool ShowGuidance => Guidance != 0 && !EntityManager.BlindPractice;

        // t=0 is the end of Wormhole Formation at 629.3 in the public cactbot timeline.
        internal const double NumberTime=12.15, ChakramLock=13.5, ChakramTime=20.2, JumpTime=21.6, RayTime=24.0, CrossTime=28.6;
        internal static readonly double[] RayTicks = {24.63,25.69,26.76,27.83,28.90};
        private static readonly uint[] SoakIds = {18537,18536,18535};
        private static readonly uint[] PoolIds = {0x1EA1DF,0x1EA1E0,0x1EA1E1};
        private static readonly int[] FirstSoaker = {5,7,1};
        // 中途也可能判定剑、冲锋、射线或井。不得只按下一条移动指令推算起跑时间。
        private static readonly double[] MovementChecks = new[] {ChakramTime,JumpTime,RayTime,CrossTime,35.86}
            .Concat(RayTicks).Concat(TeaWormholePlan.SoakTimes)
            .Concat(TeaWormholePlan.SwordTimes.SelectMany(t=>new[]{t-1.32,t-.13,t}))
            .Concat(TeaWormholePlan.ChargeTimes.SelectMany(t=>new[]{t-.13,t}))
            .OrderBy(t=>t).ToArray();
        private static readonly Vector2 Park = new Vector2(161,161);
        private static readonly ActionArea ChakramLine = ActionArea.Rectangle(73,6);
        private static readonly ActionArea RayCone = ActionArea.Cone(25.5f,90);
        private static readonly ActionArea SacramentCross = ActionArea.Cross(100,16);
        private static readonly string[] RoleNames = {"MT","ST","H1","H2","D1","D2","D3","D4"};

        private TeaWormholePlan _plan;
        private SimActor _alex, _justice, _chaser;
        private readonly SimActor[] _chakrams = new SimActor[2], _soakCasters = new SimActor[2], _rayCasters = new SimActor[1];
        private readonly EventObject[,] _pools = new EventObject[3,2];
        private readonly float[] _chakramFacing = new float[2];
        private readonly int[] _chakramTarget = new int[2];
        private readonly double[] _magicWeakUntil = new double[8];
        private int[] _numbers;
        private double _origin;
        private int[] _outsideArena = Array.Empty<int>();
        private Vector2 _jumpLanding, _swordFrom, _chargeAim;
        private float _rayFacing, _swordFacing, _chargeFacing;
        private int MySlot => PlayerSlot-1;

        public P32次元断绝阵列逻辑(PluginHost host,SimPresetBase preset):base(host,preset) { }

        protected override void BuildTimeline(SimTimeline t)
            => t.At(0,()=>GeneratePartyMembers(PlayerSlot,PrepareActors),"准备次元断绝小队");

        private void PrepareActors()
        {
            _outsideArena = Array.Empty<int>();
            Array.Clear(_magicWeakUntil,0,_magicWeakUntil.Length);
            _numbers=P15限界突破逻辑.DrawNumbers(Random,MySlot,MyNumber);
            _plan=new TeaWormholePlan(JusticeSide==0?Random.Next(2)==0:JusticeSide==1,
                PuddleSide==0?Random.Next(2)==0:PuddleSide==2);
            for(int i=0;i<2;i++) _chakramTarget[i]=Random.Next(8);
            var ready=WhenAllActorsReady(8,()=>Scheduler.ScheduleAfter(.25,Begin,"断绝阵列就绪"));
            Spawn(11347,9220,a=>_alex=a,ready);
            Spawn(11340,9216,a=>_justice=a,ready);
            Spawn(11342,9218,a=>_chaser=a,ready);
            for(int i=0;i<2;i++)
            {
                int index=i;
                Spawn(11341,9217,a=>_chakrams[index]=a,ready);
            }
            SpawnHelpers(_soakCasters,new Vector3(Park,0),ready,9220);
            SpawnHelpers(_rayCasters,new Vector3(Park,0),ready,9216);
        }

        private void Spawn(uint id,uint name,Action<SimActor> bind,Action ready)
        {
            EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec{
                BNpcBaseId=id, BNpcNameId=name,Level=80,MaxHealthPoints=1000000,
                Targetable=false, Pos=new Vector3(Park,0)
            },actor=>{bind(actor);ready();});
        }

        private void Begin()
        {
            _origin=Scheduler.ElapsedSeconds;
            var timeline=new SimTimeline();
            for(int s=0;s<8;s++)
            {
                Party[s].Pos=_plan.StartPosition(_numbers[s]);
                if(s==MySlot) continue;
                Party[s].StopMoving();
                int slot=s;
                double[] times=_plan.MoveTimes(_numbers[slot]);
                for(int i=0;i<times.Length;i++)
                {
                    int move=i;
                    double by=MovementChecks.First(t=>t>times[move]);
                    if(i+1<times.Length) by=Math.Min(by,times[i+1]);
                    timeline.At(times[i],()=>Party[slot].MoveNetworkForMechanic(_plan.MovePoint(_numbers[slot],move),60,_origin+by),
                        "编号"+_numbers[slot]+"走位"+(i+1));
                }
            }
            AddMechanics(timeline);
            Scheduler.PlayAt(timeline,_origin,_origin);
        }

        internal void AddMechanics(SimTimeline t)
        {
            t.At(0,()=>{
                Place(_alex,TeaLimitCutPlan.Center,0);
                _alex.ExecuteActionEffect(18542u,_alex);
                if(ShowGuidance) Speak("先在场心集合。待战轮锁向后奇数向西、偶数向东。");
            },"次元断绝阵列");
            t.At(3.5,()=>{
                Place(_alex,_plan.AlexanderStart,(float)Math.PI);
                Place(_justice,_plan.JusticeStart,Face(_plan.JusticeStart,TeaLimitCutPlan.Center));
                Place(_chaser,_plan.ChaserStart,Face(_plan.ChaserStart,TeaLimitCutPlan.Center));
            },"三机就位");
            t.At(6.4,()=>_chaser.Cast(19215u,target:_chaser,castTime:2,executeOnFinish:false),"限制器减档读条");
            t.At(8.4,()=>_chaser.ExecuteActionEffect(19215u,_chaser),"限制器减档");
            t.At(11.4,()=>_justice.ExecuteActionEffect(18495u,_justice),"系统连接");
            t.At(11.4,()=>_alex.Cast(18534u,target:_alex,castTime:3,executeOnFinish:false),"忏悔区读条");
            t.At(14.4,()=>_alex.ExecuteActionEffect(18534u,_alex),"忏悔区");
            t.At(NumberTime,NumberParty,"一至八号图标");
            t.At(ChakramLock,AimChakrams,"双战轮位置与锁向");
            t.At(ChakramTime-6,()=>{for(int i=0;i<2;i++)_chakrams[i].Cast(18517u,target:_chakrams[i],
                omenHeading:_chakramFacing[i],castTime:6,executeOnFinish:false);},"双战轮读条");
            t.At(ChakramTime,HitChakrams,"双战轮");
            t.At(ChakramTime+.8,()=>{foreach(var a in _chakrams)Place(a,Park,0);},"战轮离场");
            t.At(JumpTime-3.9,()=>_justice.Cast(18505u,target:_justice,castTime:3.9f,executeOnFinish:false),"超级跳跃读条");
            t.At(JumpTime,SuperJump,"超级跳跃");
            t.At(RayTime,LockRay,"末世宣言锁向");
            for(int i=0;i<RayTicks.Length;i++)
            {
                int wave=i;
                t.At(RayTicks[i],()=>RayHit(wave),"末世宣言"+(i+1));
            }
            t.At(CrossTime-6,()=>_alex.Cast(18519u,target:_alex,omenHeading:(float)Math.PI,
                castTime:6,executeOnFinish:false),"十字圣礼读条");
            t.At(CrossTime,ResolveSacrament,"十字圣礼");
            for(int i=0;i<3;i++)
            {
                int wave=i;
                double hit=TeaWormholePlan.SoakTimes[i];
                double show=i==0?15.5:TeaWormholePlan.SoakTimes[i-1]+.25;
                t.At(show,()=>SpawnPools(wave),"第"+(i+1)+"对忏悔区出现");
                t.At(show+.7,()=>AnimatePools(wave,1),"第"+(i+1)+"对忏悔区显现");
                t.At(hit-.12,()=>AnimatePools(wave,4),"第"+(i+1)+"对忏悔区结算提示");
                t.At(hit,()=>Repent(wave),"罪恶感"+(i+1));
                t.At(hit+1,()=>ClearPools(wave),"第"+(i+1)+"对忏悔区消退");
            }
            for(int i=0;i<4;i++)
            {
                int pair=i;
                double sword=TeaWormholePlan.SwordTimes[i],charge=TeaWormholePlan.ChargeTimes[i];
                t.At(sword-1.6,()=>PrepareNumberedPair(pair),"第"+(i+1)+"组防击退");
                t.At(sword-1.32,()=>FaceOdd(pair),"奇数引剑"+(i+1));
                t.At(sword-1.20,()=>WarpBehindOdd(pair),"巡航驱逐者传送"+(i+1));
                t.At(sword-.13,()=>AimNumber(pair,true),"剑锁向"+(i+1));
                t.At(sword,()=>Cut(pair,true),"阿尔法之剑"+(i+1));
                t.At(charge-.13,()=>AimNumber(pair,false),"冲锋锁向"+(i+1));
                t.At(charge,()=>Cut(pair,false),"超级摧毁者冲击"+(i+1));
                t.At(charge+.65,()=>Place(_chaser,Park,0),"巡航驱逐者退场"+(i+1));
            }
            t.Repeat(.5,.1,456,_=>CheckBoundary(),"断绝阵列电网");
            AddWormholeFinish(t);
        }

        private void NumberParty()
        {
            for(int slot=0;slot<8;slot++)
                Party[slot].ActorControl(ActorControlCategory.TargetIcon,(uint)(78+_numbers[slot]),Party[slot].Id);
            int n=_numbers[MySlot];
            if(EntityManager.BlindPractice)
                Speak("次元断绝　你是 "+n+" 号。");
            if(!ShowGuidance)return;
            int wave=Array.FindIndex(FirstSoaker,x=>x==n || x+1==n);
            string extra=n==_plan.JumpNumber?"。你引超级跳跃":n==_plan.RayNumber?"。你引末世宣言":"";
            Speak("你是 "+n+" 号，去"+(n%2==1?"西":"东")+"侧"+
                (wave>=0?"，接第 "+(wave+1)+" 轮忏悔区":"")+extra+"。");
        }

        private void AimChakrams()
        {
            for(int i=0;i<2;i++)
            {
                var from=_plan.ChakramSource(i);
                _chakramFacing[i]=Face(from,Party[_chakramTarget[i]].JudgementPosition);
                Place(_chakrams[i],from,_chakramFacing[i]);
            }
        }

        internal static bool ChakramHits(Vector2 point,Vector2 caster,float heading)=>ChakramLine.Contains(point,caster,heading);
        internal static bool InRay(Vector2 point,Vector2 origin,float heading)=>RayCone.Contains(point,origin,heading);
        internal static bool SacramentHits(Vector2 point,Vector2 caster)=>SacramentCross.Contains(point,caster,(float)Math.PI);
        internal static bool SingleHolder(int[] hits,int expected)=>hits.Length==1&&hits[0]==expected;
        internal static int Farthest(Vector2[] positions,Vector2 source)
            => Enumerable.Range(0,positions.Length).OrderByDescending(i=>Vector2.DistanceSquared(positions[i],source)).First();

        private void HitChakrams()
        {
            var p=Positions();
            var bad=new HashSet<int>();
            for(int i=0;i<2;i++)
            {
                int k=i;
                int[] hits=HitSlots(p,point=>ChakramHits(point,_plan.ChakramSource(k),_chakramFacing[k]));
                _chakrams[k].ExecuteActionEffect(18517u,_chakrams[k],_chakramFacing[k],hits.Select(s=>Party[s]),8,0,false);
                foreach(int s in hits)bad.Add(s);
            }
            if(bad.Count>0)ReportPracticeMistake(bad,"蒸汽战轮："+Names(bad)+"站在战轮直线上。");
        }

        private void SuperJump()
        {
            var p=Positions();
            int target=Farthest(p,_plan.JusticeStart);
            _jumpLanding=p[target];
            Place(_justice,_jumpLanding,Face(_plan.JusticeStart,_jumpLanding));
            var hits=HitSlots(p,at=>Vector2.DistanceSquared(at,_jumpLanding)<=100);
            _justice.ExecuteActionEffectAt(18506u,new Vector3(_jumpLanding,0),0,hitTargets:hits.Select(s=>Party[s]),packetTargetCapacity:8,damageHits:false);
            if(_numbers[target]!=_plan.JumpNumber || !SingleHolder(hits,target))
            {
                var offenders = new HashSet<int>(BaitOffenders(p,_plan.JusticeStart,target,_plan.JumpNumber));
                offenders.UnionWith(P15限界突破逻辑.SingleHitOffenders(target,hits,MySlot));
                ReportPracticeMistake(offenders,"超级跳跃：应由 "+_plan.JumpNumber+" 号单独引跳，实际引跳 "+_numbers[target]+" 号，范围内："+Names(hits)+"。");
            }
        }

        private IEnumerable<int> BaitOffenders(Vector2[] positions, Vector2 source, int actual, int expectedNumber)
        {
            int expected = SlotOf(expectedNumber);
            if (actual == expected) yield break;
            // Both designated baits hold their first waypoint through their respective lock.
            // Compare distances from the actual source, including a misplaced jump landing.
            float planned = Vector2.Distance(source, _plan.MovePoint(expectedNumber, 0));
            bool baitShort = Vector2.Distance(source, positions[expected]) < planned - .2f;
            bool otherTooFar = Vector2.Distance(source, positions[actual]) > planned + .2f;
            if (baitShort || !otherTooFar) yield return expected;
            if (otherTooFar || !baitShort) yield return actual;
        }

        private void LockRay()
        {
            var p=Positions();
            int target=Farthest(p,_jumpLanding);
            _rayFacing=Face(_jumpLanding,p[target]);
            _justice.FaceNetwork(_rayFacing);
            _justice.ExecuteActionEffect(18507u,_justice,_rayFacing,null,1,0,false);
            if(_numbers[target]!=_plan.RayNumber)
                ReportPracticeMistake(BaitOffenders(p,_jumpLanding,target,_plan.RayNumber),
                    "末世宣言：跳跃落地后应由 "+_plan.RayNumber+" 号引导，实际最远是 "+_numbers[target]+" 号。");
        }

        private void RayHit(int wave)
        {
            var hits=HitSlots(Positions(),at=>InRay(at,_jumpLanding,_rayFacing));
            Place(_rayCasters[0],_jumpLanding,_rayFacing);
            _rayCasters[0].ExecuteActionEffect(18508u,_rayCasters[0],_rayFacing,hits.Select(s=>Party[s]),8,0,false);
            if(hits.Length>0)ReportPracticeMistake(hits,"末世宣言："+Names(hits)+"进入第 "+(wave+1)+" 次射线。");
        }

        private void ResolveSacrament()
        {
            var hits=HitSlots(Positions(),at=>SacramentHits(at,_plan.AlexanderStart));
            _alex.ExecuteActionEffect(18519u,_alex,(float)Math.PI,hits.Select(s=>Party[s]),8,0,false);
            if(hits.Length>0)ReportPracticeMistake(hits,"十字圣礼："+Names(hits)+"站在十字范围内。");
        }

        private void SpawnPools(int wave)
        {
            for(int side=0;side<2;side++)
                _pools[wave,side]=EntityManager.SpawnEObj(new EventObjectSpawnSpec{
                    Index=(byte)(2*wave+side),BaseId=PoolIds[wave],EventId=0x80037586,
                    Pos=new Vector3(_plan.SoakCenter(side),0),TargetableFlags=5,
                    SharedGroupState=(wave==1?0x420003u:0x400003u)+((uint)side<<16)
                });
        }

        private void AnimatePools(int wave,ushort state)
        {
            for(int side=0;side<2;side++)
                if(_pools[wave,side]!=null)EntityManager.PlayEObjAnimation(_pools[wave,side],state,(ushort)(state==1?2:8));
        }

        private void ClearPools(int wave)
        {
            for(int side=0;side<2;side++)
                if(_pools[wave,side]!=null)
                {
                    EntityManager.Delete(_pools[wave,side]);
                    _pools[wave,side]=null;
                }
        }

        private void Repent(int wave)
        {
            var p=Positions();
            float r=TeaWormholePlan.SoakRadii[wave];
            var failures=new List<string>();
            var offenders=new HashSet<int>();
            for(int side=0;side<2;side++)
            {
                var center=_plan.SoakCenter(side);
                int[] hits=HitSlots(p,at=>Vector2.DistanceSquared(at,center)<=r*r);
                int number=FirstSoaker[wave]+side,slot=SlotOf(number);
                var helper=_soakCasters[side];
                Place(helper,center,0);
                if(hits.Length==0)
                    helper.ExecuteActionEffect(18538u,helper,0,Party,8,0,false);
                else
                    helper.ExecuteActionEffectAt(SoakIds[wave],new Vector3(center,0),0,hitTargets:hits.Select(s=>Party[s]),packetTargetCapacity:8,damageHits:false);
                if(!SingleHolder(hits,slot))
                {
                    failures.Add((side==0?"西":"东")+"井应由 "+number+" 号单独进入，实际 "+Names(hits));
                    offenders.UnionWith(hits.Where(s=>s!=slot));
                    if(!hits.Contains(slot))offenders.Add(slot);
                }
                foreach(int hit in hits)
                {
                    if(_magicWeakUntil[hit]>TeaWormholePlan.SoakTimes[wave])
                    {
                        failures.Add(_numbers[hit]+" 号尚有魔法易伤");
                        offenders.Add(hit);
                    }
                    ApplyMagicWeak(hit,TeaWormholePlan.SoakTimes[wave],helper);
                    Party[hit].SetStatus((ushort)444,3,source:helper);
                }
            }
            if(failures.Count>0)ReportPracticeMistake(offenders,"忏悔区第"+(wave+1)+"轮："+string.Join("；",failures)+"。");
        }

        private void PrepareNumberedPair(int pair)
        {
            for(int number=2*pair+1;number<=2*pair+2;number++)
            {
                int slot=SlotOf(number);
                if(slot==MySlot)
                {
                    if(ShowGuidance)Speak(number+" 号准备"+(number%2==1?"引剑，可使用防击退。":"接冲锋，看向巡航驱逐者或用防击退。"));
                }
                else
                    Party[slot].SetStatus((ushort)(slot==2||slot==3||slot==7?160:1209),5.5f,source:Party[slot]);
            }
        }

        private void FaceOdd(int pair)
        {
            int number=2*pair+1,slot=SlotOf(number);
            if(slot!=MySlot)Party[slot].FaceNetwork(_plan.BotHeading(number));
        }

        private void WarpBehindOdd(int pair)
        {
            var odd=Party[SlotOf(2*pair+1)];
            _swordFrom=TeaLimitCutPlan.Behind(odd.JudgementPosition,odd.JudgementHeading);
            _swordFacing=Face(_swordFrom,odd.JudgementPosition);
            Place(_chaser,_swordFrom,_swordFacing);
        }

        private void AimNumber(int pair,bool sword)
        {
            int n=2*pair+(sword?1:2);
            var target=Party[SlotOf(n)].JudgementPosition;
            float h=Face(_swordFrom,target);
            _chaser.FaceNetwork(h);
            if(sword)_swordFacing=h;
            else{_chargeFacing=h;_chargeAim=target;}
        }

        private void Cut(int pair,bool sword)
        {
            int n=2*pair+(sword?1:2),target=SlotOf(n);
            var hits=HitSlots(Positions(),at=>sword?TeaLimitCutPlan.InSword(at,_swordFrom,_swordFacing):
                TeaLimitCutPlan.InCharge(at,_swordFrom,_chargeAim));
            _chaser.ExecuteActionEffect(sword?18484u:18883u,Party[target],sword?_swordFacing:_chargeFacing,hits.Select(s=>Party[s]),8,0,false);
            if(!SingleHolder(hits,target))
            {
                var offenders=P15限界突破逻辑.SingleHitOffenders(target,hits,MySlot);
                ReportPracticeMistake(offenders,(sword?"阿尔法之剑":"超级摧毁者冲击")+"："+n+" 号需单独承受，实际命中 "+Names(hits)+"。");
            }
            double time=sword?TeaWormholePlan.SwordTimes[pair]:TeaWormholePlan.ChargeTimes[pair];
            foreach(int hit in hits)
            {
                var actor=Party[hit];
                ApplyMagicWeak(hit,time,_chaser);
                actor.SetStatus((ushort)695,17,source:_chaser);
                bool facing=P15限界突破逻辑.FacesAttacker(actor.JudgementPosition,actor.JudgementHeading,_swordFrom);
                ushort knock=P15限界突破逻辑.KnockbackRow(!sword,facing,actor.IsKnockbackImmune);
                if(knock!=0)SimKnockback.Resolve(Scheduler,new[]{actor},KnockbackEffect.RadialFromRow(_swordFrom,knock));
            }
            if(!sword)Place(_chaser,_chargeAim,_chargeFacing);
        }

        private void ApplyMagicWeak(int slot,double time,SimActor source)
        {
            _magicWeakUntil[slot]=time+10;
            Party[slot].SetStatus((ushort)1138,10,source:source);
        }

        private void CheckBoundary()
        {
            int[] outside=HitSlots(Positions(),at=>!TeaLimitCutPlan.InArena(at));
            int[] entered=outside.Except(_outsideArena).ToArray();
            _outsideArena=outside;
            if(entered.Length>0)ReportPracticeMistake(entered,"场地电网："+Names(entered)+"越过场边。");
        }

        private int SlotOf(int number)=>Array.IndexOf(_numbers,number);
        private Vector2[] Positions()=>Party.Select(a=>a.JudgementPosition).ToArray();
        private static int[] HitSlots(Vector2[] p,Func<Vector2,bool> hit)=>Enumerable.Range(0,p.Length).Where(i=>hit(p[i])).ToArray();
        private string Names(IEnumerable<int> slots)
        {
            string value=string.Join("、",slots.Select(s=>RoleNames[s]+"（"+_numbers[s]+"号）"));
            return value.Length>0?value:"无人";
        }
        private static float Face(Vector2 from,Vector2 to)=>(float)Math.Atan2(to.X-from.X,to.Y-from.Y);
        private static void Place(SimActor actor,Vector2 point,float heading)=>actor.ActorSetPos(new Vector3(point,0),heading);
        private void Speak(string text)
        {
            try { GameChat.SendEcho("［次元断绝］"+text); }
            catch(Exception error) { _host.LogWarning("［次元断绝］默语提示发送失败："+error.Message); }
        }
    }
}
