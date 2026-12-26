using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Core.Entity;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Options;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(2.11)]
    internal sealed class P2苍穹雷枪全程:P2苍穹雷枪
    {
        public P2苍穹雷枪全程(){Options.Add(new ComboBoxOption<int>(nameof(P2苍穹雷枪逻辑.SecondMark),"后半本人点名",0,new Map<int>{[0]="随机",[1]="蓝标穿天（非坦）",[2]="无标分摊（非坦）"}));}
        public override string Name=>"P2 苍穹之阵·雷枪（两段连续）";
        protected override string MoogleDescription => "开场南北引导八扇，MT 单接三道顺劈。" + StrengthInstructions +
            "蓝标、双盾、五人分摊和六塔后，天踵锁定一仇，换坦或开无敌处理第二轮三连。";
        public override string Description=>"从三骑五震、八向扇接到三蓝标、双坦截盾线、五人分摊、六塔与古代爆震。前后半之间保持玩家原位。以新骑神为北，按岗位列表从前到后，蓝标分西南东、无标分西北正北东北塔。坦克分别接左、右骑士并拉到骑神脚下两侧。";
    }

    internal sealed partial class P2苍穹雷枪逻辑
    {
         [SimOption(Optional=true)] public int SecondMark{get;set;}
        private bool Full=>_preset is P2苍穹雷枪全程;
        private DsrStrengthSecond _sec;
        private readonly SimActor[] _shields=new SimActor[2],_towers=new SimActor[6];
        private SimActor _grinnaux,_hermenost;
        private readonly int[] _holders={-1,-1};
        private readonly Vector2[] _blades=new Vector2[2],_aim=new Vector2[2],_lastGoal=new Vector2[2];
        private void MakeSecondActors(Action ready)
        {
            _sec=new DsrStrengthSecond(Random.Next(8),DsrStrengthSecond.RollMask(Random,PlayerSlot-1,SecondMark),Random.Next(6));
            var park=new Vector2(100,165);
            Spawn(0x3158,3635,park,0,a=>_shields[0]=a,ready);
            Spawn(0x3139,3634,park,0,a=>_shields[1]=a,ready);
            Spawn(0x313A,3639,park,0,a=>_grinnaux=a,ready);
            Spawn(0x315C,3640,park,0,a=>_hermenost=a,ready);
            SpawnHelpers(_towers,V(park),ready,3640);
        }
        private Vector2[] Positions()=>Party.Select(a=>a.JudgementPosition).ToArray();
        private void Go(int s,Vector2 dest,double arrive,double hold)
        {
            if(s!=PlayerSlot-1)Party[s].MoveForMechanic(SimPosition.Ellipse(dest,.025f),_origin+arrive,_origin+hold,urgent:true);
        }
        private void AttachSecond(SimTimeline t)
        {
            t.At(13,()=>{for(int i=0;i<2;i++)_shields[i].ActorSetPos(V(_sec.Guide(i)),P2StrengthPlan.Face(_sec.Guide(i),DsrStrengthSecond.Center));},"两名盾骑预示后半方向");
            t.At(23.59,()=>
            {
                var north=_sec.Point(0,23);
                if (UseMoogleGuide) _sec.AssignMoogleTowers(Positions());
                _boss.ActorSetPos(V(north),P2StrengthPlan.Face(north,DsrStrengthSecond.Center));
                _grinnaux.ActorSetPos(V(_sec.Point(180,8)),0);_hermenost.ActorSetPos(V(_sec.Point(180,23)),0);
                foreach(var s in _sec.Blue)Party[s].ActorControl(ActorControlCategory.TargetIcon,0x14A,Party[s].Id);
                var role=P2StrengthPlan.Roles;
                if(Guidance!=0 && !EntityManager.BlindPractice)GameChat.SendEcho("［雷枪后半］以骑神为北。蓝标西、南、东："+string.Join("、",_sec.Blue.Select(i=>role[i]))+"。其他三人去北。"+
                    (UseMoogleGuide ? "双坦截线后交叉拉到骑神脚下两侧，无标按预站位分左中右塔。" : "双坦各截同侧盾线，再拉到骑神脚下两侧。"));
                if(EntityManager.BlindPractice)
                {
                    int blue=Array.IndexOf(_sec.Blue,PlayerSlot-1);
                    int white=Array.IndexOf(_sec.White,PlayerSlot-1);
                    BlindCue("［雷枪］"+(blue>=0?"蓝标 · 第 "+(blue+1)+" 人":white>=0?"无标 · 第 "+(white+1)+" 人":"无标 · 坦克"));
                }
                else if(Guidance==0)GameChat.SendEcho("［雷枪后半］蓝标出现，读骑神和双盾骑的方位。");
                if(Guidance!=0 && !EntityManager.BlindPractice && PlayerSlot>2) {
                    int si=PlayerSlot-1,j=Array.IndexOf(_sec.Blue,si);
                    GameChat.SendEcho("［本人］"+(j>=0?new[]{"西","南","东"}[j]+"侧蓝标，之后入同侧塔。":"先北侧五人分摊，之后入"+new[]{"西北","北","东北"}[Array.IndexOf(_sec.White,si)]+"塔。"));
                }
            },"蓝标与骑神相对北");
            t.At(DsrStrengthSecond.Portal-8.7,()=>{
                _grinnaux.Cast(25563,target:_grinnaux,castTime:7.7f);
                for(int i=0;i<8;i++){var pt=_sec.PortalAt(i);_helper[i].ActorSetPos(V(pt),0);
                    _helper[i].Cast(25564,omenPosition:V(pt),castTime:8.7f,executeOnFinish:false);}
            },"八处空间破碎预兆");
            t.At(P2StrengthPlan.Ring(4)+.04,()=>{
                for(int s=0;s<8;s++)
                {
                    int blue=Array.IndexOf(_sec.Blue,s);
                    if(UseMoogleGuide && (blue==0 || blue==2))
                    {
                        if(s!=PlayerSlot-1)
                            Party[s].MoveForMechanic(SimPosition.Ellipse(_sec.Stand(s),.025f),
                                new[]{_sec.BelowShield(blue/2)},_origin+DsrStrengthSecond.Portal-.45,_origin+DsrStrengthSecond.Rage+.05);
                        else if(Guidance!=0 && !EntityManager.BlindPractice)
                            GameChat.SendEcho("［蓝标］从盾骑下方绕到场边，给双坦让出接线路线。");
                    }
                    else Go(s,s<2?_sec.Intercept(s,_sec.Stand(_sec.Initial[s])):_sec.Stand(s),
                        s<2?27.8:DsrStrengthSecond.Portal-.45,DsrStrengthSecond.Rage+.05);
                }
            },"避开末震后走向蓝标、分摊或截线位");
            t.At(DsrStrengthSecond.Towers-10.7,()=>{
                _hermenost.Cast(25566,target:_hermenost,castTime:8.2f);
                for(int s=2;s<8;s++){var p=_sec.Tower(s);var a=_towers[s-2];a.ActorSetPos(V(p),0);a.Cast(25567,omenPosition:V(p),castTime:10.7f,executeOnFinish:false);}
            },"显示六座信仰塔");
            t.At(27.346,()=>_boss.Cast(25550,target:Party[_sec.StackTarget],castTime:4.4f),"邪龙魔炎读条");
            t.At(28.05,()=>{
                for(int i=0;i<2;i++){_holders[i]=_sec.Initial[i];_shields[i].TetherTo(Party[_holders[i]],84);}
                if(PlayerSlot<=2 || _holders.Contains(PlayerSlot-1))
                    BlindCue("［盾骑连线］"+P2StrengthPlan.Roles[_holders[0]]+"、"+P2StrengthPlan.Roles[_holders[1]]);
            },"盾骑连向两名无标队员");
            t.Repeat(28.07,.10,51,_=>PollShield(),"实际走位截线");
            t.At(DsrStrengthSecond.Portal,()=>{var p=Positions();for(int j=0;j<8;j++){var h=_sec.PortalAt(j);var hit=Enumerable.Range(0,8).Where(i=>DsrStrengthSecond.Within(p[i],h,9)).ToArray();
                _helper[j].ExecuteActionEffectAt(25564,V(h),0,hitTargets:hit.Select(i=>Party[i]));if(hit.Length>0)ReportPracticeMistake(hit,"空间破碎："+string.Join("、",hit.Select(i=>P2StrengthPlan.Roles[i]))+"未避开。");}},"八处空间破碎结算");
            t.At(DsrStrengthSecond.Jump,()=>{var p=Positions();for(int j=0;j<3;j++){int s=_sec.Blue[j];
                var hit=Enumerable.Range(0,8).Where(i=>DsrStrengthSecond.Within(p[i],p[s],24)).ToArray();
                _riders[j].ActorSetPos(V(p[s]),0);_riders[j].ExecuteActionEffect(25565,Party[s],hitTargets:hit.Select(i=>Party[i]));
                if(hit.Length!=1)ReportPracticeMistake(hit.Where(slot=>slot!=s || slot==PlayerSlot-1),"穿天："+P2StrengthPlan.Roles[s]+"的蓝标卷入队友。");}},"三次穿天");
            t.At(DsrStrengthSecond.Shield,Bash,"两条盾击结算");
            t.At(DsrStrengthSecond.Rage,()=>{var p=Positions();int s=_sec.StackTarget;
                var hit=Enumerable.Range(0,8).Where(i=>DsrStrengthSecond.Within(p[i],p[s],8)).ToArray();
                _boss.ExecuteActionEffect(25551,Party[s],hitTargets:hit.Select(i=>Party[i]));
                if(hit.Length!=5||_sec.Blue.Any(hit.Contains)){
                    var wrong = new HashSet<int>(Enumerable.Range(0,8).Except(_sec.Blue));
                    wrong.SymmetricExceptWith(hit);
                    ReportPracticeMistake(wrong,"邪龙魔炎：三名无标和两坦需共同分摊。");
                }
                for(int i=2;i<8;i++)Go(i,_sec.Tower(i),DsrStrengthSecond.Towers-.18,DsrStrengthSecond.Towers+.3);
            },"五人邪龙魔炎");
            t.At(35.223,()=>{foreach(var k in _shields)k.ExecuteActionEffect(25298,k);},"圣光剑舞起手");
            foreach(var time in DsrStrengthSecond.Dance)t.At(time,Bladedance,"盾骑剑舞");
            t.At(DsrStrengthSecond.Towers,ResolveSixTowers,"六塔判定");
            t.At(38.525,()=>{_boss.ActorSetPos(V(DsrStrengthSecond.Center),0);_boss.Cast(0x63C6,target:_boss,castTime:5.7f,executeOnFinish:false);},"古代爆震读条");
            t.At(DsrStrengthSecond.Quaga,()=>_boss.ExecuteActionEffect(0x63C6,_boss,0,Party,8),"古代爆震");
            t.Repeat(24.5,.2,98,_=>CheckEdge(),"雷枪后半场边");
            if(UseMoogleGuide) AddThordanHeel(t);
            else t.At(45.1,()=>{if(!IsStage)Session.TrySetResult(SimSessionResult.Cleared);GameChat.SendEcho(PracticeCompletion("［雷枪］两段通过。"));FinishTimeline();},"完成苍穹雷枪");
        }
        private void ResolveSixTowers()
        {
            var positions = Positions();
            var soaked = new HashSet<int>();
            var offenders = new HashSet<int>();
            for (int slot = 2; slot < 8; slot++)
            {
                var pos = _sec.Tower(slot);
                var hit = Enumerable.Range(0,8).Where(s=>DsrStrengthSecond.Within(pos,positions[s],3)).ToArray();
                _towers[slot-2].ExecuteActionEffectAt(hit.Length==0?25568u:25567u,V(pos),0,hitTargets:hit.Select(s=>Party[s]));
                soaked.UnionWith(hit);
                if (hit.Length > 1 || hit.Any(s => s < 2))
                    offenders.UnionWith(hit.Where(s => s != slot));
            }
            offenders.UnionWith(Enumerable.Range(2,6).Except(soaked));
            if (offenders.Count > 0)
                ReportPracticeMistake(offenders, "信仰六塔：每座塔需要一名非坦克。");
        }
        private void PollShield()
        {
            var p=Positions();double now=Scheduler.ElapsedSeconds-_origin;
            for(int i=0;i<2;i++) {
                if(_holders[i]<0||_holders[i]<2)continue;
                var src=_sec.Guide(i);var end=p[_holders[i]];
                // Either tank may intercept. One tank cannot take both lines in this drill.
                int tank=Enumerable.Range(0,2).Where(s=>s!=_holders[1-i] && DsrStrengthSecond.Segment(src,end,p[s],1.4f))
                    .OrderBy(s=>Vector2.DistanceSquared(p[s],_sec.Intercept(i,end))).DefaultIfEmpty(-1).First();
                if(tank>=0){
                    _shields[i].CancelTether(0,84);_holders[i]=tank;_shields[i].TetherTo(Party[tank],84);
                    int side=UseMoogleGuide ? 1-i : i;
                    Go(tank,_sec.Stand(side),DsrStrengthSecond.Portal-.19,DsrStrengthSecond.Rage+6.4);
                    if(tank==PlayerSlot-1)GuideEcho("［雷枪］已接盾线，去骑神脚下"+(side==0?"左":"右")+"侧与无标组分摊。");
                    if(tank==PlayerSlot-1)BlindCue("［雷枪］你已接盾线");
                }else { int pursuer=_holders[1-i]==i?1-i:i; if(pursuer==PlayerSlot-1)continue;
                    var goal=_sec.Intercept(i,end);
                    if(Vector2.DistanceSquared(goal,_lastGoal[i])>.36f){_lastGoal[i]=goal;Go(pursuer,goal,Math.Min(now+.45,DsrStrengthSecond.Shield),DsrStrengthSecond.Shield);}
                }
            }
        }
        private void Bash()
        {
            var p=Positions();
            for(int i=0;i<2;i++){
                int s=_holders[i];
                if(s<0 || s>=2){
                    ReportPracticeMistake(Enumerable.Range(0,2).Where(slot=>!_holders.Contains(slot)),
                        "圣盾猛击：盾线未由两名坦克分别接走。");
                    if(s<0) s=_holders[i]=_sec.Initial[i];
                }
                var src=_sec.Guide(i);var end=p[s];
                var hit=Enumerable.Range(0,8).Where(j=>DsrStrengthSecond.Segment(src,end,p[j],4)).ToArray();
                _shields[i].ExecuteActionEffect(25297,Party[s],P2StrengthPlan.Face(src,end),hit.Select(j=>Party[j]),8);
                var delta=end-src;
                if(hit.Length!=1 || delta.Length()<20){
                    var offenders=hit.Where(slot=>slot!=s).ToList();
                    if(s<2 && (delta.Length()<20 || s==PlayerSlot-1)) offenders.Add(s);
                    ReportPracticeMistake(offenders,"圣盾猛击：盾线距离不足二十米，或冲锋扫到其他队员。");
                }
                var direction=delta.LengthSquared()>.0001f ? delta : DsrStrengthSecond.Center-src;
                _shields[i].CancelTether(0,84);_blades[i]=end-Vector2.Normalize(direction)*5;_aim[i]=end;
                _shields[i].ActorSetPos(V(_blades[i]),P2StrengthPlan.Face(src,end));
                Party[s].SetStatus((ushort)0xC5D,5.95f,source:_shields[i]);
            }
        }
        private void Bladedance(){
            var p=Positions();for(int i=0;i<2;i++){var hit=Enumerable.Range(0,8).Where(s=>DsrStrengthSecond.Blade(_blades[i],_aim[i],p[s])).ToArray();
                _shields[i].ExecuteActionEffect(25299,Party[_holders[i]],P2StrengthPlan.Face(_blades[i],_aim[i]),hit.Select(s=>Party[s]),8);
                if(hit.Any(s=>s!=_holders[i]))ReportPracticeMistake(hit.Where(s=>s!=_holders[i]),"圣光剑舞：盾骑面前扇形卷入队友。");}
        }
    }
}
