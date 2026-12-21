using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>태풍의 눈 몸개그 장애물(시제품) — 닿으면 튕기거나 기절하거나 떠오르고, 절대 죽이지 않는다.</summary>
    public class SkydiveStormTests
    {
        private const float Dt = 0.02f;

        private static SkydiveConfig Config() => new SkydiveConfig(
            spreadFallSpeed: 60f, diveFallSpeed: 90f, glideFallSpeed: 6f,
            spreadMoveSpeed: 12f, diveMoveSpeed: 9f, glideMoveSpeed: 14f,
            spreadTurnAccel: 22f, diveTurnAccel: 6f, glideTurnAccel: 18f,
            fallApproach: 29f, postureRate: 4f,
            bodyRadius: 0.4f, bodyHeight: 1.8f, groundY: 0f,
            staminaMax: 300f, glideDrain: 20f, groundRecover: 40f,
            groundMoveSpeed: 4f, groundAccel: 100f, jumpPower: 10f, poseClearance: 5f,
            fallBrake: 150f,
            glideWindLag: 0.2f, spreadWindLag: 2.06f, diveWindLag: 3.1f,
            landingLethalSpeed: 30f,
            restitution: 0.35f, downedSeconds: 1f,
            landingStumbleSpeed: 18f, stumbleSeconds: 0.5f);

        private static Entity Diver(Vector3 feet, Vector3 velocity)
        {
            var e = new Entity("d1");
            e.Add(new GameFramework.World.Transform { Position = new System.Numerics.Vector3(feet.x, feet.y, feet.z) });
            e.Add(new Velocity { Linear = new System.Numerics.Vector3(velocity.x, velocity.y, velocity.z) });
            e.Add(new Posture { Gliding = true });
            e.Add(new FinishState());
            e.Add(new StormState());
            return e;
        }

        [Test]
        public void 구름_쿠션을_위에서_밟으면_튕겨_오른다()
        {
            var field = new StormHazardField();
            field.Cushions.Add(new CloudCushion(new Vector3(0f, 100f, 0f), 5f));
            var d = Diver(new Vector3(1f, 99.5f, 0f), new Vector3(0f, -40f, 0f));

            new StormHazardSystem().Detect(d, 10, Dt, field, Config(), before: new Vector3(1f, 100.3f, 0f));

            Assert.Greater(d.Get<Velocity>().Linear.Y, 20f, "세게 떨어지면 높이 튕긴다");
            Assert.AreEqual(StormHazardKind.CloudCushion, d.Get<StormState>().LastHitKind);
            Assert.IsFalse(d.Get<Posture>().Gliding, "패러세일이 접힌다");
        }

        [Test]
        public void 구름_쿠션_옆을_지나가면_아무_일_없다()
        {
            var field = new StormHazardField();
            field.Cushions.Add(new CloudCushion(new Vector3(0f, 100f, 0f), 5f));
            var d = Diver(new Vector3(8f, 99.5f, 0f), new Vector3(0f, -40f, 0f));

            new StormHazardSystem().Detect(d, 10, Dt, field, Config(), before: new Vector3(8f, 100.3f, 0f));

            Assert.AreEqual(-40f, d.Get<Velocity>().Linear.Y, 1e-4f);
            Assert.AreEqual(-1, d.Get<StormState>().LastHitTick);
        }

        [Test]
        public void 먹구름에_박으면_기절해_조작이_잠긴다()
        {
            var field = new StormHazardField();
            var cloud = new StormCloud(y: 200f, orbit: 0f, startDegrees: 0f, degreesPerTick: 0f, bob: 0f, bobPeriod: 0, radius: 4f);
            field.Clouds.Add(cloud);
            var d = Diver(new Vector3(0f, 202f, 0f) - Vector3.up * 0.9f, new Vector3(0f, -30f, 0f));

            new StormHazardSystem().Detect(d, 100, Dt, field, Config(), before: new Vector3(0f, 205f, 0f));

            var s = d.Get<StormState>();
            Assert.IsTrue(s.ControlLocked(101), "다음 틱부터 기절");
            Assert.IsFalse(s.ControlLocked(100 + StormHazardSystem.Ticks(StormHazardSystem.StunSeconds, Dt)), "정해진 시간 뒤 풀린다");
        }

        [Test]
        public void 정하지_않는_몸이_먹구름에_박히면_튕기기만_하고_기절은_서버를_기다린다()
        {
            //  남의 지지직은 서버 확정 뒤에 보인다 — 틀린 예측의 "지지직했다 멀쩡"이 티가 나서(스펙 §8.8).
            var field = new StormHazardField();
            field.Clouds.Add(new StormCloud(y: 200f, orbit: 0f, startDegrees: 0f, degreesPerTick: 0f, bob: 0f, bobPeriod: 0, radius: 4f));
            var d = Diver(new Vector3(0f, 202f, 0f) - Vector3.up * 0.9f, new Vector3(0f, -30f, 0f));

            new StormHazardSystem().Detect(d, 100, Dt, field, Config(), before: new Vector3(0f, 205f, 0f), decides: false);

            var s = d.Get<StormState>();
            Assert.Greater(d.Get<Velocity>().Linear.Y, 0f, "튕겨 나가는 움직임은 예측한다");
            Assert.AreEqual(0, s.StunEndTick, "기절 끝 틱은 서버 값으로만");
            Assert.AreEqual(-1, s.LastHitTick, "\"지지직!\"도 서버 값으로만");
            Assert.IsTrue(s.ControlLocked(101), "기다리는 동안 조작은 잠근다 — 서버에선 이미 기절이다");
            Assert.AreEqual(100, s.PendingStunStartTick);
            Assert.Greater(s.CloudReadyTick, 100, "같은 구름에 매 틱 다시 튕기지 않는다");
        }

        [Test]
        public void 정하지_않는_몸은_먹구름에_박혀도_패러세일을_접지_않는다()
        {
            //  리뷰 I-2: 패러세일 접힘은 가장 눈에 띄는 자세 변화다 — 남의 몸은 서버 스냅이 접는다.
            var field = new StormHazardField();
            field.Clouds.Add(new StormCloud(y: 200f, orbit: 0f, startDegrees: 0f, degreesPerTick: 0f, bob: 0f, bobPeriod: 0, radius: 4f));
            var mine = Diver(new Vector3(0f, 202f, 0f) - Vector3.up * 0.9f, new Vector3(0f, -30f, 0f));
            var other = Diver(new Vector3(0f, 202f, 0f) - Vector3.up * 0.9f, new Vector3(0f, -30f, 0f));
            var sys = new StormHazardSystem();

            sys.Detect(mine, 100, Dt, field, Config(), before: new Vector3(0f, 205f, 0f));
            sys.Detect(other, 100, Dt, field, Config(), before: new Vector3(0f, 205f, 0f), decides: false);

            Assert.IsFalse(mine.Get<Posture>().Gliding, "양성 대조 — 정하는 몸은 접힌다");
            Assert.IsTrue(other.Get<Posture>().Gliding);
        }

        [Test]
        public void 정하지_않는_몸도_소에게_연달아_맞지_않는다()
        {
            //  리뷰 M-1: 소 쉬는 시간이 맞은 종류(서버 값으로만 적힘)에 기대 있어, 남의 몸은 닿아 있는 매 틱 다시 밀렸다.
            var field = new StormHazardField();
            var cow = new CowRun(200f, 0f, 0f, 0f, 20f, 0);
            field.Cows.Add(cow);
            Vector3 at = cow.PositionAt(100);
            Vector3 feet = at - Vector3.up * 0.9f + Vector3.forward * 1f;
            var d = Diver(feet, Vector3.zero);
            var sys = new StormHazardSystem();

            sys.Detect(d, 100, Dt, field, Config(), before: feet, decides: false);
            Assert.Greater(new Vector2(d.Get<Velocity>().Linear.X, d.Get<Velocity>().Linear.Z).magnitude, 10f, "실제로 맞았다");
            d.Get<Velocity>().Linear = System.Numerics.Vector3.Zero;
            sys.Detect(d, 101, Dt, field, Config(), before: feet, decides: false);

            Assert.AreEqual(0f, d.Get<Velocity>().Linear.Length(), 1e-4f, "쉬는 시간 안엔 다시 밀지 않는다");
        }

        [Test]
        public void 기다림보다_옛_스냅의_서버_기절은_이번_기다림을_풀지_않는다()
        {
            //  리뷰 M-3: 너무 늦어 재생을 생략하는 길은 지금 상태에 옛 스냅을 덮는다 — 예전 기절이 이번 기다림을 지우면 안 된다.
            var s = new StormState { PendingStunStartTick = 100, PendingStunEndTick = 170 };
            Assert.IsFalse(s.ResolvePending(snapTick: 95, serverStunEndTick: 120));
            Assert.AreEqual(170, s.PendingStunEndTick);
        }

        [Test]
        public void 정하지_않는_몸은_갈매기에_맞아도_머리에_새를_얹지_않는다()
        {
            var field = new StormHazardField();
            var flock = new GullFlock(200f, 0f, 0f, 0f, 20f, 1, 0);   //  멈춘 떼 — 선두가 x=-10, 벽(60) 안
            field.Flocks.Add(flock);
            Vector3 bird = flock.BirdAt(0, 100);
            var d = Diver(bird - Vector3.up * 0.9f, Vector3.zero);

            new StormHazardSystem().Detect(d, 100, Dt, field, Config(), before: bird - Vector3.up * 0.9f, decides: false);

            var s = d.Get<StormState>();
            Assert.Greater(s.GullReadyTick, 100, "실제로 맞았다 — 안 맞아서 초록이면 아무것도 안 잰 것");
            Assert.AreEqual(0, s.GullOnHeadEndTick, "머리 위 갈매기는 서버 값으로만");
            Assert.AreEqual(0, s.StunEndTick);
        }

        [Test]
        public void 서버가_기절을_안_보내면_기다림을_푼다()
        {
            var s = new StormState { PendingStunStartTick = 100, PendingStunEndTick = 170 };
            Assert.IsFalse(s.ResolvePending(snapTick: 105, serverStunEndTick: 0), "너무 이른 스냅은 아직 답이 아니다 — 서버가 몇 틱 늦게 맞을 수 있다");
            Assert.AreEqual(170, s.PendingStunEndTick);
            Assert.IsTrue(s.ResolvePending(snapTick: 110, serverStunEndTick: 0), "충분히 지났는데 기절이 없으면 예측이 틀린 것");
            Assert.AreEqual(0, s.PendingStunEndTick);
            Assert.IsFalse(s.ControlLocked(120), "다시 움직인다");
        }

        [Test]
        public void 서버가_기절을_보내면_기다림은_서버_기절에_넘긴다()
        {
            var s = new StormState { PendingStunStartTick = 100, PendingStunEndTick = 170 };
            Assert.IsTrue(s.ResolvePending(snapTick: 102, serverStunEndTick: 160), "이른 스냅이라도 서버 기절이 오면 그것이 답이다");
            Assert.AreEqual(0, s.PendingStunEndTick, "서버 기절보다 길게 잠그지 않는다");
        }

        [Test]
        public void 기다림이_없으면_스냅이_와도_아무_일_없다()
        {
            var s = new StormState();
            Assert.IsFalse(s.ResolvePending(snapTick: 500, serverStunEndTick: 0));
            Assert.IsFalse(s.PendingDenied(snapTick: 500, serverStunEndTick: 0));
        }

        [Test]
        public void 되감기_사진은_기다림도_되돌린다()
        {
            var d = Diver(Vector3.zero, Vector3.zero);
            var s = d.Get<StormState>();
            s.PendingStunStartTick = 100;
            s.PendingStunEndTick = 170;
            var saved = StormSavedState.Capture(d).Value;
            s.PendingStunStartTick = 0;
            s.PendingStunEndTick = 0;
            saved.RestoreTo(d);
            Assert.AreEqual(100, s.PendingStunStartTick);
            Assert.AreEqual(170, s.PendingStunEndTick);
        }

        [Test]
        public void 이미_긴_기절_중에_짧은_기절이_와도_줄지_않는다()
        {
            var field = new StormHazardField();
            field.Clouds.Add(new StormCloud(y: 200f, orbit: 0f, startDegrees: 0f, degreesPerTick: 0f, bob: 0f, bobPeriod: 0, radius: 4f));
            var d = Diver(new Vector3(0f, 202f, 0f) - Vector3.up * 0.9f, new Vector3(0f, -30f, 0f));
            d.Get<StormState>().StunEndTick = 1000;

            new StormHazardSystem().Detect(d, 100, Dt, field, Config(), before: new Vector3(0f, 205f, 0f));

            Assert.AreEqual(StormHazardKind.StormCloud, d.Get<StormState>().LastHitKind, "맞기는 맞았다");
            Assert.AreEqual(1000, d.Get<StormState>().StunEndTick);
        }

        [Test]
        public void 상승_기류는_떠올랐다가_끝나는_틱에_바깥으로_뱉는다()
        {
            var field = new StormHazardField();
            field.Updrafts.Add(new Updraft(new Vector3(0f, 100f, 0f), 6f, 30f));
            var d = Diver(new Vector3(3f, 110f, 0f), new Vector3(0f, -20f, 0f));
            var sys = new StormHazardSystem();

            sys.Detect(d, 50, Dt, field, Config(), before: new Vector3(3f, 111f, 0f));
            long end = d.Get<StormState>().LiftEndTick;
            Assert.Greater(end, 50);

            sys.ApplyLift(d, 51, Dt, field);
            Assert.AreEqual(StormHazardSystem.LiftSpeed, d.Get<Velocity>().Linear.Y, 1e-4f, "떠오르는 동안은 위로");

            sys.ApplyLift(d, end, Dt, field);
            Assert.Greater(d.Get<Velocity>().Linear.X, 10f, "들어온 쪽(+x) 바깥으로 휙");
        }

        [Test]
        public void 되감기_사진은_기절_상태를_되돌린다()
        {
            var d = Diver(Vector3.zero, Vector3.zero);
            d.Get<StormState>().StunEndTick = 120;
            var saved = StormSavedState.Capture(d).Value;
            d.Get<StormState>().StunEndTick = 0;
            saved.RestoreTo(d);
            Assert.AreEqual(120, d.Get<StormState>().StunEndTick);
        }

        [Test]
        public void 갈매기_떼_자리는_틱만으로_정해진다()
        {
            var flock = new GullFlock(300f, 0f, 0f, 0.4f, 160f, 7, 0);
            Assert.AreEqual(flock.BirdAt(3, 1234), flock.BirdAt(3, 1234));
            Assert.AreEqual(flock.BirdAt(0, 0), flock.BirdAt(0, 400), "한 바퀴(160m / 0.4m) 뒤 제자리");
        }

        [Test]
        public void 먹구름_띠마다_9에서_14개_반지름_10에서_54()
        {
            var field = StormHazardLayout.ForMap(StormHazardLayout.TyphoonEyeMapId);
            var bands = new System.Collections.Generic.Dictionary<float, int>();
            foreach (var c in field.Clouds)
            {
                bands[c.Y] = bands.TryGetValue(c.Y, out int n) ? n + 1 : 1;
                Assert.GreaterOrEqual(c.Orbit, 10f);
                Assert.LessOrEqual(c.Orbit, 54f);
                Assert.GreaterOrEqual(c.Radius, 5f);
                Assert.LessOrEqual(c.Radius, 8.2f);
                Assert.Greater(c.OrbitWobble, 0f);
            }
            Assert.AreEqual(8, bands.Count);
            foreach (var kv in bands)
            {
                Assert.GreaterOrEqual(kv.Value, 9);
                Assert.LessOrEqual(kv.Value, 14);
            }
        }

        [Test]
        public void 먹구름은_흔들리며_돈다()
        {
            var c = new StormCloud(100f, 30f, 0f, 0f, 0f, 0, 6f, orbitWobble: 9f, wobblePeriod: 400);
            float min = float.MaxValue, max = float.MinValue;
            for (int t = 0; t < 400; t++)
            {
                Vector3 p = c.PositionAt(t);
                float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                min = Mathf.Min(min, r); max = Mathf.Max(max, r);
            }
            Assert.AreEqual(21f, min, 0.2f);
            Assert.AreEqual(39f, max, 0.2f);
        }

        [Test]
        public void 소_떼는_두_띠에_12마리와_14마리_다른_장애물_높이와_겹치지_않는다()
        {
            var field = StormHazardLayout.ForMap(StormHazardLayout.TyphoonEyeMapId);
            Assert.AreEqual(26, field.Cows.Count);
            int upper = 0, lower = 0;
            foreach (var c in field.Cows)
            {
                if (Mathf.Abs(c.Y - 1262f) <= 14.01f) upper++;
                else if (Mathf.Abs(c.Y - 545f) <= 14.01f) lower++;
            }
            Assert.AreEqual(12, upper);
            Assert.AreEqual(14, lower);
            foreach (float center in new[] { 1262f, 545f })
            {
                foreach (var k in field.Cushions) Assert.GreaterOrEqual(Mathf.Abs(k.Top.y - center), 15f, "쿠션 " + k.Top.y);
                foreach (var u in field.Updrafts) Assert.IsFalse(center > u.Base.y - 15f && center < u.Base.y + u.Height + 15f, "상승 기류 " + u.Base.y);
                foreach (var g in field.Flocks) Assert.GreaterOrEqual(Mathf.Abs(g.Y - center), 15f, "갈매기 " + g.Y);
            }
            var only = new StormHazardField();
            only.Cows.Add(new CowRun(100f, 0f, 0f, 0.4f, 150f, 0));
            Assert.IsFalse(only.IsEmpty, "소만 있어도 비어 있지 않다");
        }

        [Test]
        public void 먹구름은_한_주기_내내_축에서_8m_벽에서_8m_안쪽을_지킨다()
        {
            var field = StormHazardLayout.ForMap(StormHazardLayout.TyphoonEyeMapId);
            foreach (var c in field.Clouds)
            {
                for (int t = 0; t < c.WobblePeriod; t++)
                {
                    Vector3 p = c.PositionAt(t);
                    float r = Mathf.Sqrt(p.x * p.x + p.z * p.z);
                    Assert.GreaterOrEqual(r, 7.99f);
                    Assert.LessOrEqual(r, 52.01f);
                }
            }
        }

        [Test]
        public void 소에_닿으면_옆으로_튕기고_잠깐_기절()
        {
            var field = new StormHazardField();
            field.Cows.Add(new CowRun(100f, 0f, 20f, 0f, 100f, 75));   // 서 있는 소 — 길 한쪽 끝 (-50, 100, 20)
            Vector3 cow = field.Cows[0].PositionAt(0);
            Assert.AreEqual(20f, cow.z, 1e-3f);
            // 몸 중심이 소에서 +x 쪽 2m
            var d = Diver(new Vector3(cow.x + 2f, cow.y - 0.9f, cow.z), new Vector3(0f, -30f, 0f));

            new StormHazardSystem().Detect(d, 100, Dt, field, Config(), before: new Vector3(cow.x + 2f, cow.y + 5f, cow.z));

            var v = d.Get<Velocity>().Linear;
            Assert.AreEqual(22f, Mathf.Sqrt(v.X * v.X + v.Z * v.Z), 1e-3f);
            Assert.Greater(v.X, 21.9f, "소 → 몸 방향(+x)");
            var s = d.Get<StormState>();
            Assert.AreEqual(100 + StormHazardSystem.Ticks(StormHazardSystem.CowStunSeconds, Dt), s.StunEndTick);
            Assert.AreEqual(StormHazardKind.Cow, s.LastHitKind);
            Assert.IsFalse(d.Get<Posture>().Gliding);
        }

        [Test]
        public void 소는_쉬는_동안_다시_안_맞는다()
        {
            var field = new StormHazardField();
            field.Cows.Add(new CowRun(100f, 0f, 20f, 0f, 100f, 75));
            Vector3 cow = field.Cows[0].PositionAt(0);
            var d = Diver(new Vector3(cow.x + 2f, cow.y - 0.9f, cow.z), new Vector3(0f, -30f, 0f));
            var sys = new StormHazardSystem();
            sys.Detect(d, 100, Dt, field, Config(), before: Vector3.zero);
            var after = d.Get<Velocity>().Linear;
            d.Get<Velocity>().Linear = new System.Numerics.Vector3(1f, 2f, 3f);

            sys.Detect(d, 101, Dt, field, Config(), before: Vector3.zero);
            Assert.AreEqual(1f, d.Get<Velocity>().Linear.X, 1e-4f, "쉬는 중엔 안 바뀐다");
            Assert.AreEqual(100, d.Get<StormState>().LastHitTick);

            long ready = 100 + StormHazardSystem.Ticks(StormHazardSystem.CowCooldownSeconds, Dt);
            sys.Detect(d, ready, Dt, field, Config(), before: Vector3.zero);
            Assert.AreEqual(ready, d.Get<StormState>().LastHitTick, "쉬는 시간이 끝나면 다시 맞는다");
        }

        [Test]
        public void 벽_밖_소는_안_맞는다()
        {
            var field = new StormHazardField();
            field.Cows.Add(new CowRun(100f, 0f, 70f, 0f, 100f, 75));   // 서 있는 소가 벽 너머(-50, 100, 70)
            Vector3 cow = field.Cows[0].PositionAt(0);
            var d = Diver(new Vector3(cow.x + 2f, cow.y - 0.9f, cow.z), new Vector3(0f, -30f, 0f));

            new StormHazardSystem().Detect(d, 100, Dt, field, Config(), before: Vector3.zero);

            Assert.AreEqual(-1, d.Get<StormState>().LastHitTick);
            Assert.AreEqual(-30f, d.Get<Velocity>().Linear.Y, 1e-4f);
        }

        [Test]
        public void 소_자리는_틱만으로_정해지고_길을_돌아온다()
        {
            var cow = new CowRun(100f, 30f, 5f, 0.4f, 150f, 17);
            Assert.AreEqual(cow.PositionAt(321), cow.PositionAt(321));
            Assert.AreEqual(cow.PositionAt(0).x, cow.PositionAt(375).x, 1e-2f, "150m / 0.4 = 375틱 뒤 제자리");
        }
    }
}
