using GameFramework;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>쓰러짐 — 붙어 있는 동안 월드가 그 몸을 통째로 건너뛴다.</summary>
    public class SkydiveDownedTests
    {
        const float Dt = 0.02f;

        static SkydiveConfig Config()
            => new SkydiveConfig(
                spreadFallSpeed: 60f, diveFallSpeed: 90f, glideFallSpeed: 6f,
                spreadMoveSpeed: 12f, diveMoveSpeed: 9f, glideMoveSpeed: 14f,
                spreadTurnAccel: 22f, diveTurnAccel: 6f, glideTurnAccel: 18f,
                fallApproach: 29f, postureRate: 4f,
                bodyRadius: 0.4f, bodyHeight: 1.8f, groundY: 0f,
                staminaMax: 100f, glideDrain: 20f, groundRecover: 40f,
                groundMoveSpeed: 4f, groundAccel: 100f, jumpPower: 11f, poseClearance: 5f, fallBrake: 150f,
                glideWindLag: 0.2f, spreadWindLag: 2.06f, diveWindLag: 3.1f,
                landingLethalSpeed: 15f,
                restitution: 0.35f, downedSeconds: 1f,
                landingStumbleSpeed: 18f, stumbleSeconds: 0.5f);

        static SkydiveWorld World(EntityRegistry registry, SavePadField pads = null,
                                  FinishLineBounds finish = null, HalfSpaceQuery map = null)
            => new SkydiveWorld(registry, new WorldEventBuffer(),
                                new SkydiveMoveSystem(), new StaminaSystem(), new WindDriftSystem(),
                                new FinishSystem(finish ?? new FinishLineBounds(FinishAxis.Y), FinishAxis.Y, increasing: false),
                                new WindField(), new DoorField(),
                                new BodyCollisionSystem(Config().BodyRadius, Config().BodyHeight, Config().Restitution, Vector3.one),
                                Config(), map ?? new HalfSpaceQuery(),
                                new FlappyWorldFixture.NoopMotionBridge(), layerMask: ~0, savePads: pads);

        static Entity Diver(string id, Vector3 pos)
        {
            var e = new Entity(id);
            e.Add(new GameFramework.World.Transform { Position = pos.ToNumerics() });
            e.Add(new Velocity());
            e.Add(new EntityKind(EntityType.Character));
            e.Add(new Posture());
            e.Add(new Stamina { Current = 100f });
            e.Add(new InputBuffer());
            e.Add(new GroundState());
            e.Add(new LandingImpact());
            e.Add(new MotionState());
            e.Add(new WindDrift());
            e.Add(new SkydiveSave());
            e.Add(new GameFramework.World.CapsuleShape(Config().BodyRadius, Config().BodyHeight));
            e.Add(new Simulated());
            return e;
        }

        static Vector3 Pos(Entity e) => e.Get<GameFramework.World.Transform>().Position.ToUnity();

        static void Down(Entity e, long tick = 0)
        {
            var cfg = Config();
            SkydiveDown.Begin(e, SkydiveRespawnCause.Laser, tick, Dt, cfg);
        }

        [Test]
        public void 쓰러진_몸은_입력과_중력이_있어도_안_움직인다()
        {
            var registry = new EntityRegistry();
            var d = Diver("a", new Vector3(0f, 1000f, 0f));
            registry.Add(d);
            var world = World(registry);
            world.GameplayStartTick = 0;
            Down(d);
            d.Get<InputBuffer>().Current = new InputCommand { Posture = 1f, Posing = true };
            var before = Pos(d);

            for (int t = 0; t < 10; t++) { world.Tick(t, Dt); }

            Assert.AreEqual(before, Pos(d));
            Assert.AreEqual(System.Numerics.Vector3.Zero, d.Get<Velocity>().Linear);
        }

        [Test]
        public void 끝_틱이_지나도_컴포넌트가_있으면_멈춰_있다()
        {
            var registry = new EntityRegistry();
            var d = Diver("a", new Vector3(0f, 1000f, 0f));
            registry.Add(d);
            var world = World(registry);
            world.GameplayStartTick = 0;
            Down(d);
            long end = d.Get<SkydiveDowned>().EndTick;
            Assert.Greater(end, 0, "끝 틱이 안 잡혔다");
            var before = Pos(d);

            for (long t = 0; t < end + 20; t++) { world.Tick(t, Dt); }

            Assert.AreEqual(before, Pos(d));
            Assert.IsTrue(SkydiveDown.IsDowned(d));
        }

        [Test]
        public void 떼면_다시_떨어진다()
        {
            var registry = new EntityRegistry();
            var d = Diver("a", new Vector3(0f, 1000f, 0f));
            registry.Add(d);
            var world = World(registry);
            world.GameplayStartTick = 0;
            Down(d);
            world.Tick(0, Dt);
            Assert.AreEqual(1000f, Pos(d).y, 1e-3f);

            d.Remove<SkydiveDowned>();
            world.Tick(1, Dt);

            Assert.Less(Pos(d).y, 1000f);
        }

        [Test]
        public void 쓰러진_몸에_남이_막히지_않는다()
        {
            var registry = new EntityRegistry();
            var downed = Diver("a", new Vector3(0f, 1000f, 0f));
            var faller = Diver("b", new Vector3(0f, 1001f, 0f));
            registry.Add(downed);
            registry.Add(faller);
            var world = World(registry);
            world.GameplayStartTick = 0;
            Down(downed);

            for (int t = 0; t < 30; t++) { world.Tick(t, Dt); }

            Assert.AreEqual(1000f, Pos(downed).y, 1e-3f);
            Assert.Less(Pos(faller).y, 1000f, "쓰러진 몸에 막혀 못 내려갔다");
        }

        [Test]
        public void 쓰러진_몸은_저장_발판과_결승을_못_한다()
        {
            var pads = new SavePadField();
            pads.Add(2, new Bounds(new Vector3(0f, -1f, 0f), new Vector3(10f, 2f, 10f)), "발판");
            var line = new FinishLineBounds(FinishAxis.Y);
            line.Register(new Bounds(new Vector3(0f, 1f, 0f), new Vector3(200f, 1f, 200f)));
            var map = new HalfSpaceQuery();
            map.AddGround(0f);

            var registry = new EntityRegistry();
            var d = Diver("a", new Vector3(0f, 0f, 0f));   // 발판 윗면(0)에 서 있다
            d.Add(new FinishState());
            d.Get<GroundState>().IsGrounded = true;
            registry.Add(d);
            var world = World(registry, pads, line, map);
            world.GameplayStartTick = 0;
            Down(d);

            for (int t = 0; t < 10; t++) { world.Tick(t, Dt); }

            Assert.AreEqual(SkydiveSave.None, d.Get<SkydiveSave>().PadId);
            Assert.IsFalse(d.Get<FinishState>().Finished);

            //  양성 대조 — 떼면 같은 자리에서 저장이 된다(발판이 실제로 재고 있었다는 증거).
            d.Remove<SkydiveDowned>();
            for (int t = 10; t < 20; t++) { world.Tick(t, Dt); }
            Assert.AreEqual(2, d.Get<SkydiveSave>().PadId, "떼도 저장이 안 된다 — 이 테스트가 아무것도 못 쟀다");
        }

        [Test]
        public void 저장_복원이_붙음과_뗌을_되돌린다()
        {
            var registry = new EntityRegistry();
            var d = Diver("a", new Vector3(0f, 1000f, 0f));
            registry.Add(d);
            var world = World(registry);
            world.GameplayStartTick = 0;

            world.SaveState(5);                       // 없음
            SkydiveDown.Begin(d, SkydiveRespawnCause.Landing, 6, Dt, Config());
            d.Get<SkydiveDowned>().DeathY = 123f;
            world.SaveState(6);                       // 있음
            var at6 = d.Get<SkydiveDowned>();
            long start = at6.StartTick, end = at6.EndTick;

            d.Remove<SkydiveDowned>();
            Assert.IsTrue(world.LoadState(6));
            var back = d.Get<SkydiveDowned>();
            Assert.IsNotNull(back, "있던 틱으로 되감았는데 안 붙었다");
            Assert.AreEqual(start, back.StartTick);
            Assert.AreEqual(end, back.EndTick);
            Assert.AreEqual(SkydiveRespawnCause.Landing, back.Cause);
            Assert.AreEqual(123f, back.DeathY, 1e-4f);

            Assert.IsTrue(world.LoadState(5));
            Assert.IsNull(d.Get<SkydiveDowned>(), "없던 틱으로 되감았는데 안 떼졌다");
        }

        [Test]
        public void Begin은_이미_쓰러진_몸을_덮지_않는다()
        {
            var d = Diver("a", new Vector3(0f, 1000f, 0f));
            SkydiveDown.Begin(d, SkydiveRespawnCause.Laser, 10, Dt, Config());
            long end = d.Get<SkydiveDowned>().EndTick;

            SkydiveDown.Begin(d, SkydiveRespawnCause.Door, 40, Dt, Config());

            Assert.AreEqual(SkydiveRespawnCause.Laser, d.Get<SkydiveDowned>().Cause);
            Assert.AreEqual(end, d.Get<SkydiveDowned>().EndTick);
            Assert.AreEqual(1000f, d.Get<SkydiveDowned>().DeathY, 1e-3f);
        }
    }
}
