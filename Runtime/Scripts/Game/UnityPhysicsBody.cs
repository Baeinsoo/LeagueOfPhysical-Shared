using GameFramework;
using GameFramework.Physics;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// <see cref="GameFramework.World.PhysicsBody"/> 포트의 Unity 어댑터 — 엔티티의 물리 몸(Rigidbody·캡슐 콜라이더)을 감싼다.
    /// 코어는 추상 PhysicsBody만 알고, 실제 rb/collider 조작은 여기서 한다. 뷰 스포너(EntityBinder)가 스폰 시 부착.
    /// </summary>
    public class UnityPhysicsBody : GameFramework.World.PhysicsBody
    {
        private readonly Rigidbody _rigidbody;
        private readonly Collider _collider;
        //  Flappy 기수 머리 원. 없으면 null — 밀어내기가 예전 그대로다.
        private readonly SphereCollider _head;
        //  머리 자리는 새의 기울기를 따라 돈다 — 밀어내기 직전에 이 모양으로 구 자리를 다시 세운다. 없으면 구 자리 그대로.
        private readonly FlappyHeadShape _headShape;
        private readonly Vector3 _bodyCenterLocal;

        public UnityPhysicsBody(Rigidbody rigidbody, Collider collider, SphereCollider head = null,
            FlappyHeadShape headShape = null, Vector3 bodyCenterLocal = default)
        {
            _rigidbody = rigidbody;
            _collider = collider;
            _head = head;
            _headShape = headShape;
            _bodyCenterLocal = bodyCenterLocal;
        }

        public override bool IsKinematic => _rigidbody != null && _rigidbody.isKinematic;

        public override void SetPosition(System.Numerics.Vector3 position)
        {
            if (_rigidbody != null)
            {
                _rigidbody.position = position.ToUnity();
            }
        }

        public override void SetRotation(System.Numerics.Quaternion rotation)
        {
            if (_rigidbody != null)
            {
                _rigidbody.rotation = rotation.ToUnity();
            }
        }

        public override void SetKinematic(bool kinematic)
        {
            if (_rigidbody == null || _rigidbody.isKinematic == kinematic)
            {
                return;
            }

            //  키네마틱 몸에 속도를 쓰면 Unity가 경고한다 — 굳히기 전에 멈춰 둔다.
            if (kinematic)
            {
                _rigidbody.linearVelocity = Vector3.zero;
                _rigidbody.angularVelocity = Vector3.zero;
            }
            _rigidbody.isKinematic = kinematic;
            //  굳힌 몸은 치워 둔 것이다 — 부딪힘도 끈다. 안 그러면 판 옆에 세워 둔 동전이 판 위 동전을 막는 벽이 된다.
            _rigidbody.detectCollisions = kinematic == false;
        }

        public override void SetVelocity(System.Numerics.Vector3 linear)
        {
            if (_rigidbody != null)
            {
                _rigidbody.linearVelocity = linear.ToUnity();
            }
        }

        public override System.Numerics.Vector3 GetPosition()
        {
            return _rigidbody == null ? System.Numerics.Vector3.Zero : _rigidbody.position.ToNumerics();
        }

        public override System.Numerics.Quaternion GetRotation()
        {
            return _rigidbody == null ? System.Numerics.Quaternion.Identity : _rigidbody.rotation.ToNumerics();
        }

        public override System.Numerics.Vector3 GetVelocity()
        {
            return _rigidbody == null ? System.Numerics.Vector3.Zero : _rigidbody.linearVelocity.ToNumerics();
        }

        public override System.Numerics.Vector3 GetAngularVelocity()
        {
            return _rigidbody == null ? System.Numerics.Vector3.Zero : _rigidbody.angularVelocity.ToNumerics();
        }

        public override void SetAngularVelocity(System.Numerics.Vector3 angular)
        {
            if (_rigidbody != null)
            {
                _rigidbody.angularVelocity = angular.ToUnity();
            }
        }

        public override void AddImpulseAtPosition(System.Numerics.Vector3 impulse, System.Numerics.Vector3 worldPoint)
        {
            if (_rigidbody == null)
            {
                return;
            }

            // 키네마틱 몸은 PhysX가 힘을 무시한다. 조용히 넘어가면 "쳤는데 안 움직인다"의
            // 원인을 런타임에 추적해야 하므로 여기서 알린다.
            if (_rigidbody.isKinematic)
            {
                Debug.LogWarning($"[UnityPhysicsBody] 키네마틱 몸에 임펄스를 줬다 — 무시된다. {_rigidbody.name}");
                return;
            }

            // 타격은 한 순간의 충격이다. ForceMode.Force로 주면 한 물리 스텝 동안만 적용돼
            // 결과가 프레임 간격에 끌려간다.
            _rigidbody.AddForceAtPosition(impulse.ToUnity(), worldPoint.ToUnity(), ForceMode.Impulse);
        }

        public override System.Numerics.Vector3 ComputePushOut(
            System.Numerics.Vector3 position, System.Numerics.Quaternion rotation, int layerMask)
        {
            // 밀어내기는 캡슐 몸(우리 키네마틱 컨트롤러) 전용 — 원반 등 다른 콜라이더는 대상이 아니다.
            if (_collider is not CapsuleCollider capsule)
            {
                return System.Numerics.Vector3.Zero;
            }
            if (_head != null)
            {
                return PushOutWithHead(capsule, position.ToUnity(), rotation.ToUnity(), layerMask, null).ToNumerics();
            }
            // 겹침 판정 포즈는 rb/트랜스폼이 아니라 호출부가 준 값을 쓴다 — rb.position은 다음 물리
            // 스텝에야 트랜스폼에 반영되고, 롤백 재생 중에는 물리를 돌리지 않아 아예 멈춰 있다.
            return KinematicDepenetration
                .ComputePushOut(capsule, position.ToUnity(), rotation.ToUnity(), layerMask)
                .ToNumerics();
        }

        /// <summary>
        /// <see cref="ComputePushOut"/>과 같은 밀어내기인데 <paramref name="skip"/>이 고른 콜라이더는 빼고 민다.
        /// 기절·무적인 Flappy 새가 치는 장애물(진자·풍차·낙석)에는 안 밀리고 맵·문에는 밀리게 하려고 있다.
        /// 식은 GameFramework <c>KinematicDepenetration.ComputePushOut</c>을 그대로 따른다(캡슐 끝점·자기 제외·
        /// ComputePenetration 합산) — 거를 것이 없으면 두 함수가 같은 답을 내야 한다. 그쪽은 다른 레포라 거름을
        /// 넣지 않고 여기 둔다.
        /// </summary>
        public System.Numerics.Vector3 ComputePushOutExcept(
            System.Numerics.Vector3 position, System.Numerics.Quaternion rotation, int layerMask,
            System.Func<Collider, bool> skip)
        {
            if (_collider is not CapsuleCollider own)
            {
                return System.Numerics.Vector3.Zero;
            }
            if (_head != null)
            {
                return PushOutWithHead(own, position.ToUnity(), rotation.ToUnity(), layerMask, skip).ToNumerics();
            }
            Vector3 pos = position.ToUnity();
            Quaternion rot = rotation.ToUnity();
            Vector3 center = pos + rot * own.center;
            float radius = own.radius;
            float halfSpan = Mathf.Max(own.height * 0.5f - radius, 0f);
            Vector3 axis = rot * (own.direction == 0 ? Vector3.right : own.direction == 2 ? Vector3.forward : Vector3.up);
            Vector3 p1 = center - axis * halfSpan;
            Vector3 p2 = center + axis * halfSpan;

            //  원본과 같은 무제한 OverlapCapsule — 고정 버퍼로 자르면 겹침이 많을 때 무엇이 잘리는지가 PhysX 순서에 달려
            //  거를 것이 없을 때도 원본과 답이 갈린다(10-24 리뷰). 기절·무적인 새에만 쓰는 자리라 할당은 감수한다.
            Collider[] overlaps = Physics.OverlapCapsule(p1, p2, radius, layerMask, QueryTriggerInteraction.Ignore);
            Vector3 total = Vector3.zero;
            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider other = overlaps[i];
                if (other == own || skip(other))
                {
                    continue;
                }
                if (Physics.ComputePenetration(own, pos, rot,
                        other, other.transform.position, other.transform.rotation,
                        out Vector3 dir, out float dist))
                {
                    total += dir * dist;
                }
            }
            return total.ToNumerics();
        }

        //  머리가 있는 몸: 몸통 캡슐로 민 다음, 민 자리에서 머리 구로 한 번 더 민다. 자기 몸통·머리 콜라이더는 둘 다
        //  "나"라서 빼야 한다 — 하나라도 남기면 몸통과 머리가 서로를 벽으로 보고 매 틱 밀어낸다.
        //  skip이 null이면 거르지 않는다(ComputePushOut과 같은 답).
        private Vector3 PushOutWithHead(CapsuleCollider own, Vector3 pos, Quaternion rot, int layerMask,
            System.Func<Collider, bool> skip)
        {
            Vector3 center = pos + rot * own.center;
            float halfSpan = Mathf.Max(own.height * 0.5f - own.radius, 0f);
            Vector3 axis = rot * (own.direction == 0 ? Vector3.right : own.direction == 2 ? Vector3.forward : Vector3.up);
            Collider[] bodyOverlaps = Physics.OverlapCapsule(center - axis * halfSpan, center + axis * halfSpan, own.radius,
                layerMask, QueryTriggerInteraction.Ignore);
            Vector3 bodyPush = Penetration(own, pos, rot, bodyOverlaps, skip);

            //  머리 자리는 몸 회전을 따르지 않고 새의 기울기를 따른다 — 쓸기·겹침(FlappyHead.CenterFrom)과 같은 월드 축 자리다.
            //  구라서 회전을 빼도 모양은 같다.
            Vector3 moved = pos + bodyPush;
            if (_headShape != null)
            {
                _head.center = _bodyCenterLocal + _headShape.Head.Tilted(_headShape.TiltDegrees).Offset;
            }
            Collider[] headOverlaps = Physics.OverlapSphere(moved + _head.center, _head.radius,
                layerMask, QueryTriggerInteraction.Ignore);
            Vector3 headPush = Penetration(_head, moved, Quaternion.identity, headOverlaps, skip);
            if (headPush == Vector3.zero)
            {
                return bodyPush;
            }

            //  키보다 낮은 틈이면 머리가 민 만큼 몸통이 다시 바닥에 묻힌다. 그대로 두면 다음 틱 중력에 조금 내려갔다
            //  다시 밀려 올라오며 틱마다 떤다. 몸통을 한 번 더 빼서 몸통이 이기게 한다 — 남는 겹침은 머리에만 남고 자리는 멈춘다.
            Vector3 final = moved + headPush;
            Collider[] again = Physics.OverlapCapsule(final + (center - pos) - axis * halfSpan, final + (center - pos) + axis * halfSpan,
                own.radius, layerMask, QueryTriggerInteraction.Ignore);
            return bodyPush + headPush + Penetration(own, final, rot, again, skip);
        }

        private Vector3 Penetration(Collider self, Vector3 pos, Quaternion rot, Collider[] overlaps,
            System.Func<Collider, bool> skip)
        {
            Vector3 total = Vector3.zero;
            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider other = overlaps[i];
                if (other == _collider || other == _head || (skip != null && skip(other)))
                {
                    continue;
                }
                if (Physics.ComputePenetration(self, pos, rot,
                        other, other.transform.position, other.transform.rotation,
                        out Vector3 dir, out float dist))
                {
                    total += dir * dist;
                }
            }
            return total;
        }
    }
}
