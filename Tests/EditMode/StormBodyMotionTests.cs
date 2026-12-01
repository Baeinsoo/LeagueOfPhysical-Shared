using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>태풍에 휩쓸리는 큰 물체 — 자세는 틱만의 함수라 클·서·되감기가 같은 답을 낸다.</summary>
    public class StormBodyMotionTests
    {
        private static void AssertMatrix(Matrix4x4 a, Matrix4x4 b, float tol)
        {
            for (int i = 0; i < 16; i++) Assert.AreEqual(a[i], b[i], tol, $"원소 {i}");
        }

        [Test]
        public void 같은_처방과_틱이면_같은_행렬이다()
        {
            var m = new StormBodyMotion
            {
                OrbitRadius = 20f, OpenRadius = 35f, StartDegrees = 30f, DegreesPerTick = 0.4f, SwayDegrees = 5f, SwayPeriod = 120,
                OrbitWobble = 2f, OrbitWobblePeriod = 90, Y = 10f, Bob = 3f, BobPeriod = 150, OpenLift = 4f,
                YawStartDegrees = 10f, YawDegreesPerTick = 1.1f, YawSwayDegrees = 8f, YawSwayPeriod = 70,
                PitchDegrees = 6f, RollDegrees = 9f, PitchPeriod = 80, RollPeriod = 100, RollDegreesPerTick = 0.3f, OpenTiltDegrees = 12f,
                BreathPeriod = 200, BreathLag = 7, Phase = 1.3f,
            };
            AssertMatrix(m.WorldAt(1234.5), m.WorldAt(1234.5), 0f);
        }

        [Test]
        public void 숨_쉬기는_닫힘_열림_닫힘으로_돈다()
        {
            var m = new StormBodyMotion { BreathPeriod = 200, BreathLag = 0 };
            Assert.AreEqual(0.0, m.Openness(0), 1e-9);
            Assert.AreEqual(0.0, m.Openness(0.15 * 200), 1e-9);
            Assert.GreaterOrEqual(m.Openness(0.55 * 200), 0.99);
            Assert.Less(m.Openness(0.97 * 200), 0.05);
        }

        [Test]
        public void 숨_쉬기는_꺾이지_않는다()
        {
            var m = new StormBodyMotion { OrbitRadius = 20f, OpenRadius = 40f, BreathPeriod = 180 };
            const double h = 0.25;
            for (double t = h; t < 360; t += h)
            {
                double x0 = m.WorldAt(t - h).GetPosition().x, x1 = m.WorldAt(t).GetPosition().x, x2 = m.WorldAt(t + h).GetPosition().x;
                Assert.Less(System.Math.Abs(x2 - 2 * x1 + x0), 0.05, $"틱 {t}");
            }
        }

        [Test]
        public void 공전은_반지름과_각도대로_선다()
        {
            var m = new StormBodyMotion { OrbitRadius = 10f, StartDegrees = 90f };
            Vector3 p = m.WorldAt(0).GetPosition();
            Assert.AreEqual(0f, p.x, 1e-4f);
            Assert.AreEqual(0f, p.y, 1e-4f);
            Assert.AreEqual(10f, p.z, 1e-4f);
        }

        [Test]
        public void 올라탈_판의_행렬은_WorldAt과_같다()
        {
            var go = new GameObject("storm");
            try
            {
                var v = go.AddComponent<StormBodyVolume>();
                v.Motion = new StormBodyMotion
                {
                    OrbitRadius = 15f, DegreesPerTick = 0.5f, Y = 8f, YawDegreesPerTick = 2f, PitchDegrees = 5f, PitchPeriod = 60,
                    RollDegreesPerTick = 0.7f, Phase = 0.4f,
                };
                Assert.IsTrue(v.TryGetPart(null, Vector3.zero, out Transform part));
                AssertMatrix(v.PartWorldAt(part, 50), v.WorldAt(50), 0f);
                v.Pose(50);
                AssertMatrix(go.transform.localToWorldMatrix, v.WorldAt(50), 1e-4f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
