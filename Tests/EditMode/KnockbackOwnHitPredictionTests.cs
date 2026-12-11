using System.Collections.Generic;
using GameFramework;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>
    /// 클라 월드가 내 몸(예측하는 몸)이 남의 탄에 맞는 것을 서버와 같은 식으로 미리 넣는지(§3.3.2).
    /// 서버 KnockbackHitSystem과의 나란한 비교는 서버 레포 시험(KnockbackOwnHitParityTests)이 한다.
    /// </summary>
    public class KnockbackOwnHitPredictionTests
    {
        const float Dt = 0.02f;
        const long FireTick = 10;

        //  시작값(스펙 §3): 탄 17 m/s·사거리 13 m·반지름 0.28, 몸 0.6, 맞을 때 +12, 날림 7 + 피해×0.12, 날림 0.18 + 피해×0.006초.
        static readonly KnockbackConfig C = new KnockbackConfig(120f, 6.2f, 14f, 17f, 1.5f, 0f, 5f, 11f,
            17f, 13f, 0.28f, 0.6f, 3, 0.95f, 0.26f, 1.2f, 12, 7f, 0.12f, 0.2f, 0.18f, 0.006f, 1.6f, 0.8f, 5f,
            new List<MountedArcheryZoneStageConfig>());

        readonly Dictionary<string, int> teams = new Dictionary<string, int>();
        KnockbackConfig cfg = C;
        bool teamMatch;
        KnockbackPillarColliders pillarColliders;

        //  NUnit은 한 묶음의 시험이 같은 인스턴스를 쓴다 — 시험마다 바꾸는 값은 처음으로 돌린다.
        [SetUp]
        public void ResetFixture()
        {
            teams.Clear();
            cfg = C;
            teamMatch = false;
        }

        [TearDown]
        public void DisposePillarColliders()
        {
            pillarColliders?.Dispose();
            pillarColliders = null;
        }

        static Entity Body(string id, float x, float z, bool simulated)
        {
            var body = new Entity(id);
            body.Add(new GameFramework.World.Transform { Position = new System.Numerics.Vector3(x, 0f, z) });
            body.Add(new GameFramework.World.Velocity());
            body.Add(new CapsuleShape(BodySizes.CharacterRadius, BodySizes.CharacterHeight));
            body.Add(new GroundState { IsGrounded = true });
            body.Add(new InputBuffer());
            if (simulated)
            {
                body.Add(new Simulated());
            }
            body.Add(new KnockbackGun(C.AmmoMax));
            body.Add(new KnockbackBody());
            body.Add(new EntityKind(EntityType.Character));
            return body;
        }

        KnockbackWorld World(bool predict, KnockbackPillars pillars, params Entity[] bodies)
        {
            var registry = new EntityRegistry();
            foreach (var b in bodies) { registry.Add(b); }
            var floor = cfg.CreateFloor();
            if (pillars != null)
            {
                pillarColliders = new KnockbackPillarColliders(pillars);
            }
            return new KnockbackWorld(registry, new WorldEventBuffer(),
                cfg.CreateMoveSystem(floor, new FlappyWorldFixture.NeverHit(), ~0),
                new FlappyWorldFixture.NoopMotionBridge(), floor,
                new KnockbackFireSystem(cfg),
                new BodyCollisionSystem(BodySizes.CharacterRadius, BodySizes.CharacterHeight, cfg.BodyRestitution, new Vector3(1, 0, 1)),
                cfg, pillars, pillars != null ? pillarColliders : null,
                predict ? new KnockbackOwnHitPrediction(id => teams.TryGetValue(id, out var t) ? t : 0, teamMatch) : null)
            { GameplayStartTick = 0 };
        }

        //  내 몸 "me"(5, 0)과 남 "foe"(원점, 시뮬 안 함). foe가 +x로 쏜다.
        (KnockbackWorld world, Entity me, Entity foe) ClientWorld(bool predict = true, float meX = 5f, float meZ = 0f)
        {
            var me = Body("me", meX, meZ, simulated: true);
            var foe = Body("foe", 0f, 0f, simulated: false);
            return (World(predict, null, me, foe), me, foe);
        }

        static KnockbackShot Shot(bool bomb = false) => new KnockbackShot("foe", FireTick, Vector2.zero, Vector2.right, bomb);

        static void Run(KnockbackWorld world, long from, long to)
        {
            for (long t = from; t <= to; t++)
            {
                world.Tick(t, Dt);
                world.SaveState(t);
            }
        }

        //  (5, 0)에 가만히 선 몸을 원점 탄이 처음 맞히는 틱 — 판정 식을 그대로 대어 따로 계산한다.
        static long ExpectedHitTick(Vector2 at)
        {
            var targets = new List<(string, Vector2)> { ("me", at) };
            var shots = new List<KnockbackShot> { Shot() };
            for (long t = FireTick; t < FireTick + 60; t++)
            {
                if (KnockbackHits.Find(shots, targets, new List<Vector2>(), 0f, t, C, Dt).Count > 0) return t;
            }
            return -1;
        }

        static long FirstFlyingTick(KnockbackWorld world, Entity me, long from, long to)
        {
            for (long t = from; t <= to; t++)
            {
                world.Tick(t, Dt);
                world.SaveState(t);
                if (me.Get<KnockbackBody>().KnockbackEndTick != long.MinValue) return t;
            }
            return -1;
        }

        [Test]
        public void 남의_탄이_내_몸에_오면_서버와_같은_틱에_맞음을_넣는다()
        {
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(Shot());
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            Assert.Greater(expected, FireTick);

            long hit = FirstFlyingTick(world, me, 1, 60);

            Assert.AreEqual(expected, hit, "서버 판정과 같은 틱에 맞아야 한다");
            var body = me.Get<KnockbackBody>();
            Assert.AreEqual(12, body.DamagePercent);
            Assert.AreEqual(hit + C.Ticks(C.StunBase + 12 * C.StunScale), body.KnockbackEndTick);
            Assert.AreEqual(7f + 12 * 0.12f, me.Get<GameFramework.World.Velocity>().Linear.X, 1e-4f, "맞은 틱에 탄 방향으로 날림");
            Assert.AreEqual(0, world.Shots.Shots.Count, "맞힌 탄은 장부에서 사라진다");
        }

        [Test]
        public void 같은_팀_탄은_지나간다()
        {
            teams["me"] = 1;
            teams["foe"] = 1;
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(Shot());
            Run(world, 1, 60);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent, "같은 팀 탄은 안 맞는다");

            //  양성 대조 — 다른 팀이면 맞는다.
            teams["foe"] = 2;
            var (world2, me2, _) = ClientWorld();
            world2.IngestRemoteShot(Shot());
            Run(world2, 1, 60);
            Assert.AreEqual(12, me2.Get<KnockbackBody>().DamagePercent);
        }

        [Test]
        public void 떨어지는_몸은_표적이_아니다()
        {
            var (world, me, _) = ClientWorld();
            me.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(5f, -1f, 0f);
            me.Get<GroundState>().IsGrounded = false;
            world.IngestRemoteShot(Shot());
            Run(world, 1, 60);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent);
        }

        [Test]
        public void 날아가는_몸도_서버처럼_표적이다()
        {
            //  서버 KnockbackHitSystem은 서 있는 몸(바닥 위)이면 날아가는 중이어도 맞힌다 — 같아야 한다.
            var (world, me, _) = ClientWorld();
            me.Get<KnockbackBody>().KnockbackEndTick = 10_000;
            world.IngestRemoteShot(Shot());
            Run(world, 1, 60);
            Assert.AreEqual(12, me.Get<KnockbackBody>().DamagePercent);
        }

        [Test]
        public void 서_있는_기둥에_먼저_닿으면_안_맞는다()
        {
            var floor = C.CreateFloor();
            var pillars = new KnockbackPillars(new KnockbackPillarLayout(1, 3f, 0.9f, 3f), floor);
            var dir = pillars.Center(0).normalized;
            var behind = dir * 5f;
            var me = Body("me", behind.x, behind.y, simulated: true);
            var foe = Body("foe", 0f, 0f, simulated: false);
            var world = World(true, pillars, me, foe);
            world.IngestRemoteShot(new KnockbackShot("foe", FireTick, Vector2.zero, dir));
            Run(world, 1, 60);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent, "기둥 뒤에 숨으면 안 맞는다");

            //  양성 대조 — 기둥이 없으면 같은 자리에서 맞는다.
            DisposePillarColliders();
            var me2 = Body("me", behind.x, behind.y, simulated: true);
            var world2 = World(true, null, me2, Body("foe", 0f, 0f, simulated: false));
            world2.IngestRemoteShot(new KnockbackShot("foe", FireTick, Vector2.zero, dir));
            Run(world2, 1, 60);
            Assert.AreEqual(12, me2.Get<KnockbackBody>().DamagePercent);
        }

        [Test]
        public void 남의_몸은_예측하지_않는다()
        {
            //  탄 길에 남의 몸만 있다 — 남은 서버 결과(스냅샷)로만 바뀐다.
            var me = Body("me", 0f, 8f, simulated: true);
            var shooter = Body("foe", 0f, 0f, simulated: false);
            var other = Body("other", 5f, 0f, simulated: false);
            var world = World(true, null, me, shooter, other);
            world.IngestRemoteShot(Shot());
            long passTick = ExpectedHitTick(new Vector2(5f, 0f));

            Run(world, 1, passTick + 1);

            Assert.AreEqual(0, other.Get<KnockbackBody>().DamagePercent);
            Assert.AreEqual(long.MinValue, other.Get<KnockbackBody>().KnockbackEndTick);
            Assert.AreEqual(0f, other.Get<GameFramework.World.Velocity>().Linear.X, 1e-6f);
            Assert.AreEqual(1, world.Shots.Shots.Count, "남의 몸을 지나도 탄은 남는다(서버 맞음 사건이 지운다)");
        }

        [Test]
        public void 늦게_온_탄은_맞은_틱으로_되감으면_처음부터_안_것과_같다()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 8;

            //  처음부터 안 월드(라이브).
            var (live, liveMe, _) = ClientWorld();
            live.IngestRemoteShot(Shot());
            Run(live, 1, now);

            //  맞은 틱이 이미 지난 뒤에 탄 사실을 안 월드.
            var (late, lateMe, _) = ClientWorld();
            Run(late, 1, now);
            Assert.AreEqual(0, lateMe.Get<KnockbackBody>().DamagePercent, "아직 모르면 안 맞았다");
            Assert.IsTrue(late.IngestRemoteShot(Shot(), long.MinValue, out long? replayFrom));
            Assert.AreEqual(expected - 1, replayFrom, "맞은 틱 바로 앞 상태로 되감으라고 알려 준다");

            //  기존 되감기 그대로: 그 틱 상태를 불러 지금까지 다시 돌린다.
            Assert.IsTrue(late.LoadState(replayFrom.Value));
            Run(late, replayFrom.Value + 1, now);

            var a = liveMe.Get<KnockbackBody>();
            var b = lateMe.Get<KnockbackBody>();
            Assert.AreEqual(12, b.DamagePercent);
            Assert.AreEqual(a.DamagePercent, b.DamagePercent);
            Assert.AreEqual(a.KnockbackEndTick, b.KnockbackEndTick);
            Assert.AreEqual(liveMe.Get<GameFramework.World.Transform>().Position, lateMe.Get<GameFramework.World.Transform>().Position);
            Assert.AreEqual(liveMe.Get<GameFramework.World.Velocity>().Linear, lateMe.Get<GameFramework.World.Velocity>().Linear);
            Assert.AreEqual(0, late.Shots.Shots.Count);
        }

        [Test]
        public void 맞은_틱이_저장_범위_밖이면_되감지_않고_예측하지_않는다()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 8;
            var (world, me, _) = ClientWorld();
            //  맞은 틱 바로 앞은 저장하지 않았다(그보다 뒤부터만 저장).
            for (long t = 1; t <= now; t++)
            {
                world.Tick(t, Dt);
                if (t >= expected) world.SaveState(t);
            }

            Assert.IsTrue(world.IngestRemoteShot(Shot(), long.MinValue, out long? replayFrom));
            Assert.IsNull(replayFrom, "되감을 상태가 없으면 되감지 않는다");
            Run(world, now + 1, now + 40);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent, "서버 결과를 기다린다");

            //  양성 대조 — 앞 틱이 저장돼 있으면 되감으라고 한다.
            var (world2, _, _) = ClientWorld();
            Run(world2, 1, now);
            Assert.IsTrue(world2.IngestRemoteShot(Shot(), long.MinValue, out long? replayFrom2));
            Assert.AreEqual(expected - 1, replayFrom2);
        }

        [Test]
        public void 맞은_틱보다_앞으로_되감아_다시_돌려도_같은_결과()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 8;
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(Shot());
            Run(world, 1, now);
            var body = me.Get<KnockbackBody>();
            long end = body.KnockbackEndTick;
            var pos = me.Get<GameFramework.World.Transform>().Position;
            Assert.AreEqual(12, body.DamagePercent);

            //  서버 스냅샷 되감기처럼 맞기 전 틱으로 돌아가 다시 계산한다.
            Assert.IsTrue(world.LoadState(expected - 3));
            Assert.AreEqual(0, body.DamagePercent);
            Run(world, expected - 2, now);

            Assert.AreEqual(12, body.DamagePercent, "탄이 장부로 돌아와 다시 한 번만 맞는다");
            Assert.AreEqual(end, body.KnockbackEndTick);
            Assert.AreEqual(pos, me.Get<GameFramework.World.Transform>().Position);
        }

        [Test]
        public void 맞은_틱보다_뒤로_되감으면_탄이_돌아오지_않는다()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 8;
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(Shot());
            Run(world, 1, now);

            Assert.IsTrue(world.LoadState(expected + 1));
            Run(world, expected + 2, now);
            Assert.AreEqual(12, me.Get<KnockbackBody>().DamagePercent, "이미 맞은 뒤라 다시 맞지 않는다");
            Assert.AreEqual(0, world.Shots.Shots.Count);
        }

        [Test]
        public void 맞은_탄이_또_와도_두_번_맞지_않는다()
        {
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(Shot());
            Run(world, 1, 40);
            Assert.AreEqual(12, me.Get<KnockbackBody>().DamagePercent);

            Assert.IsFalse(world.IngestRemoteShot(Shot()), "재전송된 같은 탄은 받지 않는다");
            Run(world, 41, 80);
            Assert.AreEqual(12, me.Get<KnockbackBody>().DamagePercent);
        }

        [Test]
        public void 폭탄도_내_몸에_직접_맞으면_예측한다()
        {
            var (world, me, _) = ClientWorld(meZ: 0.4f);
            world.IngestRemoteShot(Shot(bomb: true));
            Assert.Greater(FirstFlyingTick(world, me, 1, 60), FireTick);
            Assert.AreEqual(12, me.Get<KnockbackBody>().DamagePercent);
            //  맞은 틱의 속도 — 날림이 끝나면 줄어든다.
            var v = me.Get<GameFramework.World.Velocity>().Linear;
            Assert.Greater(v.Z, 0.1f, "폭탄은 터진 자리에서 몸 쪽으로 민다(탄 방향만이 아니다)");
        }

        [Test]
        public void 예측하지_않는_월드는_맞음을_넣지_않는다()
        {
            //  서버 월드 — 모든 몸이 시뮬 대상이지만 맞음은 서버 KnockbackHitSystem만 넣는다.
            var me = Body("me", 5f, 0f, simulated: true);
            var foe = Body("foe", 0f, 0f, simulated: true);
            var world = World(false, null, me, foe);
            world.Shots.Add(Shot());
            Run(world, 1, 60);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent);
        }

        //  ---- 리뷰 지적(predict-review) ----

        [Test]
        public void 서버가_내_맞음을_확인해도_맞기_전으로_되감으면_다시_맞는다()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 8;
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(Shot());
            Run(world, 1, now);
            Assert.AreEqual(12, me.Get<KnockbackBody>().DamagePercent);

            //  서버 맞음 사건: 이 탄이 내 몸을 맞혔다.
            world.RemoveShot("foe", FireTick, 0, hitOwnBody: true);
            //  같은 프레임에 맞기 전 앵커의 스냅 되감기.
            Assert.IsTrue(world.LoadState(expected - 3));
            Run(world, expected - 2, now);

            Assert.AreEqual(12, me.Get<KnockbackBody>().DamagePercent, "서버가 확인한 맞음을 재생이 지우면 안 된다");
            Assert.IsFalse(world.IngestRemoteShot(Shot()), "재전송은 여전히 받지 않는다");
        }

        [Test]
        public void 남이_맞았다는_서버_사건이면_되감아도_내_예측을_되살리지_않는다()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 8;
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(Shot());
            Run(world, 1, now);

            //  서버는 다른 몸이 맞았다고 한다 — 내 예측은 틀렸고, 앞으로 되감는 재생도 다시 맞히면 안 된다.
            world.RemoveShot("foe", FireTick, 0);
            Assert.IsTrue(world.LoadState(expected - 3));
            Run(world, expected - 2, now);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent);
        }

        [Test]
        public void 서버가_확정한_틱까지는_늦은_탄을_훑지_않는다()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 8;
            var (world, me, _) = ClientWorld();
            Run(world, 1, now);

            //  맞은 틱까지 서버가 이미 확정했다 — 맞았으면 서버 값에 들어 있다. 낡은 예측 자리로 되감지 않는다.
            Assert.IsTrue(world.IngestRemoteShot(Shot(), expected, out long? replayFrom));
            Assert.IsNull(replayFrom);

            //  양성 대조 — 확정이 맞은 틱 바로 앞까지면 되감는다.
            var (world2, _, _) = ClientWorld();
            Run(world2, 1, now);
            Assert.IsTrue(world2.IngestRemoteShot(Shot(), expected - 1, out long? replayFrom2));
            Assert.AreEqual(expected - 1, replayFrom2);
        }

        [Test]
        public void 같은_틱_두_발은_장부_순서대로_적용되고_되감아도_같다()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            //  같은 틱에 내 몸에 닿는 두 발: 원점에서 +x, (5, -5)에서 +z. 쏜 사람 이름순(foeA → foeB)으로 장부에 선다.
            var b = new KnockbackShot("foeB", FireTick, new Vector2(5f, -5f), Vector2.up);
            var a = new KnockbackShot("foeA", FireTick, Vector2.zero, Vector2.right);
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(b);
            world.IngestRemoteShot(a);
            Run(world, 1, expected);

            var body = me.Get<KnockbackBody>();
            Assert.AreEqual(24, body.DamagePercent, "두 발 모두 같은 틱에 맞아야 시험이 의미 있다");
            var v = me.Get<GameFramework.World.Velocity>().Linear;
            //  foeA 먼저(12%: +x 8.44), 그다음 foeB(24%: +z 9.88, 앞 속도의 0.2를 남김).
            Assert.AreEqual(8.44f * 0.2f, v.X, 1e-4f);
            Assert.AreEqual(7f + 24 * 0.12f, v.Z, 1e-4f);

            Assert.IsTrue(world.LoadState(expected - 3));
            Run(world, expected - 2, expected);
            var v2 = me.Get<GameFramework.World.Velocity>().Linear;
            Assert.AreEqual(v, v2, "되감아도 같은 순서로 적용된다");
        }

        [Test]
        public void 팀전에서_팀을_모르면_예측하지_않는다()
        {
            teamMatch = true;
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(Shot());
            Run(world, 1, 60);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent, "팀을 모르면 아군 탄일 수도 있다");

            //  양성 대조 — 팀을 알면(서로 다른 팀) 예측한다.
            teams["me"] = 1;
            teams["foe"] = 2;
            var (world2, me2, _) = ClientWorld();
            world2.IngestRemoteShot(Shot());
            Run(world2, 1, 60);
            Assert.AreEqual(12, me2.Get<KnockbackBody>().DamagePercent);
        }

        [Test]
        public void 폭탄_반경_밖이면_서버처럼_밀지_않고_그림은_서버_확인까지_남긴다()
        {
            //  반경이 몸에 닿는 거리(0.88 m)보다 작다 — 서버 Explode는 아무도 밀지 않는다.
            cfg = new KnockbackConfig(120f, 6.2f, 14f, 17f, 1.5f, 0f, 5f, 11f,
                17f, 13f, 0.28f, 0.6f, 3, 0.95f, 0.26f, 1.2f, 12, 7f, 0.12f, 0.2f, 0.18f, 0.006f, 1.6f, 0.8f, 5f,
                new List<MountedArcheryZoneStageConfig>(), blastRadius: 0.1f);
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(Shot(bomb: true));
            Run(world, 1, 60);

            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent);
            Assert.AreEqual(System.Numerics.Vector3.Zero, me.Get<GameFramework.World.Velocity>().Linear);
            Assert.AreEqual(0, world.Shots.Shots.Count, "직격한 폭탄은 터져 장부에서 빠진다");

            var pending = new List<(KnockbackShot, long)>();
            long hit = ExpectedHitTick(new Vector2(5f, 0f));
            world.CollectPendingPredictedBombs(hit + 5, 30, pending);
            Assert.AreEqual(1, pending.Count, "서버 터짐이 오기 전까지 그림은 남는다");
            world.CollectPendingPredictedBombs(hit + 31, 30, pending);
            Assert.AreEqual(0, pending.Count, "서버가 안 알려 주면 정한 시간 뒤 걷는다");
            world.RemoveShot("foe", FireTick, 0, hitOwnBody: true);
            world.CollectPendingPredictedBombs(hit + 5, 30, pending);
            Assert.AreEqual(0, pending.Count, "서버가 확인하면 걷는다");
        }

        [Test]
        public void 훑는_틱에_내_저장이_빠졌으면_예측하지_않는다()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 8;
            var (world, me, _) = ClientWorld();
            for (long t = 1; t <= now; t++)
            {
                world.Tick(t, Dt);
                if (t != expected - 4) world.SaveState(t);
            }

            Assert.IsTrue(world.IngestRemoteShot(Shot(), long.MinValue, out long? replayFrom));
            Assert.IsNull(replayFrom, "근거가 빠진 틱을 '안 맞음'으로 치고 지나가면 서버보다 늦은 틱에 맞음을 만들 수 있다");
            Assert.IsTrue(world.LoadState(expected - 2));
            Run(world, expected - 1, now);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent, "예측하지 않는 탄으로 남는다");
        }
    
        [Test]
        public void Spread_TwoLanesSameTick_HitOnce()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            //  같은 산탄의 두 갈래가 같은 틱에 내 몸에 닿는다: 원점에서 +x(갈래 0), (5, -5)에서 +z(갈래 1).
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(new KnockbackShot("foe", FireTick, Vector2.zero, Vector2.right, lane: 0));
            world.IngestRemoteShot(new KnockbackShot("foe", FireTick, new Vector2(5f, -5f), Vector2.up, lane: 1));
            Run(world, 1, expected);

            Assert.AreEqual(12, me.Get<KnockbackBody>().DamagePercent, "같은 산탄은 한 번만 민다");
            Assert.AreEqual(1, world.Shots.Shots.Count, "남은 갈래는 몸을 지나간다");
            Assert.AreEqual(1, world.Shots.Shots[0].Lane);
        }

        [Test]
        public void Spread_OneHitMemory_SurvivesRewind()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            //  갈래 0이 먼저 맞히고, 갈래 2는 3 m 뒤(-3, 0)에서 +x로 따라와 날아가는 몸을 몇 틱 뒤 지나간다.
            var (world, me, _) = ClientWorld();
            world.IngestRemoteShot(new KnockbackShot("foe", FireTick, Vector2.zero, Vector2.right, lane: 0));
            world.IngestRemoteShot(new KnockbackShot("foe", FireTick, new Vector2(-3f, 0f), Vector2.right, lane: 2));
            long now = expected + 30;
            Run(world, 1, now);
            var body = me.Get<KnockbackBody>();
            Assert.AreEqual(12, body.DamagePercent);

            Assert.IsTrue(world.LoadState(expected + 1), "맞은 뒤, 둘째 갈래가 닿기 전으로");
            Run(world, expected + 2, now);
            Assert.AreEqual(12, body.DamagePercent, "되감아도 맞은 기억이 남아 둘째 갈래가 또 밀지 않는다");

            Assert.IsTrue(world.LoadState(expected - 3), "맞기 전으로");
            Assert.AreEqual(0, body.DamagePercent);
            Run(world, expected - 2, now);
            Assert.AreEqual(12, body.DamagePercent, "처음부터 다시 해도 한 번");
        }

        [Test]
        public void Spread_UnknownLane_LeavesVolleyToServer()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 2;
            var (world, me, _) = ClientWorld();
            Run(world, 1, now);
            //  갈래 0은 서버가 이미 확정한 틱에 닿았어야 했다 — 맞았는지는 서버만 안다.
            world.IngestRemoteShot(new KnockbackShot("foe", FireTick, Vector2.zero, Vector2.right, lane: 0), expected, out _);
            //  갈래 2는 3 m 뒤에서 따라와 몇 틱 뒤에 닿는다.
            world.IngestRemoteShot(new KnockbackShot("foe", FireTick, new Vector2(-3f, 0f), Vector2.right, lane: 2), expected, out _);
            Run(world, now + 1, now + 30);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent, "같은 산탄의 다른 갈래가 맞혔을 수 있으니 서버를 기다린다");

            //  양성 대조 — 갈래 0이 없으면 갈래 2는 예측해 민다.
            var (world2, me2, _) = ClientWorld();
            Run(world2, 1, now);
            world2.IngestRemoteShot(new KnockbackShot("foe", FireTick, new Vector2(-3f, 0f), Vector2.right, lane: 2), expected, out _);
            Run(world2, now + 1, now + 30);
            Assert.AreEqual(12, me2.Get<KnockbackBody>().DamagePercent);
        }

        [Test]
        public void Spread_ServerConfirmedLane_StopsOtherLanes()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 2;
            var (world, me, _) = ClientWorld();
            Run(world, 1, now);
            //  서버가 "갈래 0이 내 몸을 맞혔다"고 알렸다(그 탄은 예측하지 못했다).
            world.RemoveShot("foe", FireTick, 0, hitOwnBody: true);
            world.IngestRemoteShot(new KnockbackShot("foe", FireTick, new Vector2(-3f, 0f), Vector2.right, lane: 2), expected, out _);
            Run(world, now + 1, now + 30);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent, "서버가 확인한 산탄 맞음 뒤로 같은 산탄은 또 밀지 않는다");
        }

        static int ShieldBlocks(KnockbackWorld world)
        {
            int n = 0;
            foreach (var e in world.EventBuffer.Snapshot) { if (e is KnockbackShieldBlockEvent) n++; }
            return n;
        }

        [Test]
        public void OwnHit_ShieldBlocks_NoKnockback()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            var (world, me, _) = ClientWorld();
            me.Get<KnockbackGun>().Skill = KnockbackSkill.Shield;
            world.IngestRemoteShot(Shot());
            int blocks = 0;
            for (long t = 1; t <= expected + 3; t++)
            {
                world.EventBuffer.Clear();
                world.Tick(t, Dt);
                world.SaveState(t);
                blocks += ShieldBlocks(world);
            }

            var body = me.Get<KnockbackBody>();
            Assert.AreEqual(0, body.DamagePercent);
            Assert.AreEqual(long.MinValue, body.KnockbackEndTick);
            Assert.AreEqual(0f, me.Get<GameFramework.World.Velocity>().Linear.X, 1e-4f);
            Assert.AreEqual(KnockbackSkill.None, me.Get<KnockbackGun>().Skill);
            Assert.AreEqual(1, blocks, "막음 사건은 한 번");
            Assert.AreEqual(0, world.Shots.Shots.Count, "막은 탄은 사라진다");
        }

        [Test]
        public void OwnHit_ShieldThenSecondShot_Lands()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            var (world, me, _) = ClientWorld();
            me.Get<KnockbackGun>().Skill = KnockbackSkill.Shield;
            world.IngestRemoteShot(Shot());
            world.IngestRemoteShot(new KnockbackShot("foe", FireTick + 20, Vector2.zero, Vector2.right));
            Run(world, 1, expected + 40);
            Assert.AreEqual(12, me.Get<KnockbackBody>().DamagePercent, "둘째 탄은 정상으로 민다");
        }

        [Test]
        public void OwnHit_ShieldBlock_LiveEqualsReplay()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            long now = expected + 8;
            var (world, me, _) = ClientWorld();
            me.Get<KnockbackGun>().Skill = KnockbackSkill.Shield;
            world.IngestRemoteShot(Shot());
            Run(world, 1, now);
            var pos = me.Get<GameFramework.World.Transform>().Position;
            Assert.AreEqual(KnockbackSkill.None, me.Get<KnockbackGun>().Skill);

            Assert.IsTrue(world.LoadState(expected - 3));
            Assert.AreEqual(KnockbackSkill.Shield, me.Get<KnockbackGun>().Skill, "막기 전으로 돌아가면 방패가 있다");
            Run(world, expected - 2, now);
            Assert.AreEqual(KnockbackSkill.None, me.Get<KnockbackGun>().Skill);
            Assert.AreEqual(0, me.Get<KnockbackBody>().DamagePercent);
            Assert.AreEqual(pos, me.Get<GameFramework.World.Transform>().Position);
        }

        [Test]
        public void RemoteSpread_ThreeLanesIngested()
        {
            var (world, _, _) = ClientWorld();
            for (int lane = 0; lane < 3; lane++)
            {
                Assert.IsTrue(world.IngestRemoteShot(new KnockbackShot("foe", FireTick, Vector2.zero, Vector2.right, lane: lane)));
            }
            Assert.IsFalse(world.IngestRemoteShot(new KnockbackShot("foe", FireTick, Vector2.zero, Vector2.right, lane: 1)), "재전송은 한 번");
            Assert.AreEqual(3, world.Shots.Shots.Count);
        }

        [Test]
        public void PredictedShieldBlock_IsCollected_AndRewound()
        {
            long expected = ExpectedHitTick(new Vector2(5f, 0f));
            var (world, me, _) = ClientWorld();
            me.Get<KnockbackGun>().Skill = KnockbackSkill.Shield;
            world.IngestRemoteShot(Shot());
            Run(world, 1, expected + 2);
            var blocks = new List<(string blockerId, KnockbackShot shot, Vector2 direction)>();
            world.CollectPredictedShieldBlocks(blocks);
            Assert.AreEqual(1, blocks.Count);
            Assert.AreEqual("me", blocks[0].blockerId);
            Assert.AreEqual("foe", blocks[0].shot.ShooterId);

            Assert.IsTrue(world.LoadState(expected - 3));
            world.CollectPredictedShieldBlocks(blocks);
            Assert.AreEqual(0, blocks.Count, "막기 전으로 되감으면 아직 안 막았다");
        }
}
}
