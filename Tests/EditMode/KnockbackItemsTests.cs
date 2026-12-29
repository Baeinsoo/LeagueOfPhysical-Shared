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

        [Test]
        public void SkillOf_MapsKinds()
        {
            Assert.AreEqual(KnockbackSkill.Bomb, KnockbackItemKinds.SkillOf(KnockbackItemKind.Bomb));
            Assert.AreEqual(KnockbackSkill.Spread, KnockbackItemKinds.SkillOf(KnockbackItemKind.Spread));
            Assert.AreEqual(KnockbackSkill.Shield, KnockbackItemKinds.SkillOf(KnockbackItemKind.Shield));
            Assert.AreEqual(KnockbackSkill.None, KnockbackItemKinds.SkillOf(KnockbackItemKind.Speed));
            Assert.AreEqual(6, (int)KnockbackItemKind.Spread);
            Assert.AreEqual(7, (int)KnockbackItemKind.Shield);
        }

        [Test]
        public void SkillSlot_SavedAndRestored()
        {
            var cfg = Cfg();
            var body = NewBody(cfg, "a", 0f, 0f, new KnockbackLoadout());
            var gun = body.Get<KnockbackGun>();
            var world = MakeWorld(cfg, body);
            gun.Skill = KnockbackSkill.Shield;
            world.Tick(10, Dt);
            world.SaveState(10);

            gun.Skill = KnockbackSkill.None;
            Assert.IsTrue(world.TryGetSaved(10, "a", out var saved));
            Assert.AreEqual(KnockbackSkill.Shield, saved.Skill);
            Assert.IsTrue(world.LoadState(10));
            Assert.AreEqual(KnockbackSkill.Shield, gun.Skill);
        }

        [Test]
        public void SaveLoad_RestoresLoadout()
        {
            var cfg = Cfg();
            var loadout = new KnockbackLoadout { SpeedLevel = 1, RangeLevel = 2, AmmoBonus = 1, SuperGauge = 34 };
            var body = NewBody(cfg, "a", 0f, 0f, loadout);
            var world = MakeWorld(cfg, body);
            world.Tick(1, Dt);
            world.SaveState(1);

            loadout.SpeedLevel = 3;
            loadout.RangeLevel = 0;
            loadout.AmmoBonus = 0;
            loadout.SuperGauge = 100;

            Assert.IsTrue(world.TryGetSaved(1, "a", out var saved));
            Assert.AreEqual(2, saved.RangeLevel);
            Assert.IsTrue(world.LoadState(1));
            Assert.AreEqual(1, loadout.SpeedLevel);
            Assert.AreEqual(2, loadout.RangeLevel);
            Assert.AreEqual(1, loadout.AmmoBonus);
            Assert.AreEqual(34, loadout.SuperGauge);
        }

        [Test]
        public void Config_ZeroSpreadAngle_FallsBackTo15()
        {
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("spread_angle_degrees"));
            var cfg = new KnockbackConfig(120f, 6.2f, 14f, 17f, 1.5f, 0f, 5f, 11f,
                30f, 18f, 0.3f, 0.55f, 3, 0.95f, 0.26f, 1.2f, 1, 6f, 0.5f, 0.5f, 0.3f, 0.1f, 0.2f, 0.8f, 5f,
                new List<MountedArcheryZoneStageConfig>(), spreadAngleDegrees: 0f);
            Assert.AreEqual(15f, cfg.SpreadAngleDegrees, 1e-6f, "0도면 세 갈래가 한 줄로 겹친다");
        }

        static KnockbackShot FireOnce(KnockbackConfig cfg, Entity body, long tick, long? pressed = null)
        {
            body.Get<InputBuffer>().Current = new InputCommand { Fire = true, AimYaw = 90f, FirePressedTick = pressed };
            Assert.IsTrue(new KnockbackFireSystem(cfg).TryFire(body, tick, out var shot));
            return shot;
        }

        [Test]
        public void 왕주먹은_보통_탄만_키운다()
        {
            var cfg = Cfg();
            var body = NewBody(cfg, "a", 0f, 0f, new KnockbackLoadout { GloveLevel = 2 });
            var shot = FireOnce(cfg, body, 10);
            Assert.AreEqual(2, shot.Glove);
            Assert.AreEqual(0.3f * 1.6f, cfg.ShotRadiusOf(shot), 1e-5f);
            Assert.AreEqual(0.3f, cfg.ShotRadiusOf(new KnockbackShot("a", 1, Vector2.zero, Vector2.up)), 1e-6f, "안 주웠으면 그대로");
            foreach (var skill in new[] { KnockbackSkill.Bomb, KnockbackSkill.Spread })
            {
                var other = NewBody(cfg, "b", 0f, 0f, new KnockbackLoadout { GloveLevel = 2 });
                other.Get<KnockbackGun>().Skill = skill;
                Assert.AreEqual(0, FireOnce(cfg, other, 10).Glove, $"{skill}에는 안 붙는다");
            }
        }

        [Test]
        public void 왕주먹은_스칠_거리의_몸과_기둥에_닿고_조금_더_민다()
        {
            var cfg = Cfg();
            //  중심에서 0.95 m 옆 — 보통 탄(0.55 + 0.3)은 스쳐 지나가고 2단계(0.55 + 0.48)는 닿는다.
            var targets = new List<(string, Vector2)> { ("v", new Vector2(3f, 0.95f)) };
            var none = new List<Vector2>();
            var noCapsules = new List<(int, Vector2)>();
            var plain = new[] { new KnockbackShot("a", 10, Vector2.zero, Vector2.right) };
            var big = new[] { new KnockbackShot("a", 10, Vector2.zero, Vector2.right, glove: 2) };
            int Hits(KnockbackShot[] shots, List<Vector2> pillars)
            {
                int n = 0;
                for (long t = 11; t <= 15; t++) n += KnockbackHits.Find(shots, targets, pillars, 0.55f, noCapsules, 0.55f, t, cfg, Dt).Count;
                return n;
            }
            Assert.AreEqual(0, Hits(plain, none));
            Assert.Greater(Hits(big, none), 0);
            Assert.AreEqual(0, Hits(big, new List<Vector2> { new Vector2(2.9f, -0.95f) }), "커진 만큼 기둥에도 걸린다");

            var bookPillar = new List<Vector2> { new Vector2(1.5f, 0.95f) };
            foreach (var (shots, left) in new[] { (plain, 1), (big, 0) })
            {
                var book = new KnockbackShotBook();
                book.Add(shots[0]);
                for (long t = 11; t <= 16; t++) book.RemoveBlocked(t, (k, into) => { into.Clear(); into.AddRange(bookPillar); }, 0.55f, cfg, Dt);
                Assert.AreEqual(left, book.Shots.Count);
            }

            float Push(int glove)
            {
                var body = new KnockbackBody { DamagePercent = 40 };
                var velocity = new GameFramework.World.Velocity();
                KnockbackRules.ApplyHit(body, velocity, Vector2.right, 1, cfg, Dt, glove);
                return velocity.Linear.X;
            }
            Assert.AreEqual(Push(0) * 1.1f, Push(2), 1e-3f);
        }

        [Test]
        public void 속사는_쏜_때부터_5초_동안_빨리_찬다()
        {
            var cfg = Cfg();
            var body = NewBody(cfg, "a", 0f, 0f);
            var gun = body.Get<KnockbackGun>();
            gun.Skill = KnockbackSkill.Rapid;
            FireOnce(cfg, body, 100);
            Assert.AreEqual(KnockbackSkill.None, gun.Skill, "한 번 쓰면 사라진다");
            Assert.AreEqual(350, gun.RapidEndTick);
            Assert.AreEqual(135, gun.NextReloadTick, "0.7초");

            var fire = new KnockbackFireSystem(cfg);
            gun.Ammo = 0;
            fire.Reload(body, 135);
            Assert.AreEqual(170, gun.NextReloadTick);
            gun.Ammo = 0;
            gun.NextReloadTick = 349;
            fire.Reload(body, 349);
            Assert.AreEqual(384, gun.NextReloadTick, "끝나기 전에 시작한 칸까지 빠르다");
            gun.Ammo = 0;
            fire.Reload(body, 384);
            Assert.AreEqual(384 + 48, gun.NextReloadTick, "끝나면 원래 속도");
        }

        [Test]
        public void 속사는_이미_차던_칸도_당기고_늦게_와도_같은_틱에_찬다()
        {
            var cfg = Cfg();
            KnockbackGun Gun() => new KnockbackGun(3) { Ammo = 1, NextReloadTick = 103, Skill = KnockbackSkill.Rapid };
            var fire = new KnockbackFireSystem(cfg);

            //  쏜 사람 화면: 100에 쏘고 103에 한 칸 찬다.
            var mine = NewBody(cfg, "a", 0f, 0f);
            mine.Remove<KnockbackGun>();
            var mineGun = Gun();
            mine.Add(mineGun);
            fire.Charge(mineGun, null, 100, KnockbackSkill.Rapid);
            fire.Reload(mine, 103);

            //  서버: 103에 먼저 차고(보통 속도로 다음 칸 시작), 106에 100에 누른 발사가 온다.
            var server = NewBody(cfg, "a", 0f, 0f);
            server.Remove<KnockbackGun>();
            var serverGun = Gun();
            server.Add(serverGun);
            fire.Reload(server, 103);
            fire.Charge(serverGun, null, 100, KnockbackSkill.Rapid);

            Assert.AreEqual(138, mineGun.NextReloadTick);
            Assert.AreEqual((mineGun.Ammo, mineGun.NextReloadTick, mineGun.RapidEndTick), (serverGun.Ammo, serverGun.NextReloadTick, serverGun.RapidEndTick));

            var slow = new KnockbackGun(3) { Ammo = 1, NextReloadTick = 145, Skill = KnockbackSkill.Rapid };
            fire.Charge(slow, null, 100, KnockbackSkill.Rapid);
            Assert.AreEqual(135, slow.NextReloadTick, "한참 남은 칸은 0.7초로 당긴다");
        }

        [Test]
        public void 되감으면_왕주먹과_속사도_그때_값()
        {
            var cfg = Cfg();
            var body = NewBody(cfg, "a", 0f, 0f, new KnockbackLoadout { GloveLevel = 1 });
            var world = MakeWorld(cfg, body);
            body.Get<KnockbackGun>().RapidEndTick = 90;
            world.SaveState(10);
            body.Get<KnockbackLoadout>().GloveLevel = 2;
            body.Get<KnockbackGun>().RapidEndTick = 0;
            Assert.IsTrue(world.LoadState(10));
            Assert.AreEqual(1, body.Get<KnockbackLoadout>().GloveLevel);
            Assert.AreEqual(90, body.Get<KnockbackGun>().RapidEndTick);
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
            Assert.AreEqual(12, cfg.ItemWeightBomb);
            Assert.AreEqual(12, cfg.ItemWeightSpread);
            Assert.AreEqual(12, cfg.ItemWeightShield);
            Assert.AreEqual(15f, cfg.SpreadAngleDegrees, 1e-6f);
            Assert.AreEqual(15, cfg.ItemOverflowGauge);
            Assert.AreEqual(34, cfg.SuperGainHit);
            Assert.AreEqual(0, cfg.ItemWeightGlove);
            Assert.AreEqual(0, cfg.ItemWeightRapid);
            Assert.AreEqual(KnockbackCapsules.Unbroken, cfg.CapsuleExpireTick(100), "수명 열이 없으면 안 사라진다");
        }
    }
}
