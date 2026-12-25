using System;

namespace Simulant.Simulation.Runtime
{
    /// <summary>模拟队员开始走位的时机。旧配置沿用教学模式。</summary>
    public enum AiMovementMode
    {
        Teaching = 0,
        Realistic = 1,
        Independent = 2
    }

    /// <summary>假玩家的可选行为；每名角色持有自己的副本，不接管真实玩家。</summary>
    public sealed class SimActorBehaviorOptions
    {
        public AiMovementMode MovementMode { get; set; } = AiMovementMode.Teaching;
        public bool AttackTarget { get; set; } = true;
        public double IdleRadius { get; set; } = 3;
        /// <summary>相对直达方向的初始偏角上限，单位为度。</summary>
        public double RouteAngleDegrees { get; set; } = 30;
        /// <summary>教学模式下，允许模拟队员延后到位。紧急走位仍立即出发。</summary>
        public bool DelayArrival { get; set; } = true;

        internal SimActorBehaviorOptions Copy()
        {
            if (MovementMode != AiMovementMode.Teaching && MovementMode != AiMovementMode.Realistic &&
                MovementMode != AiMovementMode.Independent)
                throw new ArgumentOutOfRangeException(nameof(MovementMode), "AI 走位模式无效。");

            if (double.IsNaN(IdleRadius) || double.IsInfinity(IdleRadius) || IdleRadius < 0 || IdleRadius > 3)
                throw new ArgumentOutOfRangeException(nameof(IdleRadius), "空闲走动半径必须在 0 至 3 米之间。");

            if (double.IsNaN(RouteAngleDegrees) || double.IsInfinity(RouteAngleDegrees) || RouteAngleDegrees < 0 || RouteAngleDegrees > 90)
                throw new ArgumentOutOfRangeException(nameof(RouteAngleDegrees), "绕路角度范围必须在 0 至 90 度之间。");

            return (SimActorBehaviorOptions)MemberwiseClone();
        }
    }
}
