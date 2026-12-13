using System.Collections.Generic;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>
    /// 머리 원이 새의 기울기를 따라 돈다(spec 2026-12-10 §1.1). 기울기는 시뮬 상태 — 세로 속도 쪽으로 틱마다 따라가고,
    /// 머리 자리는 몸통 중심을 축으로 그만큼 돈다. 그림과 판정이 같은 값을 쓴다.
    /// </summary>
    public class FlappyHeadTiltTests
    {
        private const float X0 = -1100f;
        private const float Dt = 0.02f;
        private const int MapMask = 1 << 0;

        private readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned)
            {
                if (go != null) { Object.DestroyImmediate(go); }
            }
            spawned.Clear();
        }

        // ── 순수 식 ─────────────────────────────────────────────

        [TestCase(23f, ExpectedResult = 25f)]     // 날갯짓 속도 = 부리 최대로 위
        [TestCase(46f, ExpectedResult = 25f)]     // 넘으면 자른다
        [TestCase(-30f, ExpectedResult = -25f)]   // 최대 낙하 = 최대로 아래
        [TestCase(-15f, ExpectedResult = -12.5f)] // 사이는 비례
        [TestCase(0f, ExpectedResult = 0f)]
        public float 목표_각도는_세로_속도에_비례한다(float vy)
            => FlappyTilt.Target(vy, flapImpulse: 23f, maxFallSpeed: 30f);

        [Test]
        public void 한_틱에_다_꺾이지_않고_따라간다()
        {
            float next = FlappyTilt.Step(-25f, 25f, Dt);

            Assert.Greater(next, -25f);
            Assert.Less(next, 0f, "날갯짓 한 틱에 50°가 거의 다 꺾였다");
            Assert.AreEqual(-25f + 50f * (1f - Mathf.Exp(-FlappyTilt.Sharpness * Dt)), next, 1e-4f);
        }

        [TestCase(25f, -0.359f, 0.603f)]   // 부리 위 — 머리는 뒤로·조금 아래로
        [TestCase(-25f, 0.232f, 0.664f)]   // 부리 아래 — 머리는 앞으로
        [TestCase(0f, -0.07f, 0.70f)]
        public void 머리_자리는_몸통_중심을_축으로_돈다(float tilt, float x, float y)
        {
            Vector3 c = FlappyWorldFixture.Head.Tilted(tilt).CenterFrom(Vector3.zero);

            Assert.AreEqual(x, c.x, 2e-3f);
            Assert.AreEqual(y, c.y, 2e-3f);
        }

        [Test]
        public void 엔티티의_머리는_그_기울기로_돈다()
        {
            var bird = FlappyWorldFixture.Bird("bird-1", withHead: true);
            bird.Get<FlappyHeadShape>().TiltDegrees = -25f;

            Assert.AreEqual(0.232f, FlappyBodyShape.HeadOf(bird).CenterFrom(Vector3.zero).x, 2e-3f);
        }

        // ── 월드 ───────────────────────────────────────────────

        private FlappyWorld World(Entity bird, FlappyPendulumField field = null, long startTick = 0)
        {
            var registry = new EntityRegistry();
            registry.Add(bird);
            var world = new FlappyWorld(registry, new WorldEventBuffer(),
                new FlappyMoveSystem(FlappyWorldFixture.Config()),
                new FlappyStunSystem(FlappyWorldFixture.Config()),
                new FlappyDashSystem(FlappyWorldFixture.Config()),
                new FinishSystem(new FinishLineBounds(FinishAxis.X), FinishAxis.X, increasing: true),
                new FlappyWindmillField(), new FlappyBoostPadField(),
                new FlappyWorldFixture.NeverHit(), new FlappyWorldFixture.NoopMotionBridge(),
                layerMask: MapMask, pendulumField: field ?? FarPendulum());
            world.GameplayStartTick = startTick;
            return world;
        }

        private static Entity HeadBird(float y = 0f)
        {
            var bird = FlappyWorldFixture.Bird("bird-1", withHead: true);
            bird.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(X0, y, 0f);
            return bird;
        }

        private static float Tilt(Entity bird) => bird.Get<FlappyHeadShape>().TiltDegrees;

        private static void Press(Entity bird, bool flap)
            => bird.Get<InputBuffer>().Current = new InputCommand { Jump = flap };

        [Test]
        public void 날갯짓하면_부리를_들고_떨어지면_숙인다()
        {
            var bird = HeadBird(y: 50f);
            var world = World(bird);

            Press(bird, flap: true);
            world.Tick(1, Dt);
            Press(bird, flap: false);
            for (long t = 2; t <= 4; t++) world.Tick(t, Dt);
            Assert.Greater(Tilt(bird), 5f, "날갯짓 뒤에 부리를 안 들었다");

            for (long t = 5; t <= 60; t++) world.Tick(t, Dt);
            Assert.Less(Tilt(bird), -5f, "떨어지는데 부리를 안 숙였다");
        }

        [Test]
        public void 출발_전에는_기울지_않는다()
        {
            var bird = HeadBird();
            bird.Get<FlappyHeadShape>().TiltDegrees = 12f;
            var world = World(bird, startTick: 100);

            world.Tick(1, Dt);

            Assert.AreEqual(0f, Tilt(bird));
        }

        [Test]
        public void 결승_뒤에는_펴진다()
        {
            var bird = HeadBird(y: 50f);
            bird.Add(new FinishState { FinishedTick = 0 });
            bird.Get<FlappyHeadShape>().TiltDegrees = -20f;
            var world = World(bird);

            for (long t = 1; t <= 120; t++) world.Tick(t, Dt);

            Assert.AreEqual(0f, Tilt(bird), 0.5f);
        }

        [Test]
        public void 되감으면_기울기도_돌아온다()
        {
            var bird = HeadBird(y: 50f);
            bird.Get<FlappyHeadShape>().TiltDegrees = 7f;
            var world = World(bird);
            world.SaveState(5);

            bird.Get<FlappyHeadShape>().TiltDegrees = -19f;
            world.LoadState(5);

            Assert.AreEqual(7f, Tilt(bird), 1e-4f);
        }

        // ── 판정 ───────────────────────────────────────────────

        private FlappyPendulumField Pendulum(float x, float y, float w, float h)
        {
            var root = new GameObject(nameof(FlappyPendulum));
            spawned.Add(root);
            root.transform.position = new Vector3(x, y, 0f);
            var p = root.AddComponent<FlappyPendulum>();
            p.Amplitude = 0f; p.Period = 2.5f;
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(root.transform, false);
            box.transform.localScale = new Vector3(w, h, 1f);
            Physics.SyncTransforms();
            var field = new FlappyPendulumField();
            field.Add(p);
            return field;
        }

        private FlappyPendulumField FarPendulum() => Pendulum(X0 - 300f, 0f, 1f, 1f);

        //  상자 x 0.30~0.50, y 1.02~1.22(발 기준). 고정 머리(중심 −0.07, 1.15)·몸통(중심 0, 0.45)과는 안 겹치고,
        //  −25°로 숙인 머리(중심 +0.23, 1.11)와만 겹친다.
        [TestCase(-25f, -30f, ExpectedResult = true)]
        [TestCase(0f, 0f, ExpectedResult = false)]
        public bool 숙인_머리_자리에만_들어온_진자에_맞는다(float tilt, float vy)
        {
            var bird = HeadBird();
            bird.Get<FlappyHeadShape>().TiltDegrees = tilt;
            bird.Get<Velocity>().Linear = new System.Numerics.Vector3(0f, vy, 0f);
            var world = World(bird, Pendulum(X0 + 0.40f, 1.12f, 0.2f, 0.2f));

            world.Tick(FlappyWorldFixture.StartTick, Dt);

            return bird.Get<FlappyStun>().StunRemaining > 0f;
        }

        [TestCase(-25f, ExpectedResult = true)]
        [TestCase(0f, ExpectedResult = false)]
        public bool 밀어내기도_돈_머리_자리로_민다(float tilt)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(box);
            box.transform.position = new Vector3(X0 + 0.40f, 1.12f, 0f);
            box.transform.localScale = new Vector3(0.2f, 0.2f, 1f);
            var entity = HeadBird();
            entity.Get<FlappyHeadShape>().TiltDegrees = tilt;
            entity.Add(new PhysicsConfig(BodyKind.Kinematic, freezeRotation: true, isTrigger: false));
            var root = new GameObject("bird");
            spawned.Add(root);
            var body = PhysicsBodyFactory.Create(root, entity);
            Physics.SyncTransforms();

            System.Numerics.Vector3 push = body.ComputePushOut(new System.Numerics.Vector3(X0, 0f, 0f),
                System.Numerics.Quaternion.Identity, MapMask);

            return push.Length() > 0.01f;
        }
    }
}
