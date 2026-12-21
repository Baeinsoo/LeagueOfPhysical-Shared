using System.Collections.Generic;
using GameFramework;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class SkydiveWorldTests
    {
        const float Tolerance = 1e-3f;

        static SkydiveConfig Config(float lethal = 15f, float stumble = 18f)
            => new SkydiveConfig(
                spreadFallSpeed: 60f, diveFallSpeed: 90f, glideFallSpeed: 6f,
                spreadMoveSpeed: 12f, diveMoveSpeed: 9f, glideMoveSpeed: 14f,
                spreadTurnAccel: 22f, diveTurnAccel: 6f, glideTurnAccel: 18f,
                fallApproach: 29f, postureRate: 4f,
                bodyRadius: 0.4f, bodyHeight: 1.8f, groundY: 0f,
                staminaMax: 100f, glideDrain: 20f, groundRecover: 40f,
                groundMoveSpeed: 4f, groundAccel: 100f, jumpPower: 11f, poseClearance: 5f, fallBrake: 150f,
                glideWindLag: 0.2f, spreadWindLag: 2.06f, diveWindLag: 3.1f,
                landingLethalSpeed: lethal,
                restitution: 0.35f, downedSeconds: 1f,
                landingStumbleSpeed: stumble, stumbleSeconds: 0.5f);

        // 기본 맵은 면이 하나도 없는 하늘이다(HalfSpaceQuery에 면을 안 넣으면 늘 CollisionHit.None).
        static SkydiveWorld World(EntityRegistry registry,
                                  GameFramework.Physics.ICollisionQuery query = null,
                                  WindField wind = null,
                                  DoorField doors = null,
                                  FinishLineBounds finish = null,
                                  BodyCollisionSystem bodyCollisionSystem = null,
                                  CatchTargetField catchTargets = null,
                                  ObstacleField obstacles = null,
                                  GameFramework.World.IMotionBridge motionBridge = null,
                                  int layerMask = ~0,
                                  SkydiveConfig? config = null,
                                  RetryField retries = null,
                                  System.Predicate<Entity> decidesDown = null,
                                  LaserField lasers = null)
            => new SkydiveWorld(registry, new WorldEventBuffer(),
                                new SkydiveMoveSystem(), new StaminaSystem(),
                                new WindDriftSystem(),
                                //  결승선을 안 주면 아무도 통과하지 않는다 — 대부분의 테스트가 그걸 원한다.
                                new FinishSystem(finish ?? new FinishLineBounds(FinishAxis.Y),
                                                 FinishAxis.Y, increasing: false),
                                wind ?? new WindField(), doors ?? new DoorField(),
                                bodyCollisionSystem ?? new BodyCollisionSystem(
                                    Config().BodyRadius, Config().BodyHeight, Config().Restitution, Vector3.one),
                                config ?? Config(),
                                query ?? new HalfSpaceQuery(),
                                motionBridge ?? new FlappyWorldFixture.NoopMotionBridge(), layerMask: layerMask,
                                obstacles: obstacles, catchTargets: catchTargets, retries: retries,
                                decidesDown: decidesDown, lasers: lasers);

        //  결승선은 "서서 접지한 다이버의 몸이 실제로 닿는 높이"에 둬야 한다 — 그래야 아래 세
        //  테스트가 서로 다른 결론(접지 전 통과 안 됨 / 치명 착지는 통과 안 됨 / 안전 착지는
        //  통과됨)을 실제로 가른다. 선을 몸이 안 닿는 높이에 두면 뒤의 두 "완주 아님" 단언은
        //  그냥 몸이 못 닿아서 통과하는 가짜 초록이 되어 아무것도 못 잰다 — 그 방지턱이
        //  안전_속도로_접지하면_완주다(양성 대조군)다. 여기 쓰는 좌표는 이 파일 안에서만
        //  의미가 있고, 실제 맵 씬의 결승선 마커 좌표를 따르지 않는다(따로 맞출 필요 없음).
        static FinishLineBounds GroundFinishLine()
        {
            var line = new FinishLineBounds(FinishAxis.Y);
            line.Register(new Bounds(new Vector3(0f, 1f, 0f), new Vector3(200f, 1f, 200f)));
            return line;
        }

        static bool Finished(EntityRegistry r, string id)
            => r.Get(id).Get<FinishState>()?.Finished ?? false;

        static Entity Diver(string id, bool simulated = true, EntityType kind = EntityType.Character)
        {
            var e = new Entity(id);
            e.Add(new GameFramework.World.Transform { Position = new Vector3(0f, 1000f, 0f).ToNumerics() });
            e.Add(new Velocity());
            e.Add(new EntityKind(kind));
            e.Add(new Posture());
            e.Add(new Stamina { Current = 100f });
            e.Add(new InputBuffer());
            e.Add(new GroundState());   // 이동 커널이 매 틱 접지 여부를 여기 적는다
            e.Add(new LandingImpact());   // 이동이 매 틱 착지 충격을 여기 적는다
            e.Add(new MotionState());
            e.Add(new WindDrift());
            if (simulated) { e.Add(new Simulated()); }
            return e;
        }

        //  FinishState/CapsuleShape을 기본 Diver()에는 안 넣는다 — 넣으면 결승선을 등록하지 않는
        //  다른 모든 테스트에서도 FinishSystem.Tick이 "결승선을 모른다" 에러 로그를 쏘게 되어
        //  (지금은 state==null에서 조용히 빠져나간다) 관계없는 테스트들이 LogAssert로 깨진다.
        //  결승선을 실제로 재는 이 세 테스트에만 두 컴포넌트를 얹는다.
        static Entity FinishingDiver(string id)
        {
            var e = Diver(id);
            e.Add(new GameFramework.World.CapsuleShape(Config().BodyRadius, Config().BodyHeight));
            e.Add(new FinishState());
            return e;
        }

        static float HeightOf(EntityRegistry r, string id)
            => r.Get(id).Get<GameFramework.World.Transform>().Position.Y;

        static float ImpactOf(EntityRegistry r, string id)
            => r.Get(id).Get<LandingImpact>().DownwardSpeed;

        //  18~30으로 닿은 몸을 바닥 바로 위에 세워 한 틱 돌린다.
        static (EntityRegistry registry, SkydiveWorld world, Entity diver) LandAt(float downward,
            System.Action<Entity> setup = null, RetryField retries = null,
            System.Predicate<Entity> decidesDown = null, LaserField lasers = null)
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            setup?.Invoke(diver);
            diver.Add(new StormState());
            //  한 틱에 가는 거리의 절반 높이 — 어떤 속도든 이 틱에 확실히 닿는다.
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, downward * 0.02f * 0.5f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(5f, -downward, 0f).ToNumerics();
            registry.Add(diver);
            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map, config: Config(lethal: 30f, stumble: 18f), retries: retries,
                              decidesDown: decidesDown, lasers: lasers);
            world.GameplayStartTick = 0;
            world.SaveState(9);   //  닿기 전 — 되감아 다시 돌리는 시험이 쓴다
            world.Tick(10, 0.02f);
            return (registry, world, diver);
        }

        [Test]
        public void 엉덩방아_칸으로_닿으면_0점5초_조작이_잠기고_제자리에_선다()
        {
            var (_, _, diver) = LandAt(22f);
            var storm = diver.Get<StormState>();
            Assert.Greater(ImpactOfEntity(diver), 18f, "실제로 그 칸 속도로 닿았다");
            Assert.AreEqual(StormHazardKind.HardLanding, storm.LastHitKind);
            Assert.AreEqual(10, storm.LastHitTick);
            Assert.AreEqual(10 + 25, storm.StunEndTick, "0.5초 = 25틱");
            Assert.IsTrue(storm.ControlLocked(11));
            var v = diver.Get<Velocity>().Linear;
            Assert.AreEqual(0f, new Vector2(v.X, v.Z).magnitude, Tolerance, "미끄러지지 않고 제자리");
        }

        [Test]
        public void 느리게_닿으면_엉덩방아가_없다()
        {
            var (_, _, diver) = LandAt(8f);
            Assert.Greater(ImpactOfEntity(diver), 0f, "실제로 닿았다 — 안 닿아서 초록이면 아무것도 안 잰 것");
            Assert.AreEqual(0, diver.Get<StormState>().StunEndTick);
            Assert.AreEqual(StormHazardKind.None, diver.Get<StormState>().LastHitKind);
        }

        [Test]
        public void 이_클라가_정하지_않는_몸은_치명_속도로_닿아도_착지_쓰러짐을_걸지_않는다()
        {
            //  남의 반죽은 서버 확정을 받아 보인다 — 예측했다가 취소되면 티가 나서(스펙 §8.5).
            var (_, _, diver) = LandAt(45f, decidesDown: e => false);
            Assert.Greater(ImpactOfEntity(diver), 30f, "실제로 치명 속도로 닿았다");
            Assert.IsNull(diver.Get<SkydiveDowned>());
            Assert.AreEqual(0, diver.Get<StormState>().StunEndTick, "엉덩방아로 바꿔 걸지도 않는다");
        }

        [Test]
        public void 정하지_않는_몸은_엉덩방아를_보이지_않고_그_자리에서_서버를_기다린다()
        {
            //  남의 엉덩방아는 서버 확정 뒤에 보인다(스펙 §8.8). 그 사이 걸어가면 "걷다가 털썩"이 되므로 조작은 잠가 둔다.
            var (_, world, diver) = LandAt(22f, decidesDown: e => false);
            var storm = diver.Get<StormState>();
            Assert.Greater(ImpactOfEntity(diver), 18f, "실제로 엉덩방아 칸 속도로 닿았다");
            Assert.AreEqual(0, storm.StunEndTick, "기절 끝 틱은 서버 값으로만");
            Assert.AreEqual(StormHazardKind.None, storm.LastHitKind, "\"쿵!\"·납작함도 서버 값으로만");
            Assert.AreEqual(10, storm.PendingStunStartTick);
            Assert.AreEqual(10 + 25, storm.PendingStunEndTick, "기다리는 길이는 엉덩방아와 같다");
            Assert.IsTrue(storm.ControlLocked(11), "기다리는 동안 조작이 잠긴다");
            var v = diver.Get<Velocity>().Linear;
            Assert.AreEqual(0f, new Vector2(v.X, v.Z).magnitude, Tolerance, "미끄러지지 않고 제자리");
        }

        [Test]
        public void 정하는_몸의_엉덩방아는_기다림이_아니라_바로_보인다()
        {
            var (_, _, diver) = LandAt(22f, decidesDown: e => true);
            var storm = diver.Get<StormState>();
            Assert.AreEqual(10 + 25, storm.StunEndTick);
            Assert.AreEqual(0, storm.PendingStunEndTick, "내 몸은 기다릴 서버 답이 없다");
        }

        //  착지한 뒤 옆으로 밀어 두고 몇 틱 돌린다 — 멈춰 세운 몸은 그 자리에 있어야 한다.
        static float SlideAfterLanding(SkydiveWorld world, Entity diver, int ticks)
        {
            float x0 = diver.Get<GameFramework.World.Transform>().Position.X;
            for (int t = 11; t < 11 + ticks; t++)
            {
                diver.Get<Velocity>().Linear = new Vector3(6f, 0f, 0f).ToNumerics();
                world.Tick(t, 0.02f);
            }
            return diver.Get<GameFramework.World.Transform>().Position.X - x0;
        }

        [Test]
        public void 정하지_않는_몸이_치명_속도로_닿으면_서버_답까지_그_자리에_멈춰_선다()
        {
            //  남의 반죽은 서버를 기다린다 — 그 사이 일어나 걸으면 "섰다가 쓰러지는" 모습이 된다(스펙 §8.6, 예고 연출).
            var (_, world, diver) = LandAt(45f, decidesDown: e => false);
            var hold = diver.Get<SkydiveLandingHold>();
            Assert.IsNotNull(hold, "닿은 틱에 멈춤이 걸린다");
            Assert.AreEqual(10, hold.StartTick);
            Assert.AreEqual(10 + 75, hold.EndTick, "1.5초 = 75틱 — 폰의 늦은 확정도 덮는 안전망(서버가 아니라고 하면 바로 풀린다)");
            Assert.IsNull(diver.Get<SkydiveDowned>(), "반죽은 여전히 서버 몫");
            Assert.AreEqual(Vector3.zero, diver.Get<Velocity>().Linear.ToUnity(), "닿는 순간 멈춘다");

            Assert.AreEqual(0f, SlideAfterLanding(world, diver, 5), 1e-4f, "멈춘 동안 옆으로 가지 않는다");
        }

        [Test]
        public void 안전하게_닿은_몸은_멈추지_않고_움직인다()
        {
            var (_, world, diver) = LandAt(10f, decidesDown: e => false);
            Assert.IsNull(diver.Get<SkydiveLandingHold>());
            Assert.Greater(SlideAfterLanding(world, diver, 5), 0.1f, "양성 대조 — 위 시험의 0이 이동이 원래 안 되는 탓이 아니다");
        }

        [Test]
        public void 멈춤은_끝_틱이_지나면_풀려_다시_움직인다()
        {
            var (_, world, diver) = LandAt(45f, decidesDown: e => false);
            for (int t = 11; t <= 85; t++) world.Tick(t, 0.02f);
            Assert.IsNull(diver.Get<SkydiveLandingHold>(), "서버 답이 끝내 안 오면(예측이 틀림) 풀린다");
            float x0 = diver.Get<GameFramework.World.Transform>().Position.X;
            diver.Get<Velocity>().Linear = new Vector3(6f, 0f, 0f).ToNumerics();
            world.Tick(86, 0.02f);
            Assert.Greater(diver.Get<GameFramework.World.Transform>().Position.X - x0, 0.01f);
        }

        [Test]
        public void 서버_쓰러짐이_오면_멈춤은_떨어진다()
        {
            var (_, world, diver) = LandAt(45f, decidesDown: e => false);
            diver.Add(new SkydiveDowned { StartTick = 10, EndTick = 60, Cause = SkydiveRespawnCause.Landing });
            world.Tick(11, 0.02f);
            Assert.IsNull(diver.Get<SkydiveLandingHold>());
        }

        [Test]
        public void 되감으면_멈춤도_그_틱_것으로_돌아온다()
        {
            var (_, world, diver) = LandAt(45f, decidesDown: e => false);
            world.SaveState(10);
            diver.Remove<SkydiveLandingHold>();
            Assert.IsTrue(world.LoadState(10));
            Assert.AreEqual(85, diver.Get<SkydiveLandingHold>()?.EndTick, "저장한 틱엔 멈춤이 있었다");
            Assert.AreEqual(10, diver.Get<SkydiveLandingHold>()?.StartTick);

            diver.Remove<SkydiveLandingHold>();
            world.SaveState(10);
            diver.Add(new SkydiveLandingHold { StartTick = 10, EndTick = 85 });
            Assert.IsTrue(world.LoadState(10));
            Assert.IsNull(diver.Get<SkydiveLandingHold>(), "저장한 틱엔 멈춤이 없었다");
        }

        [Test]
        public void 닿기_전으로_되감아_다시_돌려도_같은_틱에_같은_멈춤이_걸린다()
        {
            var (_, world, diver) = LandAt(45f, decidesDown: e => false);
            Assert.IsTrue(world.LoadState(9));
            Assert.IsNull(diver.Get<SkydiveLandingHold>(), "닿기 전 상태로 돌아갔다");
            world.Tick(10, 0.02f);
            Assert.AreEqual(10, diver.Get<SkydiveLandingHold>()?.StartTick);
            Assert.AreEqual(85, diver.Get<SkydiveLandingHold>()?.EndTick);
        }

        [Test]
        public void 서버가_멈춘_뒤_충분히_지난_틱에도_안_쓰러졌다고_하면_멈춤을_푼다()
        {
            //  예측이 틀린 경우 — 끝 틱까지 기다리면 스냅마다 되감기가 걸린다(리뷰).
            var e = new Entity("x");
            e.Add(new SkydiveLandingHold { StartTick = 100, EndTick = 175 });
            Assert.IsTrue(SkydiveLandingHold.ReleaseIfServerDenied(e, snapTick: 110, serverDowned: false));
            Assert.IsNull(e.Get<SkydiveLandingHold>());
        }

        [Test]
        public void 서버_착지가_몇_틱_늦을_수_있어_바로는_풀지_않는다()
        {
            var e = new Entity("x");
            e.Add(new SkydiveLandingHold { StartTick = 100, EndTick = 175 });
            Assert.IsFalse(SkydiveLandingHold.ReleaseIfServerDenied(e, snapTick: 105, serverDowned: false), "서버가 몇 틱 늦게 닿는 경우");
            Assert.IsFalse(SkydiveLandingHold.ReleaseIfServerDenied(e, snapTick: 99, serverDowned: false), "멈추기 전 틱의 스냅");
            Assert.IsFalse(SkydiveLandingHold.ReleaseIfServerDenied(e, snapTick: 130, serverDowned: true), "서버가 쓰러뜨렸으면 쓰러짐이 넘겨받는다");
            Assert.IsNotNull(e.Get<SkydiveLandingHold>());
        }

        [Test]
        public void 정하는_몸은_멈춤이_아니라_바로_쓰러진다()
        {
            var (_, _, diver) = LandAt(45f, decidesDown: e => true);
            Assert.IsNotNull(diver.Get<SkydiveDowned>());
            Assert.IsNull(diver.Get<SkydiveLandingHold>());
        }

        [Test]
        public void 이_클라가_정하는_몸은_치명_속도로_닿으면_착지_쓰러짐이_걸린다()
        {
            var (_, _, diver) = LandAt(45f, decidesDown: e => e.Id == "a");
            Assert.IsNotNull(diver.Get<SkydiveDowned>());
        }

        [Test]
        public void 치명_속도로_닿으면_엉덩방아가_아니라_그_틱에_착지_쓰러짐이_걸린다()
        {
            //  반죽은 내 몸 착지 속도 하나로 정해져 클·서가 같은 답을 낸다 — 내 화면이 서버를 기다리지 않는다(스펙 §8).
            var (_, _, diver) = LandAt(45f);
            Assert.Greater(ImpactOfEntity(diver), 30f, "실제로 치명 속도로 닿았다");
            Assert.AreEqual(0, diver.Get<StormState>().StunEndTick, "엉덩방아는 걸지 않는다");
            var downed = diver.Get<SkydiveDowned>();
            Assert.IsNotNull(downed, "닿은 틱에 쓰러짐이 걸려야 한다");
            Assert.AreEqual(SkydiveRespawnCause.Landing, downed.Cause);
            Assert.AreEqual(10, downed.StartTick, "서버와 같은 틱 — 그래야 확정이 와도 장면이 이어진다");
            Assert.AreEqual(10 + 50, downed.EndTick, "1초 = 50틱");
            Assert.AreEqual(Vector3.zero, diver.Get<Velocity>().Linear.ToUnity(), "쓰러지면 멈춘다");
        }

        [Test]
        public void 엉덩방아_속도로_닿으면_쓰러지지_않는다()
        {
            var (_, _, diver) = LandAt(22f);
            Assert.AreEqual(StormHazardKind.HardLanding, diver.Get<StormState>().LastHitKind, "양성 대조 — 실제로 엉덩방아가 났다");
            Assert.IsFalse(diver.Has<SkydiveDowned>());
        }

        [Test]
        public void 결승한_몸은_치명_속도로_닿아도_쓰러지지_않는다()
        {
            var (_, _, diver) = LandAt(45f, d => d.Add(new FinishState { FinishedTick = 5 }));
            Assert.Greater(ImpactOfEntity(diver), 30f, "실제로 치명 속도로 닿았다");
            Assert.IsFalse(diver.Has<SkydiveDowned>());
        }

        [Test]
        public void 다시_떨어지기에_걸리는_몸은_착지로_쓰러지지_않는다()
        {
            //  서버는 다시 떨어지기를 착지보다 먼저 본다 — 별을 놓치고 구름 아래 땅에 세게 닿으면 다시 떨어뜨린다.
            var retries = new RetryField();
            retries.Add(new RetryZone(belowY: 100f, point: new Vector3(0f, 500f, 0f)));
            var (_, _, diver) = LandAt(45f, retries: retries);
            Assert.Greater(ImpactOfEntity(diver), 30f, "실제로 치명 속도로 닿았다");
            Assert.IsFalse(diver.Has<SkydiveDowned>(), "다시 떨어지기는 서버가 순간이동으로 한다");
        }

        [Test]
        public void 다시_떨어지기_표식이_있어도_그_높이_위면_착지로_쓰러진다()
        {
            var retries = new RetryField();
            retries.Add(new RetryZone(belowY: -50f, point: new Vector3(0f, 500f, 0f)));
            var (_, _, diver) = LandAt(45f, retries: retries);
            Assert.IsTrue(diver.Has<SkydiveDowned>());
        }

        static float ImpactOfEntity(Entity e) => e.Get<LandingImpact>().DownwardSpeed;

        [Test]
        public void 출발_전에는_아무도_움직이지_않는다()
        {
            var registry = new EntityRegistry();
            registry.Add(Diver("a"));
            var world = World(registry);
            world.GameplayStartTick = 100;

            world.Tick(10, 0.02f);

            Assert.AreEqual(1000f, HeightOf(registry, "a"), Tolerance);
        }

        [Test]
        public void 바닥에_닿으면_멈추고_접지로_기록된다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 0.3f, 0f).ToNumerics();
            registry.Add(diver);

            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map);
            world.GameplayStartTick = 0;

            for (int t = 0; t < 20; t++) { world.Tick(t, 0.02f); }

            Assert.GreaterOrEqual(HeightOf(registry, "a"), -0.01f, "바닥을 뚫고 내려가면 안 된다");
            Assert.IsTrue(diver.Get<GroundState>().IsGrounded, "바닥에 서 있으면 접지여야 한다");
        }

        [Test]
        public void 발판_위에_서면_스태미나가_찬다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 0.3f, 0f).ToNumerics();
            diver.Get<Stamina>().Current = 0f;
            registry.Add(diver);

            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map);
            world.GameplayStartTick = 0;

            // y=0.3에서 떨어져 바닥에 앉기까지 일곱 틱쯤 걸린다(수렴 가속이라 처음엔 느리다).
            // 1초를 굴리면 그중 40틱 이상이 접지이고, 회복 40/s이므로 30 넘게 차 있어야 한다.
            for (int t = 0; t < 50; t++) { world.Tick(t, 0.02f); }

            Assert.Greater(diver.Get<Stamina>().Current, 20f, "발판 위에서는 스태미나가 차야 한다");
        }

        [Test]
        public void 허공에서는_스태미나가_차지_않는다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<Stamina>().Current = 0f;
            registry.Add(diver);

            var world = World(registry);   // 면이 없는 하늘
            world.GameplayStartTick = 0;

            for (int t = 0; t < 50; t++) { world.Tick(t, 0.02f); }

            Assert.AreEqual(0f, diver.Get<Stamina>().Current, Tolerance, "공중에서는 안 찬다(젤다 규칙)");
        }

        [Test]
        public void 허공에서는_접지가_아니다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            registry.Add(diver);

            var map = new HalfSpaceQuery();
            map.AddGround(0f);   // 1000m 아래 — 이번 틱엔 닿지 않는다
            var world = World(registry, map);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            Assert.IsFalse(diver.Get<GroundState>().IsGrounded);
            Assert.Less(HeightOf(registry, "a"), 1000f, "허공에서는 내려가야 한다");
        }

        [Test]
        public void Simulated가_없으면_굴리지_않는다()
        {
            var registry = new EntityRegistry();
            registry.Add(Diver("a", simulated: false));
            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(1, 0.02f);

            Assert.AreEqual(1000f, HeightOf(registry, "a"), Tolerance);
        }

        [Test]
        public void 캐릭터가_아니면_굴리지_않는다()
        {
            var registry = new EntityRegistry();
            registry.Add(Diver("a", kind: EntityType.Item));
            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(1, 0.02f);

            Assert.AreEqual(1000f, HeightOf(registry, "a"), Tolerance);
        }

        [Test]
        public void 등록_순서를_뒤집어도_결과가_같다()
        {
            // 이 월드가 존재하는 이유가 결정론이다 — 레지스트리 순회 순서는 정해져 있지 않으므로
            // 처리 순서를 id로 고정한다.
            // ⚠️ 지금 이 테스트는 공허하다: 슬라이스 2에는 엔티티 사이의 상호작용이 없어서
            // 정렬을 지워도 통과한다. 슬라이스 3이 몸싸움을 넣는 순간 load-bearing이 된다 —
            // 그때 이 자리가 "정렬이 조용히 사라진 것"을 잡는다.
            float RunWith(string[] order)
            {
                var registry = new EntityRegistry();
                foreach (var id in order) { registry.Add(Diver(id)); }
                var world = World(registry);
                world.GameplayStartTick = 0;
                for (int i = 0; i < 10; i++) { world.Tick(i, 0.02f); }
                return HeightOf(registry, "b");
            }

            Assert.AreEqual(RunWith(new[] { "a", "b", "c" }), RunWith(new[] { "c", "b", "a" }), Tolerance);
        }

        // 자세 문(발밑 여유) 관련 — 슬라이더를 끝까지 민 다이버를 만든다.
        static Entity PosingDiver(string id, float height)
        {
            var e = Diver(id);
            e.Get<GameFramework.World.Transform>().Position = new Vector3(0f, height, 0f).ToNumerics();
            e.Get<InputBuffer>().Current = new InputCommand { Posture = 1f, Glide = false, Posing = true };
            return e;
        }

        [Test]
        public void 착지하면_걷기로_돌아온다()
        {
            var registry = new EntityRegistry();
            var diver = PosingDiver("a", 0.3f);
            diver.Get<MotionState>().Value = SkydiveMotionState.Skydiving;
            registry.Add(diver);
            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map);
            world.GameplayStartTick = 0;

            // 접지는 이동 커널이 틱 끝에 적으므로 한 틱으로는 아직 false다 — 내려앉을 시간을 준다.
            for (int t = 0; t < 20; t++) { world.Tick(t, 0.02f); }

            Assert.AreEqual(SkydiveMotionState.Walking, diver.Get<MotionState>().Value);
        }

        [Test]
        public void 공중에서_별에_닿으면_결승이고_그_뒤로는_펴진_채_내려앉는다()
        {
            //  별 붙잡기(왕국의 눈물 엔딩 오마주) — 월드 한 틱을 실제로 돌려 Detection의 잡기와 다음 틱의 강제 펼침이 이어지는지.
            var registry = new EntityRegistry();
            var diver = FinishingDiver("a");   // y 1000, 발밑은 허공
            registry.Add(diver);
            var stars = new CatchTargetField();
            stars.Add(new CatchTarget(new Vector3(0f, 1000f, 0f), 0f, 0f, 0f, 0f, 0, catchRadius: 6f));
            var world = World(registry, catchTargets: stars);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);
            Assert.IsTrue(Finished(registry, "a"), "접지 없이 공중에서 결승");

            world.Tick(1, 0.02f);
            Assert.IsTrue(diver.Get<Posture>().Gliding, "잡은 뒤엔 입력 없이도 펴진다");
        }

        [Test]
        public void 별이_멀면_공중에서_결승이_아니다()
        {
            var registry = new EntityRegistry();
            var diver = FinishingDiver("a");
            registry.Add(diver);
            var stars = new CatchTargetField();
            stars.Add(new CatchTarget(new Vector3(0f, 600f, 0f), 0f, 0f, 0f, 0f, 0, catchRadius: 6f));
            var world = World(registry, catchTargets: stars);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);
            Assert.IsFalse(Finished(registry, "a"));
            Assert.IsFalse(diver.Get<Posture>().Gliding);
        }

        [Test]
        public void 발밑이_비면_낙하에서_활공으로_들어간다()
        {
            var registry = new EntityRegistry();
            var diver = PosingDiver("a", 500f);   // 발밑이 뻥 뚫려 있다
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            Assert.AreEqual(SkydiveMotionState.Skydiving, diver.Get<MotionState>().Value);
        }

        [Test]
        public void 한_번_활공에_들면_지면이_가까워도_패러세일이_유지된다()
        {
            // 이게 이 설계의 핵심이다. 발밑 여유를 매 틱 보면 착지 직전에 낙하산이 접혀
            // 그대로 처박힌다 — 젤다는 땅에 닿기 직전까지 펼 수 있다.
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 2f, 0f).ToNumerics();
            diver.Get<MotionState>().Value = SkydiveMotionState.Skydiving;   // 이미 들어와 있다
            diver.Get<Posture>().Gliding = true;
            diver.Get<InputBuffer>().Current = new InputCommand { Glide = true, Posing = true };
            registry.Add(diver);
            var map = new HalfSpaceQuery();
            map.AddGround(0f);   // 발밑 2m — 여유(5m)보다 가깝다
            var world = World(registry, map);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            Assert.IsTrue(diver.Get<Posture>().Gliding, "지면이 가깝다고 공중에서 접히면 안 된다");
        }

        [Test]
        public void 발판_위에서_뛰면_자세를_못_잡는다()
        {
            // 선반 위에서 2m 뛰어봐야 발밑이 막혀 있으니 활공에 못 들어간다.
            var registry = new EntityRegistry();
            var diver = PosingDiver("a", 2f);
            registry.Add(diver);
            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            Assert.AreEqual(0f, diver.Get<Posture>().Axis, Tolerance, "발밑이 막혀 있으면 자세가 안 잡힌다");
        }

        [Test]
        public void 발_딛고_있으면_자세를_못_잡는다()
        {
            var registry = new EntityRegistry();
            var diver = PosingDiver("a", 0.3f);
            registry.Add(diver);
            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map);
            world.GameplayStartTick = 0;

            for (int t = 0; t < 40; t++) { world.Tick(t, 0.02f); }

            Assert.AreEqual(0f, diver.Get<Posture>().Axis, Tolerance,
                "서 있는데 슬라이더로 다이브가 되면 안 된다");
        }

        [Test]
        public void 착지하면_패러세일이_저절로_접힌다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 0.3f, 0f).ToNumerics();
            diver.Get<MotionState>().Value = SkydiveMotionState.Skydiving;
            diver.Get<Posture>().Gliding = true;
            diver.Get<InputBuffer>().Current = new InputCommand { Glide = true, Posing = true };
            registry.Add(diver);
            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map);
            world.GameplayStartTick = 0;

            for (int t = 0; t < 40; t++) { world.Tick(t, 0.02f); }

            Assert.IsFalse(diver.Get<Posture>().Gliding, "닿으면 접혀야 한다");
        }

        [Test]
        public void 입력이_자세로_반영된다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<InputBuffer>().Current = new InputCommand { Posture = 1f, Posing = true };
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;

            for (int i = 0; i < 30; i++) { world.Tick(i, 0.02f); }   // 0.6초 > 전환 0.25초

            Assert.AreEqual(1f, diver.Get<Posture>().Axis, 1e-2f);
        }

        [Test]
        public void 서버_기절을_기다리는_남의_몸도_자세_입력은_먹는다()
        {
            //  리뷰 I-2: 기다림이 자세까지 잠그면 남의 패러세일이 예측으로 접혔다가 서버 답에 다시 펴진다(스펙 §8.8).
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<InputBuffer>().Current = new InputCommand { Posture = 1f, Posing = true };
            diver.Add(new StormState { PendingStunStartTick = 0, PendingStunEndTick = 1000 });
            registry.Add(diver);
            var world = World(registry, decidesDown: e => false);
            world.GameplayStartTick = 0;

            for (int i = 0; i < 30; i++) { world.Tick(i, 0.02f); }

            Assert.IsTrue(diver.Get<StormState>().ControlLocked(29), "기다림은 걸려 있다 — 안 걸려서 초록이면 아무것도 안 잰 것");
            Assert.AreEqual(1f, diver.Get<Posture>().Axis, 1e-2f);
        }

        [Test]
        public void 보이는_기절_중엔_자세가_풀린다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<InputBuffer>().Current = new InputCommand { Posture = 1f, Posing = true };
            diver.Add(new StormState { StunEndTick = 1000 });
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;

            for (int i = 0; i < 30; i++) { world.Tick(i, 0.02f); }

            Assert.AreEqual(0f, diver.Get<Posture>().Axis, 1e-2f, "양성 대조 — 기절은 예전처럼 자세를 푼다");
        }

        [Test]
        public void 자세_축은_한_틱에_끝까지_가지_않는다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<InputBuffer>().Current = new InputCommand { Posture = 1f, Posing = true };
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            Assert.Less(diver.Get<Posture>().Axis, 0.5f, "0.02초에 4×0.02=0.08만 움직여야 한다");
            Assert.Greater(diver.Get<Posture>().Axis, 0f);
        }

        [Test]
        public void 되감으면_자세와_스태미나가_그때로_돌아간다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<InputBuffer>().Current = new InputCommand { Posture = 1f, Glide = true, Posing = true };
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);
            world.SaveState(0);
            float axisAt0 = diver.Get<Posture>().Axis;
            bool glidingAt0 = diver.Get<Posture>().Gliding;
            float staminaAt0 = diver.Get<Stamina>().Current;
            diver.Get<Stamina>().Exhausted = true;
            world.SaveState(0);

            for (int i = 1; i <= 20; i++) { world.Tick(i, 0.02f); world.SaveState(i); }
            Assert.AreNotEqual(axisAt0, diver.Get<Posture>().Axis, "20틱 뒤엔 달라져 있어야 한다");
            diver.Get<Stamina>().Exhausted = false;   // 공중에선 탈진이 안 풀리니 직접 바꿔 되감기가 되돌리는지 본다

            Assert.IsTrue(world.LoadState(0));
            // 자세·스태미나 필드(Axis/Gliding/Stamina/Exhausted) 전부를 확인한다 — 두 개만 재면 되감기가 "완전하다"는 주장을 실제로 재는 게 아니다.
            Assert.AreEqual(axisAt0, diver.Get<Posture>().Axis, Tolerance);
            Assert.AreEqual(glidingAt0, diver.Get<Posture>().Gliding);
            Assert.AreEqual(staminaAt0, diver.Get<Stamina>().Current, Tolerance);
            Assert.IsTrue(diver.Get<Stamina>().Exhausted);
        }

        [Test]
        public void 잔고가_0이면_펴라고_해도_안_펴진다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<Stamina>().Current = 0f;
            diver.Get<InputBuffer>().Current = new InputCommand { Glide = true, Posing = true };
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;

            for (int i = 0; i < 10; i++) { world.Tick(i, 0.02f); }

            Assert.IsFalse(diver.Get<Posture>().Gliding);

            //  양성 대조 — 같은 자리에서 잔고만 채우면 바로 펴진다(다른 이유로 못 펴는 게 아니다).
            diver.Get<Stamina>().Current = 100f;
            world.Tick(10, 0.02f);
            Assert.IsTrue(diver.Get<Posture>().Gliding);
        }

        [Test]
        public void 저장된_틱의_자세를_되돌려_읽을_수_있다()
        {
            //  보정 핸들러(SkydiveServerCorrectionHandler)가 "그 틱에 내가 뭘 예측했나"를
            //  서버 스냅과 비교하려면 이 조회가 필요하다.
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<InputBuffer>().Current = new InputCommand { Posture = 1f, Posing = true };
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);
            world.SaveState(0);
            float axisAt0 = diver.Get<Posture>().Axis;

            for (int i = 1; i <= 20; i++) { world.Tick(i, 0.02f); world.SaveState(i); }
            float axisAfterMore = diver.Get<Posture>().Axis;
            Assert.AreNotEqual(axisAt0, axisAfterMore, "20틱 뒤엔 달라져 있어야 한다");

            Assert.IsTrue(world.TryGetSavedPosture(0, diver.Id, out var saved));
            Assert.AreEqual(axisAt0, saved.Axis, Tolerance);
            Assert.AreNotEqual(axisAfterMore, saved.Axis, "돌려준 값이 현재와 달라야 저장된 프레임을 읽은 것");
        }

        [Test]
        public void 저장_안_한_틱을_조회하면_false다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);
            world.SaveState(0);

            Assert.IsFalse(world.TryGetSavedPosture(999, diver.Id, out _));
        }

        [Test]
        public void 없는_엔티티_id를_조회하면_false다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);
            world.SaveState(0);

            Assert.IsFalse(world.TryGetSavedPosture(0, "no-such-entity", out _));
        }

        [Test]
        public void 컴포넌트가_없어도_예외가_나지_않는다()
        {
            var registry = new EntityRegistry();
            var broken = new Entity("broken");
            broken.Add(new EntityKind(EntityType.Character));
            broken.Add(new Simulated());   // Transform/Velocity/Posture 없음
            registry.Add(broken);
            registry.Add(Diver("ok"));
            var world = World(registry);
            world.GameplayStartTick = 0;

            Assert.DoesNotThrow(() => world.Tick(1, 0.02f));
        }

        [Test]
        public void 상승풍_속에서는_천천히_떨어진다()
        {
            var registry = new EntityRegistry();
            registry.Add(Diver("a"));

            var wind = new WindField();
            wind.Add(new WindCylinder(
                new System.Numerics.Vector3(0f, 1000f, 0f), 1000f, 2000f,
                new System.Numerics.Vector3(0f, 14f, 0f)));
            var world = World(registry, wind: wind);
            world.GameplayStartTick = 0;   // 안 정하면 기본값(long.MaxValue)이라 아예 안 떨어진다

            var noWindRegistry = new EntityRegistry();
            noWindRegistry.Add(Diver("a"));
            var noWindWorld = World(noWindRegistry);
            noWindWorld.GameplayStartTick = 0;

            for (long tick = 1; tick <= 100; tick++)
            {
                world.Tick(tick, 0.02f);
                noWindWorld.Tick(tick, 0.02f);
            }

            Assert.That(HeightOf(registry, "a"), Is.GreaterThan(HeightOf(noWindRegistry, "a")),
                        "상승풍을 받은 쪽이 덜 내려가야 한다");
        }

        [Test]
        public void 되감으면_실린_바람도_돌아온다()
        {
            var registry = new EntityRegistry();
            registry.Add(Diver("a"));

            var wind = new WindField();
            wind.Add(new WindCylinder(
                new System.Numerics.Vector3(0f, 1000f, 0f), 1000f, 2000f,
                new System.Numerics.Vector3(9f, 0f, 0f)));
            var world = World(registry, wind: wind);
            world.GameplayStartTick = 0;   // 안 정하면 기본값(long.MaxValue)이라 아예 안 떨어진다

            for (long tick = 1; tick <= 40; tick++)
            {
                world.Tick(tick, 0.02f);
                world.SaveState(tick);
            }
            float atTwenty = registry.Get("a").Get<WindDrift>().Value.X;

            for (long tick = 41; tick <= 80; tick++)
            {
                world.Tick(tick, 0.02f);
                world.SaveState(tick);
            }
            Assert.That(registry.Get("a").Get<WindDrift>().Value.X, Is.Not.EqualTo(atTwenty));

            Assert.IsTrue(world.LoadState(40));

            Assert.AreEqual(atTwenty, registry.Get("a").Get<WindDrift>().Value.X, Tolerance);
        }

        // 되감기가 Value만 담고 Anchor를 빠뜨리면, 볼륨 밖 틱으로 되감았을 때 살아 있는 Anchor가
        // 그 틱의 것과 달라 바람이 빠지는 속도가 어긋난다.
        [Test]
        public void 저장한_바람은_실린_값과_기준을_모두_되돌린다()
        {
            var entity = Diver("a");
            var drift = entity.Get<WindDrift>();
            drift.Value = new Vector3(1f, 2f, 3f).ToNumerics();
            drift.Anchor = new Vector3(0f, 14f, 0f).ToNumerics();

            var snapshot = SkydiveSavedState.Capture(entity);

            drift.Value = new Vector3(9f, 9f, 9f).ToNumerics();
            drift.Anchor = new Vector3(0f, 5f, 0f).ToNumerics();
            snapshot.RestoreTo(entity);

            Assert.AreEqual(1f, drift.Value.X, Tolerance);
            Assert.AreEqual(2f, drift.Value.Y, Tolerance);
            Assert.AreEqual(3f, drift.Value.Z, Tolerance);
            Assert.AreEqual(14f, drift.Anchor.Y, Tolerance);
        }

        /// <summary>
        /// 대자로 떨어지다 바닥에 닿는 틱에만 충격이 남는다. 다음 틱에도 남아 있으면 서 있는 동안
        /// 매 틱 죽으므로, 둘째 단언이 이 테스트의 핵심이다.
        /// </summary>
        [Test]
        public void 접지로_뒤집힌_틱에만_충격_속도가_남는다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            //  한 틱(0.02초)에 대자 속도로 1.2m를 가므로, 2m 위에서 시작하면 두 틱째에 닿는다.
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 2f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -Config().SpreadFallSpeed, 0f).ToNumerics();
            registry.Add(diver);

            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            //  충격 기록만 잰다 — 치명 문턱을 올려 쓰러짐(월드가 거는 반죽)이 몸을 멈추지 않게 한다.
            var world = World(registry, map, config: Config(lethal: 999f, stumble: 998f));
            world.GameplayStartTick = 0;

            //  닿을 때까지 돌린다. 닿은 그 틱의 값을 잡아 둔다.
            float atLanding = 0f;
            int landedAt = -1;
            for (int t = 0; t < 10 && landedAt < 0; t++)
            {
                world.Tick(t, 0.02f);
                if (diver.Get<GroundState>().IsGrounded)
                {
                    landedAt = t;
                    atLanding = ImpactOf(registry, "a");
                }
            }

            Assert.GreaterOrEqual(landedAt, 0, "열 틱 안에 닿지 않았다 — 이 테스트가 아무것도 못 쟀다");
            Assert.That(atLanding, Is.EqualTo(Config().SpreadFallSpeed).Within(1f),
                        "닿은 틱의 충격이 대자 낙하 속도와 달랐다");

            world.Tick(landedAt + 1, 0.02f);
            Assert.IsTrue(diver.Get<GroundState>().IsGrounded, "여전히 서 있어야 한다");
            Assert.That(ImpactOf(registry, "a"), Is.EqualTo(0f).Within(Tolerance),
                        "서 있는 동안에도 값이 남으면 매 틱 죽는다");
        }

        /// <summary>공중을 떨어지는 동안에는 0이다 — "빠르다"가 아니라 "부딪혔다"를 재기 때문.</summary>
        [Test]
        public void 공중에서는_아무리_빨라도_0이다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<Velocity>().Linear = new Vector3(0f, -Config().DiveFallSpeed, 0f).ToNumerics();
            registry.Add(diver);

            var world = World(registry);   // 면이 없는 하늘
            world.GameplayStartTick = 0;

            for (int t = 0; t < 5; t++)
            {
                world.Tick(t, 0.02f);
                Assert.IsFalse(diver.Get<GroundState>().IsGrounded);
                Assert.That(ImpactOf(registry, "a"), Is.EqualTo(0f).Within(Tolerance), $"t={t}");
            }
        }

        /// <summary>
        /// 되감기 재생이 라이브와 같은 값을 낸다 — LandingImpact를 저장 상태에 안 넣기로 한 선택의 근거다.
        /// (스펙 §7.1) 넣지 않아도 매 틱 이동이 다시 계산하므로 같은 답이 나와야 한다.
        /// </summary>
        [Test]
        public void 되감아_다시_돌려도_같은_충격이_나온다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 2f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -Config().SpreadFallSpeed, 0f).ToNumerics();
            registry.Add(diver);

            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);
            world.SaveState(0);
            world.Tick(1, 0.02f);
            float live = ImpactOf(registry, "a");

            world.LoadState(0);
            world.Tick(1, 0.02f);
            Assert.That(ImpactOf(registry, "a"), Is.EqualTo(live).Within(Tolerance),
                        "재생이 라이브와 다른 충격을 냈다 — 저장 상태에서 빠뜨린 것이 있다");
        }

        /// <summary>
        /// 스펙 §2.0. 결승선은 몸 바운드가 선을 지나면 성립하고 착지는 발이 멈춰야 성립하는데,
        /// 대자 60m/s면 한 틱에 1.2m를 가고 몸은 1.8m라 <b>선을 먼저 넘고 한두 틱 뒤에 부딪히는</b>
        /// 순간이 실재한다. 순서만으로는 같은 틱의 죽음밖에 못 막으므로 완주 조건에 접지를 넣는다.
        /// </summary>
        [Test]
        public void 선을_넘어도_접지_전에는_완주가_아니다()
        {
            var registry = new EntityRegistry();
            var diver = FinishingDiver("a");
            //  선(윗면 y=1.5) 아래로 이미 들어와 있지만 아직 바닥(y=0)에 닿지는 않은 자리.
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 1.2f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -Config().SpreadFallSpeed, 0f).ToNumerics();
            registry.Add(diver);

            //  바닥을 훨씬 아래에 둬서 이 틱엔 접지가 안 되게 한다.
            var map = new HalfSpaceQuery();
            map.AddGround(-100f);
            var world = World(registry, map, finish: GroundFinishLine());
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            Assert.IsFalse(diver.Get<GroundState>().IsGrounded, "이 테스트는 공중 상태를 재야 한다");
            Assert.IsFalse(Finished(registry, "a"), "접지 전인데 완주로 잡혔다");
        }

        [Test]
        public void 치명_속도로_접지하면_완주가_아니다()
        {
            var registry = new EntityRegistry();
            var diver = FinishingDiver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 2f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -Config().SpreadFallSpeed, 0f).ToNumerics();
            registry.Add(diver);

            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map, finish: GroundFinishLine());
            world.GameplayStartTick = 0;

            //  착지 틱에서 멈춘다(접지로_뒤집힌_틱에만_충격_속도가_남는다와 같은 이유) — 충격은
            //  접지가 뒤집히는 그 한 틱만 남고 다음 틱엔 0으로 리셋된다(Task 3에서 검증됨). 죽음을
            //  되돌리는 건 서버 전용(스펙 §7)이라 이 공유 시뮬 테스트엔 그 뒤처리가 없다 — 착지 틱을
            //  지나 계속 돌리면 다음 틱엔 치명이 아니게 되어 완주가 잡혀 버린다(실측: 착지+1틱에
            //  Finished=True). 이 테스트가 재려는 것은 "착지 그 순간의 게이트"이므로 거기서 멈춘다.
            int landedAt = -1;
            for (int t = 0; t < 10 && landedAt < 0; t++)
            {
                world.Tick(t, 0.02f);
                if (diver.Get<GroundState>().IsGrounded) { landedAt = t; }
            }

            Assert.GreaterOrEqual(landedAt, 0, "열 틱 안에 닿지 않았다 — 이 테스트가 아무것도 못 쟀다");
            Assert.IsTrue(diver.Get<GroundState>().IsGrounded, "이 테스트는 접지한 상태를 재야 한다");
            Assert.IsFalse(Finished(registry, "a"), "치명 착지인데 완주로 잡혔다");
        }

        /// <summary>
        /// 방지턱이다 — 결승선을 잘못 놓으면 위 두 테스트가 "완주 아님"으로 둘 다 초록이 되어
        /// 아무것도 못 잰다.
        /// </summary>
        [Test]
        public void 안전_속도로_접지하면_완주다()
        {
            var registry = new EntityRegistry();
            var diver = FinishingDiver("a");
            //  바닥 바로 위에서 활공 속도로 내려온다 — 충격이 문턱 아래다.
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 0.3f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -Config().GlideFallSpeed, 0f).ToNumerics();
            diver.Get<Posture>().Gliding = true;
            registry.Add(diver);

            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map, finish: GroundFinishLine());
            world.GameplayStartTick = 0;

            for (int t = 0; t < 10; t++) { world.Tick(t, 0.02f); }

            Assert.IsTrue(diver.Get<GroundState>().IsGrounded);
            Assert.IsTrue(Finished(registry, "a"), "안전하게 내려섰는데 완주가 안 됐다");
        }

        [Test]
        public void 별이_있는_맵에서는_착지해도_완주가_아니다()
        {
            //  별만 결승(사용자 10-07) — 별을 놓치고 땅에 내려서도 결승선이 결승을 주면 별이 무의미해진다.
            var registry = new EntityRegistry();
            var diver = FinishingDiver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 0.3f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -Config().GlideFallSpeed, 0f).ToNumerics();
            diver.Get<Posture>().Gliding = true;
            registry.Add(diver);

            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var stars = new CatchTargetField();
            stars.Add(new CatchTarget(new Vector3(0f, 600f, 0f), 0f, 0f, 0f, 0f, 0, catchRadius: 6f));
            var world = World(registry, map, finish: GroundFinishLine(), catchTargets: stars);
            world.GameplayStartTick = 0;

            for (int t = 0; t < 10; t++) { world.Tick(t, 0.02f); }

            Assert.IsTrue(diver.Get<GroundState>().IsGrounded);
            Assert.IsFalse(Finished(registry, "a"), "별 맵인데 착지로 완주됐다");
        }

        //  문 자세는 틱의 순수 함수라(스펙 §2.3), 그 판이 틱의 어느 지점에서 서느냐가 곧
        //  "누가 그 자세를 보느냐"다. 클라 뷰가 프레임 사이에 패널을 소수 틱 자세로 옮겨 두므로,
        //  틱이 그것을 덮기 전에 도는 질의는 클라에만 있는 자세를 보게 된다.
        [Test]
        public void 발밑_여유를_재기_전에_문이_이_틱_자세로_선다()
        {
            var door = MakeDoor();
            door.Pose(999);   // 뷰가 프레임 사이에 남겨 둔 자세

            var doors = new DoorField();
            doors.Add(door);
            var probe = new PanelPoseAtRaycast(door);

            var registry = new EntityRegistry();
            registry.Add(Diver("a"));
            var world = World(registry, probe, doors: doors);
            world.GameplayStartTick = 0;

            world.Tick(12, 0.02f);

            Assert.IsTrue(probe.Sampled, "발밑 여유 레이가 안 불렸다 — 이 테스트가 아무것도 못 잰다");
            door.Pose(12);
            Assert.AreEqual(door.PanelA.localPosition.x, probe.PanelX, Tolerance);
        }

        //  출발 전에도 문은 돈다 — 여기서 안 세우면 뷰가 옮겨 둔 자세가 출발 순간까지 남는다.
        [Test]
        public void 출발_전에도_문은_이_틱_자세로_선다()
        {
            var door = MakeDoor();
            door.Pose(999);

            var doors = new DoorField();
            doors.Add(door);

            var registry = new EntityRegistry();
            registry.Add(Diver("a"));
            var world = World(registry, doors: doors);
            world.GameplayStartTick = 100;

            world.Tick(12, 0.02f);
            float posed = door.PanelA.localPosition.x;

            door.Pose(12);
            Assert.AreEqual(door.PanelA.localPosition.x, posed, Tolerance);
        }

        //  엔진 겹침 질의가 방금 옮긴 트랜스폼을 보게 한다(실제 브리지가 하는 일만).
        sealed class SyncingBridge : GameFramework.World.IMotionBridge
        {
            public void SyncTransforms() => Physics.SyncTransforms();
            public System.Numerics.Vector3 Depenetrate(Entity entity) => System.Numerics.Vector3.Zero;
            public void Separate(Entity entity) { }
            public void PushMotion(Entity entity) { }
        }

        [Test]
        public void 도는_원판_위에_서_있으면_원판과_같이_돈다()
        {
            //  사용자 10-09 — 발밑만 미끄러지면 얼음판처럼 보인다. 진짜 콜라이더·진짜 레이로 잰다.
            var root = new GameObject("Spinner");
            doorRoots.Add(root);
            var spinner = root.AddComponent<SpinnerVolume>();
            spinner.DegreesPerTick = 1f;
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.transform.SetParent(root.transform, false);
            plate.transform.localPosition = new Vector3(0f, -0.5f, 0f);   // 윗면 y 0
            plate.transform.localScale = new Vector3(40f, 1f, 40f);
            var obstacles = new ObstacleField();
            obstacles.Add(spinner);

            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(10f, 0f, 0f).ToNumerics();
            diver.Get<GroundState>().IsGrounded = true;
            diver.Get<MotionState>().Value = SkydiveMotionState.Walking;
            registry.Add(diver);
            var world = World(registry, new GameFramework.Physics.UnityCollisionQuery(), obstacles: obstacles, motionBridge: new SyncingBridge());
            world.GameplayStartTick = 0;

            for (int t = 1; t <= 30; t++) { world.Tick(t, 0.02f); }

            //  30틱에 30도. 판 중심에서 10m 떨어져 있었으니 같은 반지름으로 30도 돌아 있어야 한다.
            Vector3 p = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Vector3 expected = Quaternion.Euler(0f, 30f, 0f) * new Vector3(10f, 0f, 0f);
            Assert.IsTrue(diver.Get<GroundState>().IsGrounded, "판 위에 서 있어야 이 테스트가 잰다");
            Assert.AreEqual(10f, new Vector2(p.x, p.z).magnitude, 0.3f, "반지름이 유지된다");
            Assert.Less(Vector3.Angle(new Vector3(p.x, 0f, p.z), expected), 2f, $"판과 같이 돌아야 한다 — 지금 {p}");
        }

        [Test]
        public void 도는_방향으로_걸어_틈으로_내려서도_모서리에_끼지_않고_떨어진다()
        {
            //  사용자 10-09: 시계 방향으로 도는 원판에서 시계 방향으로 걸어 내려서면 껴 버린다(반대로 걸으면 내려가진다).
            //  내려선 몸이 원판 속도를 안 이어받아, 뒤따라 도는 모서리(반지름 15m에서 초속 7.9m)가 걷는 몸(초속 4m)을 덮쳤다.
            var root = new GameObject("Spinner");
            doorRoots.Add(root);
            var spinner = root.AddComponent<SpinnerVolume>();
            spinner.DegreesPerTick = 0.6f;   // 위에서 보면 시계 방향 — x>0 쪽 판은 -z로 간다
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);   // 절반짜리 판: z 0~20, 나머지 반은 틈
            plate.transform.SetParent(root.transform, false);
            plate.transform.localPosition = new Vector3(0f, -1.5f, 10f);   // 윗면 y 0, 두께 3
            plate.transform.localScale = new Vector3(40f, 3f, 20f);
            var obstacles = new ObstacleField();
            obstacles.Add(spinner);

            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(15f, 0f, 1f).ToNumerics();
            diver.Get<GroundState>().IsGrounded = true;
            diver.Get<MotionState>().Value = SkydiveMotionState.Walking;
            diver.Get<InputBuffer>().Current = new InputCommand { Vertical = -1f };   // 판이 가는 쪽(-z)으로 걷는다
            //  진짜 몸·진짜 밀어내기 — 모서리가 몸을 덮치면 밖으로 미는 단계까지 실제 게임과 같은 길로.
            diver.Add(new GameFramework.World.CapsuleShape(Config().BodyRadius, Config().BodyHeight));
            diver.Add(new GameFramework.World.PhysicsConfig(GameFramework.World.BodyKind.Kinematic, freezeRotation: true, isTrigger: false));
            var bodyGo = new GameObject("DiverBody");
            doorRoots.Add(bodyGo);
            diver.Add<GameFramework.World.PhysicsBody>(PhysicsBodyFactory.Create(bodyGo, diver));
            registry.Add(diver);
            int env = LayerMask.GetMask("Default");
            var world = World(registry, new GameFramework.Physics.UnityCollisionQuery(), obstacles: obstacles,
                              motionBridge: new MotionBridge(env, LayerMask.GetMask("Character"), 1f), layerMask: env);
            world.GameplayStartTick = 0;

            for (int t = 1; t <= 150; t++) { world.Tick(t, 0.02f); }

            Assert.Less(diver.Get<GameFramework.World.Transform>().Position.Y, -4f,
                $"3초 뒤엔 판(두께 3) 아래로 빠져 있어야 한다 — 지금 {diver.Get<GameFramework.World.Transform>().Position}");
        }

        [Test]
        public void 몸_가운데가_틈_위에_있고_가장자리만_판에_걸쳐도_같이_돌아_결국_떨어진다()
        {
            //  10-09 실측: 도는 방향으로 걸으면 몸 가운데는 틈 위·가장자리만 판 모서리에 걸친 채 접지가 유지됐다.
            //  발밑 판을 가운데 레이로만 찾아 실어 나르기가 빠졌고, 모서리가 걷는 속도와 비슷하게 같이 돌아 영영 안 떨어졌다.
            var root = new GameObject("Spinner");
            doorRoots.Add(root);
            var spinner = root.AddComponent<SpinnerVolume>();
            spinner.DegreesPerTick = 0.458f;   // 반지름 10에서 초속 4m — 걷는 속도와 같다
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.transform.SetParent(root.transform, false);
            plate.transform.localPosition = new Vector3(0f, -1.5f, 10f);   // z 0~20, 윗면 y 0
            plate.transform.localScale = new Vector3(40f, 3f, 20f);
            var obstacles = new ObstacleField();
            obstacles.Add(spinner);

            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(10f, 0f, -0.2f).ToNumerics();   // 가운데는 틈, 가장자리(0.4)는 판
            diver.Get<GroundState>().IsGrounded = true;
            diver.Get<MotionState>().Value = SkydiveMotionState.Walking;
            diver.Get<InputBuffer>().Current = new InputCommand { Vertical = -1f };
            diver.Add(new GameFramework.World.CapsuleShape(Config().BodyRadius, Config().BodyHeight));
            diver.Add(new GameFramework.World.PhysicsConfig(GameFramework.World.BodyKind.Kinematic, freezeRotation: true, isTrigger: false));
            var bodyGo = new GameObject("DiverBody");
            doorRoots.Add(bodyGo);
            diver.Add<GameFramework.World.PhysicsBody>(PhysicsBodyFactory.Create(bodyGo, diver));
            registry.Add(diver);
            int env = LayerMask.GetMask("Default");
            var world = World(registry, new GameFramework.Physics.UnityCollisionQuery(), obstacles: obstacles,
                              motionBridge: new MotionBridge(env, LayerMask.GetMask("Character"), 1f), layerMask: env);
            world.GameplayStartTick = 0;

            for (int t = 1; t <= 150; t++) { world.Tick(t, 0.02f); }

            Assert.Less(diver.Get<GameFramework.World.Transform>().Position.Y, -4f,
                $"모서리에 걸친 채 버티면 안 된다 — 지금 {diver.Get<GameFramework.World.Transform>().Position}");
        }

        [TestCase(29f)]   // 실측 자리 — 모서리 초속 15m
        [TestCase(55f)]   // 원판 가장자리 — 초속 29m, 가장 빠른 곳
        public void 빠르게_도는_판_모서리에서_도는_방향으로_내려서도_판_위로_도로_밀려_올라가지_않는다(float radius)
        {
            //  10-09 실측: Disc_760(틱당 0.6도) 반지름 29m — 모서리가 초속 15m로 돈다. 걷는 몸(초속 4m)이 내려서면
            //  뒤따라 온 모서리가 덮쳐 판 위로 도로 밀어 올려 영영 못 내려갔다.
            var root = new GameObject("Spinner");
            doorRoots.Add(root);
            var spinner = root.AddComponent<SpinnerVolume>();
            spinner.DegreesPerTick = 0.6f;
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.transform.SetParent(root.transform, false);
            plate.transform.localPosition = new Vector3(0f, -1.5f, 30f);   // z 0~60, 윗면 y 0, 두께 3
            plate.transform.localScale = new Vector3(120f, 3f, 60f);
            var obstacles = new ObstacleField();
            obstacles.Add(spinner);

            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(radius, 0f, 1f).ToNumerics();
            diver.Get<GroundState>().IsGrounded = true;
            diver.Get<MotionState>().Value = SkydiveMotionState.Walking;
            diver.Get<InputBuffer>().Current = new InputCommand { Vertical = -1f };   // 판이 가는 쪽(-z)으로 걷는다
            diver.Add(new GameFramework.World.CapsuleShape(Config().BodyRadius, Config().BodyHeight));
            diver.Add(new GameFramework.World.PhysicsConfig(GameFramework.World.BodyKind.Kinematic, freezeRotation: true, isTrigger: false));
            var bodyGo = new GameObject("DiverBody");
            doorRoots.Add(bodyGo);
            diver.Add<GameFramework.World.PhysicsBody>(PhysicsBodyFactory.Create(bodyGo, diver));
            registry.Add(diver);
            int env = LayerMask.GetMask("Default");
            var world = World(registry, new GameFramework.Physics.UnityCollisionQuery(), obstacles: obstacles,
                              motionBridge: new MotionBridge(env, LayerMask.GetMask("Character"), 1f), layerMask: env);
            world.GameplayStartTick = 0;

            for (int t = 1; t <= 150; t++) { world.Tick(t, 0.02f); }

            Assert.Less(diver.Get<GameFramework.World.Transform>().Position.Y, -4f,
                $"3초 걸었으면 판 아래로 빠져 있어야 한다 — 지금 {diver.Get<GameFramework.World.Transform>().Position}");
        }

        //  ---- 판 실어 나르기 공용 도우미: 진짜 콜라이더·진짜 몸·진짜 밀어내기 ----

        UnityEngine.Transform SpinningPlate(float degreesPerTick, Vector3 plateCenter, Vector3 plateSize, ObstacleField obstacles)
        {
            var root = new GameObject("Spinner");
            doorRoots.Add(root);
            var spinner = root.AddComponent<SpinnerVolume>();
            spinner.DegreesPerTick = degreesPerTick;
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.transform.SetParent(root.transform, false);
            plate.transform.localPosition = plateCenter;
            plate.transform.localScale = plateSize;
            obstacles.Add(spinner);
            return root.transform;
        }

        Entity StandingDiver(string id, Vector3 position, InputCommand input)
        {
            var diver = Diver(id);
            diver.Get<GameFramework.World.Transform>().Position = position.ToNumerics();
            diver.Get<GroundState>().IsGrounded = true;
            diver.Get<MotionState>().Value = SkydiveMotionState.Walking;
            diver.Get<InputBuffer>().Current = input;
            diver.Add(new GameFramework.World.CapsuleShape(Config().BodyRadius, Config().BodyHeight));
            diver.Add(new GameFramework.World.PhysicsConfig(GameFramework.World.BodyKind.Kinematic, freezeRotation: true, isTrigger: false));
            var bodyGo = new GameObject("DiverBody");
            doorRoots.Add(bodyGo);
            diver.Add<GameFramework.World.PhysicsBody>(PhysicsBodyFactory.Create(bodyGo, diver));
            return diver;
        }

        SkydiveWorld RealWorld(EntityRegistry registry, ObstacleField obstacles, DoorField doors = null, SkydiveConfig? config = null,
                               System.Predicate<Entity> decidesDown = null)
        {
            int env = LayerMask.GetMask("Default");
            var world = World(registry, new GameFramework.Physics.UnityCollisionQuery(), doors: doors, obstacles: obstacles, config: config,
                              motionBridge: new MotionBridge(env, LayerMask.GetMask("Character"), 1f), layerMask: env,
                              decidesDown: decidesDown);
            world.GameplayStartTick = 0;
            return world;
        }

        [Test]
        public void 도는_판에서_뛰었다가_같은_판에_내려앉아도_판_위에서_미끄러지지_않는다()
        {
            //  리뷰 1차 Critical: 뛰는 틱에 판 속도를 이어받고, 다시 내려앉으면 판이 또 옮겨 줘 판 속도가 두 번 들어갔다.
            var obstacles = new ObstacleField();
            UnityEngine.Transform plate = SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles);
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(29f, 0f, 0f), new InputCommand { Jump = true });
            //  판과 같이 돌던 사람으로 시작한다(속도는 세계 기준 — 판 속도).
            var spinner = plate.GetComponent<SpinnerVolume>();
            Matrix4x4 firstStep = spinner.WorldAt(1) * spinner.WorldAt(0).inverse;
            diver.Get<Velocity>().Linear = ((firstStep.MultiplyPoint3x4(new Vector3(29f, 0f, 0f)) - new Vector3(29f, 0f, 0f)) / 0.02f).ToNumerics();
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            bool leftGround = false;
            long landed = -1;
            for (int t = 1; t <= 400 && landed < 0; t++)
            {
                world.Tick(t, 0.02f);
                diver.Get<InputBuffer>().Current = new InputCommand();
                bool grounded = diver.Get<GroundState>().IsGrounded;
                if (grounded == false) { leftGround = true; }
                else if (leftGround) { landed = t; }
            }
            Assert.IsTrue(landed > 0, "뛰었다가 다시 내려앉아야 이 테스트가 잰다");

            Vector3 atLanding = plate.InverseTransformPoint(diver.Get<GameFramework.World.Transform>().Position.ToUnity());
            for (long t = landed + 1; t <= landed + 10; t++) { world.Tick(t, 0.02f); }
            Vector3 after = plate.InverseTransformPoint(diver.Get<GameFramework.World.Transform>().Position.ToUnity());

            Assert.Less(Vector3.Distance(atLanding, after), 0.5f, $"판 기준으로 {Vector3.Distance(atLanding, after):F2}m 미끄러졌다");
        }

        [Test]
        public void 도는_판에_엉덩방아로_내려앉으면_잠긴_동안_판_위_제자리에_있다()
        {
            //  엉덩방아의 "제자리"는 발밑 땅 기준이다. 세계 기준으로 멈추면 다음 틱부터 판에 실리며 그만큼 뒤로 밀린다.
            var obstacles = new ObstacleField();
            UnityEngine.Transform plate = SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles);
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(29f, 22f * 0.02f * 0.5f, 0f), new InputCommand());
            diver.Get<GroundState>().IsGrounded = false;
            diver.Get<MotionState>().Value = SkydiveMotionState.Falling;
            diver.Get<Velocity>().Linear = new Vector3(0f, -22f, 0f).ToNumerics();
            diver.Add(new StormState());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles, config: Config(lethal: 30f, stumble: 18f));

            world.Tick(1, 0.02f);
            Assert.AreEqual(StormHazardKind.HardLanding, diver.Get<StormState>().LastHitKind, "이 틱에 엉덩방아로 닿아야 이 시험이 잰다");
            Vector3 atLanding = plate.InverseTransformPoint(diver.Get<GameFramework.World.Transform>().Position.ToUnity());
            for (long t = 2; t <= 20; t++) { world.Tick(t, 0.02f); }
            Assert.IsTrue(diver.Get<StormState>().ControlLocked(20), "아직 잠긴 동안을 잰다");
            Vector3 after = plate.InverseTransformPoint(diver.Get<GameFramework.World.Transform>().Position.ToUnity());

            Assert.Less(Vector3.Distance(atLanding, after), 0.05f, $"판 기준으로 {Vector3.Distance(atLanding, after):F2}m 밀렸다");
        }

        //  반죽이 된 몸은 이동·충돌에서 빠지지만, 밟고 있던 판에는 계속 실려 간다.
        //  안 실리면 판(태풍의 눈 섬·집·통나무)이 몸 밑에서 오르내리고 돌아 반죽이 땅에 묻히거나 허공에 뜬다(12-18 실측).
        [Test]
        public void 도는_판에서_반죽이_되면_판에_실려_간다()
        {
            var obstacles = new ObstacleField();
            UnityEngine.Transform plate = SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles);
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(29f, 0f, 0f), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            world.Tick(1, 0.02f);
            SkydiveDown.Begin(diver, SkydiveRespawnCause.Landing, 1, 0.02f, Config());
            Vector3 worldAtDown = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Vector3 atDown = plate.InverseTransformPoint(worldAtDown);
            for (long t = 2; t <= 30; t++) { world.Tick(t, 0.02f); }
            Assert.IsTrue(diver.Has<SkydiveDowned>(), "쓰러진 동안을 잰다");
            Vector3 worldAfter = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Vector3 after = plate.InverseTransformPoint(worldAfter);

            Assert.Greater(Vector3.Distance(worldAtDown, worldAfter), 3f, "판이 돌았으니 세계 기준으로는 옮겨졌어야 한다");
            Assert.Less(Vector3.Distance(atDown, after), 0.05f, $"판 기준으로 {Vector3.Distance(atDown, after):F2}m 어긋났다");
        }

        UnityEngine.Transform StormPlank(StormBodyMotion motion, Vector3 size, ObstacleField obstacles)
        {
            var root = new GameObject("Plank");
            doorRoots.Add(root);
            var volume = root.AddComponent<StormBodyVolume>();
            volume.Motion = motion;
            volume.Parts = new StormBodyPart[0];
            var box = new GameObject("Part");
            box.transform.SetParent(root.transform, false);
            box.AddComponent<BoxCollider>().size = size;
            volume.Pose(0);
            obstacles.Add(volume);
            return root.transform;
        }

        [Test]
        public void 오르내리는_섬_위_반죽은_땅에_묻히지도_뜨지도_않는다()
        {
            var obstacles = new ObstacleField();
            var motion = new StormBodyMotion { Y = -1.5f, Bob = 2f, BobPeriod = 40 };
            UnityEngine.Transform plank = StormPlank(motion, new Vector3(40f, 3f, 40f), obstacles);
            float top0 = motion.WorldAt(0).GetPosition().y + 1.5f;
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(5f, top0, 0f), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            world.Tick(1, 0.02f);
            SkydiveDown.Begin(diver, SkydiveRespawnCause.Landing, 1, 0.02f, Config());
            float worst = 0f, moved = 0f;
            float y0 = diver.Get<GameFramework.World.Transform>().Position.Y;
            for (long t = 2; t <= 40; t++)
            {
                world.Tick(t, 0.02f);
                float top = motion.WorldAt(t).GetPosition().y + 1.5f;
                float y = diver.Get<GameFramework.World.Transform>().Position.Y;
                worst = Mathf.Max(worst, Mathf.Abs(y - top));
                moved = Mathf.Max(moved, Mathf.Abs(y - y0));
            }
            Assert.Greater(moved, 1f, "섬이 오르내렸으니 몸도 같이 오르내렸어야 한다");
            Assert.Less(worst, 0.06f, $"섬 윗면과 최대 {worst:F2}m 어긋났다");
        }

        //  굴러 넘어가는 거목(StormBodyLayout.AddTrees)처럼 판이 뒤집혀도, 반죽은 판에 매달려 같이 돌지 않는다.
        [Test]
        public void 굴러_넘어가는_판_위_반죽은_묻히거나_허공에_멈추지_않는다()
        {
            var obstacles = new ObstacleField();
            var motion = new StormBodyMotion { Y = -0.5f, RollDegreesPerTick = 3f };
            StormPlank(motion, new Vector3(12f, 1f, 6f), obstacles);
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(2f, 0f, 0f), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            world.Tick(1, 0.02f);
            SkydiveDown.Begin(diver, SkydiveRespawnCause.Landing, 1, 0.02f, Config());
            int mask = LayerMask.GetMask("Default");
            float previousY = diver.Get<GameFramework.World.Transform>().Position.Y;
            for (long t = 2; t <= 61; t++)
            {
                world.Tick(t, 0.02f);
                Vector3 feet = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
                float r = Config().BodyRadius;
                bool inside = Physics.CheckSphere(feet + Vector3.up * r, r * 0.8f, mask);
                Assert.IsFalse(inside, $"틱 {t}: 반죽이 판 속에 묻혔다 — 발 {feet}");
                //  발밑이 비었으면 떨어지는 중이어야 한다 — 허공에 멈춰 있으면 지나가는 판이 몸을 뚫고 지나간다.
                bool resting = Physics.SphereCast(feet + Vector3.up * (r + 0.1f), r, Vector3.down, out _, 0.15f, mask);
                Assert.IsTrue(resting || feet.y < previousY - 1e-4f, $"틱 {t}: 발밑이 빈 채 허공에 멈춰 있다 — 발 {feet}");
                previousY = feet.y;
            }
        }

        //  옆으로 지나가는 물체: 반지름 50m 궤도를 돈다 — 틱 0에 (50, y, 0)에서 +z로 간다.
        (Entity diver, StormState state) ImpactScene(float mass, float metersPerSecond, out SkydiveWorld world,
                                                     System.Predicate<Entity> decidesDown = null)
        {
            var obstacles = new ObstacleField();
            var floor = new GameObject("Floor");
            doorRoots.Add(floor);
            floor.AddComponent<BoxCollider>().size = new Vector3(400f, 1f, 400f);
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            float degreesPerTick = metersPerSecond * 0.02f / 50f * Mathf.Rad2Deg;
            var motion = new StormBodyMotion { OrbitRadius = 50f, OpenRadius = 50f, DegreesPerTick = degreesPerTick, Y = 1.6f,
                                               YawDegreesPerTick = -degreesPerTick };
            StormPlank(motion, new Vector3(2f, 3f, 2f), obstacles).GetComponent<StormBodyVolume>().Mass = mass;
            var registry = new EntityRegistry();
            var d = StandingDiver("a", new Vector3(50f, 0f, 2.6f), new InputCommand());
            d.Add(new StormState());
            registry.Add(d);
            world = RealWorld(registry, obstacles, decidesDown: decidesDown);
            return (d, d.Get<StormState>());
        }

        [Test]
        public void 정하지_않는_몸은_물체에_맞아_튕기기만_하고_기절은_서버를_기다린다()
        {
            //  튕겨 나가는 움직임은 예측하고, 눈에 띄는 기절(쾅·빙글)은 서버 값이 와야 보인다(스펙 §8.8).
            var (diver, state) = ImpactScene(400f, 20f, out SkydiveWorld world, decidesDown: e => false);
            float fastest = 0f;
            for (long t = 1; t <= 12; t++)
            {
                world.Tick(t, 0.02f);
                fastest = Mathf.Max(fastest, diver.Get<Velocity>().Linear.Z);
            }
            Assert.Greater(fastest, 15f, "튕겨 나가는 움직임은 그대로 예측한다");
            Assert.AreEqual(0, state.StunEndTick, "기절은 서버 값으로만");
            Assert.AreEqual(StormHazardKind.None, state.LastHitKind, "\"쾅!\"도 서버 값으로만");
            Assert.Greater(state.PendingStunEndTick, 0, "보이지 않는 조작 잠금은 건다");
        }

        [Test]
        public void 무거운_물체가_옆에서_세게_치면_튕겨_나가며_기절한다()
        {
            var (diver, state) = ImpactScene(400f, 20f, out SkydiveWorld world);
            float fastest = 0f;
            for (long t = 1; t <= 12; t++)
            {
                world.Tick(t, 0.02f);
                fastest = Mathf.Max(fastest, diver.Get<Velocity>().Linear.Z);
            }
            Assert.AreEqual(StormHazardKind.MovingImpact, state.LastHitKind);
            Assert.Greater(fastest, 15f, "물체가 가던 쪽으로 세게 튕겨 나가야 한다");
            Assert.Greater(state.StunEndTick, state.LastHitTick, "세게 맞았으니 잠깐 기절");
        }

        [Test]
        public void 가벼운_물체에_맞으면_밀리기만_하고_반응이_없다()
        {
            var (diver, state) = ImpactScene(1f, 20f, out SkydiveWorld world);
            float fastest = 0f;
            for (long t = 1; t <= 12; t++)
            {
                world.Tick(t, 0.02f);
                fastest = Mathf.Max(fastest, diver.Get<Velocity>().Linear.Z);
            }
            Assert.AreEqual(StormHazardKind.None, state.LastHitKind);
            Assert.Less(fastest, 3f);
            Assert.AreEqual(0, state.StunEndTick);
        }

        [Test]
        public void 무거운_물체가_천천히_밀면_밀리기만_한다()
        {
            var (diver, state) = ImpactScene(400f, 2f, out SkydiveWorld world);
            for (long t = 1; t <= 60; t++)
            {
                world.Tick(t, 0.02f);
            }
            Assert.AreEqual(StormHazardKind.None, state.LastHitKind);
        }

        [Test]
        public void 올라오는_섬에_빠르게_떨어져도_튕겨_오르지_않는다()
        {
            //  리뷰 Critical: 섬이 몸 속으로 올라온 틱에 낙하 속도가 세기에 들어가 위로 30m/s 튕겼다.
            var obstacles = new ObstacleField();
            var motion = new StormBodyMotion { Y = -1f, Bob = 2f, BobPeriod = 100, Phase = -2f };   //  최대 약 6m/s, 틱 0 근처에서 오르는 중
            StormPlank(motion, new Vector3(20f, 2f, 20f), obstacles).GetComponent<StormBodyVolume>().Mass = 20000f;
            //  틱 1은 오르는 중 — 윗면보다 3cm 아래(섬이 몸 속으로 막 올라온 자리)에 둔다.
            float top = motion.WorldAt(1).GetPosition().y + 1f;
            Assert.Greater(motion.WorldAt(1).GetPosition().y, motion.WorldAt(0).GetPosition().y, "틱 1에 섬이 올라오고 있어야 한다");
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, top - 0.03f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -60f, 0f).ToNumerics();
            diver.Add(new GameFramework.World.CapsuleShape(Config().BodyRadius, Config().BodyHeight));
            diver.Add(new GameFramework.World.PhysicsConfig(GameFramework.World.BodyKind.Kinematic, freezeRotation: true, isTrigger: false));
            var bodyGo = new GameObject("DiverBody");
            doorRoots.Add(bodyGo);
            diver.Add<GameFramework.World.PhysicsBody>(PhysicsBodyFactory.Create(bodyGo, diver));
            diver.Add(new StormState());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            world.Tick(1, 0.02f);
            Assert.AreNotEqual(StormHazardKind.MovingImpact, diver.Get<StormState>().LastHitKind);
            Assert.Less(diver.Get<Velocity>().Linear.Y, 5f, "위로 튕겨 오르면 안 된다");
        }

        [Test]
        public void 움직이는_물체에_밀려_벽에_끼어도_한_번만_맞는다()
        {
            //  리뷰 Important: 끼어 있는 동안 쿨다운이 풀릴 때마다 다시 맞아 기절이 끝없이 이어졌다.
            var (diver, state) = ImpactScene(400f, 20f, out SkydiveWorld world);
            var wall = new GameObject("Wall");
            doorRoots.Add(wall);
            wall.AddComponent<BoxCollider>().size = new Vector3(10f, 10f, 1f);
            wall.transform.position = new Vector3(50f, 3f, 3.6f);
            var hits = new System.Collections.Generic.HashSet<long>();
            for (long t = 1; t <= 120; t++)
            {
                world.Tick(t, 0.02f);
                if (state.LastHitKind == StormHazardKind.MovingImpact)
                {
                    hits.Add(state.LastHitTick);
                }
            }
            Assert.AreEqual(1, hits.Count, $"맞은 틱: {string.Join(",", hits)}");
        }

        [Test]
        public void 판에_맞아_튕겨_나가는_것을_되감아_다시_돌려도_같다()
        {
            var (diver, state) = ImpactScene(400f, 20f, out SkydiveWorld world);
            world.SaveState(0);
            for (long t = 1; t <= 12; t++)
            {
                world.Tick(t, 0.02f);
                world.SaveState(t);
            }
            Vector3 live = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            long liveStun = state.StunEndTick;
            world.LoadState(0);
            for (long t = 1; t <= 12; t++)
            {
                world.Tick(t, 0.02f);
            }
            Assert.Less(Vector3.Distance(live, diver.Get<GameFramework.World.Transform>().Position.ToUnity()), 1e-3f);
            Assert.AreEqual(liveStun, diver.Get<StormState>().StunEndTick);
        }

        [Test]
        public void 판에_실려_가는_반죽을_되감아_다시_돌려도_같다()
        {
            var obstacles = new ObstacleField();
            SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles);
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(29f, 0f, 0f), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            world.Tick(1, 0.02f);
            SkydiveDown.Begin(diver, SkydiveRespawnCause.Landing, 1, 0.02f, Config());
            world.SaveState(1);
            for (long t = 2; t <= 12; t++) { world.Tick(t, 0.02f); world.SaveState(t); }
            Vector3 live = diver.Get<GameFramework.World.Transform>().Position.ToUnity();

            Assert.IsTrue(world.LoadState(1));
            for (long t = 2; t <= 12; t++) { world.Tick(t, 0.02f); }
            Assert.AreEqual(0f, Vector3.Distance(live, diver.Get<GameFramework.World.Transform>().Position.ToUnity()), 1e-3f);
        }

        [Test]
        public void 도는_판_위_엉덩방아를_되감아_다시_돌려도_같다()
        {
            //  판 위 엉덩방아는 저장되지 않는 값(올라탄 판, 발밑 땅 속도)을 매 틱 다시 구해 쓴다 — 되감아도 같아야 한다.
            var obstacles = new ObstacleField();
            SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles);
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(29f, 22f * 0.02f * 3.5f, 0f), new InputCommand());
            diver.Get<GroundState>().IsGrounded = false;
            diver.Get<MotionState>().Value = SkydiveMotionState.Falling;
            diver.Get<Velocity>().Linear = new Vector3(0f, -22f, 0f).ToNumerics();
            diver.Add(new StormState());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles, config: Config(lethal: 30f, stumble: 18f));

            world.SaveState(0);
            for (long t = 1; t <= 12; t++) { world.Tick(t, 0.02f); world.SaveState(t); }
            var storm = diver.Get<StormState>();
            Assert.AreEqual(StormHazardKind.HardLanding, storm.LastHitKind, "라이브에서 판 위 엉덩방아가 났다");
            long endTick = storm.StunEndTick;
            Vector3 position = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Vector3 velocity = diver.Get<Velocity>().Linear.ToUnity();

            Assert.IsTrue(world.LoadState(0));
            for (long t = 1; t <= 12; t++) { world.Tick(t, 0.02f); }
            Assert.AreEqual(endTick, diver.Get<StormState>().StunEndTick);
            Assert.AreEqual(0f, Vector3.Distance(position, diver.Get<GameFramework.World.Transform>().Position.ToUnity()), 1e-3f, "자리");
            Assert.AreEqual(0f, Vector3.Distance(velocity, diver.Get<Velocity>().Linear.ToUnity()), 1e-3f, "속도");
        }

        //  판 경계: 고정 바닥과 도는 판이 맞붙은 곳에 엉덩방아로 내려앉는다. 발밑은 아래로 쓸어 본 공(몸 반지름)이
        //  처음 닿은 땅이다 — 공의 가장 낮은 점이 몸 가운데 축 위라, 높이가 같으면 가운데 아래 땅이 먼저 닿는다.
        //  판 턱이 그보다 높아 몸이 실제로 얹혀 있을 때만 판이 잡힌다(그땐 판에 실리는 게 맞다).
        //  (가운데가 이음매 바로 위면 두 땅이 같은 거리라 어느 쪽인지는 물리 엔진 순서에 맡긴다 — 여기선 재지 않는다.)
        Entity LandAtPlateEdge(float x, float plateRaise = 0f)
        {
            var obstacles = new ObstacleField();
            SpinningPlate(0.6f, new Vector3(0f, -1.5f + plateRaise, 0f), new Vector3(60f, 3f, 60f), obstacles);   // x -30~30
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);   // 고정 바닥 x 30~50, 윗면 0
            doorRoots.Add(floor);
            floor.transform.position = new Vector3(40f, -1.5f, 0f);
            floor.transform.localScale = new Vector3(20f, 3f, 60f);
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(x, 22f * 0.02f * 0.5f, 0f), new InputCommand());
            diver.Get<GroundState>().IsGrounded = false;
            diver.Get<MotionState>().Value = SkydiveMotionState.Falling;
            diver.Get<Velocity>().Linear = new Vector3(0f, -22f, 0f).ToNumerics();
            diver.Add(new StormState());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles, config: Config(lethal: 30f, stumble: 18f));
            world.Tick(1, 0.02f);
            Assert.AreEqual(StormHazardKind.HardLanding, diver.Get<StormState>().LastHitKind, "이 틱에 엉덩방아로 닿아야 이 시험이 잰다");
            Assert.IsTrue(diver.Get<GroundState>().IsGrounded, "실제로 접지했다 — 아니면 발밑 땅 속도가 그냥 0이다");
            return diver;
        }

        [Test]
        public void 가운데가_고정_바닥이면_가장자리가_판에_걸쳐도_판_속도를_받지_않는다()
        {
            //  가장자리 0.2m가 판 위에 있다 — "겹치기만 해도 판을 고르는" 판정이면 판 속도를 받는다.
            var diver = LandAtPlateEdge(30.2f);
            Assert.AreEqual(0f, diver.Get<MovementBase>().Velocity.Length(), 0.01f, "발밑 땅은 고정 바닥 — 엉덩방아 제자리");
        }

        [Test]
        public void 가운데가_판이면_판_속도로_멈춘다()
        {
            var diver = LandAtPlateEdge(29.8f);
            Assert.Greater(diver.Get<MovementBase>().Velocity.Length(), 5f, "양성 대조 — 발밑 땅은 판");
        }

        [Test]
        public void 가운데가_고정_바닥이어도_판_턱에_얹혔으면_판_속도를_받는다()
        {
            //  판이 15cm 높다 — 가운데에서 0.2m 떨어진 공 겉면은 바닥점보다 5cm 위라 턱에 걸려 얹힌다
            //  (15cm 턱이 공에 닿는 건 가운데에서 수평 0.31m 안 — 슬라이드로 몸이 그 밖으로 밀리지 않았는지 같이 본다).
            var diver = LandAtPlateEdge(30.2f, plateRaise: 0.15f);
            float x = diver.Get<GameFramework.World.Transform>().Position.X;
            Assert.That(x, Is.InRange(30f, 30.3f), "몸 가운데는 고정 바닥 위, 턱이 공에 닿는 거리 안");
            Assert.Greater(diver.Get<MovementBase>().Velocity.Length(), 5f, "실제로 판에 얹혀 있다");
        }

        [Test]
        public void 미끄러지는_문_위에_선_사람은_실려_가지_않고_문이_열리면_떨어진다()
        {
            //  닫힌 판 윗면에 선 몸은 끼지 않는다 — 이 시험이 셔터 죽음 판정과 같이 돌아도 서 있어야 한다.
            //  문은 판이 아니라 관문이다 — 열리면 발밑이 빠져 그 자리로 떨어진다(사용자 10-10, 엔진의 "탈 수 없는 바닥" 설정과 같은 선택).
            var door = MakeDoor();
            //  장애물마다 "사람을 태움"(Rideable)을 고른다 — 문·조리개는 기본 꺼짐(사용자 10-10).
            Assert.IsFalse(door.Rideable, "문은 기본으로 사람을 태우지 않는다");
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.transform.SetParent(door.PanelA, false);
            //  판정 판(DoorGeometry: 문 높이 ±두께/2)과 같은 자리에 그린다 — 낮게 그리면 그 위에 선 몸이 판정 판 속이라 끼어 죽는다.
            panel.transform.localPosition = Vector3.zero;   // 윗면 = 문 높이 + 0.25
            panel.transform.localScale = new Vector3(8f, 0.5f, 8f);
            var doors = new DoorField();
            doors.Add(door);
            door.Pose(15);   // 닫힘
            Vector3 start = door.PanelA.position;

            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(start.x, 0.25f, start.z), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, new ObstacleField(), doors);

            for (int t = 17; t <= 49; t++) { world.Tick(t, 0.02f); }   // 35~39에 열리고 49까지 열려 있다

            Vector3 p = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Assert.AreEqual(start.x, p.x, 0.5f, "문과 같이 옆으로 실려 갔다");
            Assert.IsFalse(diver.Get<GroundState>().IsGrounded, "문이 열렸으면 발밑이 비어야 한다");
            Assert.Less(p.y, -0.5f, "문이 열렸으면 그 자리로 떨어지기 시작해야 한다");
        }

        [Test]
        public void Rideable_초기값은_문_꺼짐이다()
        {
            //  Unity는 키가 없는 직렬화 데이터(Rideable 이전에 구운 씬·번들)를 읽을 때 이 C# 초기값을 남긴다 — 초기값을 고정한다.
            var go = new GameObject("Defaults");
            doorRoots.Add(go);
            var door = go.AddComponent<DoorVolume>();
            Assert.IsFalse(door.Rideable);
        }

        [Test]
        public void 문을_태움으로_켜면_문과_같이_실려_간다()
        {
            //  장애물마다 고른다(엔진의 "탈 수 있음" 설정처럼). 같은 문을 태움으로 켜면 표준대로 같이 실려 간다.
            var door = MakeDoor();
            door.Rideable = true;
            var panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.transform.SetParent(door.PanelA, false);
            panel.transform.localPosition = Vector3.zero;   // 판정 판과 같은 자리(위 시험 참고)
            panel.transform.localScale = new Vector3(8f, 0.5f, 8f);
            var doors = new DoorField();
            doors.Add(door);
            door.Pose(15);
            Vector3 start = door.PanelA.position;

            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(start.x, 0.25f, start.z), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, new ObstacleField(), doors);

            //  17틱부터 — 16틱 이전엔 문이 닫히는 중이라(10~14), 그때부터 서 있던 사람이면 문 속도를 이미 갖고 있어야 한다.
            for (int t = 17; t <= 40; t++) { world.Tick(t, 0.02f); }

            Vector3 p = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Vector3 panelNow = door.PanelA.position;
            Assert.Greater(Vector3.Distance(panelNow, start), 5f, "패널이 움직여야 이 테스트가 잰다");
            Assert.IsTrue(diver.Get<GroundState>().IsGrounded, "패널 위에 그대로 서 있어야 한다");
            Assert.AreEqual(panelNow.x, p.x, 0.5f, "패널과 같이 실려 가야 한다");
        }

        [Test]
        public void 원판을_태움에서_끄면_발밑에서_판만_돈다()
        {
            var obstacles = new ObstacleField();
            var spinner = SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles).GetComponent<SpinnerVolume>();
            Assert.IsTrue(spinner.Rideable, "원판은 기본으로 사람을 태운다");
            spinner.Rideable = false;
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(20f, 0f, 0f), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            for (int t = 1; t <= 30; t++) { world.Tick(t, 0.02f); }

            Vector3 p = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Assert.AreEqual(20f, p.x, 0.05f, "태우지 않는 판이면 그 자리에 서 있어야 한다");
            Assert.AreEqual(0f, p.z, 0.05f);
        }

        /// <summary>
        /// 시험용 도는 판. 틱만 넣으면 각도가 나오고 위에 선 사람을 같이 돌린다 — <see cref="SkydiveWorld"/>의 실어 나르기 규칙을 잴 때 쓴다.
        /// (예전 원통 맵의 원판·풍차였다. 맵에서 빠진 뒤 시험 도구로만 남겼다. 시험 어셈블리의 스크립트 파일은
        /// AddComponent가 거절하므로 중첩 클래스로 둔다.)
        /// </summary>
        sealed class SpinnerVolume : MonoBehaviour, IPosedObstacle, IMovingPlatform
        {
            /// <summary>위에 선 사람을 같이 돌릴지(PhysX의 "탈 수 있음" 플래그에 해당).</summary>
            public bool Rideable = true;

            public float StartDegrees;

            /// <summary>도 / 틱. 음수면 반대로 돈다.</summary>
            public float DegreesPerTick;

            /// <summary>0~360. 틱이 커져도 오차가 쌓이지 않게 double로 한 번에 계산한다.</summary>
            public static float AngleAt(float start, float degreesPerTick, double tick)
            {
                double a = start + degreesPerTick * tick;
                a -= System.Math.Floor(a / 360.0) * 360.0;
                return (float)a;
            }

            /// <summary>그 틱 자세의 판 행렬(부모까지 포함). 트랜스폼을 옮기지 않고 식으로만 낸다 — 판 속도·실어 나르기가 같은 출처를 쓴다.</summary>
            public Matrix4x4 WorldAt(double tick)
            {
                Matrix4x4 parent = transform.parent != null ? transform.parent.localToWorldMatrix : Matrix4x4.identity;
                return parent * Matrix4x4.TRS(transform.localPosition, Quaternion.Euler(0f, AngleAt(StartDegrees, DegreesPerTick, tick), 0f), transform.localScale);
            }

            public bool TryGetPart(Collider hit, Vector3 feet, out UnityEngine.Transform part)
            {
                //  자식 콜라이더는 루트와 같이 돈다 — 조각은 루트 하나다.
                part = transform;
                return true;
            }

            public Matrix4x4 PartWorldAt(UnityEngine.Transform part, double tick) => WorldAt(tick);

            bool IMovingPlatform.Rideable => Rideable;

            /// <summary>몸을 칠 때의 무게(kg) — <see cref="MovingImpact"/>. 기본 0(밀기만).</summary>
            public float Mass = 0f;

            float IMovingPlatform.ImpactMass => Mass;

            public void Pose(double tick)
            {
                transform.localRotation = Quaternion.Euler(0f, AngleAt(StartDegrees, DegreesPerTick, tick), 0f);
            }
        }

        //  시험용 판: 20틱까지 멈춰 있다가 갑자기 +x로 초속 20m로 미끄러지고, 30틱에 갑자기 선다(가속·감속하는 판).
        sealed class StartingSlide : MonoBehaviour, IPosedObstacle, IMovingPlatform
        {
            public Vector3 Home;

            static float XAt(double tick) => tick <= 20 ? 0f : tick >= 30 ? 4f : (float)(tick - 20) * 0.4f;

            public void Pose(double tick) => transform.localPosition = Home + new Vector3(XAt(tick), 0f, 0f);

            public bool TryGetPart(Collider hit, Vector3 feet, out UnityEngine.Transform part)
            {
                part = transform;
                return true;
            }

            public Matrix4x4 PartWorldAt(UnityEngine.Transform part, double tick)
                => Matrix4x4.TRS(Home + new Vector3(XAt(tick), 0f, 0f), transform.localRotation, transform.localScale);

            public bool Rideable => true;
            public float ImpactMass => 0f;
        }

        [Test]
        public void 판이_갑자기_움직이기_시작해도_실린_사람이_도로_걸어_돌아가지_않는다()
        {
            //  틱 시작에 판 기준으로 바꿀 때 *이번 틱* 판 속도를 빼면, 판이 가속하는 틱에 그 가속이 몸의 판 기준 속도로 새어
            //  실린 만큼 도로 걸어 돌아갔다(문을 태워 보다 드러남). KCC처럼 지난 틱 끝에 더했던 판 속도를 빼야 한다.
            var go = new GameObject("Slide");
            doorRoots.Add(go);
            var slide = go.AddComponent<StartingSlide>();
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(go.transform, false);
            box.transform.localPosition = new Vector3(0f, -0.25f, 0f);
            box.transform.localScale = new Vector3(40f, 0.5f, 10f);
            var obstacles = new ObstacleField();
            obstacles.Add(slide);
            slide.Pose(0);

            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(0f, 0f, 0f), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            for (int t = 1; t <= 30; t++) { world.Tick(t, 0.02f); }   // 21~30틱에 판이 4m 간다

            Vector3 p = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Assert.IsTrue(diver.Get<GroundState>().IsGrounded);
            Assert.AreEqual(4f, p.x, 0.3f, $"판과 같이 4m 가야 한다 — 지금 {p.x:F2}m");

            //  판이 서면 위에 선 사람도 선다 — 실려 가던 속도가 판 기준 속도로 남아 미끄러지면 안 된다(리뷰 PR2-2차 #1).
            for (int t = 31; t <= 40; t++) { world.Tick(t, 0.02f); }
            Vector3 stopped = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Vector3 v = diver.Get<Velocity>().Linear.ToUnity();
            Assert.IsTrue(diver.Get<GroundState>().IsGrounded);
            Assert.AreEqual(4f, stopped.x, 0.3f, $"판이 섰는데 {stopped.x:F2}m까지 미끄러졌다");
            Assert.Less(new Vector3(v.x, 0f, v.z).magnitude, 0.5f, $"판이 섰는데 {v}로 움직인다");
        }

        [Test]
        public void 도는_판에서_내려선_틱의_수평_속도는_판_속도에_걷기를_더한_것이다()
        {
            //  리뷰 1차: "떨어졌다"만 재면 이어받은 속도가 10배·엉뚱한 방향이어도 초록이다.
            var obstacles = new ObstacleField();
            SpinningPlate(0.6f, new Vector3(0f, -1.5f, 30f), new Vector3(120f, 3f, 60f), obstacles);   // z 0~60만 판
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(29f, 0f, 1f), new InputCommand { Vertical = -1f });
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            Vector3 h = Vector3.zero;
            for (int t = 1; t <= 100; t++)
            {
                world.Tick(t, 0.02f);
                if (diver.Get<GroundState>().IsGrounded == false)
                {
                    Vector3 v = diver.Get<Velocity>().Linear.ToUnity();
                    h = new Vector3(v.x, 0f, v.z);
                    break;
                }
            }
            float plateSpeed = 0.6f * Mathf.Deg2Rad / 0.02f * 29f;   // 초속 약 15.2m, 이 자리에선 -z 방향
            Assert.Greater(h.magnitude, plateSpeed + Config().GroundMoveSpeed - 1f, $"판 속도+걷기를 못 이어받았다 — {h}");
            Assert.Less(h.magnitude, plateSpeed + Config().GroundMoveSpeed + 1f, $"판 속도가 넘치게 들어갔다 — {h}");
            Assert.Greater(Vector3.Dot(h.normalized, Vector3.back), 0.9f, $"방향이 틀렸다 — {h}");
        }

        [Test]
        public void 도는_판_위에서는_되감아_다시_돌려도_라이브와_같은_자리다()
        {
            //  클라는 서버 답이 오면 되감아 같은 틱들을 다시 돈다. 실어 나르기·이어받기·내려앉기가 숨은 상태를 남기면 라이브와 재생이 갈린다.
            //  재생 구간(11~120)에 점프 → 공중 → 내려앉기가 다 들어가게 한다(리뷰 2차).
            var obstacles = new ObstacleField();
            var spinner = SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles).GetComponent<SpinnerVolume>();
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(20f, 0f, 0f), new InputCommand());
            //  판과 같이 움직이던 사람으로 시작한다 — 속도 0이면 "도는 판 위에 세계 기준으로 멈춰 선 사람"이라 잠깐 미끄러진다.
            Matrix4x4 firstStep = spinner.WorldAt(1) * spinner.WorldAt(0).inverse;
            diver.Get<Velocity>().Linear = ((firstStep.MultiplyPoint3x4(new Vector3(20f, 0f, 0f)) - new Vector3(20f, 0f, 0f)) / 0.02f).ToNumerics();
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            //  입력 없이 10틱 — 걷기 없이 판만으로 6도 돌아 있어야 한다(실어 나르기가 일어났다는 증거).
            for (int t = 1; t <= 10; t++) { world.Tick(t, 0.02f); world.SaveState(t); }
            Vector3 carried = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Vector3 expected = Quaternion.Euler(0f, 6f, 0f) * new Vector3(20f, 0f, 0f);
            Assert.Less(Vector3.Distance(new Vector3(carried.x, 0f, carried.z), expected), 0.05f, $"판과 같이 6도 돌아야 한다 — {carried}");

            InputCommand InputAt(long t) => t == 11 ? new InputCommand { Jump = true } : new InputCommand();
            bool sawAir = false;
            for (int t = 11; t <= 120; t++)
            {
                diver.Get<InputBuffer>().Current = InputAt(t);
                world.Tick(t, 0.02f);
                world.SaveState(t);
                if (diver.Get<GroundState>().IsGrounded == false) { sawAir = true; }
            }
            Assert.IsTrue(sawAir && diver.Get<GroundState>().IsGrounded, "재생 구간에 뛰고 내려앉아야 이 테스트가 잰다");
            Vector3 live = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Vector3 liveVel = diver.Get<Velocity>().Linear.ToUnity();
            Quaternion liveRot = diver.Get<GameFramework.World.Transform>().Rotation.ToUnity();

            Assert.IsTrue(world.LoadState(10));
            for (int t = 11; t <= 120; t++)
            {
                diver.Get<InputBuffer>().Current = InputAt(t);
                world.Tick(t, 0.02f);
            }
            Vector3 replay = diver.Get<GameFramework.World.Transform>().Position.ToUnity();

            Assert.AreEqual(live.x, replay.x, 1e-4f);
            Assert.AreEqual(live.y, replay.y, 1e-4f);
            Assert.AreEqual(live.z, replay.z, 1e-4f);
            Assert.Less(Vector3.Distance(liveVel, diver.Get<Velocity>().Linear.ToUnity()), 1e-4f);
            Assert.Less(Quaternion.Angle(liveRot, diver.Get<GameFramework.World.Transform>().Rotation.ToUnity()), 0.01f);
        }

        [Test]
        public void 거꾸로_도는_아래_판에_내려앉으면_세계_기준_속도가_그대로_이어진다()
        {
            //  KCC 방식(사용자 10-09 선택): 내 속도는 "올라탄 판 기준"이고, 판이 바뀌는 순간에만 (옛 판 속도 − 새 판 속도)로 바꾼다.
            //  그래서 내려앉는 틱 앞뒤로 세계 기준 속도(내 속도 + 판 속도)는 그대로다. 거꾸로 도는 판이면 판 기준으로는 잠깐 미끄러진다(실제 물리).
            var obstacles = new ObstacleField();
            SpinningPlate(0.6f, new Vector3(0f, -1.5f, 30f), new Vector3(120f, 3f, 60f), obstacles);   // 위 판: z 0~60만
            UnityEngine.Transform lowerRoot = SpinningPlate(-0.6f, new Vector3(0f, -21.5f, 0f), new Vector3(120f, 3f, 120f), obstacles);
            var lower = lowerRoot.GetComponent<SpinnerVolume>();
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(29f, 0f, 1f), new InputCommand { Vertical = -1f });
            registry.Add(diver);
            //  속도 이어짐만 잰다 — 판 위로 떨어지는 속도가 치명이라도 쓰러지지 않게 문턱을 올린다.
            var world = RealWorld(registry, obstacles, config: Config(lethal: 999f, stumble: 998f));

            bool leftGround = false;
            long landed = -1;
            Vector3 airVelocity = Vector3.zero;
            for (int t = 1; t <= 600 && landed < 0; t++)
            {
                world.Tick(t, 0.02f);
                bool grounded = diver.Get<GroundState>().IsGrounded;
                if (grounded == false)
                {
                    leftGround = true;
                    diver.Get<InputBuffer>().Current = new InputCommand();
                    airVelocity = diver.Get<Velocity>().Linear.ToUnity();
                }
                else if (leftGround && diver.Get<GameFramework.World.Transform>().Position.Y < -15f) { landed = t; }
            }
            Assert.IsTrue(landed > 0, "아래 판에 내려앉아야 이 테스트가 잰다");

            Vector3 feet = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Matrix4x4 step = lower.WorldAt(landed) * lower.WorldAt(landed - 1).inverse;
            Vector3 plateVelocity = (step.MultiplyPoint3x4(feet) - feet) / 0.02f;
            Vector3 landedVelocity = diver.Get<Velocity>().Linear.ToUnity();   // 틱 경계의 속도는 늘 세계 기준(리뷰 5차)
            Vector3 worldAfter = new Vector3(landedVelocity.x, 0f, landedVelocity.z);
            Vector3 worldBefore = new Vector3(airVelocity.x, 0f, airVelocity.z);
            Assert.Greater(worldBefore.magnitude, 5f, "위 판 속도를 이어받은 채 떨어졌어야 이 테스트가 잰다");
            Assert.Less(Vector3.Distance(worldBefore, worldAfter), 1f, $"내려앉으며 세계 기준 속도가 바뀌었다 — 전 {worldBefore} 후 {worldAfter}");
        }

        [Test]
        public void 도는_판_위를_걷다_뛰었다_내려앉아도_걷던_속도가_남는다()
        {
            //  리뷰 3차: 같은 판에 다시 닿을 때 수평 속도를 0으로 버리면 걷기 몫까지 사라져 착지마다 멈칫했다.
            //  KCC 방식에선 같은 판이면 판 기준 속도를 건드리지 않는다(떠날 때 더한 판 속도를 닿을 때 다시 뺄 뿐).
            var obstacles = new ObstacleField();
            var spinner = SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles).GetComponent<SpinnerVolume>();
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(20f, 0f, 0f), new InputCommand { Vertical = 1f });
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            bool leftGround = false;
            long landed = -1;
            for (int t = 1; t <= 400 && landed < 0; t++)
            {
                diver.Get<InputBuffer>().Current = new InputCommand { Vertical = 1f, Jump = t == 20 };
                world.Tick(t, 0.02f);
                bool grounded = diver.Get<GroundState>().IsGrounded;
                if (t > 20 && grounded == false) { leftGround = true; }
                else if (leftGround && grounded) { landed = t; }
            }
            Assert.IsTrue(landed > 0, "뛰었다 내려앉아야 이 테스트가 잰다");

            diver.Get<InputBuffer>().Current = new InputCommand { Vertical = 1f };
            world.Tick(landed + 1, 0.02f);
            Vector3 feet = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Matrix4x4 step = spinner.WorldAt(landed + 1) * spinner.WorldAt(landed).inverse;
            Vector3 plate = (step.MultiplyPoint3x4(feet) - feet) / 0.02f;
            Vector3 v = diver.Get<Velocity>().Linear.ToUnity() - plate;   // 판 기준
            Assert.Greater(new Vector3(v.x, 0f, v.z).magnitude, Config().GroundMoveSpeed - 0.5f, $"착지하며 걷던 속도가 사라졌다 — 판 기준 {v}");
        }

        [Test]
        public void 아주_느리게_도는_판도_같이_돈다()
        {
            //  느린 판도 "안 움직였다"로 건너뛰지 않는다. (근사 비교 == 와 정확 비교의 차이는 이 판 크기에선 한 틱 이동이
            //  float 해상도 아래로 내려가서야 생겨 시험으로 가를 수 없다 — PR #1 리뷰 2차 답글. 회전 정규화는 PlatformCarryTests가 지킨다.)
            var obstacles = new ObstacleField();
            SpinningPlate(0.01f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles);   // 틱당 0.01도 — 맵에서 가장 느린 판(0.5도)의 1/50, 한 틱 3.5mm
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(20f, 0f, 0f), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            for (int t = 1; t <= 500; t++) { world.Tick(t, 0.02f); }

            //  500틱에 5도 → 반지름 20m에서 약 1.75m.
            Vector3 p = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            float moved = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(20f, 0f, 0f));
            Assert.AreEqual(2f * 20f * Mathf.Sin(2.5f * Mathf.Deg2Rad), moved, 0.05f, $"아주 느린 판을 못 따라갔다 — {moved}m");
        }

        [Test]
        public void 되감을_때_서버의_접지값까지_덮으면_착지_틱이_어긋나도_라이브와_같아진다()
        {
            //  리뷰 4차: 속도가 "올라탄 판 기준"이라 접지가 곧 속도의 기준이다. 클라 Reconciler가 서버의 위치·속도만 덮고
            //  접지는 예측값으로 두면, 착지 틱이 한 틱 어긋났을 때 판 속도가 두 번 빠지거나 안 빠진다.
            //  이 테스트는 그 되감기 길을 흉내 낸다: 라이브 = 서버, 되감은 뒤 접지를 일부러 틀리게 두고 서버 값을 덮어 재생.
            var obstacles = new ObstacleField();
            SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles);
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(29f, 0f, 0f), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            InputCommand InputAt(long t) => t == 5 ? new InputCommand { Jump = true } : new InputCommand();
            var pos = new Dictionary<long, Vector3>();
            var vel = new Dictionary<long, Vector3>();
            var grounded = new Dictionary<long, bool>();
            long landed = -1;
            bool left = false;
            for (int t = 1; t <= 200 && (landed < 0 || t <= landed + 10); t++)
            {
                diver.Get<InputBuffer>().Current = InputAt(t);
                world.Tick(t, 0.02f);
                world.SaveState(t);
                pos[t] = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
                vel[t] = diver.Get<Velocity>().Linear.ToUnity();
                grounded[t] = diver.Get<GroundState>().IsGrounded;
                if (grounded[t] == false) { left = true; }
                else if (left && landed < 0) { landed = t; }
            }
            Assert.IsTrue(landed > 0 && landed < 190, "뛰었다 내려앉아야 이 테스트가 잰다");

            //  서버는 landed에 내려앉았는데 클라 예측은 아직 공중이라고 본 경우.
            long anchor = landed;
            Assert.IsTrue(world.LoadState(anchor));
            diver.Get<GroundState>().IsGrounded = false;                       // 틀린 예측
            diver.Get<GameFramework.World.Transform>().Position = pos[anchor].ToNumerics();   // 서버 위치
            diver.Get<Velocity>().Linear = vel[anchor].ToNumerics();                            // 서버 속도
            diver.Get<GroundState>().IsGrounded = grounded[anchor];                            // 서버 접지 — Reconciler가 해야 할 일
            for (long t = anchor + 1; t <= anchor + 10; t++)
            {
                diver.Get<InputBuffer>().Current = InputAt(t);
                world.Tick(t, 0.02f);
            }

            Vector3 replay = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Assert.Less(Vector3.Distance(pos[anchor + 10], replay), 1e-3f, $"재생이 라이브와 갈렸다 — 라이브 {pos[anchor + 10]} 재생 {replay}");
        }

        [Test]
        public void 도는_판_위에_서_있으면_속도는_판과_같이_움직이는_세계_기준_속도다()
        {
            //  리뷰 5차: 속도를 판 기준으로 들고 있으면, 그 값을 세계 기준으로 읽는 곳(화면 보정·스냅샷·애니)이 판 속도만큼 틀린다.
            //  KCC도 밖으로 내보이는 속도는 "판 기준 + 판 속도"다. 틱이 끝난 뒤의 Velocity는 세계 기준이어야 한다.
            var obstacles = new ObstacleField();
            var spinner = SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles).GetComponent<SpinnerVolume>();
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(20f, 0f, 0f), new InputCommand());
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            for (int t = 1; t <= 10; t++) { world.Tick(t, 0.02f); }

            Vector3 feet = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Matrix4x4 step = spinner.WorldAt(10) * spinner.WorldAt(9).inverse;
            Vector3 plate = (step.MultiplyPoint3x4(feet) - feet) / 0.02f;   // 반지름 20에서 초속 약 10.5m
            Vector3 v = diver.Get<Velocity>().Linear.ToUnity();
            Assert.Greater(plate.magnitude, 10f);
            Assert.Less(Vector3.Distance(new Vector3(v.x, 0f, v.z), new Vector3(plate.x, 0f, plate.z)), 0.5f, $"속도 {v} 판 {plate}");

            //  리뷰 6차: 세계 기준 속도만 있으면 "땅에 대해 얼마나 움직이나"(달리기 애니)를 알 수 없다 — 발밑 땅 속도를 따로 둔다.
            var groundUnder = diver.Get<MovementBase>();
            Assert.IsNotNull(groundUnder, "발밑 땅 속도가 기록돼야 한다");
            Vector3 relative = v - groundUnder.Velocity.ToUnity();
            Assert.Less(new Vector3(relative.x, 0f, relative.z).magnitude, 0.1f, $"가만히 서 있는데 땅 기준으로 {relative} 움직인다");
        }

        [Test]
        public void 공중의_사람과_판_위의_사람이_부딪혀도_같은_기준의_속도로_계산한다()
        {
            //  리뷰 6차: 틱 안에서 판 위 사람은 판 기준, 공중 사람은 세계 기준 속도다. 몸싸움이 그 둘을 그대로 비교하면
            //  실제로는 같이 움직이던 둘이 판 속도만큼 부딪치는 것으로 계산된다.
            var obstacles = new ObstacleField();
            var spinner = SpinningPlate(0.6f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles).GetComponent<SpinnerVolume>();
            var registry = new EntityRegistry();
            Vector3 aPos = new Vector3(20f, 0f, 0f);
            Matrix4x4 firstStep = spinner.WorldAt(1) * spinner.WorldAt(0).inverse;
            Vector3 plate = (firstStep.MultiplyPoint3x4(aPos) - aPos) / 0.02f;   // 이 자리에선 -z 쪽
            var a = StandingDiver("a", aPos, new InputCommand());
            a.Get<Velocity>().Linear = plate.ToNumerics();
            //  b는 a의 회전 방향 뒤(+z)에 붙어, 판 속도를 이어받은 채 공중에 막 뜬 사람이다 — 실제로 둘이 다가오는 속도는 0.
            var b = StandingDiver("b", aPos + new Vector3(0f, 0.2f, 0.7f), new InputCommand());   // 몸끼리 0.1m 겹쳐 반드시 부딪힌다
            b.Get<GroundState>().IsGrounded = false;
            b.Get<MotionState>().Value = SkydiveMotionState.Falling;
            b.Get<Velocity>().Linear = plate.ToNumerics();
            registry.Add(a);
            registry.Add(b);
            var world = RealWorld(registry, obstacles);

            world.Tick(1, 0.02f);

            Vector3 va = a.Get<Velocity>().Linear.ToUnity();
            Vector3 vb = b.Get<Velocity>().Linear.ToUnity();
            Vector3 ha = new Vector3(va.x, 0f, va.z), hb = new Vector3(vb.x, 0f, vb.z), hp = new Vector3(plate.x, 0f, plate.z);
            Assert.Less(Vector3.Distance(ha, hp), 1f, $"판 위 a가 튕겼다 — a {ha} 판 {hp}");
            Assert.Less(Vector3.Distance(hb, hp), 1f, $"공중 b가 튕겼다 — b {hb} 판 {hp}");
        }

        [Test]
        public void 멈춘_판_위에_오래_서_있어도_자리와_방향이_그대로다()
        {
            //  안 움직이는 판이면 실어 나르기가 아무 일도 안 해야 한다(행렬 오차로 자리·방향이 조금씩 새면 안 된다).
            var obstacles = new ObstacleField();
            SpinningPlate(0f, new Vector3(0f, -1.5f, 0f), new Vector3(120f, 3f, 120f), obstacles);
            var registry = new EntityRegistry();
            var diver = StandingDiver("a", new Vector3(20f, 0f, 7f), new InputCommand());
            Quaternion startRot = Quaternion.Euler(0f, 37f, 0f);
            diver.Get<GameFramework.World.Transform>().Rotation = startRot.ToNumerics();
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            for (int t = 1; t <= 500; t++) { world.Tick(t, 0.02f); }

            Vector3 p = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Assert.AreEqual(20f, p.x, 1e-3f);
            Assert.AreEqual(7f, p.z, 1e-3f);
            Assert.Less(Quaternion.Angle(startRot, diver.Get<GameFramework.World.Transform>().Rotation.ToUnity()), 0.01f);
        }

        readonly List<GameObject> doorRoots = new List<GameObject>();

        //  ---- 태풍에 휩쓸린 물체(StormBodyVolume) 위 ----

        StormBodyVolume StormBox(ObstacleField obstacles, StormBodyMotion motion)
        {
            var go = new GameObject("StormBox");
            doorRoots.Add(go);
            var volume = go.AddComponent<StormBodyVolume>();
            volume.Motion = motion;
            var part = new GameObject("Part");
            part.transform.SetParent(go.transform, false);
            part.transform.localPosition = new Vector3(0f, -0.5f, 0f);   // 윗면 y 0
            part.AddComponent<BoxCollider>().size = new Vector3(40f, 1f, 40f);
            volume.Pose(0);
            obstacles.Add(volume);
            Physics.SyncTransforms();
            return volume;
        }

        static StormBodyMotion TiltingOrbit() => new StormBodyMotion
        {
            OrbitRadius = 8f, OpenRadius = 8f, StartDegrees = 0f, DegreesPerTick = 1f, Y = 0f,
            PitchDegrees = 1f, PitchPeriod = 400, RollDegrees = 1f, RollPeriod = 300,
        };

        [Test]
        public void 기울며_공전하는_물체_위에_선_몸은_같이_옮겨진다()
        {
            var obstacles = new ObstacleField();
            var volume = StormBox(obstacles, TiltingOrbit());
            var registry = new EntityRegistry();
            Vector3 start = volume.WorldAt(0).MultiplyPoint3x4(new Vector3(3f, 0f, 2f));
            var diver = StandingDiver("a", start, default);
            registry.Add(diver);
            var world = RealWorld(registry, obstacles);

            //  처음 몇 틱은 몸이 판 속도에 맞춰 가는 과도기라 건너뛰고, 그 뒤로 물체 기준 자리가 안 변하는지 본다.
            Vector3 LocalNow(int t) => volume.WorldAt(t).inverse.MultiplyPoint3x4(diver.Get<GameFramework.World.Transform>().Position.ToUnity());
            for (int t = 1; t <= 10; t++) { world.Tick(t, 0.02f); }
            Vector3 settled = LocalNow(10);
            for (int t = 11; t <= 60; t++) { world.Tick(t, 0.02f); }

            Assert.IsTrue(diver.Get<GroundState>().IsGrounded, "물체 위에 서 있어야 이 시험이 잰다");
            Vector3 world60 = diver.Get<GameFramework.World.Transform>().Position.ToUnity();
            Assert.Greater((world60 - start).magnitude, 5f, "물체가 몸을 실어 가지 않았다 — 이 시험이 못 쟀다");
            Vector3 local = LocalNow(60);
            Assert.AreEqual(settled.x, local.x, 0.05f, $"물체 기준 x — {settled} → {local}");
            Assert.AreEqual(settled.z, local.z, 0.05f, $"물체 기준 z — {settled} → {local}");
        }

        [Test]
        public void 빠르게_닿으면_죽고_느리게_닿으면_올라탄다()
        {
            float Land(float speed, out bool grounded)
            {
                var obstacles = new ObstacleField();
                var volume = StormBox(obstacles, TiltingOrbit());
                var registry = new EntityRegistry();
                Vector3 above = volume.WorldAt(0).MultiplyPoint3x4(new Vector3(0f, 2f, 0f));
                var diver = StandingDiver("a", above, default);
                diver.Get<GroundState>().IsGrounded = false;
                diver.Get<MotionState>().Value = SkydiveMotionState.Falling;
                diver.Get<Velocity>().Linear = new Vector3(0f, -speed, 0f).ToNumerics();
                registry.Add(diver);
                var world = RealWorld(registry, obstacles);
                float impact = 0f;
                grounded = false;
                for (int t = 1; t <= 30 && grounded == false; t++)
                {
                    world.Tick(t, 0.02f);
                    if (diver.Get<GroundState>().IsGrounded) { grounded = true; impact = ImpactOf(registry, "a"); }
                }
                return impact;
            }

            float fast = Land(60f, out bool fastGrounded);
            Assert.IsTrue(fastGrounded, "빠른 쪽이 안 닿았다 — 이 시험이 못 쟀다");
            Assert.GreaterOrEqual(fast, Config().LandingLethalSpeed, "빠르게 닿으면 치명 충격이어야 한다");

            float slow = Land(6f, out bool slowGrounded);
            Assert.IsTrue(slowGrounded, "느린 쪽이 올라타지 못했다");
            Assert.Less(slow, Config().LandingLethalSpeed, "느리게 닿으면 치명이 아니어야 한다");
        }


        // ── 셔터·레이저 죽음도 공유 월드가 정한다(스펙 §8.7) ─────────────────────────

        //  MakeDoor는 15~34틱에 닫혀 있고 판이 y -0.25~0.25다. 발이 -1이면 몸(-1~0.8)이 판을 지난다.
        (EntityRegistry registry, SkydiveWorld world, Entity diver) InClosedDoor(System.Predicate<Entity> decides = null)
        {
            var doors = new DoorField();
            doors.Add(MakeDoor());
            var registry = new EntityRegistry();
            var diver = DiverAt("a", 0f, -1f);
            registry.Add(diver);
            var world = World(registry, doors: doors, decidesDown: decides);
            world.GameplayStartTick = 1000;   // 출발 전 — 몸이 안 움직여 판 속에 그대로 있다
            return (registry, world, diver);
        }

        [Test]
        public void 닫힌_셔터에_낀_몸은_월드가_그_틱에_셔터로_쓰러뜨린다()
        {
            var (_, world, diver) = InClosedDoor();
            world.Tick(20, 0.02f);
            var downed = diver.Get<SkydiveDowned>();
            Assert.IsNotNull(downed, "닫힌 셔터 속인데 안 쓰러졌다");
            Assert.AreEqual(SkydiveRespawnCause.Door, downed.Cause);
            Assert.AreEqual(20, downed.StartTick);
        }

        [Test]
        public void 열린_셔터_자리에선_쓰러지지_않는다()
        {
            var (_, world, diver) = InClosedDoor();
            world.Tick(5, 0.02f);   // 0~9 열림
            Assert.IsNull(diver.Get<SkydiveDowned>());
        }

        [Test]
        public void 이_클라가_정하지_않는_몸은_셔터에_끼면_쓰러뜨리지_않고_세워_둔다()
        {
            var (_, world, diver) = InClosedDoor(decides: e => false);
            world.Tick(20, 0.02f);
            Assert.IsNull(diver.Get<SkydiveDowned>(), "남의 몸 죽음은 서버 확정을 받는다");
            Assert.AreEqual(20, diver.Get<SkydiveLandingHold>()?.StartTick, "그 자리에 세워 서버 답을 기다린다");
        }

        [Test]
        public void 결승한_몸은_닫힌_셔터_속이어도_쓰러지지_않는다()
        {
            var (_, world, diver) = InClosedDoor();
            diver.Add(new FinishState { FinishedTick = 3 });
            world.Tick(20, 0.02f);
            Assert.IsNull(diver.Get<SkydiveDowned>());
        }

        //  y 0을 x축으로 가로지르는 고정 빔.
        static LaserField CrossingBeam()
        {
            var lasers = new LaserField();
            lasers.Add(new Laser(new System.Numerics.Vector3(-5f, 0f, 0f), length: 10f, radius: 0.1f,
                startAngle: 0f, angularSpeed: 0f, sweepHalfRange: 0f, period: 0, onTicks: 0, phase: 0));
            return lasers;
        }

        //  빔 바로 위에서 초속 60으로 떨어져 한 틱(1.2m)에 빔을 지난다.
        (EntityRegistry registry, SkydiveWorld world, Entity diver) AboveBeam(System.Predicate<Entity> decides = null)
        {
            var registry = new EntityRegistry();
            var diver = DiverAt("a", 0f, 1.0f);
            diver.Get<Velocity>().Linear = new Vector3(0f, -60f, 0f).ToNumerics();
            registry.Add(diver);
            var world = World(registry, lasers: CrossingBeam(), decidesDown: decides);
            world.GameplayStartTick = 0;
            return (registry, world, diver);
        }

        [Test]
        public void 레이저를_지나면_월드가_그_틱에_레이저로_쓰러뜨린다()
        {
            var (registry, world, diver) = AboveBeam();
            world.Tick(10, 0.02f);
            Assert.Less(HeightOf(registry, "a") + Config().BodyRadius, 0f + Config().BodyRadius + 0.1f, "실제로 빔 자리까지 내려왔다");
            var downed = diver.Get<SkydiveDowned>();
            Assert.IsNotNull(downed, "빔을 지났는데 안 쓰러졌다");
            Assert.AreEqual(SkydiveRespawnCause.Laser, downed.Cause);
            Assert.AreEqual(10, downed.StartTick);
        }

        [Test]
        public void 빔이_없으면_같은_낙하에_쓰러지지_않는다()
        {
            var registry = new EntityRegistry();
            var diver = DiverAt("a", 0f, 1.0f);
            diver.Get<Velocity>().Linear = new Vector3(0f, -60f, 0f).ToNumerics();
            registry.Add(diver);
            var world = World(registry);
            world.GameplayStartTick = 0;
            world.Tick(10, 0.02f);
            Assert.IsNull(diver.Get<SkydiveDowned>());
        }

        [Test]
        public void 남의_몸은_레이저를_지나도_세우지_않고_서버를_기다린다()
        {
            //  빔은 얇고 남의 입력은 늦게 와 예측이 자주 틀린다 — 공중에 세워 뒀다가 서버 답에 수십 m 튀는 게 더 나쁘다.
            var (_, world, diver) = AboveBeam(decides: e => false);
            world.Tick(10, 0.02f);
            Assert.IsNull(diver.Get<SkydiveDowned>());
            Assert.IsNull(diver.Get<SkydiveLandingHold>(), "남의 몸을 레이저로 세우면 안 된다");

            var (_, mine, me) = AboveBeam();   // 양성 대조: 내 몸은 같은 낙하에 쓰러진다
            mine.Tick(10, 0.02f);
            Assert.AreEqual(SkydiveRespawnCause.Laser, me.Get<SkydiveDowned>()?.Cause);
        }

        [Test]
        public void 한_틱에_빔을_통째로_건너도_쓰러진다()
        {
            //  틱 끝 자리는 빔 한참 아래 — 끝 자리만 보면 놓친다. 틱 시작 자리에서 쓸어야 잡힌다.
            var registry = new EntityRegistry();
            var diver = DiverAt("a", 0f, 1.0f);
            diver.Get<Velocity>().Linear = new Vector3(0f, -200f, 0f).ToNumerics();
            registry.Add(diver);
            var world = World(registry, lasers: CrossingBeam());
            world.GameplayStartTick = 0;
            world.Tick(10, 0.02f);
            Assert.Less(HeightOf(registry, "a") + Config().BodyHeight, -0.2f, "틱 끝에 몸이 빔 아래로 다 지나가 있어야 이 시험이 잰다");
            Assert.AreEqual(SkydiveRespawnCause.Laser, diver.Get<SkydiveDowned>()?.Cause);
        }

        [Test]
        public void 결승하는_틱에_빔이_켜져도_결승이_이긴다()
        {
            (EntityRegistry, Entity) Run(LaserField lasers)
            {
                var registry = new EntityRegistry();
                var diver = FinishingDiver("a");
                diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 0.3f, 0f).ToNumerics();
                diver.Get<Velocity>().Linear = new Vector3(0f, -Config().GlideFallSpeed, 0f).ToNumerics();
                diver.Get<Posture>().Gliding = true;
                registry.Add(diver);
                var map = new HalfSpaceQuery();
                map.AddGround(0f);
                var world = World(registry, map, finish: GroundFinishLine(), lasers: lasers);
                world.GameplayStartTick = 0;
                for (int t = 0; t < 10 && Finished(registry, "a") == false && diver.Get<SkydiveDowned>() == null; t++) { world.Tick(t, 0.02f); }
                return (registry, diver);
            }

            var (plain, plainDiver) = Run(null);
            long landed = plainDiver.Get<FinishState>().FinishedTick;
            Assert.IsTrue(Finished(plain, "a"), "빔 없이 안전하게 내려서 결승해야 이 시험이 잰다");

            //  결승하는 그 틱에만 켜지는 빔(몸 높이 한가운데).
            LaserField OnlyAt(long tick)
            {
                var lasers = new LaserField();
                lasers.Add(new Laser(new System.Numerics.Vector3(-5f, 0.5f, 0f), length: 10f, radius: 0.1f,
                    startAngle: 0f, angularSpeed: 0f, sweepHalfRange: 0f, period: 1000, onTicks: 1, phase: (int)(1000 - tick % 1000) % 1000));
                return lasers;
            }
            var (_, beamed) = Run(OnlyAt(landed));
            Assert.IsNull(beamed.Get<SkydiveDowned>(), "같은 틱이면 결승이 먼저다(예전 서버 순서)");
            Assert.AreEqual(landed, beamed.Get<FinishState>().FinishedTick);

            var (_, control) = Run(OnlyAt(landed - 1));   // 양성 대조: 한 틱 먼저 켜지면 빔이 잡는다
            Assert.AreEqual(SkydiveRespawnCause.Laser, control.Get<SkydiveDowned>()?.Cause);
        }

        [Test]
        public void 닫히는_중인_셔터에선_쓰러지지_않는다()
        {
            var (_, world, diver) = InClosedDoor();
            world.Tick(12, 0.02f);   // 10~14 닫히는 중
            Assert.IsNull(diver.Get<SkydiveDowned>(), "다 닫혀야 낀다");
            world.Tick(15, 0.02f);
            Assert.AreEqual(SkydiveRespawnCause.Door, diver.Get<SkydiveDowned>()?.Cause, "양성 대조: 다 닫힌 틱엔 낀다");
        }

        [Test]
        public void 레이저_부활_뒤_2초_동안은_같은_빔에_다시_쓰러지지_않는다()
        {
            var (registry, world, diver) = AboveBeam();
            world.Tick(10, 0.02f);
            long end = diver.Get<SkydiveDowned>().EndTick;   // 1초 뒤 = 60

            //  서버 부활을 흉내 낸다: 쓰러짐을 떼고 빔 위로 되돌린다.
            diver.Remove<SkydiveDowned>();
            void Drop() {
                diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 1.0f, 0f).ToNumerics();
                diver.Get<Velocity>().Linear = new Vector3(0f, -60f, 0f).ToNumerics();
            }
            Drop();
            world.Tick(end + 1, 0.02f);
            Assert.IsNull(diver.Get<SkydiveDowned>(), "부활 직후 2초 안 — 같은 빔에 다시 죽으면 고리에 갇힌다");

            Drop();
            world.Tick(end + 101, 0.02f);   // 2초(100틱) 지남
            Assert.IsNotNull(diver.Get<SkydiveDowned>(), "2초가 지나면 다시 걸린다");
        }

        [Test]
        public void 서버가_알려_준_레이저_쓰러짐에도_부활_뒤_2초_보호가_붙는다()
        {
            //  예측 못 하고 스냅샷으로 받은 쓰러짐 — 월드가 Begin을 안 불렀어도 보호는 같아야 서버와 갈리지 않는다.
            var (_, world, diver) = AboveBeam();
            diver.Add(new SkydiveDowned { StartTick = 5, EndTick = 55, Cause = SkydiveRespawnCause.Laser });
            world.Tick(6, 0.02f);
            diver.Remove<SkydiveDowned>();
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 1.0f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -60f, 0f).ToNumerics();
            world.Tick(60, 0.02f);
            Assert.IsNull(diver.Get<SkydiveDowned>());
        }

        [Test]
        public void 레이저_보호는_되감으면_그_틱_값으로_돌아간다()
        {
            var (_, world, diver) = AboveBeam();
            world.SaveState(9);
            world.Tick(10, 0.02f);
            world.SaveState(10);
            Assert.IsNotNull(diver.Get<SkydiveLaserGrace>(), "쓰러지면 보호가 붙는다");
            world.LoadState(9);
            Assert.IsNull(diver.Get<SkydiveLaserGrace>(), "닿기 전으로 되감으면 보호도 없다");
            world.LoadState(10);
            Assert.AreEqual(diver.Get<SkydiveDowned>().EndTick + 100, diver.Get<SkydiveLaserGrace>()?.EndTick);
        }

        [Test]
        public void 같은_틱에_치명_착지와_레이저가_겹치면_착지가_이긴다()
        {
            //  바닥 바로 위를 가로지르는 빔 — 치명 속도로 내려앉는 틱에 몸이 이 빔도 지난다.
            var lasers = new LaserField();
            lasers.Add(new Laser(new System.Numerics.Vector3(-5f, 0.5f, 0f), length: 10f, radius: 0.1f,
                startAngle: 0f, angularSpeed: 0f, sweepHalfRange: 0f, period: 0, onTicks: 0, phase: 0));
            var (_, _, diver) = LandAt(45f, lasers: lasers);
            Assert.AreEqual(SkydiveRespawnCause.Landing, diver.Get<SkydiveDowned>()?.Cause);

            var (_, _, control) = LandAt(10f, lasers: lasers);   // 느리게 닿으면 착지는 무사 → 레이저가 잡는다(빔이 실제로 닿는다는 대조)
            Assert.AreEqual(SkydiveRespawnCause.Laser, control.Get<SkydiveDowned>()?.Cause);
        }

        [TearDown]
        public void DestroyDoors()
        {
            foreach (var root in doorRoots)
            {
                if (root != null) { UnityEngine.Object.DestroyImmediate(root); }
            }
            doorRoots.Clear();
        }

        //  네 구간이 다 나오는 문: 0~9 열림, 10~14 닫히는 중, 15~34 닫힘, 35~39 열리는 중.
        DoorVolume MakeDoor()
        {
            var root = new GameObject("Door");
            doorRoots.Add(root);

            var volume = root.AddComponent<DoorVolume>();
            volume.HalfWidth = 8f;
            volume.HalfDepth = 4f;
            volume.Thickness = 0.5f;
            volume.AxisAngleDegrees = 0f;
            volume.Period = 40;
            volume.OpenTicks = 10;
            volume.MoveTicks = 5;
            volume.Phase = 0;

            volume.PanelA = new GameObject("PanelA").transform;
            volume.PanelA.SetParent(root.transform, worldPositionStays: false);
            volume.PanelB = new GameObject("PanelB").transform;
            volume.PanelB.SetParent(root.transform, worldPositionStays: false);
            return volume;
        }

        //  "틱이 끝난 뒤" 세로 간격이 (1.0, 1.8)에 오게 하는 시작 간격. 떨어지는 속도가 다르면
        //  한 틱에 좁혀지는 양도 달라서 값이 둘이다 — 초속 60이면 1.2m, 6이면 0.12m를 간다.
        const float HardSpawnGap = 2.6f;   // 1.2m 좁혀져 ≈1.41
        const float SoftSpawnGap = 1.6f;   // 0.12m 좁혀져 ≈1.49

        static Entity DiverAt(string id, float x, float y)
        {
            var e = Diver(id);
            e.Get<GameFramework.World.Transform>().Position = new Vector3(x, y, 0f).ToNumerics();
            return e;
        }

        //  예외 분기(간격 ≤ 1.0에서 거리 0 → 규칙으로 정한 법선)로 통과하지 않았음을 못 박는다.
        static void AssertVerticalContact(EntityRegistry r, string lowerId, string upperId)
        {
            float gap = HeightOf(r, upperId) - HeightOf(r, lowerId);
            Assert.Greater(gap, 1.0f,
                $"세로 간격 {gap:F3}은 심 선분이 겹치는 구간이라 접촉 법선이 기하가 아니라 " +
                "규칙으로 정해진다 — 이 테스트는 판별을 시험하지 못한다");
        }

        [Test]
        public void 남의_머리에_세게_떨어지면_죽을_속도가_기록된다()
        {
            var registry = new EntityRegistry();
            registry.Add(DiverAt("a", 0f, 1000f));
            var upper = DiverAt("b", 0f, 1000f + HardSpawnGap);
            upper.Get<Velocity>().Linear = new Vector3(0f, -60f, 0f).ToNumerics();
            registry.Add(upper);

            var world = World(registry);   // 면이 없는 하늘 — 맵 접지가 섞이지 않는다
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            AssertVerticalContact(registry, "a", "b");
            Assert.Greater(ImpactOf(registry, "b"), 15f);
        }

        [Test]
        public void 남의_머리에_살살_내려오면_서고_죽지_않는다()
        {
            var registry = new EntityRegistry();
            registry.Add(DiverAt("a", 0f, 1000f));
            var upper = DiverAt("b", 0f, 1000f + SoftSpawnGap);
            upper.Get<Velocity>().Linear = new Vector3(0f, -6f, 0f).ToNumerics();
            registry.Add(upper);

            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            AssertVerticalContact(registry, "a", "b");
            Assert.IsTrue(registry.Get("b").Get<GroundState>().IsGrounded);
            Assert.LessOrEqual(ImpactOf(registry, "b"), 15f);
        }

        [Test]
        public void 옆으로_부딪히면_접지도_충격도_없다()
        {
            var registry = new EntityRegistry();
            registry.Add(DiverAt("a", 0f, 1000f));
            registry.Add(DiverAt("b", 0.5f, 1000f));

            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            Assert.IsFalse(registry.Get("a").Get<GroundState>().IsGrounded);
            Assert.IsFalse(registry.Get("b").Get<GroundState>().IsGrounded);
            Assert.AreEqual(0f, ImpactOf(registry, "a"), 1e-4f);
            Assert.AreEqual(0f, ImpactOf(registry, "b"), 1e-4f);
        }

        //  "틱이 끝난 뒤" 세로 간격이 (0.12, 1.0)에 오게 하는 시작 간격. 이 구간이 조용히
        //  실패하던 자리다 — 심 선분(길이 1.0)이 겹쳐 <b>틱 끝 모습의 접촉 방향에 세로 성분이
        //  아예 없다</b>. 초속 90(다이브)이면 한 틱에 ≈1.79 m를 가므로 2.4 − 1.79 ≈ 0.61.
        const float StompSpawnGap = 2.4f;
        [Test]
        public void 엉덩방아가_끝나면_다시_걷는다()
        {
            var (_, world, diver) = LandAt(22f);
            diver.Get<InputBuffer>().Current = new InputCommand { Horizontal = 1f };
            for (long t = 11; t < 35; t++) { world.Tick(t, 0.02f); }
            var v = diver.Get<Velocity>().Linear;
            Assert.AreEqual(0f, new Vector2(v.X, v.Z).magnitude, Tolerance, "잠긴 동안은 입력이 안 먹는다");
            for (long t = 35; t < 45; t++) { world.Tick(t, 0.02f); }
            v = diver.Get<Velocity>().Linear;
            Assert.Greater(new Vector2(v.X, v.Z).magnitude, 1f, "풀리면 걷는다");
        }

        [Test]
        public void 착지_반죽을_되감아_다시_돌려도_같은_틱에_같은_끝으로_걸린다()
        {
            //  내 화면은 착지 틱을 사이에 두고 자주 되감는다 — 재생에서 시작·끝 틱이 라이브와 같아야 보정이 일치로 본다.
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Add(new StormState());
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 45f * 0.02f * 3.5f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -45f, 0f).ToNumerics();
            registry.Add(diver);
            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map, config: Config(lethal: 30f, stumble: 18f));
            world.GameplayStartTick = 0;
            world.SaveState(0);
            for (long t = 1; t <= 10; t++) { world.Tick(t, 0.02f); world.SaveState(t); }
            var live = diver.Get<SkydiveDowned>();
            Assert.IsNotNull(live, "라이브에서 반죽이 났다");
            long start = live.StartTick, end = live.EndTick;

            Assert.IsTrue(world.LoadState(0));
            Assert.IsFalse(diver.Has<SkydiveDowned>(), "되감으면 반죽 전으로 돌아간다");
            for (long t = 1; t <= 10; t++) { world.Tick(t, 0.02f); }
            var replay = diver.Get<SkydiveDowned>();
            Assert.IsNotNull(replay);
            Assert.AreEqual(start, replay.StartTick);
            Assert.AreEqual(end, replay.EndTick);
        }

        [Test]
        public void 엉덩방아를_되감아_다시_돌려도_같다()
        {
            var registry = new EntityRegistry();
            var diver = Diver("a");
            diver.Add(new StormState());
            diver.Get<GameFramework.World.Transform>().Position = new Vector3(0f, 22f * 0.02f * 3.5f, 0f).ToNumerics();
            diver.Get<Velocity>().Linear = new Vector3(0f, -22f, 0f).ToNumerics();
            registry.Add(diver);
            var map = new HalfSpaceQuery();
            map.AddGround(0f);
            var world = World(registry, map, config: Config(lethal: 30f, stumble: 18f));
            world.GameplayStartTick = 0;
            world.SaveState(0);
            for (long t = 1; t <= 10; t++) { world.Tick(t, 0.02f); world.SaveState(t); }
            var storm = diver.Get<StormState>();
            Assert.AreEqual(StormHazardKind.HardLanding, storm.LastHitKind, "라이브에서 엉덩방아가 났다");
            long hitTick = storm.LastHitTick, endTick = storm.StunEndTick;
            Vector3 position = diver.Get<GameFramework.World.Transform>().Position.ToUnity();

            Assert.IsTrue(world.LoadState(0));
            Assert.AreNotEqual(StormHazardKind.HardLanding, diver.Get<StormState>().LastHitKind, "되감으면 엉덩방아 전으로 돌아간다");
            for (long t = 1; t <= 10; t++) { world.Tick(t, 0.02f); }
            storm = diver.Get<StormState>();
            Assert.AreEqual(hitTick, storm.LastHitTick);
            Assert.AreEqual(endTick, storm.StunEndTick);
            Assert.AreEqual(0f, Vector3.Distance(position, diver.Get<GameFramework.World.Transform>().Position.ToUnity()), Tolerance);
        }

        //  공중에서 떨어지는 남의 몸 위에 닿는 것은 엉덩방아가 아니다 — 둘 다 떨어지는 중이라 세계 기준
        //  낙하 속도는 부딪힌 세기가 아니다(엉덩방아는 맵 바닥에 닿을 때만).
        [Test]
        public void 공중에서_남의_몸에_닿으면_엉덩방아가_아니다()
        {
            var registry = new EntityRegistry();
            var lower = DiverAt("a", 0f, 1000f);
            lower.Add(new StormState());
            registry.Add(lower);
            var upper = DiverAt("b", 0.3f, 1000f + Config().BodyHeight + 0.2f);
            upper.Add(new StormState());
            upper.Get<Velocity>().Linear = new Vector3(0f, -22f, 0f).ToNumerics();
            registry.Add(upper);

            var world = World(registry, config: Config(lethal: 30f, stumble: 18f));
            world.GameplayStartTick = 0;
            world.Tick(0, 0.02f);

            Assert.IsTrue(upper.Get<GroundState>().IsGrounded, "실제로 몸 위에 닿았다");
            Assert.Greater(ImpactOf(registry, "b"), 18f, "엉덩방아 칸 속도로 닿았다");
            Assert.AreEqual(0, upper.Get<StormState>().StunEndTick);
        }

        const float StompFallSpeed = 90f;

        //  일부러 가로로 조금 어긋나게 둔다. 정확히 포개면 심 거리가 0이 되어 BodyOverlap의 예외
        //  분기(규칙으로 정한 아래 방향)로 빠져 <b>옛 코드에서도</b> 접지가 나온다 — 실제 플레이에서
        //  x·z가 딱 맞아떨어지는 일은 없으니 그 우연에 기대면 회귀를 못 잡는다.
        const float StompSideOffset = 0.3f;

        //  몸싸움이 풀기 <b>직전</b>의 세로 간격. 해소가 끝난 자리로는 잴 수 없다 — 밀어내기가
        //  이미 간격을 벌려 놓았기 때문이다. 가로로 멀찍이 떼어 놓아도 세로 운동은 똑같다:
        //  맵도 없고(하늘) 가로로 미는 힘도 없다.
        static float GapBeforeContact(float spawnGap, float fallSpeed)
        {
            var registry = new EntityRegistry();
            registry.Add(DiverAt("a", 0f, 1000f));
            var upper = DiverAt("b", 50f, 1000f + spawnGap);   // 서로 닿을 수 없는 거리
            upper.Get<Velocity>().Linear = new Vector3(0f, -fallSpeed, 0f).ToNumerics();
            registry.Add(upper);

            var world = World(registry);
            world.GameplayStartTick = 0;
            world.Tick(0, 0.02f);

            return HeightOf(registry, "b") - HeightOf(registry, "a");
        }

        [Test]
        public void 깊이_파고든_밟기도_접지와_치명_충격을_남긴다()
        {
            var registry = new EntityRegistry();
            registry.Add(DiverAt("a", 0f, 1000f));
            var upper = DiverAt("b", StompSideOffset, 1000f + StompSpawnGap);
            upper.Get<Velocity>().Linear = new Vector3(0f, -StompFallSpeed, 0f).ToNumerics();
            registry.Add(upper);

            var world = World(registry);   // 면이 없는 하늘 — 맵 접지가 섞이지 않는다
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            float freeGap = GapBeforeContact(StompSpawnGap, StompFallSpeed);
            AssertDeepOverlapContact(freeGap);

            float resolvedGap = HeightOf(registry, "b") - HeightOf(registry, "a");
            TestContext.WriteLine(
                $"밟기: 해소 전 세로 간격 {freeGap:F4} m → 해소 뒤 {resolvedGap:F4} m " +
                $"(벌어진 양 {resolvedGap - freeGap:F4} m, 한 몸당 {(resolvedGap - freeGap) * 0.5f:F4} m)");

            Assert.IsTrue(registry.Get("b").Get<GroundState>().IsGrounded, "밟은 쪽이 접지로 안 잡혔다");
            Assert.Greater(ImpactOf(registry, "b"), 15f, "죽을 속도가 안 기록됐다");
        }

        //  이 테스트가 <b>정말</b> 깨지던 구간을 재고 있는지 못 박는다. 값이 흘러 세로 간격이
        //  (1.0, 1.8)로 돌아가면 이 테스트는 "이미 되던 것"을 재며 엉뚱한 이유로 초록이 된다.
        static void AssertDeepOverlapContact(float gap)
        {
            Assert.Greater(gap, 0.12f, $"세로 간격 {gap:F3}이 너무 좁다");
            Assert.Less(gap, 1.0f,
                $"세로 간격 {gap:F3}은 심 선분이 안 겹치는 구간이라 예전 코드도 세로 법선을 냈다 " +
                "— 이 테스트가 회귀를 못 잡는다");

            //  같은 말을 기하로 한 번 더. 틱 끝 모습의 방향에 세로 성분이 0이어야 "예전엔 접지가
            //  아예 안 나오던 자리"다.
            Assert.IsTrue(BodyOverlap.TryCompute(
                Vector3.zero, new Vector3(StompSideOffset, gap, 0f),
                0.4f, 1.8f, out Vector3 endPushDir, out _), "겹치지도 않았다");
            Assert.AreEqual(0f, endPushDir.y, 1e-6f,
                "틱 끝 모습의 접촉 방향에 세로 성분이 남아 있다 — 예전 코드로도 접지가 나오는 자리다");
        }

        [Test]
        public void 빠르게_옆에서_부딪혀도_접지가_안_생긴다()
        {
            //  옆으로_부딪히면_접지도_충격도_없다는 둘이 나란히 떨어져 <b>상대 이동이 0</b>이라
            //  훑기가 아예 돌지 않는다(틱 끝 모습으로 물러선다). 서로 다가오는 경우도 따로 본다 —
            //  C1의 실패 모습이 바로 "옆으로 밀리고 접지가 없다"라, 훑기가 옆 접촉까지 세로로
            //  오인하기 시작해도 그 테스트로는 못 잡는다.
            var registry = new EntityRegistry();
            var left = DiverAt("a", -0.6f, 1000f);
            left.Get<Velocity>().Linear = new Vector3(12f, 0f, 0f).ToNumerics();
            registry.Add(left);
            var right = DiverAt("b", 0.6f, 1000f);
            right.Get<Velocity>().Linear = new Vector3(-12f, 0f, 0f).ToNumerics();
            registry.Add(right);

            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            //  실제로 부딪혔는지부터. 자리만 보면 안 된다 — 안 닿아도 가로 거리는 0.8보다 작다.
            //  가로 속도가 뒤집혀야 접촉이 있었다는 증거가 된다(들어올 때 +12였다).
            Assert.Less(registry.Get("a").Get<Velocity>().Linear.ToUnity().x, 0f,
                "가로 속도가 안 튕겼다 — 이 테스트가 옆 충돌을 재고 있지 않다");

            Assert.IsFalse(registry.Get("a").Get<GroundState>().IsGrounded);
            Assert.IsFalse(registry.Get("b").Get<GroundState>().IsGrounded);
            Assert.AreEqual(0f, ImpactOf(registry, "a"), 1e-4f);
            Assert.AreEqual(0f, ImpactOf(registry, "b"), 1e-4f);
        }

        [Test]
        public void 몸이_서로_통과하지_않는다()
        {
            var registry = new EntityRegistry();
            registry.Add(DiverAt("a", 0f, 1000f));
            registry.Add(DiverAt("b", 0.3f, 1000f));

            var world = World(registry);
            world.GameplayStartTick = 0;

            world.Tick(0, 0.02f);

            Vector3 pa = registry.Get("a").Get<GameFramework.World.Transform>().Position.ToUnity();
            Vector3 pb = registry.Get("b").Get<GameFramework.World.Transform>().Position.ToUnity();
            float horizontal = new Vector2(pb.x - pa.x, pb.z - pa.z).magnitude;
            Assert.GreaterOrEqual(horizontal, 0.79f);   // 지름 0.8 − 허용 겹침 0.01
        }

        //  결과가 아니라 질의 시점의 상태를 적어 둔다 — 재려는 것이 "언제"이기 때문이다.
        class PanelPoseAtRaycast : GameFramework.Physics.ICollisionQuery
        {
            readonly DoorVolume door;

            public bool Sampled { get; private set; }
            public float PanelX { get; private set; }

            public PanelPoseAtRaycast(DoorVolume door) => this.door = door;

            public GameFramework.Physics.CollisionHit Raycast(
                Vector3 origin, Vector3 direction, float distance, int layerMask)
            {
                if (Sampled == false)
                {
                    Sampled = true;
                    PanelX = door.PanelA.localPosition.x;
                }
                return GameFramework.Physics.CollisionHit.None;
            }

            public GameFramework.Physics.CollisionHit CapsuleCast(
                Vector3 point1, Vector3 point2, float radius,
                Vector3 direction, float distance, int layerMask)
                => GameFramework.Physics.CollisionHit.None;

            public GameFramework.Physics.CollisionHit[] OverlapSphere(
                Vector3 center, float radius, int layerMask)
                => System.Array.Empty<GameFramework.Physics.CollisionHit>();
        }
    }
}
