using GameFramework;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 엔티티의 물리 몸(Rigidbody + 콜라이더)을 만들어 <see cref="UnityPhysicsBody"/>로 감싼다.
    ///
    /// 클·서가 **같은 몸**을 써야 예측과 권위가 어긋나지 않는다 — 그래서 캡슐 치수는 엔티티의
    /// <see cref="GameFramework.World.CapsuleShape"/>가 갖고 있고, 이 팩토리는 그 값을 읽어 쓸 뿐 다시
    /// 정하지 않는다. 예전엔 클·서에 `PhysicsFollower`라는 MonoBehaviour가 한 벌씩 있었지만, 붙이자마자
    /// rb·콜라이더만 뽑아 쓰고 아무도 다시 찾지 않는 껍데기였다(이름과 달리 따라가는 일은 MotionBridge가 한다).
    /// </summary>
    public static class PhysicsBodyFactory
    {
        public static UnityPhysicsBody Create(GameObject root, GameFramework.World.Entity worldEntity)
        {
            var config = worldEntity.Get<GameFramework.World.PhysicsConfig>();
            if (config == null)
            {
                // 몸을 어떻게 세울지는 엔티티를 만드는 쪽(게임)이 정한다 — 여기서 기본값을
                // 지어내면 시뮬이 쓰는 몸과 다시 어긋난다(CapsuleShape과 같은 이유).
                throw new System.InvalidOperationException(
                    $"[PhysicsBodyFactory] {worldEntity.Id}에 PhysicsConfig가 없다 — 크리에이터가 붙여야 한다.");
            }

            var capsule = worldEntity.Get<GameFramework.World.CapsuleShape>();
            var disc = worldEntity.Get<GameFramework.World.DiscShape>();
            if (capsule == null && disc == null)
            {
                throw new System.InvalidOperationException(
                    $"[PhysicsBodyFactory] {worldEntity.Id}에 몸 모양이 없다 — CapsuleShape이나 DiscShape을 붙여야 한다.");
            }

            var worldTransform = worldEntity.Get<GameFramework.World.Transform>();
            var worldVelocity = worldEntity.Get<GameFramework.World.Velocity>();

            root.layer = LayerMask.NameToLayer("Character");

            //  루트(시뮬 바디)를 스폰 위치에 즉시 놓는다. kinematic rb의 rb.position은 다음 물리 스텝에야
            //  트랜스폼에 반영돼, 루트가 한 틱 원점에 머물다 점프하면 자식 모델이 끌려가 첫 틱에 순간이동한다.
            root.transform.SetPositionAndRotation(worldTransform.Position.ToUnity(), worldTransform.Rotation.ToUnity());

            var rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.linearDamping = 0f;   //  수평 정지는 이동 모터가 0으로 제동한다. 수직은 순수 중력.
            rigidbody.angularDamping = 0.05f;
            rigidbody.constraints = config.FreezeRotation
                ? RigidbodyConstraints.FreezeRotation
                : RigidbodyConstraints.None;
            rigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rigidbody.position = worldTransform.Position.ToUnity();
            rigidbody.rotation = worldTransform.Rotation.ToUnity();
            rigidbody.linearVelocity = worldVelocity.Linear.ToUnity();
            rigidbody.isKinematic = config.Kind != GameFramework.World.BodyKind.Dynamic;

            Collider collider;
            if (disc != null)
            {
                //  캡슐은 쓸 수 없다 — 높이를 지름(2*반지름)보다 낮게 주면 유니티가 그냥 구로 만든다.
                //  구는 면이 없어서 "엎어졌다/뒤집혔다"가 성립하지 않는다.
                //  박스도 쓸 수 없다 — 옆면이 평평해서 **모로 세우면 그대로 안정하게 선다**(실측: 기울기
                //  7도까지 버팀). 실제 동전이 못 서는 이유는 얇아서가 아니라 옆면이 둥글어 굴러서다.
                //  그래서 옆면을 촘촘한 다각형으로 깎은 원기둥을 볼록 메시로 쓴다.
                var mesh = root.AddComponent<MeshCollider>();
                mesh.sharedMesh = DiscMesh.Get(disc.Radius, disc.Thickness);
                mesh.convex = true;
                collider = mesh;

                //  기본 회전 상한(프로젝트 설정 7)은 관성이 아주 작은 동전을 거의 항상 포화시켜
                //  "어디를 쳤나"가 회전에 반영되지 않는다. 이 몸에서만 풀어 준다.
                rigidbody.maxAngularVelocity = 100f;

            }
            else
            {
                var capsuleCollider = root.AddComponent<CapsuleCollider>();
                capsuleCollider.radius = capsule.Radius;
                //  direction: 0=X(누운), 1=Y(세운). height는 "축 방향 전체 길이"라 Length를 준다
                //  (세운 캡슐은 Length==Height라 지금까지와 같다) — center는 여전히 발밑에서
                //  세로로 Height/2만큼 올린 자리다(누운 캡슐도 세로 두께는 Height=지름).
                capsuleCollider.direction = capsule.Axis == GameFramework.World.CapsuleAxis.X ? 0 : 1;
                capsuleCollider.height = capsule.Length;
                capsuleCollider.center = new Vector3(0, capsule.Height * 0.5f, 0);
                collider = capsuleCollider;
            }
            collider.isTrigger = config.IsTrigger;

            //  Flappy 기수 머리 원 — 몸통 위 구 하나(새가 기울면 밀어내기 때 자리가 돈다). 밀어내기가 이 구로도 한 번 더 민다(UnityPhysicsBody).
            SphereCollider head = null;
            FlappyHead headShape = FlappyBodyShape.HeadOf(worldEntity);
            if (headShape.Exists && capsule != null)
            {
                head = root.AddComponent<SphereCollider>();
                head.radius = headShape.Radius;
                head.center = new Vector3(-headShape.Back, capsule.Height * 0.5f + headShape.Up, 0f);
                head.isTrigger = config.IsTrigger;
            }

            return new UnityPhysicsBody(rigidbody, collider, head,
                head != null ? worldEntity.Get<FlappyHeadShape>() : null,
                capsule != null ? new Vector3(0f, capsule.Height * 0.5f, 0f) : Vector3.zero);
        }
    }
}
