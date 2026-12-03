using System;
using System.Numerics;
using NUnit.Framework;

namespace LOP.TriGrab.Tests
{
    public class TriGrabTrackTests
    {
        const double H = TriGrabTrack.HalfLength;
        static readonly double Arc = Math.PI * TriGrabTrack.Seat;

        [Test]
        public void 둘레는_직선_넷과_반원_둘()
        {
            Assert.AreEqual(4 * TriGrabTrack.HalfLength + 2 * Math.PI * TriGrabTrack.Seat, TriGrabTrack.Perimeter, 1e-6);
        }

        static readonly double[] Probes =
        {
            0.0, 2.0, H - 1e-3, H + 1e-3, H + Arc / 2, H + Arc - 1e-3, H + Arc + 1e-3, 2 * H + Arc,
            3 * H + Arc + 1e-3, 3 * H + 1.5 * Arc, 3 * H + 2 * Arc - 1e-3, 3 * H + 2 * Arc + 1e-3, TriGrabTrack.Perimeter - 1e-3,
        };

        [Test]
        public void 자리에서_구한_점을_다시_s로_되돌리면_같다()
        {
            foreach (double s in Probes)
            {
                var p = TriGrabTrack.Point(s, TriGrabTrack.Seat);
                double back = TriGrabTrack.PathS(p);
                Assert.AreEqual(0.0, TriGrabTrack.WrapDelta(back - s), 1e-4, $"s={s}");
            }
        }

        [Test]
        public void 점의_가운데_선분_거리는_r()
        {
            foreach (double s in Probes)
                foreach (double r in new[] { 0.5, 2.0, TriGrabTrack.Seat, 5.0 })
                    Assert.AreEqual(r, TriGrabTrack.SpineDistance(TriGrabTrack.Point(s, r)), 1e-4, $"s={s} r={r}");
        }

        [Test]
        public void 접선은_단위이고_점의_미분과_같은_방향()
        {
            const double e = 1e-4;
            foreach (double s in Probes)
            {
                var t = TriGrabTrack.Tangent(s);
                Assert.AreEqual(1f, t.Length(), 1e-5f, $"s={s}");
                var a = TriGrabTrack.Point(s - e, TriGrabTrack.Seat);
                var b = TriGrabTrack.Point(s + e, TriGrabTrack.Seat);
                var d = Vector2.Normalize(b - a);
                Assert.Greater(Vector2.Dot(d, t), 0.999f, $"s={s}");
            }
        }

        [Test]
        public void 이음매에서_점이_튀지_않는다()
        {
            foreach (double seam in new[] { H, H + Arc, 3 * H + Arc, 3 * H + 2 * Arc })
            {
                var a = TriGrabTrack.Point(seam - 1e-4, TriGrabTrack.Seat);
                var b = TriGrabTrack.Point(seam + 1e-4, TriGrabTrack.Seat);
                Assert.Less(Vector2.Distance(a, b), 1e-3f, $"seam={seam}");
            }
        }

        [Test]
        public void 당기기는_멀면_r로_가깝으면_그대로()
        {
            var far = new Vector2(8f, 3f);
            Assert.IsTrue(TriGrabTrack.Clamp(ref far, 2f));
            Assert.AreEqual(2.0, TriGrabTrack.SpineDistance(far), 1e-4);
            var near = new Vector2(1f, 1f);
            Assert.IsFalse(TriGrabTrack.Clamp(ref near, 2f));
            Assert.AreEqual(new Vector2(1f, 1f), near);
            Assert.AreEqual(new Vector2(0, -1), TriGrabTrack.Outward(new Vector2(3f, -2f)));
        }

        [Test]
        public void 길_폭은_몸이_들어갈_만큼()
        {
            Assert.AreEqual(4.73f, TriGrabTrack.Seat, 1e-4f);
            Assert.AreEqual(TriGrabTrack.Field + TriGrabTrack.FenceThickness, TriGrabTrack.FenceOuter, 1e-4f);
            Assert.Less(TriGrabTrack.CardWall, TriGrabConfig.FieldRadius, "카드는 필드 안에 머문다");
            Assert.GreaterOrEqual(TriGrabConfig.HookRange, TriGrabTrack.Seat + TriGrabTrack.CardWall, "자리에서 반대편 카드 벽까지 닿는다");
            Assert.AreEqual(TriGrabTrack.Seat - 1.1f, TriGrabTrack.FenceOuter, 1e-5f);
            Assert.AreEqual(TriGrabTrack.Seat + 1.1f, TriGrabTrack.WallInner, 1e-5f);
            Assert.AreEqual(TriGrabTrack.FenceOuter + TriGrabConfig.BodyRadius, TriGrabConfig.LaneMin, 1e-4f);
            Assert.AreEqual(TriGrabTrack.WallInner - TriGrabConfig.BodyRadius, TriGrabConfig.LaneMax, 1e-4f);
        }
    }
}
