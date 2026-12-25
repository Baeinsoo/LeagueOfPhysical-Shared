using GameFramework;
using GameFramework.Physics;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 넉백 생존전의 몸 하나 움직이기. 수평은 기존 충돌 커널(다른 몸·장애물)에 맡기고,
    /// 수직은 "발밑에 칸이 있나"를 계산으로 정한다 — 칸이 없으면 중력으로 떨어진다.
    /// </summary>
    public sealed class KnockbackMoveSystem
    {
        const float Gravity = -9.81f * 2f;   // KinematicMoveSystem과 같은 값
        // 이만큼보다 아래로 내려간 몸은 칸 위를 지나가도 다시 서지 않는다(떨어지는 중).
        const float StandMinY = -0.05f;
        // 이보다 느리게 미끄러질 땐 몸을 돌리지 않는다(멈추는 중에 방향이 흔들리지 않게).
        const float FaceMinSpeed = 0.8f;
        // 막 떨어진 캡슐이 밑에 있던 몸을 밀어내는 속도(m/s). 한 틱에 다 빼면 1 m 넘게 순간 이동한다.
        const float LandingPushSpeed = 8f;

        readonly KnockbackFloor floor;
        readonly ICollisionQuery query;
        readonly int layerMask;
        readonly float moveSpeed;
        readonly float moveGain;
        readonly float stunGain;
        readonly float hazardSpeedScale;
        readonly float speedPerLevel;

        /// <summary>몸을 막는 캡슐 목록. 월드가 같은 한 개를 탄 막기에 쓴다.</summary>
        public KnockbackCapsules Capsules { get; }

        public KnockbackMoveSystem(KnockbackFloor floor, ICollisionQuery query, int layerMask, float moveSpeed, float moveGain, float stunGain, float hazardSpeedScale = 1f,
                                   KnockbackCapsules capsules = null, float speedPerLevel = 0f)
        {
            Capsules = capsules ?? new KnockbackCapsules(0.55f);
            this.speedPerLevel = speedPerLevel;
            this.floor = floor;
            this.query = query;
            this.layerMask = layerMask;
            this.moveSpeed = moveSpeed;
            this.moveGain = moveGain;
            this.stunGain = stunGain;
            this.hazardSpeedScale = hazardSpeedScale;
        }

        public void Tick(GameFramework.World.Entity entity, long tick, float dt)
        {
            var transform = entity.Get<GameFramework.World.Transform>();
            var velocity = entity.Get<GameFramework.World.Velocity>();
            var body = entity.Get<GameFramework.World.CapsuleShape>();
            var ground = entity.Get<GameFramework.World.GroundState>();
            if (transform == null || velocity == null || body == null || ground == null)
            {
                return;
            }

            Vector3 pos = transform.Position.ToUnity();
            Vector3 vel = velocity.Linear.ToUnity();

            if (ground.IsGrounded)
            {
                // 날려지는 동안엔 입력을 받지 않는다 — 목표 속도 0으로 천천히 줄어 갑자기 서지 않는다.
                bool stunned = tick < (entity.Get<KnockbackBody>()?.KnockbackEndTick ?? long.MinValue);
                var input = stunned ? null : entity.Get<InputBuffer>()?.Current;
                var horizontal = new Vector2(input?.Horizontal ?? 0f, input?.Vertical ?? 0f);
                float gain = stunned ? stunGain : moveGain;
                // 위험 지대에 서 있으면 목표 속도가 느려진다(몸 중심 기준).
                float baseSpeed = KnockbackConfig.ScaledMoveSpeed(moveSpeed, entity.Get<KnockbackLoadout>(), speedPerLevel);
                float speed = floor.InHazard(pos.x, pos.z, tick) ? baseSpeed * hazardSpeedScale : baseSpeed;
                var next = KnockbackMotor.Step(new Vector2(vel.x, vel.z), horizontal, speed, gain, dt);
                vel.x = next.x;
                vel.z = next.y;
            }

            var moved = KinematicMover.Move(new KinematicMoveInput(
                pos, new Vector3(vel.x, 0f, vel.z), body.Radius, body.Height, dt, layerMask,
                stepOffset: 0f, groundProbe: 0f), query);

            float x = moved.position.x;
            float z = moved.position.z;
            float y = pos.y;
            float vy = vel.y;
            float hx = moved.velocity.x;
            float hz = moved.velocity.z;
            //  떨어지는 몸은 캡슐 아래로 빠졌으니 막지 않는다.
            if (y >= StandMinY)
            {
                PushOutOfCapsules(ref x, ref z, ref hx, ref hz, body.Radius, tick, dt);
            }

            bool standing = y >= StandMinY && floor.IsSolid(x, z, tick) && vy <= 0f;
            if (standing)
            {
                y = 0f;
                vy = 0f;
            }
            else
            {
                vy += Gravity * dt;
                y += vy * dt;
            }

            ground.IsGrounded = standing;
            if (hx * hx + hz * hz > FaceMinSpeed * FaceMinSpeed)
            {
                float yaw = Mathf.Atan2(hx, hz) * Mathf.Rad2Deg;
                transform.Rotation = Quaternion.Euler(0f, yaw, 0f).ToNumerics();
            }
            transform.Position = new Vector3(x, y, z).ToNumerics();
            velocity.Linear = new Vector3(hx, vy, hz).ToNumerics();
        }

        //  캡슐은 PhysX 콜라이더가 아니라 틱마다 있나 없나가 정해지는 사실이라, 콜라이더를 켜고 끄지 않고 여기서 원으로 민다.
        //  겹친 만큼 바깥으로 밀고, 캡슐 쪽으로 가던 속도만 없앤다(옆으로 미끄러지는 건 남는다).
        private void PushOutOfCapsules(ref float x, ref float z, ref float vx, ref float vz, float bodyRadius, long tick, float dt)
        {
            var all = Capsules.All;
            float reach = Capsules.Radius + bodyRadius;
            for (int i = 0; i < all.Count; i++)
            {
                var capsule = all[i];
                if (capsule.IsAliveAt(tick) == false)
                {
                    continue;
                }
                float dx = x - capsule.Position.x;
                float dz = z - capsule.Position.y;
                float d2 = dx * dx + dz * dz;
                if (d2 >= reach * reach)
                {
                    continue;
                }

                float d = Mathf.Sqrt(d2);
                float nx, nz;
                if (d > 1e-6f)
                {
                    nx = dx / d;
                    nz = dz / d;
                }
                else
                {
                    //  정확히 한가운데면 정해진 쪽(+x)으로 — 클·서가 같은 답을 내게.
                    nx = 1f;
                    nz = 0f;
                }
                float push = reach - d;
                if (capsule.IsLandingAt(tick))
                {
                    push = Mathf.Min(push, LandingPushSpeed * dt);
                }
                x += nx * push;
                z += nz * push;
                float into = vx * nx + vz * nz;
                if (into < 0f)
                {
                    vx -= nx * into;
                    vz -= nz * into;
                }
            }
        }
    }
}
