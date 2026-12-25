using System;
using System.Numerics;

namespace Simulant.Simulation.Runtime
{
    // 每次收到新的机制走位指令才取一次起点。只观察真人有没有移动，不借用其方向或终点。
    internal sealed class AiDeparture
    {
        private const float Threshold = .7f;
        private readonly bool _waitForPlayer;
        private Vector2? _anchor;
        internal readonly double StartBy;

        private AiDeparture(bool waitForPlayer, double startBy, Vector2? anchor)
        {
            _waitForPlayer = waitForPlayer;
            StartBy = startBy;
            _anchor = anchor;
        }

        internal static AiDeparture Create(AiMovementMode mode, double now, double latest, double travel,
            double sample, Vector2? reference)
        {
            if (mode == AiMovementMode.Teaching || latest - travel <= now)
                return null;

            var limit = latest - travel;
            if (mode == AiMovementMode.Realistic)
            {
                // 短窗口按剩余余量缩放，避免七人都被同一个上限截到同一帧。
                double end = Math.Min(.8, limit - now);
                double start = end >= .4 ? .4 : end * .5;
                return new AiDeparture(false, now + start + (end - start) * sample, null);
            }
            return new AiDeparture(true, limit, reference);
        }

        internal bool Ready(double now, Vector2? reference)
        {
            if (now >= StartBy) return true;
            if (!_waitForPlayer) return false;
            if (!reference.HasValue || !_anchor.HasValue)
            {
                // 强制位移或切换阶段期间的坐标变化不算主动起跑。
                _anchor = reference;
                return false;
            }
            return Vector2.DistanceSquared(_anchor.Value, reference.Value) >= Threshold * Threshold;
        }
    }

    internal sealed partial class SimActorBehaviorController
    {
        private static SimActor ReferencePlayer(SimEntityManager manager)
        {
            var party = manager.Party;
            int host = manager.MovementHostSlot;
            if (host > 0)
                return host <= party.Count ? party[host - 1] : null;
            return party.Find(member => member != null && member.Entity.Identity.Slot == 0);
        }

        private Vector2? ReferencePosition(State state)
        {
            if (state.Options.MovementMode != AiMovementMode.Independent) return null;
            var player = ReferencePlayer(state.Actor.Manager);
            if (player == null || !player.IsActive || player.MovementLocked || player.Entity.HP == 0 ||
                _scheduler.ElapsedSeconds < player.ForcedMovementUntil ||
                _movement.IsKnockingBack(player)) return null;
            return player.Pos;
        }

        private void PlanDeparture(State state, MovePlan plan, double now, double travel,
            double maxReaction = double.PositiveInfinity)
        {
            var mode = state.Options.MovementMode;
            if (mode == AiMovementMode.Teaching) return;
            var manager = state.Actor.Manager;
            // 与机制抽签、走位取点、各端的角色创建顺序解耦。联机同一职能使用同一串反应时间。
            if (state.Reaction == null)
            {
                int seat = manager.Party.IndexOf(state.Actor) + 1;
                state.Reaction = new Random(unchecked(manager.MovementSeed + 104729 * seat));
            }
            var sample = state.Reaction.NextDouble();
            if (plan.Arrived || maxReaction <= 0) return;
            var latest = Math.Min(plan.Latest, now + maxReaction + travel);
            plan.Departure = AiDeparture.Create(mode, now, latest, travel, sample,
                now > _scheduler.ElapsedSeconds ? null : ReferencePosition(state));
            plan.TimedDeparture = plan.Departure != null;
            plan.Scope = _scheduler.CurrentScope;
        }

        private bool WaitingForPlayer(State state, MovePlan plan, double now)
        {
            if (plan.Departure == null) return false;
            if (!plan.Departure.Ready(now, ReferencePosition(state))) return true;
            plan.Departure = null;
            return false;
        }

        // 保留脚本指定的速度、回调和章节作用域，使用同一个 MovePlan 管理替换、击退和停止。
        internal bool DeferNetworkMove(SimActor actor, Vector2 target, byte speed, double arriveBy, Action onArrived)
        {
            lock (_gate)
            {
                if (_disposed || !_states.TryGetValue(actor, out var state) ||
                    state.Options.MovementMode == AiMovementMode.Teaching || speed == 0 ||
                    !Finite(arriveBy) || !actor.IsActive || actor.MovementLocked)
                    return false;

                var now = _scheduler.ElapsedSeconds;
                var position = _movement.PositionAfterKnockback(actor);
                var distance = Vector2.Distance(position, target);
                var canResume = CanResumeMovement(state, now);
                if (canResume && distance <= SimMovementController.NetworkArrivalTolerance) return false;

                var plan = new MovePlan
                {
                    Destination = target, Speed = speed, Latest = arriveBy, Immediate = true,
                    ScriptedMove = true, OnArrived = onArrived
                };
                PlanDeparture(state, plan, Math.Max(now, state.SuspendedUntil), distance * 10.0 / speed + .24);
                if (canResume)
                {
                    if (plan.Departure == null) return false;
                    _movement.Stop(actor);
                }
                SetSprintEffect(state, false);
                state.Move = plan;
                state.ManualMovement = true;
                QueueTick();
                return true;
            }
        }
    }
}
