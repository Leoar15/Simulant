using Simulant.Core;
using Simulant.Game;
using Simulant.Game.FFCS.Client.System.Framework;
using Simulant.Simulation.Runtime;
using System;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal static class P6WingCue
    {
        private const float East = (float)(Math.PI / 2);
        internal static readonly Vector2 WestHome = new Vector2(78,100);
        internal static readonly Vector2 EastHome = new Vector2(122,100);

        // 27966/27967 的收招分别是 hide/mon_sp001 和 hide/mon_sp003。
        // 归位包本身不能复原隐藏动作。恢复可见性后用同一动画槽的 show/mon_sp001 收尾。
        internal static void ShowAt(SimActor dragon, Vector2 point, float heading)
        {
            dragon.ActorSetPos(new Vector3(point,0),heading);
            dragon.EnableDraw();
            dragon.SetReadyToDraw();
            dragon.ActorControl(ActorControlCategory.ToggleInvisible,0);
            dragon.ActorControl(ActorControlCategory.SetRenderVisibility,1,0);
            dragon.SetTargetable(true);
        }

        internal static void Land(SimActor dragon)
        {
            // 只播放空降的显形动作，不额外施放空降技能或造成伤害。
            dragon.ActorControl(ActorControlCategory.PlayActionTimeline,4561);
        }

        internal static void ShowPair(SimActor dark, SimActor white)
        {
            ShowAt(dark,WestHome,East);
            ShowAt(white,EastHome,-East);
        }

        internal static void CastWingTail(SimActor dark, bool wing, bool resolve)
        {
            ShowAt(dark,WestHome,East);
            dark.Cast(wing ? 27947u : 27949u, target:dark, omenPosition:new Vector3(WestHome,0),
                omenHeading:East, castTime:5.5f, executeOnFinish:resolve);
        }

        internal static Vector2 LaneOrigin(bool wing, int lane)
            => new Vector2(78, 100 + (wing ? (lane == 0 ? -14.5f : 14.5f) : 0));

        // 27947/27949 只负责邪龙本体动作。27948/27950 自带矩形预兆，随本体起读立即显示。
        internal static void CastLanes(SimActor[] helpers, int first, bool wing, float seconds)
        {
            for (int i = 0; i < (wing ? 2 : 1); ++i)
            {
                var actor = helpers[first + i];
                var origin = new Vector3(LaneOrigin(wing, i), 0);
                actor.ActorSetPos(origin, East);
                actor.Cast(wing ? 27948u : 27950u, omenDelay: 0, target: actor,
                    omenPosition: origin, omenHeading: East, castTime: seconds, executeOnFinish: false);
            }
        }

        internal static string Attack(bool wing)
            => wing ? "燃烧之翼打南北两侧" : "燃烧之尾打中间";

        internal static string Formation(bool wing, int startZ)
            => wing ? "中线排开" : (startZ < 0 ? "南" : "北") + "侧排开";

        // 圣翼和邪炎俯冲没有技能自带的地面预兆。general02f 的横向缩放取半宽。
        internal static void ShowHalf(object owner, Vector2 origin, float heading, float length, double seconds)
        {
            try
            {
                VfxManager.ShowOmen("general02f", new Vector3(origin, 0), heading,
                    new Vector3(11, length, 1), seconds, owner);
            }
            catch (Exception error)
            {
                PluginHost.Instance?.LogWarning("双龙半场预兆显示失败：" + error.Message);
            }
        }

        internal static void ClearHalves(object owner)
        {
            try { VfxManager.Remove(owner); }
            catch (Exception error)
            {
                // 定时预兆清理失败时，VfxManager 会重试；不打断后续练习。
                PluginHost.Instance?.LogWarning("双龙半场预兆清理失败：" + error.Message);
            }
        }

        internal static void Announce(DsrGuideLogic logic, string text)
        {
            var scheduler = logic.Scheduler;
            var session = logic.Session;
            if (!session.IsCurrentAttempt(scheduler) || session.Result.HasValue) return;
            try
            {
                GameInterop.Connection.RunInFrame(() =>
                {
                    if (session.IsCurrentAttempt(scheduler) && !session.Result.HasValue)
                        Framework.Instance.UIModule.ShowWideText(text);
                });
            }
            catch (Exception error)
            {
                PluginHost.Instance?.LogWarning("双龙横幅显示失败：" + error.Message);
            }
            if (!session.IsCurrentAttempt(scheduler) || session.Result.HasValue) return;
            try { GameChat.SendEcho("［双龙］" + text); }
            catch (Exception error) { PluginHost.Instance?.LogWarning("双龙提示发送失败：" + error.Message); }
        }
    }
}
