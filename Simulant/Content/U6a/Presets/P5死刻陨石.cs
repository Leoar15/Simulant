using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Core.Party;
using Simulant.Game;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    // 从地图正北顺时针计数，魔纹不随死刻斧骑方位旋转。
    // https://docs.qq.com/doc/DUnhlTUhLSG9qU2h1
    // https://github.com/Asunnya/AsuMech/tree/master/AsuMech/Scenarios/Dsr/P5Death
    internal static class P5MeteorPlan
    {
        internal const double Spawn=38.23, Targetable=Spawn+1, Impact=Spawn+15.7, Return=Impact+1.8;
        internal static readonly int[] Assignment={7,1,5,3,6,2,0,4};
        internal static Vector2 Point(int index) => FullDothPlan.Bearing(index*45,14);
        internal static Vector2 Approach(int slot) => FullDothPlan.Bearing(Assignment[slot]*45,slot>=6 ? 7 : 11);
        // 转火练习用近战 6 米、远程 25 米的中心距。坦奶可以点任意斜点，也能站两圈之间打群攻。
        internal static bool InPosition(int slot,int selected,Vector2 position)
        {
            if(!DothPlan.InArena(position)) return false;
            if(slot<4)
            {
                if(selected>=0 && (selected&1)==1 && Vector2.Distance(position,Point(selected))<=(slot<2 ? 6 : 25))
                    return true;
                for(int i=0;i<8;i++)
                    if(Vector2.Distance(position,(Point(i)+Point((i+1)%8))*.5f)<=3.2f) return true;
                return false;
            }
            return selected==Assignment[slot] && Vector2.Distance(position,Point(selected))<=(slot<6 ? 6 : 25);
        }
    }

    internal partial class P5死刻锁链逻辑
    {
        private SimActor _noudenet;
        private readonly SimActor[] _meteors=new SimActor[8];
        private bool _meteorFocused,_meteorGauge;
        private void PrepareMeteors(Vector2 park,Action ready)
        {
            Spawn(12639,3644,park,a=>_noudenet=a,ready);
            for(int i=0;i<8;i++)
            {
                int k=i;
                EntityManager.SpawnNetworkBNpc(new NetworkNpcSpawnSpec {
                    BNpcBaseId=13920,BNpcNameId=4386,Level=90,MaxHealthPoints=116948,
                    Pos=new Vector3(park,0),Targetable=false,EnemyListVisibility=false
                },a=>{_meteors[k]=a;ready();});
            }
        }
        private void AddMoogleMeteors(SimTimeline tl)
        {
            tl.At(27.5,()=>PlaceFullNpc(_noudenet,FullDothPlan.Bearing(90*_quarter+180,9)),"陨石骑士登场");
            tl.At(30.26,()=>_noudenet.Cast(0x6B97u,target:_noudenet,castTime:7.7f,executeOnFinish:false),"陨石圣星读条");
            tl.At(P5MeteorPlan.Spawn,()=>{
                _noudenet.ExecuteActionEffect(0x6B97u,_noudenet);
                for(int i=0;i<4;i++)
                {
                    if(_pools[i]!=null) { EntityManager.Delete(_pools[i]); _pools[i]=null; }
                    Actor(i).RemoveStatus((ushort)2976,_knight);
                }
                for(int i=0;i<8;i++) PlaceFullNpc(_meteors[i],P5MeteorPlan.Point(i));
            },"八个流星魔纹出现");
            tl.At(P5MeteorPlan.Targetable,StartMeteors,"魔纹可选中");
            tl.Repeat(P5MeteorPlan.Targetable+.02,.1,147,_=>ObserveMeteor(),"检查转火与站位");
            tl.Repeat(P5MeteorPlan.Targetable+1,1,13,tick=>{
                foreach(var meteor in _meteors) meteor.Entity.SetNetworkVitals(meteor.Entity.MaxHP*(uint)(14-tick)/15);
            },"魔纹模拟血量");
            tl.At(P5MeteorPlan.Impact,EndMeteors,"陨石转火结算");
            tl.Repeat(37.65,.12,440,_=>CheckDothBoundary(),"陨石与天踵场边检测");
            const double back=P5MeteorPlan.Return;
            new P5ThordanSequence(this,_thordan,PlayerSlot-1,new Vector2(0,-1)).AddTankSequence(tl,back,true);
            tl.At(back+29.5,()=>{
                _thordan.Entity.SetNetworkVitals(_thordan.Entity.MaxHP/20);
                _thordan.Cast(0x6B88u,target:_thordan,castTime:5.7f,executeOnFinish:false);
                GameChat.SendEcho("［以太爆发］骑神血量降至 2% 时停手，保留骑神进入双龙阶段。");
            },"以太爆发读条");
            tl.At(back+33,()=>{
                _thordan.StopCasting();
                _thordan.Entity.SetNetworkVitals(_thordan.Entity.MaxHP/50);
                EntityManager.SetCombatTarget(null);
                _thordan.SetTargetable(false);
                GameChat.SendEcho("［莫古力］骑神求饶，停手。此处按时间模拟血量，不检查输出。");
            },"骑神血量百分之二，取消狂暴");
            tl.At(back+35,()=>_thordan.ActorControl(ActorControlCategory.PlayActionTimeline,0x1E39),"骑神退场");
            tl.At(back+36,()=>{
                if(!IsStage) Session.TrySetResult(SimSessionResult.Cleared);
                GameChat.SendEcho(PracticeCompletion("［莫古力］死刻、陨石与第二轮天踵通过。"));
                FinishTimeline();
            },"完成死刻至骑神退场");
        }
        private void StartMeteors()
        {
            var park=new Vector3(100,170,0);
            foreach(var a in _lines.Concat(new[]{_thordan,_warrior,_wings,_knight,_mage,_noudenet}))
                a.ActorSetPos(park,0);
            for(int i=0;i<8;i++)
            {
                var meteor=_meteors[i];
                meteor.SetTargetable(true);
                EntityManager.SetEnemyListVisibility(meteor,true);
                EntityManager.SetPartyEnmity(meteor,false,100,85,4,4,6,6,6,6);
                MoveBot(i,P5MeteorPlan.Approach(_slots[i]),6.5,15.5);
            }
            if(PlayerSlot==8)
            {
                _meteorGauge=true;
                EntityManager.ShowLimitBreakGauge(Party[7],3,20000);
            }
            GameChat.SendEcho("［八陨石］按地图标点选中魔纹，D1 西 D、D2 东 B，近战靠近至 6 米内。D3 北 A、D4 南 C，法系可向 C 放 LB2。坦奶选斜点或到两圈之间群攻。");
        }
        private void ObserveMeteor()
        {
            if(_meteorFocused) return;
            int me=PlayerSlot-1;
            var p=Party[me].JudgementPosition;
            bool Check(IntPtr target)
            {
                int index=target==IntPtr.Zero ? -1 : Array.FindIndex(_meteors,m=>m.Address==target);
                return P5MeteorPlan.InPosition(me,index,p);
            }
            _meteorFocused=Check(SimPartyService.GetSelectedTarget()) || Check(SimPartyService.GetSelectedTarget(true));
        }
        private void ReleaseMeteorGauge()
        {
            if(!_meteorGauge) return;
            EntityManager.ClearLimitBreakGauge();
            _meteorGauge=false;
        }
        private void EndMeteors()
        {
            ObserveMeteor();
            int me=PlayerSlot-1;
            if(!_meteorFocused)
            {
                var missed=_meteors[P5MeteorPlan.Assignment[me]];
                missed.ExecuteActionEffect(0x6B98u,missed,0,Party,8,0,false);
                ReportPracticeMistake(new[]{me},"八陨石未完成转火。请选中负责的魔纹并进入攻击距离，坦奶也可站两圈之间。");
            }
            ReleaseMeteorGauge();
            foreach(var meteor in _meteors)
            {
                meteor.SetTargetable(false);
                EntityManager.SetEnemyListVisibility(meteor,false);
                meteor.Entity.SetNetworkVitals(0);
                meteor.ActorControl(ActorControlCategory.DeathAnimation);
                meteor.ActorControl(ActorControlCategory.SetStatus,2);
            }
        }
    }
}
