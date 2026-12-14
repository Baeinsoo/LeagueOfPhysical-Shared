using GameFramework.Physics;
using NUnit.Framework;

namespace LOP.Tests
{
    /// <summary>월드가 틱마다 "새가 그 틱에 날갯짓·대시를 받을 수 있었나"를 남기나(spec 2026-12-14 §4.4). 서버가 늦은 날갯짓을 살릴지 이걸로 정한다.</summary>
    public class FlappyWorldOneShotReadinessTests
    {
        private class EmptySkyQuery : ICollisionQuery
        {
            public CollisionHit CapsuleCast(UnityEngine.Vector3 p1, UnityEngine.Vector3 p2, float radius,
                UnityEngine.Vector3 direction, float distance, int layerMask)
                => CollisionHit.None;

            public CollisionHit Raycast(UnityEngine.Vector3 origin, UnityEngine.Vector3 direction, float distance, int layerMask)
                => CollisionHit.None;

            public CollisionHit[] OverlapSphere(UnityEngine.Vector3 center, float radius, int layerMask)
                => System.Array.Empty<CollisionHit>();
        }

        private const float Dt = 0.02f;

        private static FlappyWorld Create(out GameFramework.World.Entity bird, out OneShotReadiness readiness)
        {
            var world = FlappyWorldFixture.Create(new EmptySkyQuery(), out bird);
            readiness = new OneShotReadiness();
            bird.Add(readiness);
            return world;
        }

        [Test]
        public void 출발_전_틱은_못_받음으로_적는다()
        {
            var world = Create(out _, out var readiness);
            world.GameplayStartTick = 100;
            //  같은 고리 칸의 낡은 값이 남아 있어도 덮어써야 한다.
            readiness.Record(50, true, true);

            world.Tick(50, Dt);

            Assert.IsFalse(readiness.FlapReady(50));
            Assert.IsFalse(readiness.DashReady(50));
        }

        [Test]
        public void 출발_뒤_평소엔_받음()
        {
            var world = Create(out var bird, out var readiness);
            world.GameplayStartTick = 100;
            bird.Get<FlappyDash>().Charge = 1.5f;

            world.Tick(101, Dt);

            Assert.IsTrue(readiness.FlapReady(101));
            Assert.IsTrue(readiness.DashReady(101));
        }

        [Test]
        public void 기절_중엔_못_받음()
        {
            var world = Create(out var bird, out var readiness);
            world.GameplayStartTick = 0;
            bird.Get<FlappyStun>().StunRemaining = 1f;
            readiness.Record(10, true, true);

            world.Tick(10, Dt);

            Assert.IsFalse(readiness.FlapReady(10));
            Assert.IsFalse(readiness.DashReady(10));
        }

        [Test]
        public void 대시_중엔_날갯짓_대시_모두_못_받음()
        {
            var world = Create(out var bird, out var readiness);
            world.GameplayStartTick = 0;
            bird.Get<FlappyDash>().DashRemaining = 0.5f;

            world.Tick(10, Dt);

            Assert.IsFalse(readiness.FlapReady(10));
            Assert.IsFalse(readiness.DashReady(10));
        }

        [Test]
        public void 완주_뒤엔_날갯짓은_못_받고_대시는_받음()
        {
            var world = Create(out var bird, out var readiness);
            world.GameplayStartTick = 0;
            bird.Get<FlappyDash>().Charge = 1.5f;
            var finish = bird.Get<FinishState>() ?? AddFinish(bird);
            finish.FinishedTick = 5;

            world.Tick(10, Dt);

            Assert.IsFalse(readiness.FlapReady(10));
            Assert.IsTrue(readiness.DashReady(10));
        }

        [Test]
        public void 게이지가_한_칸_안_되면_대시는_못_받음()
        {
            var world = Create(out var bird, out var readiness);
            world.GameplayStartTick = 0;
            bird.Get<FlappyDash>().Charge = 0.95f;

            world.Tick(10, Dt);

            Assert.IsFalse(readiness.DashReady(10), "원래 틱에 게이지가 모자라 실패했을 대시를 나중에 살리면 안 된다");
            Assert.IsTrue(readiness.FlapReady(10));
        }

        private static FinishState AddFinish(GameFramework.World.Entity bird)
        {
            var finish = new FinishState();
            bird.Add(finish);
            return finish;
        }
    }
}
