using Simulant.Core;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // 风枪以旋风冲落地为第 7 秒，陨石后以骑神重新可选中为零点。
    // https://github.com/Asunnya/AsuMech/blob/master/AsuMech/Scenarios/Dsr/P5Wrath/DsrP5WrathScenario.cs
    // https://github.com/OverlayPlugin/cactbot/blob/main/ui/raidboss/data/06-ew/ultimate/dragonsongs_reprise_ultimate.txt
    internal sealed class P5ThordanSequence
    {
        private readonly DsrGuideLogic _owner;
        private readonly SimActor _king;
        private readonly int _self;
        private readonly Vector2 _front;
        private static Vector2 Center => DothPlan.Center;
        private List<SimActor> Party => _owner.EntityManager.Party;
        private int _heelTarget;

        internal P5ThordanSequence(DsrGuideLogic owner,SimActor king,int self,Vector2 front)
        {
            _owner=owner; _king=king; _self=self; _front=Vector2.Normalize(front);
        }
        internal static Vector2 Position(int slot,int tank,Vector2 front,bool swapped)
        {
            var right=new Vector2(-front.Y,front.X);
            if(slot==tank) return Center+front*5;
            if(slot<2) return Center+right*(swapped ? 5 : -5);
            return Center-front*6.8f+right*((slot-4.5f)*.35f);
        }
        private int CurrentTank()
        {
            var leader=_owner.EntityManager.GetPartyEnmityOrder(_king).FirstOrDefault();
            return Math.Max(0,Party.IndexOf(leader));
        }
        internal void MoveGroup(int tank,bool swapped)
        {
            double now=_owner.Scheduler.ElapsedSeconds;
            for(int slot=0;slot<8;slot++) if(slot!=_self)
            {
                Vector2 p=Position(slot,tank,_front,swapped);
                Party[slot].MoveForMechanic(SimPosition.Ellipse(p,.1f),now+(swapped ? 2.65 : 5.6),now+25,urgent:true);
            }
        }
        internal void Engage()
        {
            _king.ActorSetPos(new Vector3(Center,0),FullDothPlan.Heading(_front));
            _king.SetTargetable(true);
            _owner.EntityManager.SetEnemyListVisibility(_king,true);
            _owner.EntityManager.SetPartyEnmity(_king,100,85,4,4,6,6,6,6);
        }
        internal static int[] Hits(Vector2[] p,int tank,bool auto)
        {
            float h=FullDothPlan.Heading(p[tank]-Center);
            var cone=auto ? ActionArea.Cone(10,90) : ActionArea.Cone(50,60);
            return Enumerable.Range(0,8).Where(s=>s==tank || cone.Contains(p[s],Center,h)).ToArray();
        }
        internal static bool UnsafeTank(int tank,int heelTarget,bool invulnerable)
            => tank>=2 || (tank==heelTarget && !invulnerable);
        internal void Strike(bool auto)
        {
            int tank=CurrentTank();
            var p=Party.Select(a=>a.JudgementPosition).ToArray();
            float h=FullDothPlan.Heading(p[tank]-Center);
            int[] hit=Hits(p,tank,auto);
            _king.FaceNetwork(h);
            _king.ExecuteActionEffect(auto ? 0x63BBu : 0x63C5u,Party[tank],h,hit.Select(i=>Party[i]),8,0,false);
            var errors=hit.Where(i=>i!=tank).ToList();
            bool swap=UnsafeTank(tank,auto ? -1 : _heelTarget,Party[tank].JudgementInvulnerable);
            if(swap)
            {
                errors.Add(tank);
                if(!auto && _heelTarget<2 && _self==1-_heelTarget) errors.Add(_self);
            }
            if(errors.Count==0) return;
            if(tank==_self && hit.Length>1) errors.Add(tank);
            string why=swap ? "请换坦或无敌，天踵易伤不能硬接。" : "别让正面扫到队友。";
            _owner.ReportPracticeMistake(errors,(auto ? "骑神范围普攻，" : "阿斯卡隆之威，")+why);
        }
        private void BeginHeel()
        {
            _heelTarget=CurrentTank();
            _king.Cast(0x63C7u,target:Party[_heelTarget],castTime:3.7f,executeOnFinish:false);
            _owner.GuideEcho("［天踵］已锁定"+(_heelTarget==0 ? " MT" : _heelTarget==1 ? " ST" : "非坦克")+"。另一坦挑衅接正面，原坦去侧面让开三次顺劈。","［天踵］已锁定"+(_heelTarget==0 ? " MT" : _heelTarget==1 ? " ST" : "非坦克")+"。");
        }
        private void ResolveHeel()
        {
            var target=Party[_heelTarget];
            _king.ExecuteActionEffect(0x63C7u,target,FullDothPlan.Heading(target.JudgementPosition-Center),new[]{target},1,0,false);
            target.SetStatus((ushort)0xC3A,15f,source:_king);
            if(_heelTarget>=2) _owner.ReportPracticeMistake(new[]{_heelTarget},"天踵应由坦克承受。");
            int next=_heelTarget==0 ? 1 : 0;
            if(next!=_self && CurrentTank()!=next && !target.JudgementInvulnerable)
                _owner.EntityManager.UsePartyEnmityAction(Party[next],provoke:true,target:_king);
            MoveGroup(target.JudgementInvulnerable && CurrentTank()==_heelTarget ? _heelTarget : next,true);
        }
        internal void AddTankSequence(SimTimeline tl,double returnAt,bool afterMeteors)
        {
            double quaga=returnAt+(afterMeteors ? 8.1 : 6.07);
            double heel=returnAt+(afterMeteors ? 18.3 : 16.46);
            tl.At(returnAt,Engage,"骑神回到场中");
            tl.At(quaga-5.99,()=>{
                _king.Cast(0x63C6u,target:_king,castTime:5.7f,executeOnFinish:false);
                _owner.GuideEcho(afterMeteors ? "［古代爆震］MT 北，ST 西，人群南侧集合。注意范围普攻和天踵。" :
                    "［古代爆震］等地火结束，人群留在斧骑侧，MT 去对面，ST 去侧面。注意范围普攻和天踵。");
            },"古代爆震读条");
            tl.At(returnAt+1.2,()=>MoveGroup(0,false),"双坦分开，人群背后集合");
            tl.At(quaga,()=>_king.ExecuteActionEffect(0x63C6u,_king,0,Party,8,0,false),"古代爆震结算");
            tl.At(heel-6.02,()=>Strike(true),"天踵前范围普攻");
            tl.At(heel-3.97,BeginHeel,"天踵锁定一仇");
            tl.At(heel,ResolveHeel,"天踵结算与仇恨交接");
            var offsets=afterMeteors ? new[]{3.1,4.7,6.3} : new[]{3.13,4.77,6.43};
            for(int i=0;i<3;i++)
                tl.At(heel+offsets[i],()=>Strike(false),"阿斯卡隆之威第"+(i+1)+"次顺劈");
            if(afterMeteors) tl.At(returnAt+27.7,()=>Strike(true),"以太爆发前范围普攻");
            tl.At(heel+10,()=>Party[_heelTarget].RemoveStatus((ushort)0xC3A,_king),"清理本段天踵易伤");
        }
    }
}
