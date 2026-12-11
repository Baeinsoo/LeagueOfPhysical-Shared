using GameFramework.Physics;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 새 몸통 + 기수 머리, 원 두 개로 벽을 찾는 질의. 이동 커널이 몸통 캡슐을 쓸면, 같은 방향·같은 거리로 머리 구도
    /// 한 번 더 쓸어 <b>더 가까운 히트</b>를 돌려준다 — 커널은 그 히트로 멈추고 면을 따라 미끄러진다.
    /// 커널을 고치지 않으려고 질의를 감싼다(다른 모드도 같은 커널을 쓴다).
    /// <para>맨 안쪽(실제 질의 바로 바깥)에 둔다. 그래야 바깥의 기절 중 통과 거름·히트 기록이 머리 히트에도 똑같이 걸린다.</para>
    /// </summary>
    public sealed class FlappyTwoCircleQuery : ICollisionQuery
    {
        private ICollisionQuery _inner;
        private FlappyHead _head;

        public FlappyTwoCircleQuery Reset(ICollisionQuery inner, FlappyHead head)
        {
            _inner = inner;
            _head = head;
            return this;
        }

        public CollisionHit CapsuleCast(Vector3 point1, Vector3 point2, float radius,
            Vector3 direction, float distance, int layerMask)
        {
            CollisionHit body = _inner.CapsuleCast(point1, point2, radius, direction, distance, layerMask);
            if (_head.Exists == false)
            {
                return body;
            }
            Vector3 center = _head.CenterFrom((point1 + point2) * 0.5f);
            CollisionHit head = _inner.CapsuleCast(center, center, _head.Radius, direction, distance, layerMask);
            if (head.HasHit && (body.HasHit == false || head.Distance < body.Distance))
            {
                return head;
            }
            return body;
        }

        public CollisionHit Raycast(Vector3 origin, Vector3 direction, float distance, int layerMask)
            => _inner.Raycast(origin, direction, distance, layerMask);

        public CollisionHit[] OverlapSphere(Vector3 center, float radius, int layerMask)
            => _inner.OverlapSphere(center, radius, layerMask);
    }
}
