using System;
using System.Linq;
using GameFramework.World;
using NUnit.Framework;

namespace LOP.Tests
{
    /// <summary>
    /// 출발 높이가 달라도 첫 문에 닿을 때 게이지가 비슷한가. 광산 그랑프리의 값(출발 자리 넷·첫 문 0~3.6 m, 14 m 앞)으로,
    /// 조심스러운 비행부터 욕심내는 비행까지 진짜 게이지·세로 이동 코드로 날려 자리마다 평균을 잰다.
    /// </summary>
    public class FlappyStartGaugeTests
    {
        const float Dt = 0.02f, GateLow = 0f, GateHigh = 3.6f, GateX = 14f, Radius = 0.45f;
        static readonly float[] Spawns = { 4.275f, 2.675f, 1.075f, -0.525f };

        static FlappyConfig Config()
            => new FlappyConfig(forwardSpeed: 4.5f, flapImpulse: 10.125f, gravity: 33.75f, maxFallSpeed: 11.25f,
                                bodyRadius: Radius, bodyHeight: 0.9f, restitution: 0.35f, stunTime: 1.2f, invulnTime: 0.6f,
                                dashMult: 2.2f, dashDuration: 0.48f, dashChargeBase: 0f, dashChargeDive: 1.3f);

        static FlappyMapRulesField Rules(bool even = true)
        {
            var rules = new FlappyMapRulesField();
            rules.Set(chaser: false, manualDash: true, diveCharge: true, diveStartRate: 0.05f, diveRampSeconds: 0.8f, diveFullRate: 2.2f);
            if (even) { rules.SetEvenStart(Spawns.Max(), GateLow); }
            return rules;
        }

        static Entity Bird(float feetY)
        {
            var e = new Entity("bird");
            e.Add(new GameFramework.World.Transform { Position = new System.Numerics.Vector3(0f, feetY, 0f) });
            e.Add(new Velocity());
            e.Add(new FlappyDash());
            return e;
        }

        static float StartCharge(float feetY, FlappyMapRulesField rules)
        {
            var bird = Bird(feetY);
            new FlappyDashSystem(Config(), rules).ResetForStart(bird, Dt);
            return bird.Get<FlappyDash>().Charge;
        }

        [Test]
        public void 맨_위는_0이고_낮을수록_같거나_더_받는다()
        {
            var charges = Spawns.Select(y => StartCharge(y, Rules())).ToArray();
            Assert.AreEqual(0f, charges[0]);
            for (int i = 1; i < charges.Length; i++) { Assert.GreaterOrEqual(charges[i], charges[i - 1]); }
            Assert.AreEqual(0.137f, charges[3], 0.003f);
        }

        [Test]
        public void 켜지_않은_맵은_모두_0에서_출발한다()
        {
            foreach (float y in Spawns) { Assert.AreEqual(0f, StartCharge(y, Rules(even: false))); }
        }

        [Test]
        public void 맵이_내려가면_보정도_꺼진다()
        {
            var rules = Rules();
            rules.Clear();
            Assert.IsFalse(rules.EvenStart);
        }

        [Test]
        public void 첫_문에서_자리마다_평균_게이지_차이가_2퍼센트_안이다()
        {
            float before = Spread(Rules(even: false)), after = Spread(Rules());
            TestContext.WriteLine($"자리 차이: 보정 전 {before:F4}칸 → 보정 뒤 {after:F4}칸");
            Assert.Greater(before, 0.1f, "보정이 없으면 차이가 커야 이 시험이 뜻이 있다");
            Assert.Less(after, 0.02f);
        }

        //  자리마다 평균 게이지의 가장 큰 차이(칸).
        static float Spread(FlappyMapRulesField rules)
        {
            var means = Spawns.Select(y => MeanAtGate(y, rules)).ToArray();
            TestContext.WriteLine(string.Join(" · ", means.Select(m => m.ToString("F4"))));
            return means.Max() - means.Min();
        }

        static float MeanAtGate(float feetY, FlappyMapRulesField rules)
        {
            FlappyConfig config = Config();
            var dash = new FlappyDashSystem(config, rules);
            var random = new System.Random(7);
            float U(float a, float b) => a + (float)random.NextDouble() * (b - a);
            float sum = 0f;
            int passed = 0;
            for (int pilot = 0; pilot < 3000; pilot++)
            {
                float greed = pilot % 6 / 5f, aim = U(-0.3f, 0.3f);
                float top = 1.8f + aim + greed * U(1.5f, 4.5f), bottom = 0.9f + aim - greed * U(0f, 3f);
                var bird = Bird(feetY);
                dash.ResetForStart(bird, Dt);
                var velocity = bird.Get<Velocity>();
                float y = feetY + Radius, vy = 0f;
                bool climbing = false;
                int lastFlap = -99, ticks = (int)(GateX / config.ForwardSpeed / Dt);
                for (int t = 0; t < ticks; t++)
                {
                    dash.Tick(bird, Dt);
                    bool near = (ticks - t) * Dt < 0.75f;
                    if (y <= (near ? Math.Max(bottom, 1f + aim) : bottom)) { climbing = true; }
                    if (y >= (near ? 2f + aim : top) - 1f) { climbing = false; }
                    bool flap = climbing && t - lastFlap >= 9;
                    if (flap) { lastFlap = t; }
                    vy = FlappyVerticalKernel.Next(vy, flap, FlappyAirflowKind.None, config.FlapImpulse, config.Gravity, config.MaxFallSpeed, Dt, 0f, 0f, 1f);
                    velocity.Linear = new System.Numerics.Vector3(config.ForwardSpeed, vy, 0f);
                    y += vy * Dt;
                }
                if (y < GateLow + Radius || y > GateHigh - Radius) { continue; }
                sum += bird.Get<FlappyDash>().Charge;
                passed++;
            }
            Assert.Greater(passed, 2000);
            return sum / passed;
        }
    }
}
