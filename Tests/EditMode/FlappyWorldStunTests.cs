using GameFramework;
using GameFramework.Physics;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    // 맵은 막는다(FlappyWorldSolidMapTests 참고) — 여기서는 부딪힌 새가 스턴(FlappyStunSystem)에
    // 걸리는지, 스턴 중 속도가 0인지처럼 "막기"와 무관한 스턴 자체의 동작만 다룬다.
    public class FlappyWorldStunTests
    {
        private class AlwaysHit : ICollisionQuery
        {
            public CollisionHit CapsuleCast(Vector3 p1, Vector3 p2, float radius,
                Vector3 direction, float distance, int layerMask)
                => new CollisionHit(true, 0f, Vector3.up, p1, null);

            public CollisionHit Raycast(UnityEngine.Vector3 origin, UnityEngine.Vector3 direction, float distance, int layerMask)
                => CollisionHit.None;

            public CollisionHit[] OverlapSphere(UnityEngine.Vector3 center, float radius, int layerMask)
                => System.Array.Empty<CollisionHit>();

        }

        private class NeverHit : ICollisionQuery
        {
            public CollisionHit CapsuleCast(Vector3 p1, Vector3 p2, float radius,
                Vector3 direction, float distance, int layerMask)
                => CollisionHit.None;

            public CollisionHit Raycast(UnityEngine.Vector3 origin, UnityEngine.Vector3 direction, float distance, int layerMask)
                => CollisionHit.None;

            public CollisionHit[] OverlapSphere(UnityEngine.Vector3 center, float radius, int layerMask)
                => System.Array.Empty<CollisionHit>();

        }

        [Test]
        public void 맵에_닿으면_막히고_스턴에_걸린다()
        {
            var world = FlappyWorldFixture.Create(new AlwaysHit(), out var bird);
            world.GameplayStartTick = 0;   // 이 파일은 스턴을 다룬다, 출발 게이트가 아니다
            Vector3 before = bird.Get<GameFramework.World.Transform>().Position.ToUnity();

            world.Tick(1, 0.02f);

            // 막힌다 — 거리 0인 벽이라 위치는 그대로다(FlappyWorldSolidMapTests가 이 회귀를 더 깊이 다룬다).
            Vector3 after = bird.Get<GameFramework.World.Transform>().Position.ToUnity();
            Assert.That(after.x, Is.EqualTo(before.x));
            // 그리고 스턴에 걸렸다.
            Assert.That(bird.Get<LOP.FlappyStun>().StunRemaining, Is.GreaterThan(0f));
        }

        [Test]
        public void 스턴_중에는_속도가_0이다()
        {
            var world = FlappyWorldFixture.Create(new AlwaysHit(), out var bird);
            world.GameplayStartTick = 0;   // 이 파일은 스턴을 다룬다, 출발 게이트가 아니다
            // 스턴 진입 전에 눈에 띄는 0 아닌 속도를 심어 둔다 — 새가 아예 수집조차 안 됐다면
            // (예: EntityKind 누락) 이 값이 그대로 남아 아래 "0이어야 한다" 단언이 그 경우를
            // 잡아낸다. 실제 경로에서는 tick1의 MoveSystem이 스턴 진입보다 먼저 이 값을 자기
            // 계산값으로 덮어쓰므로(진입은 MoveBlockedByMap에서 그 다음에 일어난다) 최종 결과에는
            // 영향이 없다 — tick2에서 IsStunned 가드가 무조건 0으로 만든다.
            bird.Get<GameFramework.World.Velocity>().Linear = new Vector3(5f, 5f, 5f).ToNumerics();

            world.Tick(1, 0.02f);   // 스턴 진입

            world.Tick(2, 0.02f);

            Vector3 velocity = bird.Get<GameFramework.World.Velocity>().Linear.ToUnity();
            Assert.That(velocity, Is.EqualTo(Vector3.zero));
        }

        [Test]
        public void 맵에_안_닿으면_평소대로_전진한다()
        {
            var world = FlappyWorldFixture.Create(new NeverHit(), out var bird);
            world.GameplayStartTick = 0;   // 이 파일은 스턴을 다룬다, 출발 게이트가 아니다

            world.Tick(1, 0.02f);

            Assert.That(bird.Get<LOP.FlappyStun>().StunRemaining, Is.EqualTo(0f));
            Assert.That(bird.Get<GameFramework.World.Velocity>().Linear.X, Is.GreaterThan(0f));
        }

        //  늘 정해진 면에 막히는 맵. 면의 방향만 바꿔 벽·바닥을 흉내 낸다.
        private class AlwaysHitFacing : ICollisionQuery
        {
            public Vector3 Normal;
            public bool Open;

            public CollisionHit CapsuleCast(Vector3 p1, Vector3 p2, float radius,
                Vector3 direction, float distance, int layerMask)
                => Open ? CollisionHit.None : new CollisionHit(true, 0f, Normal, p1, null);

            public CollisionHit Raycast(Vector3 origin, Vector3 direction, float distance, int layerMask) => CollisionHit.None;
            public CollisionHit[] OverlapSphere(Vector3 center, float radius, int layerMask) => System.Array.Empty<CollisionHit>();
        }

        //  처음 기절이 풀린 뒤 seconds 동안 다시 기절했나.
        private static bool StunnedAgain(AlwaysHitFacing map, float seconds, out GameFramework.World.Entity bird, out FlappyWorld world, out long tick)
        {
            world = FlappyWorldFixture.Create(map, out bird);
            world.GameplayStartTick = 0;
            var stun = bird.Get<LOP.FlappyStun>();
            tick = 0;
            do { world.Tick(++tick, 0.02f); } while (stun.StunRemaining > 0f);
            Assert.That(stun.InvulnRemaining, Is.GreaterThan(0f));
            for (long end = tick + (long)(seconds / 0.02f); tick < end;)
            {
                world.Tick(++tick, 0.02f);
                if (stun.StunRemaining > 0f) { return true; }
            }
            return false;
        }

        [Test]
        public void 앞이_벽에_막혀_있는_동안은_다시_기절하지_않는다()
        {
            Assert.That(StunnedAgain(new AlwaysHitFacing { Normal = Vector3.left }, 5f, out _, out _, out _), Is.False);
        }

        [Test]
        public void 바닥을_미끄러지면_무적이_끝나고_다시_기절한다()
        {
            Assert.That(StunnedAgain(new AlwaysHitFacing { Normal = Vector3.up }, 5f, out _, out _, out _), Is.True);
        }

        //  가파른 천장을 타고 내려가는 것은 막힌 게 아니다 — 세면 그 면을 타는 내내 장애물까지 뚫고 지나간다.
        [TestCase(61f)]
        [TestCase(45f)]
        public void 가파른_경사를_타면_무적이_끝나고_다시_기절한다(float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            var slope = new Vector3(-Mathf.Sin(a), -Mathf.Cos(a), 0f);
            Assert.That(StunnedAgain(new AlwaysHitFacing { Normal = slope }, 5f, out _, out _, out _), Is.True);
        }

        [Test]
        public void 벽에서_벗어나면_잠깐_뒤_무적이_끝난다()
        {
            var map = new AlwaysHitFacing { Normal = Vector3.left };
            StunnedAgain(map, 5f, out var bird, out var world, out long tick);
            var stun = bird.Get<LOP.FlappyStun>();
            Assert.That(stun.InvulnRemaining, Is.GreaterThan(0f));

            map.Open = true;
            for (int i = 0; i < 16; i++) { world.Tick(++tick, 0.02f); }   // 0.32초
            Assert.That(stun.InvulnRemaining, Is.EqualTo(0f));

            map.Open = false;
            world.Tick(++tick, 0.02f);
            Assert.That(stun.StunRemaining, Is.GreaterThan(0f), "새로 박은 벽은 다시 기절이다");
        }
    }
}
