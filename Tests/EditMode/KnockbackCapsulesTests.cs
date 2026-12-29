using System.Collections.Generic;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class KnockbackCapsulesTests
    {
        const float Dt = 0.02f;
        static readonly List<Vector2> NoPillars = new List<Vector2>();

        static readonly KnockbackConfig Config = new KnockbackConfig(120f, 6.2f, 14f, 17f, 1.5f, 0f, 5f, 11f,
            30f, 18f, 0.3f, 0.55f, 3, 0.95f, 0.26f, 1.2f, 1, 6f, 0.5f, 0.5f, 0.3f, 0.1f, 0.2f, 0.8f, 5f,
            new List<MountedArcheryZoneStageConfig>());

        static Entity NewBody(string id, float x, float z)
        {
            var body = new Entity(id);
            body.Add(new GameFramework.World.Transform { Position = new System.Numerics.Vector3(x, 0f, z) });
            body.Add(new GameFramework.World.Velocity());
            body.Add(new CapsuleShape(BodySizes.CharacterRadius, BodySizes.CharacterHeight));
            body.Add(new GroundState { IsGrounded = true });
            body.Add(new InputBuffer());
            body.Add(new Simulated());
            body.Add(new KnockbackGun(Config.AmmoMax));
            body.Add(new KnockbackBody());
            body.Add(new EntityKind(EntityType.Character));
            return body;
        }

        static KnockbackWorld MakeWorld(params Entity[] bodies)
        {
            var registry = new EntityRegistry();
            foreach (var b in bodies) { registry.Add(b); }

            var floor = Config.CreateFloor();
            return new KnockbackWorld(registry, new WorldEventBuffer(),
                Config.CreateMoveSystem(floor, new FlappyWorldFixture.NeverHit(), ~0),
                new FlappyWorldFixture.NoopMotionBridge(), floor,
                new KnockbackFireSystem(Config),
                new BodyCollisionSystem(BodySizes.CharacterRadius, BodySizes.CharacterHeight, Config.BodyRestitution, new Vector3(1, 0, 1)),
                Config)
            { GameplayStartTick = 0 };
        }

        static float X(Entity e) => e.Get<GameFramework.World.Transform>().Position.X;
        static float Z(Entity e) => e.Get<GameFramework.World.Transform>().Position.Z;

        // 캡슐(0,2)에 +z로 걸어 들어간 몸이 설 수 있는 가장 먼 자리.
        static readonly float BlockedZ = 2f - Config.CapsuleRadius - BodySizes.CharacterRadius;

        [Test]
        public void 안_깬_캡슐은_정한_틱에_사라진다()
        {
            var capsules = new KnockbackCapsules(0.55f);
            capsules.Add(1, new Vector2(0f, 2f), 100, 850);
            Assert.IsTrue(capsules.IsAlive(1, 849));
            Assert.IsFalse(capsules.IsAlive(1, 850));
            capsules.SetBroken(1, 200);
            Assert.IsFalse(capsules.IsAlive(1, 200), "먼저 깨지면 그때 사라진다");
            Assert.AreEqual(850, capsules.All[0].ExpireTick);
        }

        [Test]
        public void Capsules_AliveBetweenSpawnAndBroken()
        {
            var capsules = new KnockbackCapsules(0.55f);
            capsules.Add(1, new Vector2(0f, 2f), 100);
            Assert.IsTrue(capsules.IsAlive(1, 150), "깨지기 전엔 끝없이 살아 있다");
            capsules.SetBroken(1, 200);

            Assert.IsFalse(capsules.IsAlive(1, 99));
            Assert.IsTrue(capsules.IsAlive(1, 100));
            Assert.IsTrue(capsules.IsAlive(1, 199));
            Assert.IsFalse(capsules.IsAlive(1, 200));
            Assert.IsFalse(capsules.IsAlive(2, 150), "없는 번호는 살아 있지 않다");

            var alive = new List<(int id, Vector2 pos)>();
            capsules.CollectAlive(150, alive);
            Assert.AreEqual(1, alive.Count);
            capsules.CollectAlive(200, alive);
            Assert.AreEqual(0, alive.Count, "모을 때 목록을 먼저 비운다");
        }

        [Test]
        public void Capsules_Replace_KeepsIdOrderAndNegativeBrokenIsUnbroken()
        {
            var capsules = new KnockbackCapsules(0.55f);
            capsules.Add(9, Vector2.zero, 0);
            capsules.Replace(new[] { (3, new Vector2(1f, 0f), 10L, -1L), (2, new Vector2(2f, 0f), 10L, 50L) });

            var alive = new List<(int id, Vector2 pos)>();
            capsules.CollectAlive(20, alive);
            Assert.AreEqual(2, alive.Count, "옛 목록은 지워진다");
            Assert.AreEqual(2, alive[0].id, "번호 순으로 모은다 — 클·서가 같은 순서로 본다");
            Assert.AreEqual(3, alive[1].id);
            Assert.IsTrue(capsules.IsAlive(3, 100000), "-1은 안 깨짐");
        }

        [Test]
        public void Capsules_BlockWalkingBody()
        {
            var body = NewBody("a", 0f, 0f);
            var world = MakeWorld(body);
            world.Capsules.Add(1, new Vector2(0f, 2f), 0);
            for (long t = 1; t <= 50; t++)
            {
                body.Get<InputBuffer>().Current = new InputCommand { Vertical = 1f };
                world.Tick(t, Dt);
            }
            Assert.LessOrEqual(Z(body), BlockedZ + 1e-3f);
            Assert.Greater(Z(body), BlockedZ - 0.05f, "캡슐에 붙어 서 있어야 한다");
            Assert.LessOrEqual(body.Get<GameFramework.World.Velocity>().Linear.Z, 1e-4f, "캡슐 쪽 속도는 없어진다");

            //  양성 대조 — 캡슐이 없으면 그 자리를 지나간다.
            var free = NewBody("b", 0f, 0f);
            var freeWorld = MakeWorld(free);
            for (long t = 1; t <= 50; t++)
            {
                free.Get<InputBuffer>().Current = new InputCommand { Vertical = 1f };
                freeWorld.Tick(t, Dt);
            }
            Assert.Greater(Z(free), 2f);
        }

        [Test]
        public void Capsules_LandingOnBody_PushesOutGradually()
        {
            var body = NewBody("a", 0.2f, 0f);
            var world = MakeWorld(body);
            world.Capsules.Add(1, Vector2.zero, 10);
            for (long t = 1; t < 10; t++) world.Tick(t, Dt);
            Assert.AreEqual(0.2f, X(body), 1e-4f, "닿기 전엔 밀지 않는다");

            float before = X(body);
            for (long t = 10; t < 10 + KnockbackCapsules.LandingTicks; t++)
            {
                world.Tick(t, Dt);
                float moved = X(body) - before;
                Assert.LessOrEqual(moved, 8f * Dt + 1e-4f, $"tick {t}: 순간 이동하지 않는다");
                before = X(body);
            }
            Assert.GreaterOrEqual(X(body), 2f - BlockedZ - 1e-3f, "착지 시간이 끝나기 전에 다 빠져나온다");
        }

        [Test]
        public void Capsules_LandingPush_SameAfterRewind()
        {
            var body = NewBody("a", 0.2f, 0f);
            var world = MakeWorld(body);
            world.Capsules.Add(1, Vector2.zero, 10);
            for (long t = 1; t <= 12; t++) { world.Tick(t, Dt); world.SaveState(t); }
            for (long t = 13; t <= 20; t++) world.Tick(t, Dt);
            float live = X(body);
            world.LoadState(12);
            Assert.Less(X(body), live - 0.05f, "되감겨야 한다");
            for (long t = 13; t <= 20; t++) world.Tick(t, Dt);
            Assert.AreEqual(live, X(body), 1e-5f);
        }

        [Test]
        public void Capsules_NotYetSpawned_DoesNotBlock()
        {
            var body = NewBody("a", 0f, 0f);
            var world = MakeWorld(body);
            world.Capsules.Add(1, new Vector2(0f, 2f), 1000);
            for (long t = 1; t <= 50; t++)
            {
                body.Get<InputBuffer>().Current = new InputCommand { Vertical = 1f };
                world.Tick(t, Dt);
            }
            Assert.Greater(Z(body), 2f);
        }

        [Test]
        public void Capsules_ShotBlockedByCapsuleComesBack_WhenServerSaysItBrokeEarlier()
        {
            //  클라는 캡슐이 깨진 걸 왕복 시간만큼 늦게 안다. 그 사이 캡슐에 막혀 뺀 탄은,
            //  서버가 "그 전에 깨졌다"를 알리면 다시 날아가야 한다(서버에선 계속 날아갔다).
            var body = NewBody("a", 0f, -10f);
            var world = MakeWorld(body);
            world.Capsules.Add(1, new Vector2(2.3f, 0f), 0);
            Assert.IsTrue(world.IngestRemoteShot(new KnockbackShot("s", 0, Vector2.zero, new Vector2(1f, 0f))));
            for (long t = 1; t <= 6; t++) world.Tick(t, Dt);
            Assert.AreEqual(0, world.Shots.Shots.Count, "산 캡슐에 막혀 빠진다");

            world.Capsules.SetBroken(1, 2);
            world.Tick(7, Dt);
            Assert.AreEqual(1, world.Shots.Shots.Count, "틱 2에 이미 깨졌으니 막힌 적이 없다");

            //  음성 대조 — 캡슐이 막은 뒤에 깨졌으면 그대로 빠져 있다.
            var body2 = NewBody("b", 0f, -10f);
            var world2 = MakeWorld(body2);
            world2.Capsules.Add(1, new Vector2(2.3f, 0f), 0);
            world2.IngestRemoteShot(new KnockbackShot("s", 0, Vector2.zero, new Vector2(1f, 0f)));
            for (long t = 1; t <= 6; t++) world2.Tick(t, Dt);
            world2.Capsules.SetBroken(1, 6);
            world2.Tick(7, Dt);
            Assert.AreEqual(0, world2.Shots.Shots.Count);
        }

        //  30 m/s x 0.02 = 틱당 0.6 m. 틱 3이면 1.2 에서 1.8 구간을 지난다.
        static KnockbackShot Shot(string shooter) => new KnockbackShot(shooter, 0, Vector2.zero, new Vector2(1f, 0f));

        [Test]
        public void Capsules_BlockShot()
        {
            var shots = new[] { Shot("s") };
            var targets = new List<(string, Vector2)> { ("v", new Vector2(2.6f, 0f)) };
            var capsules = new List<(int, Vector2)> { (7, new Vector2(2.3f, 0f)) };

            //  양성 대조 — 캡슐이 없으면 몸이 맞는다.
            Assert.AreEqual(1, KnockbackHits.Find(shots, targets, NoPillars, 0f, 3, Config, Dt).Count);

            var hits = KnockbackHits.Find(shots, targets, NoPillars, 0f, capsules, 0.55f, 3, Config, Dt);
            Assert.AreEqual(0, hits.Count, "캡슐이 몸보다 먼저 닿으면 몸은 안 맞는다");

            var capsuleHits = new List<(KnockbackShot shot, int capsuleId, Vector2 point)>();
            KnockbackHits.FindCapsuleHits(shots, targets, NoPillars, 0f, capsules, 0.55f, 3, Config, Dt, capsuleHits);
            Assert.AreEqual(1, capsuleHits.Count);
            Assert.AreEqual(7, capsuleHits[0].capsuleId);
            Assert.AreEqual(2.3f - 0.55f - Config.ShotRadius, capsuleHits[0].point.x, 1e-3f, "닿은 자리는 캡슐 원(캡슐+탄 반지름)의 앞");
        }

        [Test]
        public void Capsules_BodyInFront_TakesTheShot()
        {
            var shots = new[] { Shot("s") };
            var targets = new List<(string, Vector2)> { ("v", new Vector2(2.3f, 0f)) };
            var capsules = new List<(int, Vector2)> { (7, new Vector2(2.6f, 0f)) };

            Assert.AreEqual(1, KnockbackHits.Find(shots, targets, NoPillars, 0f, capsules, 0.55f, 3, Config, Dt).Count);
            var capsuleHits = new List<(KnockbackShot shot, int capsuleId, Vector2 point)>();
            KnockbackHits.FindCapsuleHits(shots, targets, NoPillars, 0f, capsules, 0.55f, 3, Config, Dt, capsuleHits);
            Assert.AreEqual(0, capsuleHits.Count, "몸이 먼저면 캡슐은 안 맞는다");

            //  쏜 사람 자신은 막지 않는다 — 자기 몸 뒤에서 나가도 캡슐을 맞힌다.
            var self = new List<(string, Vector2)> { ("s", new Vector2(2.3f, 0f)) };
            KnockbackHits.FindCapsuleHits(shots, self, NoPillars, 0f, capsules, 0.55f, 3, Config, Dt, capsuleHits);
            Assert.AreEqual(1, capsuleHits.Count);
        }

        [Test]
        public void Capsules_PillarInFront_BlocksCapsuleHit()
        {
            var shots = new[] { Shot("s") };
            var none = new List<(string, Vector2)>();
            var capsules = new List<(int, Vector2)> { (7, new Vector2(2.6f, 0f)) };
            var pillars = new List<Vector2> { new Vector2(2.3f, 0f) };
            var capsuleHits = new List<(KnockbackShot shot, int capsuleId, Vector2 point)>();
            KnockbackHits.FindCapsuleHits(shots, none, pillars, 0.5f, capsules, 0.55f, 3, Config, Dt, capsuleHits);
            Assert.AreEqual(0, capsuleHits.Count);
            KnockbackHits.FindCapsuleHits(shots, none, NoPillars, 0f, capsules, 0.55f, 3, Config, Dt, capsuleHits);
            Assert.AreEqual(1, capsuleHits.Count, "양성 대조 — 기둥이 없으면 맞힌다");
        }

        [Test]
        public void Capsules_WorldRemovesBlockedShot()
        {
            var body = NewBody("a", 0f, 0f);
            var world = MakeWorld(body);
            world.Capsules.Add(1, new Vector2(3f, 0f), 0);
            body.Get<InputBuffer>().Current = new InputCommand { Fire = true, AimYaw = 90f };
            world.Tick(1, Dt);
            Assert.AreEqual(1, world.Shots.Shots.Count);
            for (long t = 2; t <= 10; t++)
            {
                body.Get<InputBuffer>().Current = new InputCommand();
                world.Tick(t, Dt);
            }
            Assert.AreEqual(0, world.Shots.Shots.Count, "캡슐에 막힌 탄은 사라진다");

            //  양성 대조 — 캡슐이 없으면 아직 날아간다(사거리 18 m).
            var free = NewBody("b", 0f, 0f);
            var freeWorld = MakeWorld(free);
            free.Get<InputBuffer>().Current = new InputCommand { Fire = true, AimYaw = 90f };
            freeWorld.Tick(1, Dt);
            for (long t = 2; t <= 10; t++)
            {
                free.Get<InputBuffer>().Current = new InputCommand();
                freeWorld.Tick(t, Dt);
            }
            Assert.AreEqual(1, freeWorld.Shots.Shots.Count);
        }

        [Test]
        public void Capsules_RewindReplay_SameBlocking()
        {
            var body = NewBody("a", 0f, 0f);
            var world = MakeWorld(body);
            world.Capsules.Add(1, new Vector2(0f, 2f), 0);

            void Step(long t)
            {
                body.Get<InputBuffer>().Current = new InputCommand { Vertical = 1f };
                world.Tick(t, Dt);
                world.SaveState(t);
            }

            for (long t = 1; t <= 200; t++) { Step(t); }
            Assert.LessOrEqual(Z(body), BlockedZ + 1e-3f, "라이브에선 끝까지 막혀 있었다");

            //  서버가 나중에 "180에 깨졌다"고 알린다. 150~160 사이로 되감아 다시 계산한다.
            world.Capsules.SetBroken(1, 180);
            Assert.IsTrue(world.LoadState(160));
            for (long t = 161; t <= 170; t++) { Step(t); }
            Assert.LessOrEqual(Z(body), BlockedZ + 1e-3f, "깨지기 전 틱은 다시 계산해도 막혀야 한다");
            for (long t = 171; t <= 190; t++) { Step(t); }
            Assert.Greater(Z(body), BlockedZ + 0.5f, "깨진 뒤엔 지나간다");
        }
    }
}
