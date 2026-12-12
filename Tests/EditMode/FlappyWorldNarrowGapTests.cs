using System.Collections.Generic;
using System.Text;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>
    /// 새 키(머리 꼭대기 1.46)보다 낮은 굴 — 몸통과 머리가 동시에 빠질 자리가 없다. 실제 PhysX 몸·밀어내기·쓸기로
    /// 월드 틱을 돌려, 새가 제자리에서 오르내리며 떨지 않는지 본다(리뷰 지적 4를 실제 틱으로 재현).
    /// </summary>
    public class FlappyWorldNarrowGapTests
    {
        private const float X0 = -1100f;
        private const float Dt = 0.02f;
        private const int MapMask = 1 << 0;
        private const float Ceiling = 1.3f;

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

        private void Box(float x, float y, float w, float h)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(box);
            box.transform.position = new Vector3(x, y, 0f);
            box.transform.localScale = new Vector3(w, h, 1f);
        }

        //  원조 물리(맵 도구 시험과 같은 값).
        private static FlappyConfig Original()
            => new FlappyConfig(forwardSpeed: 4.5f, flapImpulse: 10.125f, gravity: 33.75f, maxFallSpeed: 11.25f,
                                bodyRadius: 0.45f, bodyHeight: 0.9f, restitution: 0.35f,
                                stunTime: 0.8f, invulnTime: 0.6f,
                                dashMult: 2f, dashDuration: 0.2f, dashChargeBase: 0.13f, dashChargeDive: 1.2f);

        private FlappyWorld World(out Entity bird)
        {
            //  바닥 윗면 0, 천장 아랫면 1.3 — 40 m 굴.
            Box(X0 + 20f, -0.5f, 44f, 1f);
            Box(X0 + 20f, Ceiling + 0.5f, 44f, 1f);
            Physics.SyncTransforms();

            var registry = new EntityRegistry();
            bird = FlappyWorldFixture.Bird("bird-1", withHead: true);
            bird.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(X0, 0f, 0f);
            bird.Add(new PhysicsConfig(BodyKind.Kinematic, freezeRotation: true, isTrigger: false));
            var root = new GameObject("bird");
            spawned.Add(root);
            root.layer = LayerMask.NameToLayer("Character") >= 0 ? LayerMask.NameToLayer("Character") : 0;
            bird.Add<PhysicsBody>(PhysicsBodyFactory.Create(root, bird));
            registry.Add(bird);
            Physics.SyncTransforms();

            var config = Original();
            var world = new FlappyWorld(registry, new WorldEventBuffer(),
                new FlappyMoveSystem(config), new FlappyStunSystem(config), new FlappyDashSystem(config),
                new FinishSystem(new FinishLineBounds(FinishAxis.X), FinishAxis.X, increasing: true),
                new FlappyWindmillField(), new FlappyBoostPadField(),
                new GameFramework.Physics.UnityCollisionQuery(),
                new MotionBridge(MapMask, 0, 1f),
                layerMask: MapMask);
            world.GameplayStartTick = 0;
            return world;
        }

        //  flapEvery 0 = 날갯짓 없음. 틱마다 발밑 y를 적고, 세로 이동 방향이 몇 번 뒤집혔나 센다.
        private int Run(int flapEvery, int ticks, StringBuilder trace)
        {
            var world = World(out var bird);
            var tf = bird.Get<GameFramework.World.Transform>();
            float prevY = tf.Position.Y;
            int prevSign = 0, flips = 0;
            for (long t = 1; t <= ticks; t++)
            {
                bird.Get<InputBuffer>().Current = new InputCommand { Jump = flapEvery > 0 && t % flapEvery == 0 };
                world.Tick(t, Dt);
                float y = tf.Position.Y;
                float dy = y - prevY;
                int sign = Mathf.Abs(dy) < 1e-4f ? 0 : (dy > 0 ? 1 : -1);
                if (sign != 0 && prevSign != 0 && sign != prevSign) { flips++; }
                if (sign != 0) { prevSign = sign; }
                trace.AppendLine($"t{t,3} x={tf.Position.X - X0,6:F2} y={y,7:F3} dy={dy,7:F3} vy={bird.Get<Velocity>().Linear.Y,7:F2} " +
                                 $"stun={bird.Get<FlappyStun>().StunRemaining:F2} head꼭대기={y + 1.46f:F3}");
                prevY = y;
            }
            return flips;
        }

        [TestCase(0)]
        [TestCase(12)]
        public void 키보다_낮은_굴에서_새가_틱마다_오르내리지_않는다(int flapEvery)
        {
            var trace = new StringBuilder();
            int flips = Run(flapEvery, 150, trace);

            Assert.Less(flips, 20, $"세로 이동이 {flips}번 뒤집혔다 — 떨림\n{trace}");
        }
    }
}
