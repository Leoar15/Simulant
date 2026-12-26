using Simulant.Game.FFCS.Client.Game.Object;
using System.Collections.Generic;

namespace Simulant.Simulation.Runtime
{
    public sealed partial class SimEntityManager
    {
        // 表现选项属于整场会话。预设可重新配置走位，不能因此取消盲练。
        internal bool BlindPractice { get; private set; }
        private HashSet<uint> _otherMembers;
        private uint _localMember;

        internal void ConfigurePartyBehavior(SimActorBehaviorOptions options)
        {
            PlayerBehavior = options.Copy();
            _otherMembers = null;
            _localMember = 0;
            BlindPractice = PlayerBehavior.MovementMode == AiMovementMode.Blind;
            if (BlindPractice)
                PlayerBehavior.MovementMode = AiMovementMode.Teaching;
            if (PlayerBehavior.MovementMode != AiMovementMode.Teaching)
                PlayerBehavior.DelayArrival = false;
        }

        // 在分发生成请求前登记本轮的实际 ID，不能用房主或一号位代替本机。
        internal void RegisterBlindParty(uint[] members, uint self)
        {
            if (!BlindPractice) return;
            _localMember = self;
            _otherMembers = new HashSet<uint>(members);
            _otherMembers.Remove(self);
        }

        internal bool HidePartyCue(uint actor) => _otherMembers?.Contains(actor) == true;

        // 首领发出的线需要可见（例如待拦截的枪线），队员发出的线只保留与本人相关的。
        internal bool HideTether(uint source, uint target)
            => target != _localMember && HidePartyCue(source);

    }

    public sealed partial class SimActor
    {
        internal bool IsBlindAi => !IsRemoteParticipant && Manager.BlindPractice && Manager.HidePartyCue(Id);

        // 保留实体及骨骼供移动、判定和个人连线使用。只对本场生成的 AI 隐藏模型和名牌。
        internal void RefreshBlindModel()
        {
            if (!IsBlindAi) return;
            const VisibilityFlags hidden = VisibilityFlags.Model | VisibilityFlags.Nameplate;
            var field = Entity.Native.RenderFlags;
            VisibilityFlags flags = field;
            if ((flags & hidden) != hidden)
                field.Set(flags | hidden);
        }
    }
}
