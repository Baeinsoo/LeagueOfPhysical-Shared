using System.Linq;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>늦게 온 발사 살리기(spec 2026-12-27 §1). 서버 한 틱 = 발사 결론(ResolveFire) → 월드 틱.</summary>
    public class KnockbackLateFireTests
    {
        const float Dt = 0.02f;

        //  연사 0.26초 = 13틱, 충전 0.95초 = 48틱, 세 발.
        static readonly KnockbackConfig Config = new KnockbackConfig(120f, 6.2f, 14f, 17f, 1.5f, 0f, 5f, 11f, 30f, 18f, 0.3f, 0.55f, 3, 0.95f, 0.26f, 1.2f, 1, 6f, 0.5f, 0.5f, 0.3f, 0.1f, 0.2f, 0.8f, 5f, new System.Collections.Generic.List<MountedArcheryZoneStageConfig>());

        KnockbackWorld world;
        WorldEventBuffer events;
        Entity body;
        InputBuffer buffer;
        KnockbackGun gun;
        LateOneShotSystem late;

        [SetUp]
        public void SetUp()
        {
            body = new Entity("me");
            body.Add(new GameFramework.World.Transform());
            body.Add(new GameFramework.World.Velocity());
            body.Add(new CapsuleShape(BodySizes.CharacterRadius, BodySizes.CharacterHeight));
            body.Add(new GroundState { IsGrounded = true });
            buffer = new InputBuffer { LateFireWindow = KnockbackLateFire.WindowTicks };
            body.Add(buffer);
            body.Add(new OneShotReadiness());
            body.Add(new Simulated());
            gun = new KnockbackGun(Config.AmmoMax);
            body.Add(gun);
            body.Add(new KnockbackBody());
            body.Add(new EntityKind(EntityType.Character));
            var registry = new EntityRegistry();
            registry.Add(body);
            events = new WorldEventBuffer();
            var floor = Config.CreateFloor();
            world = new KnockbackWorld(registry, events,
                Config.CreateMoveSystem(floor, new FlappyWorldFixture.NeverHit(), ~0),
                new FlappyWorldFixture.NoopMotionBridge(), floor, new KnockbackFireSystem(Config),
                new BodyCollisionSystem(BodySizes.CharacterRadius, BodySizes.CharacterHeight, Config.BodyRestitution, new Vector3(1, 0, 1)),
                Config) { GameplayStartTick = 0 };
            late = new LateOneShotSystem();
        }

        void Tick(long t, InputCommand command = null)
        {
            buffer.Current = command ?? new InputCommand();
            late.ResolveFire(body, buffer, t);
            world.Tick(t, Dt);
        }

        void Run(long from, long to)
        {
            for (long t = from; t <= to; t++) Tick(t);
        }

        int Count(OneShotOutcome outcome) => buffer.Fires.Counts[(int)outcome];

        [Test]
        public void 늦은_발사는_도착한_틱에_지금_자리에서_누른_방향으로_나간다()
        {
            Run(1, 104);
            body.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(3f, 0f, 0f);
            late.NoteFire(buffer, 100, 90f, serverTick: 105);
            buffer.LastReceived = null;
            Tick(105, new InputCommand { AimYaw = 180f });   // 지금은 다른 쪽을 겨눈다

            var shot = world.Shots.Shots.Single();
            Assert.AreEqual(105, shot.FireTick);
            Assert.AreEqual(3.7f, shot.Origin.x, 1e-3f, "서버의 지금 자리 + 총구 0.7");
            Assert.AreEqual(1f, shot.Direction.x, 1e-3f);
            Assert.AreEqual(1, Count(OneShotOutcome.Rescued));
            var fired = (KnockbackShotFiredEvent)events.Snapshot.Last(e => e is KnockbackShotFiredEvent);
            Assert.AreEqual(100, fired.pressedTick);
        }

        [Test]
        public void 연사와_충전은_누른_틱부터_센다()
        {
            Run(1, 104);
            late.NoteFire(buffer, 100, 0f, 105);
            Tick(105);
            Assert.AreEqual(2, gun.Ammo);
            Assert.AreEqual(113, gun.CooldownEndTick);
            Assert.AreEqual(100 + Config.Ticks(Config.ReloadSeconds), gun.NextReloadTick);

            Run(106, 112);
            Tick(113, new InputCommand { Fire = true });
            Assert.AreEqual(2, world.Shots.Shots.Count, "제때 누른 다음 발은 막히지 않는다");
        }

        [Test]
        public void 정확히_8틱은_나가고_9틱은_안_나가며_탄도_안_준다()
        {
            Run(1, 107);
            late.NoteFire(buffer, 100, 0f, 108);
            Tick(108);
            Assert.AreEqual(1, world.Shots.Shots.Count);

            SetUp();
            Run(1, 108);
            late.NoteFire(buffer, 100, 0f, 109);
            Tick(109);
            Assert.AreEqual(0, world.Shots.Shots.Count);
            Assert.AreEqual(3, gun.Ammo);
            Assert.AreEqual(1, Count(OneShotOutcome.Expired));
        }

        [Test]
        public void 같은_발사의_사본이_또_와도_한_번만_나간다()
        {
            Run(1, 104);
            late.NoteFire(buffer, 100, 0f, 105);
            late.NoteFire(buffer, 100, 0f, 105);
            Tick(105);
            for (long t = 106; t < 140; t++)
            {
                late.NoteFire(buffer, 100, 0f, t);
                Tick(t);
            }
            Assert.AreEqual(2, gun.Ammo);
            Assert.AreEqual(1, Count(OneShotOutcome.Rescued));
        }

        [Test]
        public void 제때_온_발사는_지금과_같고_사본이_더_쏘지_않는다()
        {
            Run(1, 99);
            late.NoteFire(buffer, 100, 30f, 99);
            Tick(100, new InputCommand { Fire = true, AimYaw = 30f });
            Run(101, 108);
            Assert.AreEqual(100, world.Shots.Shots.Single().FireTick);
            Assert.AreEqual(1, Count(OneShotOutcome.OnTime));
            Assert.AreEqual(0, Count(OneShotOutcome.Rescued));
            Assert.AreEqual(0, ((KnockbackShotFiredEvent)events.Snapshot.First(e => e is KnockbackShotFiredEvent)).pressedTick);
        }

        [Test]
        public void 커맨드만_유실되고_기록이_제때_왔으면_그_틱에_나간다()
        {
            Run(1, 99);
            late.NoteFire(buffer, 100, 90f, 99);
            Tick(100);
            var shot = world.Shots.Shots.Single();
            Assert.AreEqual(100, shot.FireTick);
            Assert.AreEqual(1f, shot.Direction.x, 1e-3f);
            Assert.AreEqual(1, Count(OneShotOutcome.BitRecovered));
        }

        [TestCase(100L, TestName = "누른_틱에_날아가는_중이었으면_안_나간다")]
        [TestCase(102L, TestName = "그_사이에_날아갔으면_안_나간다")]
        [TestCase(105L, TestName = "지금_날아가는_중이면_안_나간다")]
        public void 막힌_상태(long flyingAt)
        {
            for (long t = 1; t <= 105; t++)
            {
                if (t == 105) late.NoteFire(buffer, 100, 0f, t);
                body.Get<KnockbackBody>().KnockbackEndTick = t == flyingAt ? t + 1 : long.MinValue;
                Tick(t);
            }
            Assert.AreEqual(0, world.Shots.Shots.Count);
            Assert.AreEqual(3, gun.Ammo);
            Assert.AreEqual(1, Count(OneShotOutcome.Invalid));
        }

        [Test]
        public void 떨어지는_중이었으면_안_나간다()
        {
            Run(1, 102);
            body.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(500f, -1f, 0f);
            Run(103, 104);
            late.NoteFire(buffer, 100, 0f, 105);
            Tick(105);
            Assert.AreEqual(0, world.Shots.Shots.Count);
        }

        [Test]
        public void 여러_번_누른_것이_몰려와도_먼저_것_하나만_나간다()
        {
            Run(1, 104);
            late.NoteFire(buffer, 98, 90f, 105);
            late.NoteFire(buffer, 101, 180f, 105);
            late.NoteFire(buffer, 104, 270f, 105);
            Tick(105, new InputCommand { Fire = true, AimYaw = 45f });
            Run(106, 120);

            var shot = world.Shots.Shots.Single();
            Assert.AreEqual(1f, shot.Direction.x, 1e-3f, "가장 먼저 누른 방향");
            Assert.AreEqual(2, gun.Ammo);
            Assert.AreEqual(0, buffer.Fires.Pending.Count);
            Assert.AreEqual(0, buffer.FireAims.Count);
        }

        [Test]
        public void 누른_틱에_탄이_없었으면_그_뒤_충전돼도_안_나간다()
        {
            gun.Ammo = 0;
            gun.NextReloadTick = 103;
            Run(1, 104);
            Assert.AreEqual(1, gun.Ammo, "양성 대조 — 지금은 탄이 있다");
            late.NoteFire(buffer, 100, 0f, 105);
            Tick(105);
            Assert.AreEqual(0, world.Shots.Shots.Count);
            Assert.AreEqual(1, gun.Ammo);
        }

        [Test]
        public void 출발_전에_누른_발사는_안_나간다()
        {
            world.GameplayStartTick = 103;
            Run(95, 104);
            late.NoteFire(buffer, 101, 0f, 105);
            Tick(105);
            Assert.AreEqual(0, world.Shots.Shots.Count);
        }

        [Test]
        public void 창이_꺼져_있으면_아무것도_안_한다()
        {
            buffer.LateFireWindow = 0;
            Run(1, 104);
            late.NoteFire(buffer, 100, 0f, 105);
            Tick(105);
            Assert.AreEqual(0, world.Shots.Shots.Count);
            Assert.AreEqual(0, buffer.Fires.Pending.Count);
            Assert.AreEqual(0, buffer.Fires.Resolved.Count);
        }

        [Test]
        public void 산탄도_한_번에_옮겨진다()
        {
            gun.Skill = KnockbackSkill.Spread;
            Run(1, 104);
            late.NoteFire(buffer, 100, 0f, 105);
            Tick(105);
            Assert.AreEqual(3, world.Shots.Shots.Count);
            Assert.AreEqual(2, gun.Ammo);
            Assert.AreEqual(KnockbackSkill.None, gun.Skill);
            Assert.AreEqual(3, events.Snapshot.Count(e => e is KnockbackShotFiredEvent f && f.pressedTick == 100));
        }

        [Test]
        public void 결론_비트_읽기()
        {
            var acks = new KnockbackFireAcks(110, settledBits: (1u << 2) | (1u << 3), shotBits: 1u << 2);
            Assert.AreEqual(KnockbackFireVerdict.Shot, acks.VerdictOf(108));
            Assert.AreEqual(KnockbackFireVerdict.Refused, acks.VerdictOf(107));
            Assert.AreEqual(KnockbackFireVerdict.Pending, acks.VerdictOf(102), "8틱까지는 아직 받아 줄 수 있다");
            Assert.AreEqual(KnockbackFireVerdict.Refused, acks.VerdictOf(101), "9틱째부터는 못 받아 준다");
            Assert.AreEqual(KnockbackFireVerdict.Unknown, acks.VerdictOf(111));
            Assert.AreEqual(KnockbackFireVerdict.Unknown, acks.VerdictOf(78));
        }

        [Test]
        public void 쐈다는_비트는_실제로_나간_발사만()
        {
            Run(1, 99);
            Tick(100, new InputCommand { Fire = true });
            Tick(101, new InputCommand { Fire = true });   // 연사 대기라 안 나간다
            Tick(102);
            Assert.AreEqual(1u << 2, gun.FiredBits(102));
            Assert.AreEqual((1u << 2) | (1u << 1), buffer.Fires.SettledBits(102));
        }
    }
}
