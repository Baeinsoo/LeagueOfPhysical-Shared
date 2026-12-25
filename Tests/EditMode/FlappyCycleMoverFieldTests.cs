using System.Collections.Generic;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>박자 움직임(굴착기·승강기·발판)이 틱대로 서고, 새를 치거나 막는 규칙.</summary>
    public class FlappyCycleMoverFieldTests
    {
        private readonly List<GameObject> made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in made) { if (go != null) { Object.DestroyImmediate(go); } }
            made.Clear();
        }

        //  상자가 0초에 y 10(멀리), 1초에 y 0(새 자리), 2초에 다시 10.
        private FlappyCycleMover Mover(bool solid = false)
        {
            var root = new GameObject("mover");
            made.Add(root);
            var m = root.AddComponent<FlappyCycleMover>();
            m.Period = 2f;
            m.Keys = new[] { new Vector2(0f, 10f), new Vector2(1f, 0f), new Vector2(2f, 10f) };
            m.Solid = solid;
            m.Body = new GameObject("Body").transform;
            m.Body.SetParent(root.transform, false);
            var box = new GameObject("Box").AddComponent<BoxCollider>();
            box.transform.SetParent(m.Body, false);
            box.size = new Vector3(4f, 2f, 2f);
            return m;
        }

        private static FlappyWorld World(FlappyCycleMoverField field, out Entity bird)
        {
            var registry = new EntityRegistry();
            bird = FlappyWorldFixture.Bird("bird-1");
            registry.Add(bird);
            var world = new FlappyWorld(registry, new WorldEventBuffer(),
                new FlappyMoveSystem(FlappyWorldFixture.Config()), new FlappyStunSystem(FlappyWorldFixture.Config()),
                new FlappyDashSystem(FlappyWorldFixture.Config()),
                new FinishSystem(new FinishLineBounds(FinishAxis.X), FinishAxis.X, increasing: true),
                new FlappyWindmillField(), new FlappyBoostPadField(),
                new FlappyWorldFixture.NeverHit(), new FlappyWorldFixture.NoopMotionBridge(),
                layerMask: ~0, cycleField: field);
            world.GameplayStartTick = 0;
            return world;
        }

        [Test]
        public void 틱을_건너뛰어_물어도_그_틱의_자세가_선다()
        {
            var m = Mover();
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(m.Body, false);
            m.Wheels = new[] { wheel };
            m.WheelSpeeds = new[] { 90f };
            var field = new FlappyCycleMoverField();
            field.Add(m);

            field.PoseForTick(50, 0.02f);
            Assert.AreEqual(0f, m.Body.localPosition.y, 1e-4f);
            Assert.AreEqual(90f, wheel.localEulerAngles.z, 1e-3f);
            field.PoseForTick(100, 0.02f);
            Assert.AreEqual(10f, m.Body.localPosition.y, 1e-4f);
            field.PoseForTick(50, 0.02f);
            Assert.AreEqual(0f, m.Body.localPosition.y, 1e-4f, "되감으면 그때 자리");
            Assert.AreEqual(90f, wheel.localEulerAngles.z, 1e-3f);
        }

        [Test]
        public void 내려온_상자가_새를_치면_기절한다()
        {
            var field = new FlappyCycleMoverField();
            field.Add(Mover());
            var world = World(field, out var bird);
            world.Tick(50, 0.02f);
            Assert.Greater(bird.Get<FlappyStun>().StunRemaining, 0f);
        }

        [Test]
        public void 올라가_있으면_기절하지_않는다()
        {
            var field = new FlappyCycleMoverField();
            field.Add(Mover());
            var world = World(field, out var bird);
            world.Tick(100, 0.02f);
            Assert.AreEqual(0f, bird.Get<FlappyStun>().StunRemaining);
        }

        [Test]
        public void 치는_것은_통과_대상이고_땅은_아니다()
        {
            var hit = Mover(solid: false).GetComponentInChildren<Collider>();
            var ground = Mover(solid: true).GetComponentInChildren<Collider>();
            Assert.IsTrue(FlappyMoverOverlap.IsStrikingMover(hit));
            Assert.IsFalse(FlappyMoverOverlap.IsGate(hit));
            Assert.IsFalse(FlappyMoverOverlap.IsStrikingMover(ground));
            Assert.IsTrue(FlappyMoverOverlap.IsGate(ground));
        }
    }
}
