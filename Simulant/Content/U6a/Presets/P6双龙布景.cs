using Simulant.Core;
using Simulant.Game;
using Simulant.Simulation;
using Simulant.Simulation.Runtime;
using System;

namespace Simulant.Content.U6a.Presets
{
    internal abstract class P6DragonLogic : DsrGuideLogic
    {
        private int _sceneOwner;
        protected P6DragonLogic(PluginHost host, SimPresetBase preset) : base(host,preset) { }

        protected void PrepareDragonParty(int slot, Action ready)
        {
            GeneratePartyMembers(slot, () =>
            {
                // 连练由外层决定是否切换布景，单练先加载双龙的东西两侧再生成演员。
                if (!IsStage) ChangeScenery(slot,false);
                ready();
            });
        }

        private void ChangeScenery(int slot,bool restore)
        {
            if (!Session.IsCurrentWorld || Session.Result==SimSessionResult.ZoneChanged) return;
            try
            {
                GameInterop.Connection.RunInFrame(() =>
                {
                    uint director=_host.ZoneService.ContentDirectorId;
                    if (!DsrStageScenery.CanApply(_host.ZoneService.IsInSimulatedTerritory,_host.FirewallEnabled,
                        Session.IsCurrentWorld && Session.Result!=SimSessionResult.ZoneChanged,director)) return;
                    if (!restore && (!Session.IsCurrentAttempt(Scheduler) || Session.Result.HasValue)) return;
                    if (slot<1 || slot>Party.Count || !Party[slot-1].IsActive) return;
                    if (!restore) _sceneOwner=slot;
                    var scene=restore ? DsrStageScenery.Knights : DsrStageScenery.Dragons;
                    scene.Show((command,a,b)=>Party[slot-1].ActorControlSelf(ActorControlCategory.DirectorUpdate,director,command,a,b));
                });
            }
            catch (Exception e) { _host.LogWarning("双龙布景切换失败，保留双龙和机制判定。"+e.Message); }
        }

        protected virtual bool HasDragonEffects => false;
        protected virtual void ClearDragonEffects() { }
        internal sealed override bool HasPendingCleanup => _sceneOwner!=0 || HasDragonEffects || VfxManager.HasEffect(this);
        protected sealed override void OnStop()
        {
            try { ClearDragonEffects(); }
            finally
            {
                P6WingCue.ClearImpacts(this);
                if (_sceneOwner!=0) ChangeScenery(_sceneOwner,true);
                _sceneOwner=0;
            }
        }
    }
}
