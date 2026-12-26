using Simulant.Core;
using Simulant.Core.Entity;
using Simulant.Game;
using Simulant.Game.FFCS.Client.System.Framework;
using Simulant.Simulation.Runtime;
using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.M12s
{
    internal sealed partial class M12Logic
    {
        private sealed class LiveView : M12View
        {
            private readonly M12Logic _game;
            private readonly double _origin;
            private readonly EventObject[] _towers=new EventObject[8];
            private readonly int[] _casts=new int[43];
            private readonly bool[] _shown=new bool[42];
            private int _placed;
            private Vector2[] _positions;
            private Vector2 _bossPos=new Vector2(100,92.5f);
            private double _lastMistake=double.NegativeInfinity;
            private string _lastReason;
            internal LiveView(M12Logic game,double origin) { _game=game; _origin=origin; }
            private SimActor Actor(int id) => id==-1 ? _game._boss : _game._actors[id];
            private SimActor Member(int slot) => _game.Party[slot];
            private bool Active => _game.Session.IsCurrentAttempt(_game.Scheduler) && !_game.Session.Result.HasValue;
            internal void Dispatch(M12Node node)
            {
                if (!Active) return;
                _positions=null;
                _placed=0;
                node.Run(this);
            }
            // 同一节点的全部检测读同一份位置。只在需要检测时读取，含玩家的延迟补偿。
            internal override Vector2[] Pos => _positions ?? (_positions=_game.Party.Select(p=>p.JudgementPosition).ToArray());
            internal override Vector2 BossPosition => _bossPos;
            internal override float Heading(int slot) => Member(slot).JudgementHeading;
            internal override void Turn(int slot,float heading)
            {
                if (slot!=_game.Self) Member(slot).FaceNetwork(heading);
            }
            internal override void Move(int slot,Vector2 point,double arrive,double hold)
            {
                if (slot==_game.Self) return;
                double deadline=Math.Max(_game.Scheduler.ElapsedSeconds+.01,_origin+arrive);
                Member(slot).MoveForMechanic(point,deadline,Math.Max(deadline,_origin+hold),urgent:true);
            }
            internal override void Warp(int slot,Vector2 point)
            {
                var actor=Member(slot);
                actor.StopMoving();
                if (slot==_game.Self) actor.Pos3D=new Vector3(point,0);
                else actor.ActorSetPos(new Vector3(point,0),actor.Heading);
            }
            internal override void Fail(string reason)
            {
                double now=_game.Scheduler.ElapsedSeconds;
                if (now-_lastMistake<.12 && _lastReason==reason) return;
                _lastMistake=now;
                _lastReason=reason;
                _game.ReportPracticeMistake(new[]{_game.Self},M12Plan.Roles[_game.Self]+"　"+reason);
            }
            private void Optional(string what,Action action)
            {
                try { action(); }
                catch(Exception e) { _game._host.LogWarning("M12S "+what+"失败，继续练习。"+e.Message); }
            }
            internal override void Hint(string instruction,string cue=null)
            {
                var message = _game.EntityManager.BlindPractice ? cue : instruction;
                if (!string.IsNullOrEmpty(message)) Say(message);
            }
            internal override void Say(string message)
            {
                Optional("聊天提示",()=>GameChat.SendEcho("［M12S］"+message));
                if (_game.Guidance>0)
                    Optional("横幅",()=>GameInterop.Connection.RunInFrame(()=>
                    {
                        if (Active) Framework.Instance.UIModule.ShowWideText(message);
                    }));
            }
            internal override void Place(int actor,Vector2 point,float heading=0)
            {
                var a=Actor(actor);
                a.ActorSetPos(new Vector3(point,0),heading);
                if (actor==-1) _bossPos=point;
                else if (actor>=8 && actor<24) _placed |= 1<<(actor-8);
                else if (!_shown[actor])
                {
                    a.EnableDraw();
                    a.SetReadyToDraw();
                    _shown[actor]=true;
                }
            }
            internal override void Hide(int actor)
            {
                ++_casts[actor+1];
                if (actor>=0) _shown[actor]=false;
                Actor(actor).ActorSetPos(Offstage,0);
            }
            internal override void Cast(int actor,uint action,float seconds,Vector2 point,float heading=0)
            {
                var a=Actor(actor);
                if (actor==-1 && action==0xB527) Place(actor,point,heading);
                EnsureOrigin(actor,point,heading);
                int sequence=++_casts[actor+1];
                var origin=new Vector3(point,0);
                a.Cast(action,omenDelay:0,omenPosition:origin,omenHeading:heading,castTime:seconds,
                    target:actor==-1 ? a : null,executeOnFinish:actor==-1);
                // 分身/辅助 NPC 均不可选中。对其自身指定目标会被 SimActor 拒绝，使用固定落点。
                if (actor!=-1)
                    _game.Scheduler.ScheduleAfter(seconds+.3,()=>
                    {
                        if (Active && sequence==_casts[actor+1] && a.IsActive)
                            a.ExecuteActionEffectAt(action,origin,heading,damageHits:false);
                    },"分身技能结算");
            }
            private void EnsureOrigin(int actor,Vector2 point,float heading)
            {
                // 没有指定发射点的辅助按技能落点施放。保留显式指定的跳跃、射线起点。
                if (actor>=8 && actor<24 && (_placed & (1<<(actor-8)))==0)
                    Place(actor,point,heading);
            }
            internal override void Hit(int actor,uint action,Vector2 point,float heading=0)
            {
                EnsureOrigin(actor,point,heading);
                Actor(actor).ExecuteActionEffectAt(action,new Vector3(point,0),heading,damageHits:false);
            }

            private void Ground(string file,Vector2 p,float heading,float x,float y,double seconds)
            {
                if (seconds<=0) return;
                Optional("地面提示",()=>VfxManager.ShowOmen(file,new Vector3(p,0),heading,new Vector3(x,y,1),seconds,this));
            }
            internal override void Guide(Vector2 point,float radius,double seconds)
            {
                if (_game.Guidance==2 && !_game.EntityManager.BlindPractice) Ring(point,radius,seconds,true);
            }
            internal override void Ring(Vector2 point,float radius,double seconds,bool safe=false)
                => Ground(safe ? "s5p5_general_blue_01e1" : "general_1bf",point,0,radius,radius,seconds);
            internal override void Line(Vector2 from,float heading,float length,float width,double seconds)
                => Ground("general02f",from,heading,width*.5f,length,seconds);
            internal override void Cone(Vector2 from,float heading,float degrees,float radius,double seconds)
            {
                int angle=(int)Math.Round(degrees);
                Ground(angle==15 ? "gl_fan015_0x" : "gl_fan"+angle.ToString("000",System.Globalization.CultureInfo.InvariantCulture)+"_1bf",
                    from,heading,radius,radius,seconds);
            }
            internal override void Icon(int slot,uint id)
            {
                var a=Member(slot);
                a.ActorControl(ActorControlCategory.TargetIcon,id,a.Id);
            }
            internal override void Status(int slot,ushort id,float duration,ushort stacks=0)
                => Member(slot).SetStatus(id,duration,stacks,_game._boss);
            internal override void Tether(int actor,int slot,uint id) => Actor(actor).TetherTo(Member(slot),id);
            internal override void Untether(int actor,uint id) => Actor(actor).CancelTether(0,id);
            internal override void Map(uint index,ushort state,ushort previous)
                => _game.AnimateField(index,previous,state);
            private void RemoveTower(int i)
            {
                var tower=_towers[i];
                if (tower==null) return;
                _towers[i]=null;
                Optional("回收塔",()=>_game.EntityManager.Delete(tower));
            }
            internal override void Tower(int index,uint objectId,Vector2 point)
            {
                RemoveTower(index);
                Optional("塔模型",()=>
                {
                    var tower=_game.EntityManager.SpawnEObj((ushort)(20+index),objectId,new Vector3(point,0));
                    _towers[index]=tower;
                    tower.SetSharedTimelineState(1);
                });
            }
            internal override void ClearTowers()
            {
                for(int i=0;i<_towers.Length;i++) RemoveTower(i);
            }
            internal void Cleanup()
            {
                // 事件对象由会话统一销毁，换区后不再操作原场景里的对象。
                if (_game.CanUseArena) ClearTowers();
                Optional("回收预兆",()=>VfxManager.Remove(this));
            }
        }
    }
}
