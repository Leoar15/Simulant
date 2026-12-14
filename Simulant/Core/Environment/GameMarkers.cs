using Simulant.Game;
using Simulant.Game.FFCS.Client.Game.UI;
using Simulant.Game.FFCS.Client.Network;
using System;
using System.Numerics;

namespace Simulant.Core.Environment
{
    internal static class GameMarkers
    {
        /// <summary>通过客户端的 SetTargetSign 收包入口设置或清除目标标记。</summary>
        /// <param name="marker">目标标记的槽位。</param>
        /// <param name="entityId">标记目标的实体编号，传入 <see cref="MarkingController.NoTarget"/> 清除标记。</param>
        /// <param name="sourceEntityId">路由实体编号，缺省时 SetTargetSign 仍会更新标记。</param>
        internal static void Mark(MarkerType marker, uint entityId, uint sourceEntityId = MarkingController.NoTarget)
            => PacketDispatcher.HandleActorControl(sourceEntityId, ActorControlCategory.SetTargetSign,
                (uint)marker, 0, 0, 0, 0, 0, 0, 0, entityId, 0);

        internal static void ClearMarker(MarkerType marker, uint sourceEntityId = MarkingController.NoTarget)
            => Mark(marker, MarkingController.NoTarget, sourceEntityId);

        public static void PlaceWaymarks(WaymarkLayout layout)
        {
            if (layout == null)
                throw new ArgumentNullException(nameof(layout));

            WriteWaymarks(layout);
        }

        public static void ClearWaymarks() => WriteWaymarks(null);

        private static void SetPosition(ref MarkingController.FieldMarker marker, Vector3? position)
        {
            var p = position.GetValueOrDefault();
            marker.Position = new Vector3(p.X, p.Z, p.Y);
            marker.X = (int)(p.X * 1000);
            marker.Y = (int)(p.Z * 1000);
            marker.Z = (int)(p.Y * 1000);
            marker.Active = position.HasValue ? (byte)1 : (byte)0;
        }

        // 只借用数字标。按实际场地快照还原，包括原来没有放标的情况。
        internal sealed class TemporaryNumbers
        {
            private MarkingController.FieldMarker[] _saved;
            internal bool Active => _saved != null;

            internal void Show(Vector2[] points, int first, int end)
            {
                MarkingController.Instance.UpdateFieldMarkers(markers =>
                {
                    var numbers = markers.Slice(4, 4);
                    if (_saved == null) _saved = numbers.ToArray();
                    for (int i = 0; i < numbers.Length; i++)
                        SetPosition(ref numbers[i], i >= first && i < end ? new Vector3(points[i], 0) : (Vector3?)null);
                });
            }

            internal void Restore(bool sameWorld)
            {
                if (sameWorld && _saved != null)
                    MarkingController.Instance.UpdateFieldMarkers(markers => _saved.AsSpan().CopyTo(markers.Slice(4,4)));
                _saved = null;
            }
        }

        private static void WriteWaymarks(WaymarkLayout layout)
        {
            MarkingController.Instance.UpdateFieldMarkers(markers =>
            {
                for (var slot = 0; slot < markers.Length; slot++)
                    SetPosition(ref markers[slot], layout?.Position(slot));
            });
        }
    }
}
