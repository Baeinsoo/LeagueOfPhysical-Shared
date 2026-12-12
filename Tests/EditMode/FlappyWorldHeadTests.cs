using System.Collections.Generic;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>
    /// 기수 머리 원(spec 2026-12-10): 머리가 닿아도 맞고, 기절·무적이면 머리도 치는 장애물을 통과하고 문엔 막힌다.
    /// 실제 물리 질의로 본다 — 몸통 중심 y 0.45(꼭대기 0.9), 머리 중심 (x−0.07, 1.15)(꼭대기 1.46).
    /// </summary>
    public class FlappyWorldHeadTests
    {
        //  열린 씬·다른 시험과 안 겹치는 자리.
        private const float X0 = -700f;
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

        private GameObject Box(float x, float y, float w, float h)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(box);
            box.transform.position = new Vector3(x, y, 0f);
            box.transform.localScale = new Vector3(w, h, 1f);
            Physics.SyncTransforms();
            return box;
        }

        private GameObject Marked<T>(float x, float y, float w, float h) where T : MonoBehaviour
        {
            var root = new GameObject(typeof(T).Name);
            spawned.Add(root);
            root.transform.position = new Vector3(x, y, 0f);
            root.AddComponent<T>();
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(root.transform, false);
            box.transform.localScale = new Vector3(w, h, 1f);
            Physics.SyncTransforms();
            return root;
        }

        private FlappyPendulumField Pendulum(float x, float y, float w, float h)
        {
            var root = Marked<FlappyPendulum>(x, y, w, h);
            var p = root.GetComponent<FlappyPendulum>();
            p.Amplitude = 0f; p.Period = 2.5f;
            var field = new FlappyPendulumField();
            field.Add(p);
            return field;
        }

        //  장애물 맞음 검사를 켜 두려고 멀리 둔 진자 — 필드가 비면 FlappyWorld가 그 검사를 건너뛴다.
        private FlappyPendulumField FarPendulum() => Pendulum(X0 - 300f, 0f, 1f, 1f);

        private FlappyWorld World(FlappyPendulumField field, bool withHead, out Entity bird)
        {
            var registry = new EntityRegistry();
            bird = FlappyWorldFixture.Bird("bird-1", withHead: withHead);
            bird.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(X0, 0f, 0f);
            registry.Add(bird);
            var world = new FlappyWorld(registry, new WorldEventBuffer(),
                new FlappyMoveSystem(FlappyWorldFixture.Config()),
                new FlappyStunSystem(FlappyWorldFixture.Config()),
                new FlappyDashSystem(FlappyWorldFixture.Config()),
                new FinishSystem(new FinishLineBounds(FinishAxis.X), FinishAxis.X, increasing: true),
                new FlappyWindmillField(), new FlappyBoostPadField(),
                new GameFramework.Physics.UnityCollisionQuery(), new FlappyWorldFixture.NoopMotionBridge(),
                layerMask: MapMask, pendulumField: field);
            world.GameplayStartTick = 0;
            return world;
        }

        private static float X(Entity bird) => bird.Get<GameFramework.World.Transform>().Position.X;

        [TestCase(true, ExpectedResult = true)]
        [TestCase(false, ExpectedResult = false)]
        public bool 머리만_천장에_닿아도_기절한다(bool withHead)
        {
            //  천장 아래면 1.5 — 머리 꼭대기(1.46)와 0.04, 몸통 꼭대기(0.9)와 0.6.
            Box(X0, 2.0f, 6f, 1f);
            var world = World(FarPendulum(), withHead, out var bird);
            bird.Get<Velocity>().Linear = new System.Numerics.Vector3(0f, 5f, 0f);

            world.Tick(FlappyWorldFixture.StartTick, Dt);

            return bird.Get<FlappyStun>().StunRemaining > 0f;
        }

        //  앞 판자: 앞면 X0 + 0.5, y 1.0~1.6 — 몸통(꼭대기 0.9)은 안 닿고 머리(0.84~1.46)만 닿는다.
        private const float PlankX = X0 + 0.6f;
        //  4틱 동안 0.88 m 나아가고 0.22 m 떨어진다 — 머리(꼭대기 1.24 이상)가 아직 판자 높이에 있다.
        //  더 오래 돌리면 새가 판자 밑으로 떨어져 막힘·통과를 구별 못 한다.
        private const int Ticks = 4;

        [Test]
        public void 머리_높이의_진자에_막혀_기절한다()
        {
            var world = World(Pendulum(PlankX, 1.3f, 0.2f, 0.6f), withHead: true, out var bird);

            for (long t = 1; t <= Ticks; t++)
            {
                world.Tick(t, Dt);
            }

            Assert.Greater(bird.Get<FlappyStun>().StunRemaining, 0f);
            Assert.Less(X(bird), X0 + 0.5f);
        }

        [Test]
        public void 무적이면_머리도_치는_장애물을_통과한다()
        {
            var world = World(Pendulum(PlankX, 1.3f, 0.2f, 0.6f), withHead: true, out var bird);
            bird.Get<FlappyStun>().InvulnRemaining = 1f;

            for (long t = 1; t <= Ticks; t++)
            {
                world.Tick(t, Dt);
            }

            Assert.Greater(X(bird), X0 + 0.6f, "무적인 새의 머리가 진자에 막혔다");
            Assert.AreEqual(0f, bird.Get<FlappyStun>().StunRemaining);
        }

        [Test]
        public void 무적이어도_머리는_셔터에_막힌다()
        {
            Marked<FlappyShutter>(PlankX, 1.3f, 0.2f, 0.6f);
            var world = World(FarPendulum(), withHead: true, out var bird);
            bird.Get<FlappyStun>().InvulnRemaining = 1f;

            for (long t = 1; t <= Ticks; t++)
            {
                world.Tick(t, Dt);
            }

            //  머리 앞면(x + 0.24)이 셔터 앞면(X0 + 0.5)에서 멈춘다.
            Assert.Less(X(bird), X0 + 0.3f, "무적인 새의 머리가 셔터를 뚫었다");
        }

        [Test]
        public void 무적이어도_진자_바로_뒤에_붙은_셔터는_머리를_막는다()
        {
            //  진자 앞면 X0+0.5, 셔터 앞면은 그보다 0.5 mm 뒤 — 진자를 건너뛰려고 1 mm 들어간 머리가 이미 셔터 안이다.
            //  다시 쏘는 쓸기는 출발 자리의 겹침을 못 보므로, 건너뛰기 전에 머리 자리도 셔터와 겹치나 봐야 한다.
            var field = Pendulum(PlankX, 1.3f, 0.2f, 0.6f);
            Marked<FlappyShutter>(PlankX + 0.0005f, 1.3f, 0.2f, 0.6f);
            var world = World(field, withHead: true, out var bird);
            bird.Get<FlappyStun>().InvulnRemaining = 1f;

            for (long t = 1; t <= Ticks; t++)
            {
                world.Tick(t, Dt);
            }

            Assert.Less(X(bird), X0 + 0.3f, "무적인 새의 머리가 진자 뒤 셔터를 뚫었다");
        }

        [TestCase(true, ExpectedResult = true)]
        [TestCase(false, ExpectedResult = false)]
        public bool 머리_자리에만_들어온_진자는_겹침으로_맞는다(bool withHead)
        {
            //  머리 중심 (X0−0.07, 1.15) 둘레 y 1.1~1.4 — 몸통(꼭대기 0.9)과는 안 겹친다. 시작부터 겹쳐 sweep은 못 본다.
            var world = World(Pendulum(X0 - 0.07f, 1.25f, 0.3f, 0.3f), withHead, out var bird);

            world.Tick(FlappyWorldFixture.StartTick, Dt);

            return bird.Get<FlappyStun>().StunRemaining > 0f;
        }
    }
}
