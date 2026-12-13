using GameFramework.Physics;
using GameFramework.World;

namespace LOP.Tests
{
    /// <summary>
    /// FlappyWorld를 조립하는 공용 테스트 픽스처. 스턴(Task3)·저장복원(Task4)·원격 새 보간(Task10)
    /// 테스트가 같은 조립 코드를 반복해서 베끼지 않도록 여기 한 곳에 둔다.
    /// </summary>
    internal static class FlappyWorldFixture
    {
        //  이 픽스처의 새들은 출발 게이트를 열어 둔 채(GameplayStartTick = 0) 조립되므로, 첫 실제
        //  틱은 항상 1이다 — 기존 테스트들이 반복해 온 `world.Tick(1, 0.02f)` 관례를 이름 붙인 것뿐이다.
        public const long StartTick = 1;

        /// <summary>기수 머리 실측값(spec 2026-12-10 §4).</summary>
        public static readonly FlappyHead Head = new FlappyHead(0.31f, 0.70f, 0.07f);

        public static FlappyConfig Config()
            => new FlappyConfig(forwardSpeed: 11f, flapImpulse: 23f, gravity: 70f, maxFallSpeed: 30f,
                                bodyRadius: 0.45f, bodyHeight: 0.9f, restitution: 0.35f,
                                stunTime: 0.8f, invulnTime: 0.6f,
                                dashMult: 2f, dashDuration: 0.2f, dashChargeBase: 0.13f, dashChargeDive: 1.2f);

        /// <summary>물리 바디가 없는 EditMode 테스트라 아무 일도 하지 않는 빈 구현.</summary>
        public class NoopMotionBridge : IMotionBridge
        {
            public void SyncTransforms() { }
            public System.Numerics.Vector3 Depenetrate(Entity entity) => System.Numerics.Vector3.Zero;
            public void Separate(Entity entity) { }
            public void PushMotion(Entity entity) { }
        }

        /// <summary>새를 맵에 부딪혀 스턴으로 몰아넣고 싶을 때 쓰는 스텁 — 항상 맞았다고 답한다.</summary>
        public class AlwaysHit : ICollisionQuery
        {
            public CollisionHit CapsuleCast(UnityEngine.Vector3 p1, UnityEngine.Vector3 p2, float radius,
                UnityEngine.Vector3 direction, float distance, int layerMask)
                => new CollisionHit(true, 0f, UnityEngine.Vector3.up, p1, null);

            public CollisionHit Raycast(UnityEngine.Vector3 origin, UnityEngine.Vector3 direction, float distance, int layerMask)
                => CollisionHit.None;

            public CollisionHit[] OverlapSphere(UnityEngine.Vector3 center, float radius, int layerMask)
                => System.Array.Empty<CollisionHit>();

        }

        /// <summary>맵이 비어 있을 때 — 아무 데도 안 닿는다. 부딪힘과 무관한 성질을 볼 때 쓴다.</summary>
        public class NeverHit : ICollisionQuery
        {
            public CollisionHit CapsuleCast(UnityEngine.Vector3 p1, UnityEngine.Vector3 p2, float radius,
                UnityEngine.Vector3 direction, float distance, int layerMask)
                => CollisionHit.None;

            public CollisionHit Raycast(UnityEngine.Vector3 origin, UnityEngine.Vector3 direction, float distance, int layerMask)
                => CollisionHit.None;

            public CollisionHit[] OverlapSphere(UnityEngine.Vector3 center, float radius, int layerMask)
                => System.Array.Empty<CollisionHit>();
        }

        /// <summary>
        /// 새 한 마리를 구성한다. <paramref name="simulated"/>가 false면 원격(남의 새) — 시뮬 대상이
        /// 아니라 스냅샷 보간으로만 움직이는 쪽을 흉내낼 때 쓴다(Task10).
        /// </summary>
        public static Entity Bird(string id, bool simulated = true, bool withInput = true, bool withHead = false)
        {
            var entity = new Entity(id);
            entity.Add(new GameFramework.World.Transform());
            entity.Add(new Velocity());
            entity.Add(new CapsuleShape(Config().BodyRadius, Config().BodyHeight));
            entity.Add(new EntityKind(EntityType.Character));   // FlappyWorld.CollectBirds가 이걸로 "새"를 가린다
            entity.Add(new FlappyStun());
            entity.Add(new FlappyDash());
            entity.Add(new FlappyFlapCombo());
            if (withInput)
            {
                entity.Add(new InputBuffer());
            }
            if (withHead)
            {
                entity.Add(new FlappyHeadShape(Head));
            }
            if (simulated)
            {
                entity.Add(new Simulated());
            }
            return entity;
        }

        /// <summary>기본 조립 — 새 한 마리(시뮬 대상) + 지정한 맵 충돌 쿼리. 물리 브릿지는 no-op.</summary>
        public static FlappyWorld Create(ICollisionQuery collisionQuery, out Entity bird)
            => Create(collisionQuery, new NoopMotionBridge(), out bird);

        /// <summary>물리 브릿지 호출 여부까지 확인하고 싶을 때(예: Depenetrate 카운트) 쓰는 오버로드.</summary>
        public static FlappyWorld Create(ICollisionQuery collisionQuery, IMotionBridge motionBridge, out Entity bird)
        {
            var registry = new EntityRegistry();
            bird = Bird("bird-1");
            registry.Add(bird);
            return Build(registry, collisionQuery, motionBridge);
        }

        /// <summary>
        /// 실제 레이어 마스크(예: 홀로그램 층 포함/제외)를 확인하고 싶을 때 쓰는 오버로드.
        /// 마스크 기록이 목적이라 <see cref="StartTick"/>부터 바로 굴릴 수 있게 출발 게이트를 열어 둔다.
        /// </summary>
        public static FlappyWorld Create(ICollisionQuery collisionQuery, out Entity bird, int layerMask)
        {
            var registry = new EntityRegistry();
            bird = Bird("bird-1");
            registry.Add(bird);
            var world = Build(registry, collisionQuery, new NoopMotionBridge(), layerMask);
            world.GameplayStartTick = 0;
            return world;
        }

        /// <summary>
        /// 내 새(시뮬 대상) 하나 + 원격 새(시뮬 대상 아님) 하나를 함께 등록해 조립한다.
        /// 원격 새는 InputBuffer도 없다 — 서버가 보내주는 스냅샷만 받는 쪽이라 입력을 낼 일이 없다.
        /// </summary>
        public static FlappyWorld CreateWithRemoteBird(
            ICollisionQuery collisionQuery, out Entity localBird, out Entity remoteBird)
        {
            var registry = new EntityRegistry();
            localBird = Bird("bird-1", simulated: true);
            remoteBird = Bird("bird-2", simulated: false, withInput: false);
            registry.Add(localBird);
            registry.Add(remoteBird);
            return Build(registry, collisionQuery, new NoopMotionBridge());
        }

        /// <summary>
        /// 연속 날갯짓까지 세는 월드(spec 2026-10-27). 대시 시스템과 세기 시스템이 같은 규칙 필드를 본다 — 실제 스코프와 같은 모양.
        /// 출발 게이트는 열어 둔다(<see cref="StartTick"/>부터).
        /// </summary>
        public static FlappyWorld CreateWithCombo(ICollisionQuery collisionQuery, FlappyMapRulesField rules, out Entity bird)
        {
            var registry = new EntityRegistry();
            bird = Bird("bird-1");
            registry.Add(bird);
            var dash = new FlappyDashSystem(Config(), rules);
            var world = new FlappyWorld(registry, new WorldEventBuffer(),
                new FlappyMoveSystem(Config()),
                new FlappyStunSystem(Config()),
                dash,
                new FinishSystem(new FinishLineBounds(FinishAxis.X), FinishAxis.X, increasing: true),
                new FlappyWindmillField(), new FlappyBoostPadField(),
                collisionQuery, new NoopMotionBridge(), layerMask: ~0,
                flapCombo: new FlappyFlapComboSystem(dash, rules));
            world.GameplayStartTick = 0;
            return world;
        }

        private static FlappyWorld Build(EntityRegistry registry, ICollisionQuery collisionQuery, IMotionBridge motionBridge, int layerMask = ~0)
            => new FlappyWorld(registry, new WorldEventBuffer(),
                new FlappyMoveSystem(Config()),
                new FlappyStunSystem(Config()),
                new FlappyDashSystem(Config()),
                //  결승선을 등록하지 않는다 — 이 테스트들의 관심사가 아니고, 없으면 아무도 통과하지 않는다.
                new FinishSystem(new FinishLineBounds(FinishAxis.X), FinishAxis.X, increasing: true),
                new FlappyWindmillField(), new FlappyBoostPadField(),
                collisionQuery, motionBridge, layerMask: layerMask);
    }
}
