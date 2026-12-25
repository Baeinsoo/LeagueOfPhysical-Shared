using System.Collections.Generic;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>길을 따라 달리는 것(열차·광차)의 자리, 치는 규칙, 꼬리 바람.</summary>
    public class FlappyPathMoverFieldTests
    {
        private const float Dt = 0.02f;
        private readonly List<GameObject> made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in made) { if (go != null) { Object.DestroyImmediate(go); } }
            made.Clear();
        }

        private FlappyRailPath Rail(float startX, float step, params float[] heights)
        {
            var go = new GameObject("rail");
            made.Add(go);
            var rail = go.AddComponent<FlappyRailPath>();
            rail.StartX = startX; rail.Step = step; rail.Heights = heights;
            return rail;
        }

        private FlappyPathMover Car(FlappyRailPath rail, float x, float speed = 9f, bool wind = false, float axle = 0f)
        {
            var go = new GameObject("car");
            made.Add(go);
            var m = go.AddComponent<FlappyPathMover>();
            m.Path = rail; m.StartX = -100f; m.LoopLength = 200f; m.Offset = x + 100f; m.Speed = speed; m.Axle = axle;
            m.TailWind = wind; m.RearOffset = 1.5f; m.WindFromX = -90f; m.WindToX = 90f;
            var box = new GameObject("Box").AddComponent<BoxCollider>();
            box.transform.SetParent(go.transform, false);
            box.transform.localPosition = new Vector3(0f, 1.15f, 0f);
            box.size = new Vector3(3f, 2.3f, 2f);
            return m;
        }

        private static FlappyPathMoverField Field(params FlappyPathMover[] movers)
        {
            var field = new FlappyPathMoverField();
            foreach (var m in movers) { field.Add(m); }
            return field;
        }

        private static FlappyWorld World(FlappyPathMoverField field, out Entity bird)
        {
            var registry = new EntityRegistry();
            bird = FlappyWorldFixture.Bird("bird-1");
            registry.Add(bird);
            //  실제 게임의 전진(4.5)으로 — 픽스처 기본 11은 바람(6.3)보다 빨라 바람 효과가 안 보인다.
            var config = new FlappyConfig(forwardSpeed: 4.5f, flapImpulse: 10.125f, gravity: 33.75f, maxFallSpeed: 11.25f,
                bodyRadius: 0.45f, bodyHeight: 0.9f, restitution: 0.35f, stunTime: 1.2f, invulnTime: 0.6f,
                dashMult: 2.2f, dashDuration: 0.48f, dashChargeBase: 0.13f, dashChargeDive: 1.2f);
            var world = new FlappyWorld(registry, new WorldEventBuffer(),
                new FlappyMoveSystem(config), new FlappyStunSystem(config), new FlappyDashSystem(config),
                new FinishSystem(new FinishLineBounds(FinishAxis.X), FinishAxis.X, increasing: true),
                new FlappyWindmillField(), new FlappyBoostPadField(),
                new FlappyWorldFixture.NeverHit(), new FlappyWorldFixture.NoopMotionBridge(),
                layerMask: ~0, pathField: field);
            world.GameplayStartTick = 0;
            return world;
        }

        [Test]
        public void 길의_높이는_잰_점_사이를_곧게_잇는다()
        {
            var rail = Rail(10f, 2f, 0f, 4f, 2f);
            Assert.AreEqual(0f, rail.HeightAt(5f));
            Assert.AreEqual(2f, rail.HeightAt(11f), 1e-5f);
            Assert.AreEqual(3f, rail.HeightAt(13f), 1e-5f);
            Assert.AreEqual(2f, rail.HeightAt(99f));
        }

        [Test]
        public void 끝에_닿으면_반대쪽에서_다시_나온다()
        {
            Assert.AreEqual(9f, FlappyPathCurve.XAt(0f, 100f, 0f, 9f, 50, Dt), 1e-4f);
            Assert.AreEqual(8f, FlappyPathCurve.XAt(0f, 100f, 99f, 9f, 50, Dt), 1e-4f);
            Assert.AreEqual(92f, FlappyPathCurve.XAt(0f, 100f, 1f, -9f, 50, Dt), 1e-4f, "왼쪽으로 달릴 때");
            Assert.AreEqual(FlappyPathCurve.XAt(0f, 90f, 3f, 9f, 77, Dt),
                            FlappyPathCurve.XAt(0f, 90f, 3f, 9f, 77 + 500L * 100000L, Dt), 1e-3f, "아주 큰 틱");
        }

        [Test]
        public void 칸은_앞뒤_바퀴가_길에_닿게_기운다()
        {
            var car = Car(Rail(-100f, 200f, 0f, 200f), 0f, axle: 1f);   // 45도 오르막
            FlappyPathMoverField.PoseAt(car, 0f, out Vector3 p, out Quaternion q);
            Assert.AreEqual(100f, p.y, 1e-3f);
            Assert.AreEqual(45f, q.eulerAngles.z, 1e-2f);
        }

        [Test]
        public void 달려온_칸이_새를_치면_기절하고_지나가면_아니다()
        {
            var world = World(Field(Car(Rail(-100f, 200f, 0f, 0f), 0f)), out var bird);
            world.Tick(1, Dt);
            Assert.Greater(bird.Get<FlappyStun>().StunRemaining, 0f);

            TearDown();   // 앞의 칸이 그 자리에 남아 있으면 둘째 판도 맞는다
            world = World(Field(Car(Rail(-100f, 200f, 0f, 0f), 30f)), out bird);
            world.Tick(1, Dt);
            Assert.AreEqual(0f, bird.Get<FlappyStun>().StunRemaining);
        }

        [Test]
        public void 칸_뒤에서는_빨라지고_벗어나면_보통_빠르기다()
        {
            float SpeedAt(float carX, float birdY)
            {
                var world = World(Field(Car(Rail(-100f, 200f, 0f, 0f), carX, wind: true)), out var bird);
                bird.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(0f, birdY, 0f);
                world.Tick(1, Dt);
                Assert.AreEqual(0f, bird.Get<FlappyStun>().StunRemaining, "부딪히면 재는 뜻이 없다");
                return bird.Get<Velocity>().Linear.X;
            }
            Assert.AreEqual(FlappyTailWind.Speed, SpeedAt(5.5f, 1f), 1e-3f, "바로 뒤 한가운데");
            Assert.AreEqual(4.5f, SpeedAt(5.5f, 6f), 1e-3f, "바람 위");
            Assert.AreEqual(4.5f, SpeedAt(20f, 1f), 1e-3f, "너무 뒤");
            Assert.AreEqual(4.5f, SpeedAt(-6f, 1f), 1e-3f, "칸보다 앞");
        }

        [Test]
        public void 바람_범위_밖의_칸은_바람을_안_낸다()
        {
            var car = Car(Rail(-100f, 200f, 0f, 0f), 5f, wind: true);
            Assert.IsTrue(Field(car).TryTailWind(0f, 1f, 0, Dt, out _, out _), "범위 안");
            car.WindFromX = 10f;
            Assert.IsFalse(Field(car).TryTailWind(0f, 1f, 0, Dt, out _, out _), "범위 밖");
        }

        [Test]
        public void 세기는_가장자리로_갈수록_끊김_없이_줄어든다()
        {
            float previous = FlappyTailWind.Strength(3f, 1f);
            Assert.AreEqual(1f, previous);
            for (float y = 1f; y < 5f; y += 0.01f)
            {
                float s = FlappyTailWind.Strength(3f, y);
                Assert.LessOrEqual(s, previous + 1e-6f);
                Assert.Less(previous - s, 0.05f, $"높이 {y}에서 뚝 끊긴다");
                previous = s;
            }
            Assert.AreEqual(0f, previous);
            Assert.AreEqual(0f, FlappyTailWind.Strength(FlappyTailWind.Length, 1f));
        }

        [Test]
        public void 대시로_칸을_들이받지_않고_대시가_느려지지도_않는다()
        {
            var system = new FlappyMoveSystem(new FlappyConfig(4.5f, 10.125f, 33.75f, 11.25f, 0.45f, 0.9f, 0.35f, 1.2f, 0.6f, 2.2f, 0.48f, 0.13f, 1.2f));
            var bird = FlappyWorldFixture.Bird("b");
            bird.Get<FlappyDash>().DashRemaining = 0.48f;
            system.Tick(bird, Dt, dashing: true, finished: false, tailWind: 1f, tailWindCap: 100f);
            Assert.AreEqual(9.9f, bird.Get<Velocity>().Linear.X, 1e-3f);
            system.Tick(bird, Dt, dashing: true, finished: false, tailWind: 1f, tailWindCap: 9f);
            Assert.AreEqual(9f, bird.Get<Velocity>().Linear.X, 1e-3f);
            system.Tick(bird, Dt, dashing: false, finished: false, tailWind: 1f, tailWindCap: 0f);
            Assert.AreEqual(4.5f, bird.Get<Velocity>().Linear.X, 1e-3f, "바람이 새를 늦추지는 않는다");
        }

        [Test]
        public void 칸에_가까울수록_칸_빠르기로_붙잡힌다()
        {
            var car = Car(Rail(-100f, 200f, 0f, 0f), 5f, wind: true);
            float rear = 5f - car.RearOffset;
            float CapAt(float behind)
            {
                Assert.IsTrue(Field(car).TryTailWind(rear - behind, 1f, 0, Dt, out _, out float cap));
                return cap;
            }
            Assert.AreEqual(car.Speed, CapAt(0.7f), 1e-3f, "붙잡는 거리에서는 칸과 같은 빠르기");
            Assert.AreEqual(car.Speed + 1f, CapAt(0.9f), 1e-3f, "떨어진 만큼만 빨라진다");
            Assert.Less(CapAt(0.4f), car.Speed, "더 붙으면 늦춘다");
        }

        [Test]
        public void 되감아_다시_계산해도_같은_자리에_선다()
        {
            var world = World(Field(Car(Rail(-100f, 200f, 0f, 0f), 6f, wind: true)), out var bird);
            bird.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(0f, 2f, 0f);
            for (long t = 1; t <= 10; t++) { world.Tick(t, Dt); world.SaveState(t); }
            for (long t = 11; t <= 25; t++) { world.Tick(t, Dt); }
            var live = bird.Get<GameFramework.World.Transform>().Position;
            Assert.Greater(live.X, 4.5f * 25 * Dt + 0.1f, "바람을 실제로 탔다");
            world.LoadState(10);
            for (long t = 11; t <= 25; t++) { world.Tick(t, Dt); }
            var replay = bird.Get<GameFramework.World.Transform>().Position;
            Assert.AreEqual(live.X, replay.X);
            Assert.AreEqual(live.Y, replay.Y);
        }
    }
}
