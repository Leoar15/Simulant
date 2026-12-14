using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Simulation.Runtime;
using System;
using System.Collections.Generic;

namespace Simulant.Content.M12s
{
    internal sealed partial class M12Logic
    {
        internal const uint Director=0x800375D1, BodyMap=1169;
        private bool _entered;
        private readonly Dictionary<uint,ushort> _priorState=new Dictionary<uint,ushort>();
        internal static bool AcceptScene(bool simulated,bool offline,bool current,uint director)
            => simulated && offline && current && director==Director;
        private bool CanUseArena => AcceptScene(_host.ZoneService.IsInSimulatedTerritory,_host.FirewallEnabled,
            Session.IsCurrentWorld && Session.Result!=SimSessionResult.ZoneChanged,_host.ZoneService.ContentDirectorId);

        private void Scene(string label,Action<LiveEnvironment> act)
        {
            if (!CanUseArena) return;
            try
            {
                GameInterop.Connection.RunInFrame(()=>
                {
                    if (CanUseArena && _host.EnvironmentService.TryReadCurrent(out var scene) && scene.TerritoryId==1327)
                        act(scene);
                });
            }
            catch (Exception e) { _host.LogWarning("M12S "+label+"失败，保留走位判定。"+e.Message); }
        }

        private void Remember(LiveEnvironment scene,uint slot)
        {
            if (!_priorState.ContainsKey(slot) && slot<scene.SlotCount)
                _priorState[slot]=scene.MapEffects.GetItem((int)slot).State.Get();
        }

        private void Direct(uint command,uint value)
        {
            if (Party.Count==8 && Party[Self].IsActive)
                Party[Self].ActorControlSelf(ActorControlCategory.DirectorUpdate,Director,command,value);
        }

        private void EnterArena()
        {
            // 进入时直接应用 ACT 257 记录的低位稳定状态，跳过门神退场过程。
            Scene("切换本体",scene=>
            {
                _entered=true;
                foreach (uint slot in new uint[]{0,1,0x21,0x20,0x1F})
                {
                    if (slot>=scene.SlotCount) continue;
                    Remember(scene,slot);
                    _host.EnvironmentService.RestoreMapEffect(scene.Director,slot,(ushort)(slot==0 ? 0x4000 : 1));
                }
                Direct(0x8000000D,0x20000);
                Direct(0x8000001F,BodyMap);
            });
        }

        private void AnimateField(uint index,ushort play,ushort save)
        {
            if (!_entered) return;
            Scene("切换场地",scene=>
            {
                if (index>=scene.SlotCount) return;
                Remember(scene,index);
                PlayMapEffect(index,play,save);
            });
        }

        private void LeaveArena()
        {
            if (!_entered) return;
            Scene("复原场地",scene=>
            {
                Direct(0x8000000D,0);
                Direct(0x8000001F,0);
                foreach (var entry in _priorState)
                {
                    if (entry.Key>=scene.SlotCount) continue;
                    // 未写入过的场地槽位以默认静止状态复位，防止在双岛强行停止后地板缺失。
                    ushort state=entry.Value==0 ? (ushort)1 : entry.Value;
                    _host.EnvironmentService.RestoreMapEffect(scene.Director,entry.Key,state);
                }
            });
            _entered=false;
            _priorState.Clear();
        }
    }
}
