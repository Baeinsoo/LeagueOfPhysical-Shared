using System.Collections.Generic;
using System.Linq;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class KnockbackItemsTests
    {
        const float Dt = 0.02f;

        static KnockbackConfig Cfg(float arena = 17f, int ammoMax = 3, float shotRange = 18f)
            => new KnockbackConfig(120f, 6.2f, 14f, arena, 1.5f, 0f, 5f, 11f,
                30f, shotRange, 0.3f, 0.55f, ammoMax, 0.95f, 0.26f, 1.2f, 1, 6f, 0.5f, 0.5f, 0.3f, 0.1f, 0.2f, 0.8f, 5f,
                new List<MountedArcheryZoneStageConfig>(), itemsEnabled: 1);

        static Entity NewBody(KnockbackConfig cfg, string id, float x, float z, KnockbackLoadout loadout = null)
        {
            var body = new Entity(id);
            body.Add(new GameFramework.World.Transform { Position = new System.Numerics.Vector3(x, 0f, z) });
            body.Add(new GameFramework.World.Velocity());
            body.Add(new CapsuleShape(BodySizes.CharacterRadius, BodySizes.CharacterHeight));
            body.Add(new GroundState { IsGrounded = true });
            body.Add(new InputBuffer());
            body.Add(new Simulated());
            body.Add(new KnockbackGun(cfg.AmmoMax));
            body.Add(new KnockbackBody());
            body.Add(new EntityKind(EntityType.Character));
            body.Add(loadout ?? new KnockbackLoadout());
            return body;
        }

        static KnockbackWorld MakeWorld(KnockbackConfig cfg, params Entity[] bodies)
        {
            var registry = new EntityRegistry();
            foreach (var b in bodies) { registry.Add(b); }

            var floor = cfg.CreateFloor();
            return new KnockbackWorld(registry, new WorldEventBuffer(),
                cfg.CreateMoveSystem(floor, new FlappyWorldFixture.NeverHit(), ~0),
                new FlappyWorldFixture.NoopMotionBridge(), floor,
                new KnockbackFireSystem(cfg),
                new BodyCollisionSystem(BodySizes.CharacterRadius, BodySizes.CharacterHeight, cfg.BodyRestitution, new Vector3(1, 0, 1)),
                cfg)
            { GameplayStartTick = 0 };
        }

        static System.Numerics.Vector3 Pos(Entity e) => e.Get<GameFramework.World.Transform>().Position;
        static System.Numerics.Vector3 Vel(Entity e) => e.Get<GameFramework.World.Velocity>().Linear;

        static void Walk(KnockbackWorld world, Entity body, long t, float h, float v)
        {
            body.Get<InputBuffer>().Current = new InputCommand { Horizontal = h, Vertical = v };
            world.Tick(t, Dt);
        }

        [Test]
        public void Speed_Level3_TargetSpeedTimes118()
        {
            var cfg = Cfg();
            Assert.AreEqual(6.2f * 1.18f, cfg.MoveSpeedFor(new KnockbackLoadout { SpeedLevel = 3 }), 1e-4f);
            Assert.AreEqual(6.2f, cfg.MoveSpeedFor(null), 1e-6f, "스탯이 없으면 0단계");

            //  걷기도 같은 속도로 다가간다.
            var body = NewBody(cfg, "a", 0f, -10f, new KnockbackLoadout { SpeedLevel = 3 });
            var world = MakeWorld(cfg, body);
            for (long t = 1; t <= 60; t++) { Walk(world, body, t, 0f, 1f); }
            Assert.AreEqual(6.2f * 1.18f, Vel(body).Z, 0.02f);
        }

        [Test]
        public void Range_Level2_ShotSpentAt15m()
        {
            var cfg = Cfg(shotRange: 13f);
            Assert.AreEqual(15f, cfg.ShotRangeFor(new KnockbackLoadout { RangeLevel = 2 }), 1e-5f);

            var body = NewBody(cfg, "a", 0f, 0f, new KnockbackLoadout { RangeLevel = 2 });
            var world = MakeWorld(cfg, body);
            body.Get<InputBuffer>().Current = new InputCommand { Fire = true, AimYaw = 90f };
            world.Tick(1, Dt);
            Assert.AreEqual(15f, world.Shots.Shots[0].Range, 1e-5f, "쏜 순간 사거리를 탄에 싣는다");
            var fired = world.EventBuffer.Snapshot.OfType<KnockbackShotFiredEvent>().Single();
            Assert.AreEqual(15f, fired.range, 1e-5f, "사건에도 사거리가 실린다");

            //  틱당 0.6 m. 13 m 탄이면 24틱(13.2 m를 지난 틱)에 사라질 때, 15 m 탄은 아직 날아간다.
            for (long t = 2; t <= 24; t++) { Walk(world, body, t, 0f, 0f); }
            Assert.AreEqual(1, world.Shots.Shots.Count, "13 m를 지나도 15 m 탄은 남는다");
            var shot = world.Shots.Shots[0];
            Assert.AreEqual(15f, (shot.PositionWithinRange(40, cfg.ShotSpeed, cfg.ShotRange, Dt) - shot.Origin).magnitude, 1e-4f,
                "사거리 끝에서 멈춘다");
            for (long t = 25; t <= 28; t++) { Walk(world, body, t, 0f, 0f); }
            Assert.AreEqual(0, world.Shots.Shots.Count, "15 m를 지난 다음 틱에는 사라진다");
        }

        [Test]
        public void ShotWireRangeZero_UsesConfig()
        {
            var cfg = Cfg(shotRange: 13f);
            var plain = new KnockbackShot("a", 0, Vector2.zero, Vector2.right);
            Assert.AreEqual(0f, plain.Range);
            Assert.AreEqual(13f, plain.RangeOr(cfg), 1e-6f);
            Assert.AreEqual(13f, (plain.PositionWithinRange(100, cfg.ShotSpeed, cfg.ShotRange, Dt) - plain.Origin).magnitude, 1e-4f);
            Assert.IsFalse(plain.IsSpent(22, cfg.ShotSpeed, cfg.ShotRange, Dt));
            Assert.IsTrue(plain.IsSpent(23, cfg.ShotSpeed, cfg.ShotRange, Dt));

            //  옛 맵(스탯 없음)에서 쏜 탄도 설정 사거리 그대로다.
            var body = NewBody(cfg, "a", 0f, 0f);
            body.Remove<KnockbackLoadout>();
            var world = MakeWorld(cfg, body);
            body.Get<InputBuffer>().Current = new InputCommand { Fire = true, AimYaw = 90f };
            world.Tick(1, Dt);
            Assert.AreEqual(13f, world.Shots.Shots[0].RangeOr(cfg), 1e-6f);
        }

        [Test]
        public void AmmoBonus_ReloadsUpToThree()
        {
            var cfg = Cfg(ammoMax: 2);
            var loadout = new KnockbackLoadout { AmmoBonus = 1 };
            Assert.AreEqual(3, cfg.AmmoMaxFor(loadout));
            Assert.AreEqual(2, cfg.AmmoMaxFor(null));

            var body = NewBody(cfg, "a", 0f, 0f, loadout);
            var gun = body.Get<KnockbackGun>();
            gun.Ammo = 3;   // 주운 순간 한 발이 바로 찬다(서버 몫) — 여기선 찬 상태에서 시작
            var world = MakeWorld(cfg, body);
            var fire = new KnockbackFireSystem(cfg);
            body.Get<InputBuffer>().Current = new InputCommand { Fire = true };
            Assert.IsTrue(fire.TryFire(body, 0, out _));
            Assert.IsTrue(fire.TryFire(body, 20, out _));
            Assert.IsTrue(fire.TryFire(body, 40, out _));
            Assert.AreEqual(0, gun.Ammo);

            for (long t = 41; t <= 1000; t++) { fire.Reload(body, t); }
            Assert.AreEqual(3, gun.Ammo, "보너스만큼 더 찬다");
            Assert.AreEqual(long.MaxValue, gun.NextReloadTick, "3에서 멈춘다");
        }

        // 반지름 32 원판, z축 위 마지막 칸은 30~31.5 m. 31.5를 넘는 순간 발밑이 없다.
        [Test]
        public void OneUp_ReturnsInsideOnce()
        {
            var cfg = Cfg(arena: 32f);
            var loadout = new KnockbackLoadout { OneUp = true };
            var body = NewBody(cfg, "a", 0f, 30f, loadout);
            var world = MakeWorld(cfg, body);
            var ground = body.Get<GroundState>();
            body.Get<KnockbackBody>().KnockbackEndTick = 1000;   // 날아가는 중이었다고 친다

            long usedTick = 0;
            for (long t = 1; t <= 60 && usedTick == 0; t++)
            {
                body.Get<GameFramework.World.Velocity>().Linear = new System.Numerics.Vector3(0f, 0f, 8f);
                world.Tick(t, Dt);
                if (world.OneUpUsedThisTick.Contains("a")) { usedTick = t; }
            }
            Assert.Greater(usedTick, 0, "원판 밖으로 나가는 틱에 쓰였어야 한다");
            Assert.AreEqual(0f, Pos(body).X, 1e-4f);
            Assert.AreEqual(29f, Pos(body).Z, 1e-4f, "같은 방향 원판 반지름 - 3 m 자리");
            Assert.AreEqual(0f, Pos(body).Y, 1e-6f);
            Assert.IsTrue(ground.IsGrounded);
            Assert.AreEqual(-3f, Vel(body).Z, 1e-4f, "중심 쪽 3 m/s");
            Assert.AreEqual(0f, Vel(body).Y, 1e-6f);
            Assert.IsFalse(loadout.OneUp, "한 번 쓰면 사라진다");
            Assert.LessOrEqual(body.Get<KnockbackBody>().KnockbackEndTick, usedTick, "날림은 끝난 것으로");

            world.Tick(usedTick + 1, Dt);
            Assert.AreEqual(0, world.OneUpUsedThisTick.Count, "틱마다 비운다");

            for (long t = usedTick + 2; t <= usedTick + 120; t++) { Walk(world, body, t, 0f, 1f); }
            Assert.Less(Pos(body).Y, -1f, "두 번째엔 떨어진다");
        }

        [Test]
        public void OneUp_NotUsedOnInnerCollapse()
        {
            var cfg = Cfg(arena: 32f);
            var loadout = new KnockbackLoadout { OneUp = true };
            var body = NewBody(cfg, "a", 0.7f, 10.7f, loadout);
            var world = MakeWorld(cfg, body);
            world.Floor.SetCollapseTick(world.Floor.TileIndexAt(0.7f, 10.7f), 5);
            for (long t = 1; t <= 40; t++) { Walk(world, body, t, 0f, 0f); }
            Assert.Less(Pos(body).Y, -1f, "안쪽 칸이 무너지면 그냥 떨어진다");
            Assert.IsTrue(loadout.OneUp, "쓰이지 않는다");
        }

        [Test]
        public void OneUp_LiveEqualsReplay()
        {
            var cfg = Cfg(arena: 32f);
            var loadout = new KnockbackLoadout { OneUp = true };
            var body = NewBody(cfg, "a", 3f, 29f, loadout);
            var world = MakeWorld(cfg, body);
            const long SaveTick = 3;
            const long End = 40;

            void Step(long t)
            {
                Walk(world, body, t, 0.3f, 1f);
                world.SaveState(t);
            }

            long usedLive = 0;
            for (long t = 1; t <= End; t++)
            {
                Step(t);
                if (world.OneUpUsedThisTick.Count > 0) { usedLive = t; }
            }
            Assert.Greater(usedLive, SaveTick, "저장 뒤에 쓰였어야 시험이 의미 있다");
            var pos1 = Pos(body);
            var vel1 = Vel(body);

            Assert.IsTrue(world.LoadState(SaveTick));
            Assert.IsTrue(loadout.OneUp, "되감으면 되살아남이 돌아온다");
            long usedReplay = 0;
            for (long t = SaveTick + 1; t <= End; t++)
            {
                Step(t);
                if (world.OneUpUsedThisTick.Count > 0) { usedReplay = t; }
            }
            Assert.AreEqual(usedLive, usedReplay);
            Assert.IsFalse(loadout.OneUp);
            var pos2 = Pos(body);
            var vel2 = Vel(body);
            Assert.AreEqual(pos1.X, pos2.X, 1e-5f);
            Assert.AreEqual(pos1.Y, pos2.Y, 1e-5f);
            Assert.AreEqual(pos1.Z, pos2.Z, 1e-5f);
            Assert.AreEqual(vel1.X, vel2.X, 1e-5f);
            Assert.AreEqual(vel1.Z, vel2.Z, 1e-5f);
        }

        [Test]
        public void SaveLoad_RestoresLoadout()
        {
            var cfg = Cfg();
            var loadout = new KnockbackLoadout { SpeedLevel = 1, RangeLevel = 2, AmmoBonus = 1, OneUp = true, SuperGauge = 34 };
            var body = NewBody(cfg, "a", 0f, 0f, loadout);
            var world = MakeWorld(cfg, body);
            world.Tick(1, Dt);
            world.SaveState(1);

            loadout.SpeedLevel = 3;
            loadout.RangeLevel = 0;
            loadout.AmmoBonus = 0;
            loadout.OneUp = false;
            loadout.SuperGauge = 100;

            Assert.IsTrue(world.TryGetSaved(1, "a", out var saved));
            Assert.AreEqual(2, saved.RangeLevel);
            Assert.IsTrue(world.LoadState(1));
            Assert.AreEqual(1, loadout.SpeedLevel);
            Assert.AreEqual(2, loadout.RangeLevel);
            Assert.AreEqual(1, loadout.AmmoBonus);
            Assert.IsTrue(loadout.OneUp);
            Assert.AreEqual(34, loadout.SuperGauge);
        }

        [Test]
        public void ConfigDefaults_AreOldBehavior()
        {
            var cfg = new KnockbackConfig(120f, 6.2f, 14f, 17f, 1.5f, 0f, 5f, 11f,
                30f, 18f, 0.3f, 0.55f, 3, 0.95f, 0.26f, 1.2f, 1, 6f, 0.5f, 0.5f, 0.3f, 0.1f, 0.2f, 0.8f, 5f,
                new List<MountedArcheryZoneStageConfig>());
            Assert.IsFalse(cfg.ItemsEnabled);
            Assert.AreEqual(1f, cfg.ZoneRadiusScale);
            Assert.AreEqual(0.55f, cfg.CapsuleRadius, 1e-6f);
            Assert.AreEqual(3f, cfg.OneUpInset, 1e-6f);
            Assert.AreEqual(34, cfg.SuperGainHit);
        }
    }
}
