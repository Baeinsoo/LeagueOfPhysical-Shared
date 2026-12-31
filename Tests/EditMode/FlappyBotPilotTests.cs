using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>봇 조종사가 문 셋과 오르내리는 장애물이 있는 짧은 통로를 안 부딪히고 지나가나. 진짜 콜라이더로 본다.</summary>
    public class FlappyBotPilotTests
    {
        const float Dt = 0.02f, X0 = 5000f;   // 열려 있는 씬의 것들과 멀리 떨어뜨린다
        readonly List<GameObject> made = new List<GameObject>();

        static FlappyConfig Config()
            => new FlappyConfig(forwardSpeed: 4.5f, flapImpulse: 10.125f, gravity: 33.75f, maxFallSpeed: 11.25f,
                                bodyRadius: 0.45f, bodyHeight: 0.9f, restitution: 0.35f, stunTime: 1.2f, invulnTime: 0.6f,
                                dashMult: 2.2f, dashDuration: 0.48f, dashChargeBase: 0f, dashChargeDive: 1.3f,
                                headRadius: 0.31f, headUp: 0.7f, headBack: 0.07f);

        static FlappyMapRulesField Rules()
        {
            var rules = new FlappyMapRulesField();
            rules.Set(chaser: false, manualDash: true, diveCharge: true, diveStartRate: 0.05f, diveRampSeconds: 0.8f, diveFullRate: 2.2f);
            return rules;
        }

        //  손이 절대 안 늦는 솜씨 — 길 찾기만 본다.
        static readonly FlappyBotSkill Perfect = new FlappyBotSkill(100, 0.1f, 1e9f, 0, 1f, 0f);

        GameObject Box(float x, float y0, float y1, float width, GameObject parent = null)
        {
            var go = new GameObject("box");
            go.transform.position = new Vector3(X0 + x, (y0 + y1) * 0.5f, 0f);
            go.AddComponent<BoxCollider>().size = new Vector3(width, y1 - y0, 2f);
            if (parent != null) { go.transform.SetParent(parent.transform, true); }
            made.Add(go);
            return go;
        }

        [SetUp]
        public void Corridor()
        {
            Box(20f, -7f, -5f, 80f);
            Box(20f, 8f, 10f, 80f);
            foreach (var (x, low) in new[] { (12f, 1f), (20f, -3f), (29f, 2.5f) })
            {
                Box(x, -6f, low, 1.2f);
                Box(x, low + 3.6f, 9f, 1.2f);
            }
            Physics.SyncTransforms();
        }

        [TearDown]
        public void Clean()
        {
            foreach (var go in made) { if (go != null) { Object.DestroyImmediate(go); } }
            made.Clear();
        }

        //  닿지 않고 x = 36 m까지 갔나. 못 갔으면 닿은 x를 준다.
        static float Fly(FlappyBotPilot pilot, FlappyBotSight sight, FlappyConfig config, System.Func<long, float, float, bool> hits, out int dashes)
        {
            float x = X0, y = 1f, vy = 0f;
            dashes = 0;
            for (long t = 1; x < X0 + 36f; t++)
            {
                sight.Advance(t, Dt);
                pilot.Think(t, new FlappyBotBody { X = x, Y = y, Vy = vy }, out bool flap, out bool dash);
                if (dash) { dashes++; }
                vy = FlappyVerticalKernel.Next(vy, flap, FlappyAirflowKind.None, config.FlapImpulse, config.Gravity, config.MaxFallSpeed, Dt, 0f, 0f, 1f);
                x += config.ForwardSpeed * Dt;
                y += vy * Dt;
                if (Physics.CheckSphere(new Vector3(x, y, 0f), config.BodyRadius) || hits(t, x, y)) { return x - X0; }
            }
            return 36f;
        }

        [Test]
        public void 문_셋을_안_닿고_지나간다()
        {
            FlappyConfig config = Config();
            var sight = new FlappyBotSight((t, dt) => { }, LayerMask.GetMask("Default"));
            var pilot = new FlappyBotPilot(config, Rules(), sight, null, Perfect, 1, Dt);
            Assert.AreEqual(36f, Fly(pilot, sight, config, (t, x, y) => false, out int dashes));
            Assert.AreEqual(0, dashes, "게이지가 없는데 대시를 누르면 안 된다");
        }

        [Test]
        public void 오르내리는_장애물은_도착할_때의_자리를_보고_피한다()
        {
            //  문 사이(x 16 m)에서 4 m씩 오르내리는 상자. 지금 자리만 보면 부딪힌다.
            FlappyConfig config = Config();
            var mover = Box(16f, -1.2f, 1.2f, 1f);
            var cycle = mover.AddComponent<FlappyCycleMover>();
            cycle.Body = mover.transform;
            static float YAt(long t) => 1f + 4f * Mathf.Sin(t * Dt * 2.4f);
            void Pose(long t) { mover.transform.position = new Vector3(X0 + 16f, YAt(t), 0f); Physics.SyncTransforms(); }
            var sight = new FlappyBotSight((t, dt) => Pose(t), LayerMask.GetMask("Default"));
            var pilot = new FlappyBotPilot(config, Rules(), sight, null, Perfect, 1, Dt);
            Assert.AreEqual(36f, Fly(pilot, sight, config, (t, x, y) => false, out _));
            Assert.Greater(sight.MoverCount, 0);
        }

        [Test]
        public void 대시를_포기해도_날던_계획은_그대로다()
        {
            //  12 m 앞이 꽉 막혀 대시는 늘 "위험"이다. 게이지가 있든 없든 같은 때 날갯짓해야 한다.
            FlappyConfig config = Config();
            Box(12f, -6f, 9f, 1.2f);
            Physics.SyncTransforms();
            string Presses(float charge)
            {
                var sight = new FlappyBotSight((t, dt) => { }, LayerMask.GetMask("Default"));
                var pilot = new FlappyBotPilot(config, Rules(), sight, null, Perfect, 1, Dt);
                float x = X0, y = -3.6f, vy = 0f;
                string presses = "";
                for (long t = 1; t <= 10; t++)
                {
                    sight.Advance(t, Dt);
                    pilot.Think(t, new FlappyBotBody { X = x, Y = y, Vy = vy, Charge = charge }, out bool flap, out bool dash);
                    Assert.IsFalse(dash);
                    presses += flap ? "1" : "0";
                    vy = FlappyVerticalKernel.Next(vy, flap, FlappyAirflowKind.None, config.FlapImpulse, config.Gravity, config.MaxFallSpeed, Dt, 0f, 0f, 1f);
                    x += config.ForwardSpeed * Dt;
                    y += vy * Dt;
                }
                return presses;
            }
            Assert.AreEqual(Presses(0f), Presses(1f));
        }

        [TestCase(1f)]
        [TestCase(-3.6f)]
        public void 대시하는_동안은_날갯짓으로_끊지_않고_그_뒤도_안_닿는다(float startY)
        {
            FlappyConfig config = Config();
            var sight = new FlappyBotSight((t, dt) => { }, LayerMask.GetMask("Default"));
            var pilot = new FlappyBotPilot(config, Rules(), sight, null, Perfect, 1, Dt);
            float x = X0, y = startY, vy = 0f, charge = 2f, left = 0f;
            int dashes = 0;
            for (long t = 1; x < X0 + 36f; t++)
            {
                sight.Advance(t, Dt);
                pilot.Think(t, new FlappyBotBody { X = x, Y = y, Vy = vy, Charge = charge, DashRemaining = left }, out bool flap, out bool dash);
                Assert.IsFalse(flap && left > 0f, $"대시 중 날갯짓 (x={x - X0:F1})");
                if (dash) { dashes++; charge -= 1f; left = config.DashDuration; }
                if (left > FlappyTickDuration.Epsilon)
                {
                    x += config.ForwardSpeed * FlappyDashCurve.Multiplier(left, config.DashDuration, config.DashMult) * Dt;
                    vy = 0f;
                    left -= Dt;
                    if (left <= FlappyTickDuration.Epsilon) { left = 0f; }
                }
                else
                {
                    vy = FlappyVerticalKernel.Next(vy, flap, FlappyAirflowKind.None, config.FlapImpulse, config.Gravity, config.MaxFallSpeed, Dt, 0f, 0f, 1f);
                    x += config.ForwardSpeed * Dt;
                    y += vy * Dt;
                }
                Assert.IsFalse(Physics.CheckSphere(new Vector3(x, y, 0f), config.BodyRadius), $"닿았다 (x={x - X0:F1})");
            }
            Assert.AreEqual(2, dashes);
        }

        [Test]
        public void 기절한_동안은_아무것도_안_누른다()
        {
            FlappyConfig config = Config();
            var sight = new FlappyBotSight((t, dt) => { }, LayerMask.GetMask("Default"));
            var pilot = new FlappyBotPilot(config, Rules(), sight, null, Perfect, 1, Dt);
            sight.Advance(1, Dt);
            pilot.Think(1, new FlappyBotBody { X = X0, Y = -4f, Charge = 2f, Stunned = true }, out bool flap, out bool dash);
            Assert.IsFalse(flap || dash);
        }
    }
}
