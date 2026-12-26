using Simulant.Simulation.Timeline;
using System;
using System.Linq;
using System.Numerics;
using static Simulant.Content.U6a.Presets.P1KnightsPlan;

namespace Simulant.Content.U6a.Presets
{
    internal partial class P1门神走位Logic
    {
        // 莫古力全程展示未跳机制的双骑尾段。前三次打断按 AsuMech P1Knights，
        // 至圣和双骑狂暴相对首个至圣的间隔按 cactbot，牢狱从模拟双骑退场后计算。
        internal const double MooglePrisonStart = 127.1;

        private void AddMoogleKnightsFinish(SimTimeline timeline)
        {
            AddHealInterrupt(timeline,67.96,1);
            AddHealInterrupt(timeline,86.22,2);
            AddHealInterrupt(timeline,105.41,3);
            timeline.At(84.8,()=>{
                for(int slot=0;slot<8;slot++) MoveBot(slot,Point(slot,2.5f),3.6,11);
                Guide("天火结束，回场中。第二次打断后看斧骑的钢铁或月环。");
            },"天火后回中");
            timeline.At(94.17,()=>_sword.Cast(25300u,target:_sword,castTime:4,executeOnFinish:false),"双骑第三次至圣读条");
            bool outwards=false;
            timeline.At(95.18,()=>{
                outwards=Random.Next(2)==0;
                _axe.ActorSetPos(new Vector3(C,0),0);
                _axe.Cast(outwards?25307u:25306u,target:_axe,castTime:5,executeOnFinish:false);
                for(int slot=0;slot<8;slot++) MoveBot(slot,Point(slot,outwards?8.5f:3f),4,6);
                if(ShowHints) Say(outwards?"全维空间，出 6 米。":"无维空间，进 6 米。");
                BlindCue(outwards?"［斧骑］全维空间":"［斧骑］无维空间");
            },"双骑随机钢铁月环读条");
            timeline.At(98.17,()=>Effect(_sword,25300u,_sword,0,Enumerable.Range(0,8)),"双骑第三次至圣");
            timeline.At(100.18,()=>{
                var pos=Snapshot();
                var hits=Enumerable.Range(0,8).Where(s=>DimensionHit(pos[s],outwards)).ToArray();
                Effect(_axe,outwards?25307u:25306u,_axe,0,hits);
                if(hits.Length>0) Fail(outwards?"全维空间":"无维空间",Names(hits)+(outwards?"未躲开钢铁。":"未进入月环内侧。"),hits);
                for(int slot=0;slot<8;slot++) MoveBot(slot,Point(slot,2.5f),2,24);
            },"双骑钢铁月环判定");
            timeline.Repeat(85,.15,278,_=>CheckHazards(),"双骑收尾场边");
            timeline.At(114.2,()=>_sword.Cast(25300u,target:_sword,castTime:4,executeOnFinish:false),"双骑最后至圣读条");
            timeline.At(118.2,()=>Effect(_sword,25300u,_sword,0,Enumerable.Range(0,8)),"双骑最后至圣");
            timeline.At(120.4,()=>{
                _sword.Cast(25292u,target:_sword,castTime:3,executeOnFinish:false);
                _axe.Cast(25293u,target:_axe,castTime:3,executeOnFinish:false);
                Say("双骑同时读条，准备转入西侧牢狱。");
            },"光辉剑与战争狂双读条");
            timeline.At(123.25,()=>{
                _sword.StopCasting();
                _axe.StopCasting();
                _sword.SetTargetable(false);
                _axe.SetTargetable(false);
                EntityManager.SetCombatTarget(null);
            },"双骑同步退场");
        }

        internal static bool DimensionHit(Vector2 pos,bool outwards) => Near(pos,C,6)==outwards;

        internal static int InterruptOwner(int number,int me,bool canInterrupt,bool extra)
        {
            int owner=number==1 ? 1 : number==2 ? 6 : 0;
            // 非坦克岗位选择本人练习时可以接第二次。双坦需把插言留给各自的读条。
            if(canInterrupt && number==2 && extra && me>=2) return me;
            // 所选岗位与本人职业不符，改由另外两名队友交替打断，避免技能尚未转好。
            if(!canInterrupt && me==6) return number==2 ? 0 : 1;
            if(!canInterrupt && owner==me) return me==0 ? 1 : 0;
            return owner;
        }
        private void AddHealInterrupt(SimTimeline timeline,double start,int number)
        {
            bool manual=false,started=false;
            int assigned=-1;
            string label="第"+number+"次深仁厚泽";
            timeline.At(start-(number==2?1.3:2.8),()=>{
                _sword.SetTargetable(true);
                EntityManager.SetCombatTarget(_sword);
                assigned=InterruptOwner(number,Me,CanInterrupt(),InterruptTask==1);
                manual=assigned==Me;
                Say(label+"由 "+Roles[assigned]+" 打断。"+(manual?"请选剑骑，使用插言或伤头。":""));
            },label+"分工");
            timeline.At(start,()=>{
                _sword.Cast(25296u,target:_axe,castTime:4,interruptible:true,executeOnFinish:false);
                started=_sword.HasPendingAction;
            },label+"读条");
            timeline.At(start+1.70,()=>{
                if(!manual && _sword.StopActiveCast(true))
                    Party[assigned].ExecuteActionEffect(assigned==6?7551u:7538u,_sword,0,null,1,0,false);
            },label+"队友打断");
            timeline.At(start+3.94,()=>{
                if(!started) Say(label+"未开始读条，本次跳过打断检查。");
                else if(_sword.HasPendingAction || _sword.Entity.CastingActionId==25296u)
                    Fail(label,Roles[assigned]+" 未及时打断剑骑治疗。",new[]{assigned});
            },label+"打断检查");
        }
    }
}
