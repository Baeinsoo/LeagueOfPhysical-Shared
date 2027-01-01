using GameFramework;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class ArcheryWorldTests
    {
        //  ArcheryWorld가 "자리마다 화살 다시 채우기"를 위해 코스를 묻는다. 여기 시험들은
        //  **웨이브(원형) 설정**이라 StepCount가 0이고 ArrowsPerStand도 0이라 리필이 통째로
        //  건너뛰어진다 — 즉 이 코스는 시험 내용을 바꾸지 않는다.
        private sealed class ZeroSeed : IMatchSeed { public ulong Value => 1UL; }

        private static ArcheryCourse WaveCourse(ArcheryConfig config)
            => new ArcheryCourse(config, new ZeroSeed(), new string[0], TickInterval, () => null);

        const float TickInterval = 0.02f;

        //  이 파일은 화살 목록·되감기를 잰다 — 흔들림은 관심사가 아니므로 shakeMaxDegrees=0으로 꺼 둔다.
        static ArcheryConfig NoSwayConfig() => new ArcheryConfig(
            wavePeriodTicks: 100, minTargets: 1, maxTargets: 1,
            spawnRadius: 1f, spawnMinY: 0f, spawnMaxY: 1f, minSeparation: 1f,
            trapRatioMin: 0f, trapRatioMax: 0f,
            shakeFreeSeconds: 1f, shakeRampSeconds: 1f, shakeMaxDegrees: 0f,
            riseHeightMin: 0.1f, riseHeightMax: 0.1f, staggerTicks: 1, restTicks: 1,
            kinds: null);

        static (ArcheryWorld world, EntityRegistry registry, Entity archer) Make()
        {
            var registry = new EntityRegistry();
            var archer = new Entity("archer-1");
            archer.Add(new GameFramework.World.Transform());
            // Velocity가 없으면 WorldBase.SaveState가 이 몸의 프레임을 기록하지 않고,
            // 그러면 LoadState가 프레임을 못 찾아 LoadGameState까지 가지도 못한다.
            archer.Add(new Velocity());
            archer.Add(new ArcheryAim());
            archer.Add(new InputBuffer());
            archer.Add(new Simulated());
            registry.Add(archer);

            var world = ArcheryWorldFixture.Still(registry, new ArcheryAimSystem(NoSwayConfig()), WaveCourse(NoSwayConfig()), TickInterval);
            return (world, registry, archer);
        }

        static void Feed(Entity entity, bool drawing, bool release)
        {
            //  당김은 손가락이 끈 거리가 정한다 — 완전히 당긴 상태를 먹인다(임계치 미만이면 안 쏜다).
            entity.Get<InputBuffer>().Current = new InputCommand
            {
                Drawing = drawing, Release = release, DrawRatio = 1f,
            };
        }

        //  시위가 시간을 두고 차오르므로(ArcheryAimSystem.DrawRisePerSecond) 임계치를 넘길
        //  때까지 여러 틱을 잡고 있어야 한다. 10틱(0.2초)이면 임계치(0.075초)를 넉넉히 넘는다.
        const long HoldTicks = 10;

        //  임계치를 넘길 때까지 [1, tick]을 잡고 있다가 tick+1에 뗀다.
        static void DrawThenRelease(Entity archer, ArcheryWorld world)
        {
            for (long t = 1; t <= HoldTicks; t++)
            {
                Feed(archer, drawing: true, release: false);
                world.Tick(t, TickInterval);
            }
            Feed(archer, drawing: false, release: true);
            world.Tick(HoldTicks + 1, TickInterval);
        }

        [Test]
        public void 쏘면_화살_목록에_들어간다()
        {
            var (world, _, archer) = Make();

            DrawThenRelease(archer, world);

            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual("archer-1", world.Shots[0].ShooterId);
        }

        [Test]
        public void 쏘면_발사_사건이_이벤트_버퍼에_쌓인다()
        {
            var (world, _, archer) = Make();

            DrawThenRelease(archer, world);

            int fired = 0;
            foreach (var e in world.EventBuffer.Snapshot)
            {
                if (e is ArcheryShotFiredEvent) { fired++; }
            }
            Assert.AreEqual(1, fired);
        }

        [Test]
        public void 받아들인_남의_발사가_목록에_들어간다()
        {
            var (world, _, _) = Make();

            world.IngestRemoteShot(new ArcheryShot("archer-9", 5, Vector3.zero, new Vector3(0f, 0f, 30f)));

            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual("archer-9", world.Shots[0].ShooterId);
        }

        [Test]
        public void 수명이_지난_화살은_사라진다()
        {
            var (world, _, archer) = Make();

            DrawThenRelease(archer, world);
            Assert.AreEqual(1, world.Shots.Count);

            Feed(archer, drawing: false, release: false);
            long expiryTick = (HoldTicks + 1) + (long)(ArcheryTrajectory.LifetimeSeconds / TickInterval) + 1;
            world.Tick(expiryTick, TickInterval);

            Assert.AreEqual(0, world.Shots.Count);
        }

        [Test]
        public void 되감으면_당김이_되살아난다()
        {
            var (world, _, archer) = Make();

            Feed(archer, drawing: true, release: false);
            world.Tick(10, TickInterval);
            world.SaveState(10);
            Assert.IsTrue(archer.Get<ArcheryAim>().Drawing);

            Feed(archer, drawing: false, release: true);
            world.Tick(11, TickInterval);
            Assert.IsFalse(archer.Get<ArcheryAim>().Drawing);

            world.LoadState(10);

            Assert.IsTrue(archer.Get<ArcheryAim>().Drawing);
            Assert.AreEqual(10, archer.Get<ArcheryAim>().DrawStartTick);
        }

        [Test]
        public void 되감으면_없던_화살도_사라진다()
        {
            var (world, _, archer) = Make();

            //  임계치를 넘길 때까지 잡고 있다가(아직 뗀 건 아니다) 그 시점을 저장한다.
            for (long t = 1; t <= HoldTicks; t++)
            {
                Feed(archer, drawing: true, release: false);
                world.Tick(t, TickInterval);
            }
            world.SaveState(HoldTicks);

            Feed(archer, drawing: false, release: true);
            world.Tick(HoldTicks + 1, TickInterval);
            Assert.AreEqual(1, world.Shots.Count);

            world.LoadState(HoldTicks);

            Assert.AreEqual(0, world.Shots.Count);
        }

        [Test]
        public void 되감아도_원격_엔티티_조준은_안_건드린다()
        {
            var (world, registry, archer) = Make();

            // 남의 몸 — 예측 대상이 아니라 스냅샷으로 따라온다(Simulated 없음).
            var remote = new Entity("archer-2");
            remote.Add(new GameFramework.World.Transform());
            remote.Add(new Velocity());
            remote.Add(new ArcheryAim { Yaw = 10f });
            remote.Add(new InputBuffer());
            registry.Add(remote);

            world.SaveState(10);

            // 되감는 사이 네트워크로 남의 새 조준이 도착한 상황.
            remote.Get<ArcheryAim>().Yaw = 77f;
            world.LoadState(10);

            Assert.AreEqual(77f, remote.Get<ArcheryAim>().Yaw, 1e-3f);   // 옛 값으로 덮이면 안 된다
        }

        private readonly System.Collections.Generic.List<GameObject> spawned =
            new System.Collections.Generic.List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned) { Object.DestroyImmediate(go); }
            spawned.Clear();
        }

        //  레인 하나, 사대는 원점, +z를 본다. 자리 하나(10m).
        private ArcheryRangeLayout OneLane()
        {
            var root = new GameObject("lane0");
            spawned.Add(root);
            var lane = root.AddComponent<ArcheryLane>();
            var stand = new GameObject("stand0");
            stand.transform.SetParent(root.transform);
            stand.transform.localPosition = new Vector3(0f, 1.3f, 10f);
            lane.Stands = new[] { stand.transform };
            return ArcheryRangeLayout.From(new[] { lane });
        }

        //  라운드 0 하나, 바람 8. 노출이 길어 쏘는 틱이 라운드 안에 든다.
        private static ArcheryConfig WindyShootOffConfig()
        {
            var kind = new ArcheryTargetKind(0.4f, 5, 0, false, ArcheryTargetShape.Face,
                new[] { new ArcheryRingBand(1f, 5) });
            var stands = new[] { new ArcheryRangeStand(0, 10f, 250, 0f, 0f, 0f, windMps2: 8f) };
            var range = new ArcheryRangeSettings(kind, stands, stepGapTicks: 200);
            return new ArcheryConfig(
                wavePeriodTicks: 100, minTargets: 1, maxTargets: 1,
                spawnRadius: 1f, spawnMinY: 0f, spawnMaxY: 1f, minSeparation: 1f,
                trapRatioMin: 0f, trapRatioMax: 0f,
                shakeFreeSeconds: 1f, shakeRampSeconds: 1f, shakeMaxDegrees: 0f,
                riseHeightMin: 0.1f, riseHeightMax: 0.1f, staggerTicks: 1, restTicks: 1,
                kinds: null, courseKind: ArcheryCourseKind.ShootOff, matchDurationTicks: 0, range: range);
        }

        //  라운드 둘(노출 250, 틈 200) — 라운드 0 결과는 390에 닫힌다.
        private static ArcheryConfig TwoRoundShootOffConfig(float shake = 0f, float shakeFace = 0f)
        {
            var kind = new ArcheryTargetKind(0.4f, 5, 0, false, ArcheryTargetShape.Face,
                new[] { new ArcheryRingBand(1f, 5) });
            var stands = new[] { new ArcheryRangeStand(0, 10f, 250, 0f, 0f), new ArcheryRangeStand(0, 10f, 250, 0f, 0f) };
            var range = new ArcheryRangeSettings(kind, stands, stepGapTicks: 200);
            return new ArcheryConfig(
                wavePeriodTicks: 100, minTargets: 1, maxTargets: 1,
                spawnRadius: 1f, spawnMinY: 0f, spawnMaxY: 1f, minSeparation: 1f,
                trapRatioMin: 0f, trapRatioMax: 0f,
                shakeFreeSeconds: 1f, shakeRampSeconds: 1f, shakeMaxDegrees: shake,
                riseHeightMin: 0.1f, riseHeightMax: 0.1f, staggerTicks: 1, restTicks: 1,
                kinds: null, courseKind: ArcheryCourseKind.ShootOff, matchDurationTicks: 0, range: range,
                shakeBaseRatio: 1f, shakeFaceDegrees: shakeFace);
        }

        private static Entity Seated(EntityRegistry registry, string id, bool simulated = true)
        {
            var archer = new Entity(id);
            archer.Add(new GameFramework.World.Transform());
            archer.Add(new Velocity());
            archer.Add(new ArcheryAim());
            archer.Add(new InputBuffer());
            archer.Add(new ArcheryStance(Vector3.zero, Vector3.forward));
            if (simulated)
            {
                archer.Add(new Simulated());
            }
            registry.Add(archer);
            return archer;
        }

        [Test]
        public void ShootOff에서는_각자_제_자리에_나란히_서고_라운드가_바뀌어도_그대로다()
        {
            var layout = OneLane();   // 사대는 원점, +z를 본다 → 오른쪽은 +x
            var config = TwoRoundShootOffConfig();
            var course = new ArcheryCourse(config, new ZeroSeed(), new[] { "a", "b", "c" }, TickInterval, () => layout);
            var registry = new EntityRegistry();
            var c = Seated(registry, "c");
            var a = Seated(registry, "a");
            var b = Seated(registry, "b");
            var world = ArcheryWorldFixture.Still(registry, new ArcheryAimSystem(config), course, TickInterval);
            world.GameplayStartTick = 0;

            for (long t = 0; t <= 460; t++)
            {
                world.Tick(t, TickInterval);
                if (t != 0 && t != 460) { continue; }
                Assert.AreEqual(-1.6f, a.Get<GameFramework.World.Transform>().Position.X, 1e-4f);
                Assert.AreEqual(0f, b.Get<GameFramework.World.Transform>().Position.X, 1e-4f);
                Assert.AreEqual(1.6f, c.Get<GameFramework.World.Transform>().Position.X, 1e-4f);
            }
        }

        //  세 명이 저마다 자기 과녁에 세 발씩.
        private (ArcheryWorld world, Entity[] archers, ArcheryCourse course) SetLanes(long start = 0)
        {
            var layout = OneLane();
            var kind = new ArcheryTargetKind(0.4f, 5, 0, false, ArcheryTargetShape.Face, new[] { new ArcheryRingBand(1f, 5) });
            var stands = new[] { new ArcheryRangeStand(0, 10f, 250, 0f, 0f), new ArcheryRangeStand(0, 10f, 250, 0f, 0f) };
            var config = new ArcheryConfig(100, 1, 1, 1f, 0f, 1f, 1f, 0f, 0f, 1f, 1f, 0f, 0.1f, 0.1f, 1, 1, null,
                                           ArcheryCourseKind.SetLanes, 0, new ArcheryRangeSettings(kind, stands, 200, arrowsPerStand: 3));
            var course = new ArcheryCourse(config, new ZeroSeed(), new[] { "a", "b", "c" }, TickInterval, () => layout);
            var registry = new EntityRegistry();
            var archers = new[] { "c", "a", "b" };
            foreach (var id in archers)
            {
                var e = Seated(registry, id);
                e.Add(new ArcheryQuiver());
                e.Add(new ArcheryScore());
            }
            var world = ArcheryWorldFixture.Still(registry, new ArcheryAimSystem(config), course, TickInterval);
            world.GameplayStartTick = start;
            return (world, new[] { registry.Get("a"), registry.Get("b"), registry.Get("c") }, course);
        }

        [Test]
        public void 세트에서는_자리_번호가_제_과녁_번호가_되고_제_과녁_가운데를_겨눈_화살이_거기_맞는다()
        {
            var (world, archers, course) = SetLanes();
            world.Tick(0, TickInterval);
            for (int seat = 0; seat < 3; seat++)
            {
                var archer = archers[seat];
                Assert.AreEqual(seat, archer.Get<ArcheryStance>().Seat);
                Vector3 to = course.ShootOffCenterAt(0, seat).Value
                           - (archer.Get<GameFramework.World.Transform>().Position.ToUnity() + Vector3.up * ArcheryAimSystem.EyeHeight);
                archer.Get<InputBuffer>().Current = new InputCommand
                {
                    Drawing = true, DrawRatio = 1f,
                    AimYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, AimPitch = Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg,
                };
            }
            for (long t = 1; t <= 20; t++) { world.Tick(t, TickInterval); }
            foreach (var archer in archers)
            {
                var held = archer.Get<InputBuffer>().Current;
                archer.Get<InputBuffer>().Current = new InputCommand { Release = true, DrawRatio = 1f, AimYaw = held.AimYaw, AimPitch = held.AimPitch };
            }
            world.Tick(21, TickInterval);
            Assert.AreEqual(3, world.Shots.Count);
            foreach (var shot in world.Shots)
            {
                int seat = shot.ShooterId[0] - 'a';
                Vector3 center = course.ShootOffCenterAt(0, seat).Value;
                Vector3 forward = course.ShootOffForwardAt(0, seat);
                float seconds = Vector3.Dot(center - shot.Origin, forward) / Vector3.Dot(shot.Velocity, forward);
                Assert.Less(Vector3.Distance(center, ArcheryTrajectory.PositionAt(shot, seconds)), 0.15f, shot.ShooterId);
            }
        }

        [Test]
        public void 세트에서는_한_라운드에_세_발까지_쏜다()
        {
            var (world, archers, _) = SetLanes();
            var archer = archers[0];
            int fired = 0;
            for (long t = 0; t < 200; t++)
            {
                bool release = t % 30 == 29;
                archer.Get<InputBuffer>().Current = new InputCommand { Drawing = release == false, Release = release, DrawRatio = 1f };
                int before = archer.Get<ArcheryQuiver>().Remaining;
                world.Tick(t, TickInterval);
                if (t > 0 && archer.Get<ArcheryQuiver>().Remaining < before) { fired++; }
            }
            Assert.AreEqual(3, fired);
            Assert.AreEqual(0, archer.Get<ArcheryQuiver>().Remaining);
        }

        private (ArcheryWorld world, Entity archer, ArcheryCourse course) OneArcher(int lost = 0, float shake = 0f, float shakeFace = 0f)
        {
            var layout = OneLane();
            var config = TwoRoundShootOffConfig(shake, shakeFace);
            var course = new ArcheryCourse(config, new ZeroSeed(), new[] { "a" }, TickInterval, () => layout);
            var registry = new EntityRegistry();
            var archer = Seated(registry, "a");
            archer.Add(new ArcheryQuiver());
            archer.Add(new ArcheryScore { Lost = lost });
            var world = ArcheryWorldFixture.Still(registry, new ArcheryAimSystem(config), course, TickInterval);
            world.GameplayStartTick = 0;
            return (world, archer, course);
        }

        private static void Hold(Entity archer)
            => archer.Get<InputBuffer>().Current = new InputCommand { Drawing = true, DrawRatio = 1f };

        [Test]
        public void 시간이_다_되면_당기고_있던_화살이_저절로_나간다()
        {
            var (world, archer, course) = OneArcher();
            long last = course.LastShotTick(0, 0);
            Hold(archer);
            for (long t = 0; t < last; t++) { world.Tick(t, TickInterval); }
            Assert.AreEqual(0, world.Shots.Count);

            world.Tick(last, TickInterval);
            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(last, world.Shots[0].FireTick);
        }

        //  서버 자리: [0, released)까지 당김이 제때 오고, 뗀 입력은 late틱 늦게 닿는다. 그동안은 직전 입력(당김)으로 메워진다.
        private static void ReleaseLate(ArcheryWorld world, Entity archer, long released, int late)
        {
            Hold(archer);
            for (long t = 0; t < released + late; t++) { world.Tick(t, TickInterval); }
            var buffer = archer.Get<InputBuffer>();
            buffer.LateCommands.Add(new System.Collections.Generic.KeyValuePair<long, InputCommand>(
                released, new InputCommand { Release = true, AimYaw = 2f, AimPitch = 1f }));
            buffer.Current = new InputCommand { AimYaw = 9f };
            world.Tick(released + late, TickInterval);
            buffer.LateCommands.Clear();
        }

        [TestCase(1)]
        [TestCase(8)]
        public void 뗀_입력이_늦게_닿아도_뗀_틱에_쏜_화살이_그대로_나간다(int late)
        {
            var (onTime, archerA, _) = OneArcher();
            Hold(archerA);
            for (long t = 0; t < 15; t++) { onTime.Tick(t, TickInterval); }
            archerA.Get<InputBuffer>().Current = new InputCommand { Release = true, AimYaw = 2f, AimPitch = 1f };
            onTime.Tick(15, TickInterval);

            var (world, archer, _) = OneArcher();
            ReleaseLate(world, archer, released: 15, late: late);

            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(15, world.Shots[0].FireTick);
            Assert.AreEqual(0f, (onTime.Shots[0].Velocity - world.Shots[0].Velocity).magnitude, 1e-3f, "덜 당긴 채 뗀 힘까지 같아야 한다");
            Assert.AreEqual(0, archer.Get<ArcheryQuiver>().Remaining);
        }

        [Test]
        public void 손떨림은_과녁_크기에_맞춰_줄고_늦게_닿은_뗌도_똑같다()
        {
            //  조준(2도)에서 옆으로 벗어난 각.
            static float SwayOf(ArcheryWorld world)
                => Mathf.Atan2(world.Shots[0].Velocity.x, world.Shots[0].Velocity.z) * Mathf.Rad2Deg - 2f;

            ArcheryWorld OnTime(float shakeFace)
            {
                var (world, archer, _) = OneArcher(shake: 3f, shakeFace: shakeFace);
                Hold(archer);
                for (long t = 0; t < 25; t++) { world.Tick(t, TickInterval); }
                archer.Get<InputBuffer>().Current = new InputCommand { Release = true, AimYaw = 2f, AimPitch = 1f };
                world.Tick(25, TickInterval);
                return world;
            }
            float seen = Mathf.Atan2(0.4f, 10f) * Mathf.Rad2Deg;
            float full = SwayOf(OnTime(0f)), half = SwayOf(OnTime(seen * 2f));
            Assert.Greater(Mathf.Abs(full), 0.2f, "시험이 재려는 흔들림이 없다");
            Assert.AreEqual(full * 0.5f, half, 0.01f);

            var (late, lateArcher, _) = OneArcher(shake: 3f, shakeFace: seen * 2f);
            ReleaseLate(late, lateArcher, released: 25, late: 4);
            Assert.AreEqual(half, SwayOf(late), 1e-3f);
        }

        [Test]
        public void 너무_늦게_닿은_뗌은_쏘지_않는다()
        {
            var (world, archer, _) = OneArcher();
            ReleaseLate(world, archer, released: 40, late: 9);
            Assert.AreEqual(0, world.Shots.Count);
        }

        [Test]
        public void 당긴_적이_없으면_늦은_뗌으로도_안_나간다()
        {
            var (world, archer, _) = OneArcher();
            for (long t = 0; t < 40; t++) { world.Tick(t, TickInterval); }
            var buffer = archer.Get<InputBuffer>();
            buffer.LateCommands.Add(new System.Collections.Generic.KeyValuePair<long, InputCommand>(
                38, new InputCommand { Release = true }));
            buffer.Current = new InputCommand();
            world.Tick(40, TickInterval);
            Assert.AreEqual(0, world.Shots.Count);
        }

        [Test]
        public void 시간이_다_돼_저절로_나간_뒤_닿은_늦은_뗌은_한_발을_더_쏘지_않는다()
        {
            var (world, archer, course) = OneArcher();
            ReleaseLate(world, archer, released: course.LastShotTick(0, 0) - 1, late: 4);
            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(course.LastShotTick(0, 0), world.Shots[0].FireTick);
        }

        //  서버의 진짜 입력 처리 순서(늦은 것 버리기 → 꺼내기 → 없으면 메우기)로 돌린다. arrives(t) = 틱 t에 보낸 묶음이 닿는 서버 틱.
        private static void RunServer(ArcheryWorld world, Entity archer, long until,
                                      System.Func<long, InputCommand> pressed, System.Func<long, long> arrives)
        {
            var system = new InputBufferSystem();
            var buffer = archer.Get<InputBuffer>();
            for (long now = 0; now <= until; now++)
            {
                for (long packet = System.Math.Max(0, now - 20); packet <= now; packet++)
                {
                    if (arrives(packet) != now) { continue; }
                    //  앱은 최근 3틱 입력을 겹쳐 보낸다.
                    for (long t = System.Math.Max(0, packet - 2); t <= packet; t++)
                    {
                        var command = pressed(t);
                        command.SequenceNumber = t;
                        system.Enqueue(buffer, t, command);
                    }
                }
                system.PruneBefore(buffer, now);
                if (system.Consume(buffer, now) == null) { system.PredictMissing(buffer, 8); }
                world.Tick(now, TickInterval);
            }
        }

        private static InputCommand DrawThenLetGo(long t, long from, long release) => new InputCommand
        {
            Drawing = t >= from && t < release, DrawRatio = t >= from && t < release ? 1f : 0f, Release = t == release, AimYaw = 2f, AimPitch = 1f,
        };

        //  start = 이 틱 입력부터 계속 늦는다. 0이면 당기기 시작한 것까지 늦고, 20이면 당기는 도중부터 늦는다.
        [TestCase(20, 1, 60)]
        [TestCase(20, 8, 60)]
        [TestCase(0, 1, 60)]
        [TestCase(0, 6, 60)]
        [TestCase(0, 6, 25)]
        public void 입력이_계속_늦어도_제때_온_것과_같은_화살이_나간다(int start, int late, int release)
        {
            var (onTime, archerA, _) = OneArcher();
            RunServer(onTime, archerA, 80, t => DrawThenLetGo(t, 10, release), t => t);
            var (world, archer, _) = OneArcher();
            RunServer(world, archer, 80, t => DrawThenLetGo(t, 10, release), t => t >= start ? t + late : t);

            Assert.AreEqual(1, onTime.Shots.Count);
            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(release, world.Shots[0].FireTick);
            Assert.AreEqual(0f, (onTime.Shots[0].Velocity - world.Shots[0].Velocity).magnitude, 1e-3f);
            Assert.AreEqual(10, archer.Get<ArcheryAim>().DrawStartTick);
        }

        //  시간이 끝나는 틱 언저리의 입력이 늦게 온다. 클라는 끝나는 틱까지 누르고 있으면 그 틱에 저절로 쏜다.
        [TestCase(-1, 1)]
        [TestCase(-1, 4)]
        [TestCase(-5, 8)]
        [TestCase(0, 6)]
        [TestCase(30, 1)]
        [TestCase(30, 6)]
        public void 시간이_끝날_때_뗀_것이_늦게_닿아도_쏜_사람_화면과_같은_화살이_나간다(int releaseFromLast, int late)
        {
            var (onTime, archerA, course) = OneArcher();
            long last = course.LastShotTick(0, 0);
            InputCommand Pressed(long t)
            {
                var command = DrawThenLetGo(t, 10, last + releaseFromLast);
                command.AimYaw = t * 0.1f;   // 겨누며 움직이는 중
                return command;
            }
            RunServer(onTime, archerA, last + 20, Pressed, t => t);
            var (world, archer, _) = OneArcher();
            RunServer(world, archer, last + 20, Pressed, t => t >= 20 ? t + late : t);

            Assert.AreEqual(1, onTime.Shots.Count);
            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(System.Math.Min(last, last + releaseFromLast), world.Shots[0].FireTick);
            Assert.AreEqual(0f, (onTime.Shots[0].Velocity - world.Shots[0].Velocity).magnitude, 1e-3f);
            Assert.AreEqual(0, archer.Get<ArcheryQuiver>().Remaining);
            Assert.IsFalse(archer.Get<ArcheryAim>().Drawing);
        }

        [Test]
        public void 시간이_끝날_때_끊겨_입력이_더_안_오면_당긴_화살을_쏜다()
        {
            var (world, archer, course) = OneArcher();
            long last = course.LastShotTick(0, 0);
            RunServer(world, archer, last + 20, t => DrawThenLetGo(t, 10, last + 50), t => t < last - 3 ? t : long.MaxValue);
            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(last, world.Shots[0].FireTick);
        }

        //  끝나기 조금 전부터 입력이 끊겼다가 밀린 것이 한꺼번에 닿는다. 서버의 짐작(8틱)은 기다리는 중에 바닥난다.
        [Test]
        public void 끝나기_직전에_끊겼다가_몰려_온_뗌도_쏜_사람_화면과_같은_화살이_된다([NUnit.Framework.Range(-8, -2)] int firstMissing)
        {
            var (onTime, archerA, course) = OneArcher();
            long last = course.LastShotTick(0, 0);
            InputCommand Pressed(long t)
            {
                var command = DrawThenLetGo(t, 10, last - 2);
                command.AimYaw = t * 0.1f;
                return command;
            }
            RunServer(onTime, archerA, last + 20, Pressed, t => t);
            var (world, archer, _) = OneArcher();
            RunServer(world, archer, last + 20, Pressed, t => t >= last + firstMissing ? System.Math.Max(t, last + 3) : t);
            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(last - 2, world.Shots[0].FireTick);
            Assert.AreEqual(0f, (onTime.Shots[0].Velocity - world.Shots[0].Velocity).magnitude, 1e-3f);
        }

        [Test]
        public void 끝나기_직전에_아주_끊겨도_엉뚱한_쪽으로_쏘지_않는다([NUnit.Framework.Range(-8, 0)] int firstMissing)
        {
            var (world, archer, course) = OneArcher();
            long last = course.LastShotTick(0, 0);
            RunServer(world, archer, last + 20, t => { var c = DrawThenLetGo(t, 10, last + 50); c.AimYaw = 40f; return c; },
                      t => t < last + firstMissing ? t : long.MaxValue);
            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(last, world.Shots[0].FireTick);
            Assert.AreEqual(40f, Mathf.Atan2(world.Shots[0].Velocity.x, world.Shots[0].Velocity.z) * Mathf.Rad2Deg, 1f);
        }

        [Test]
        public void 일찍_닫힌_라운드에는_돌아와도_못_쏜다()
        {
            var (world, archer, course) = OneArcher();
            world.Tick(0, TickInterval);
            course.CloseNextRound(50, 200);
            Hold(archer);
            for (long t = 51; t < course.LastShotTick(0, 0) && t < 240; t++)
            {
                world.Tick(t, TickInterval);
                Assert.IsFalse(archer.Get<ArcheryAim>().Drawing, $"틱 {t}");
            }
        }

        [Test]
        public void 시간이_끝날_때_취소한_것이_늦게_닿아도_쏘지_않는다()
        {
            var (world, archer, course) = OneArcher();
            long last = course.LastShotTick(0, 0);
            RunServer(world, archer, last + 20, t => t < last - 2 ? DrawThenLetGo(t, 10, 100000) : new InputCommand(), t => t >= 20 ? t + 4 : t);
            Assert.AreEqual(0, world.Shots.Count);
        }

        [Test]
        public void 늦음이_들쭉날쭉해도_화살이_나간다()
        {
            var (world, archer, _) = OneArcher();
            RunServer(world, archer, 80, t => DrawThenLetGo(t, 10, 60), t => t < 20 ? t : t + (t % 3 == 0 ? 4 : 2));
            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(60, world.Shots[0].FireTick);
        }

        [Test]
        public void 순서가_뒤바뀐_옛_묶음은_당김을_끊지_않는다()
        {
            //  34부터 당겼는데, 그 앞(33)에 보낸 묶음이 뒤늦게 40에 닿는다.
            var (world, archer, _) = OneArcher();
            RunServer(world, archer, 80, t => DrawThenLetGo(t, 34, 70), t => t == 33 ? 40 : t < 20 ? t : t + 2);
            Assert.AreEqual(1, world.Shots.Count);
            Assert.AreEqual(34, archer.Get<ArcheryAim>().DrawStartTick);
        }

        [Test]
        public void 늦게_닿은_취소_뒤에_톡_친_것은_쏘지_않는다()
        {
            //  10~29 당기다 취소, 34~37 살짝 당기고 뗐다 — 쏜 사람 화면에선 덜 당겨서 안 나갔다.
            var (world, archer, _) = OneArcher();
            RunServer(world, archer, 60, t => t < 30 ? DrawThenLetGo(t, 10, 1000) : DrawThenLetGo(t, 34, 38),
                      t => t < 28 ? t : t + 6);
            Assert.AreEqual(0, world.Shots.Count);
        }

        [Test]
        public void 시간이_지나면_다음_라운드까지_활을_못_든다()
        {
            var (world, archer, course) = OneArcher();
            Hold(archer);
            for (long t = course.LastShotTick(0, 0) + 1; t < course.RoundStartTick(1, 0); t++)
            {
                world.Tick(t, TickInterval);
                Assert.IsFalse(archer.Get<ArcheryAim>().Drawing, $"틱 {t}");
            }
            world.Tick(course.RoundStartTick(1, 0), TickInterval);
            Assert.IsTrue(archer.Get<ArcheryAim>().Drawing);
        }

        [Test]
        public void 탈락한_사람은_화살을_못_받는다()
        {
            var (world, archer, _) = OneArcher(lost: new ArcherySteps().StartSteps(1));
            Hold(archer);
            world.Tick(0, TickInterval);
            Assert.AreEqual(0, archer.Get<ArcheryQuiver>().Remaining);
            Assert.IsFalse(archer.Get<ArcheryAim>().Drawing);
        }

        [Test]
        public void ShootOff에서_명단의_몸이_다_모이기_전엔_아무도_옮기지_않는다()
        {
            //  명단은 셋인데 몸은 둘 — 클·서가 다른 명단으로 자리를 계산하면 영영 안 맞는다.
            var layout = OneLane();
            var config = TwoRoundShootOffConfig();
            var course = new ArcheryCourse(config, new ZeroSeed(), new[] { "a", "b", "c" }, TickInterval, () => layout);
            var registry = new EntityRegistry();
            var a = Seated(registry, "a");
            Seated(registry, "b");
            a.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(7f, 0f, 0f);
            var world = ArcheryWorldFixture.Still(registry, new ArcheryAimSystem(config), course, TickInterval);
            world.GameplayStartTick = 0;

            world.Tick(0, TickInterval);

            Assert.AreEqual(7f, a.Get<GameFramework.World.Transform>().Position.X, 1e-4f);
        }

        [Test]
        public void ShootOff에서_굴리지_않는_몸은_옮기지_않는다()
        {
            var layout = OneLane();
            var config = TwoRoundShootOffConfig();
            var course = new ArcheryCourse(config, new ZeroSeed(), new[] { "a", "b" }, TickInterval, () => layout);
            var registry = new EntityRegistry();
            Seated(registry, "a");
            var b = Seated(registry, "b", simulated: false);
            b.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(5f, 0f, 5f);
            var world = ArcheryWorldFixture.Still(registry, new ArcheryAimSystem(config), course, TickInterval);
            world.GameplayStartTick = 0;

            world.Tick(0, TickInterval);

            Assert.AreEqual(5f, b.Get<GameFramework.World.Transform>().Position.X, 1e-4f);
        }

        [Test]
        public void ShootOff에서_쏜_화살에는_그_틱의_바람이_실린다()
        {
            var layout = OneLane();
            var config = WindyShootOffConfig();
            var course = new ArcheryCourse(config, new ZeroSeed(), new[] { "archer-1" }, TickInterval, () => layout);

            var registry = new EntityRegistry();
            var archer = new Entity("archer-1");
            archer.Add(new GameFramework.World.Transform());
            archer.Add(new Velocity());
            archer.Add(new ArcheryAim());
            archer.Add(new InputBuffer());
            archer.Add(new Simulated());
            registry.Add(archer);

            var world = ArcheryWorldFixture.Still(registry, new ArcheryAimSystem(config), course, TickInterval);
            world.GameplayStartTick = 0;

            DrawThenRelease(archer, world);

            Assert.AreEqual(1, world.Shots.Count);
            var shot = world.Shots[0];
            Assert.AreEqual(course.WindAt(shot.FireTick, world.GameplayStartTick), shot.Wind);
            Assert.AreNotEqual(0f, shot.Wind.x);
        }
    }
}
