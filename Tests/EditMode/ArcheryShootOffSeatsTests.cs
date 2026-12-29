using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class ArcheryShootOffSeatsTests
    {
        [Test]
        public void 자리는_가운데를_중심으로_좌우_대칭()
        {
            float s = ArcheryShootOffSeats.SpacingMeters;
            Assert.AreEqual(0f, ArcheryShootOffSeats.LateralOffset(0, 1), 1e-5f);
            Assert.AreEqual(-s, ArcheryShootOffSeats.LateralOffset(0, 3), 1e-5f);
            Assert.AreEqual(0f, ArcheryShootOffSeats.LateralOffset(1, 3), 1e-5f);
            Assert.AreEqual(s, ArcheryShootOffSeats.LateralOffset(2, 3), 1e-5f);
            Assert.AreEqual(-1.5f * s, ArcheryShootOffSeats.LateralOffset(0, 4), 1e-5f);
        }

        [Test]
        public void 여덟_명이_서도_과녁까지의_거리가_거의_같다([Values(20f, 30f, 45f)] float target)
        {
            for (int slot = 0; slot < 8; slot++)
            {
                float side = ArcheryShootOffSeats.LateralOffset(slot, 8);
                float forward = ArcheryShootOffSeats.ForwardOffset(side);
                float distance = new Vector2(side, target - forward).magnitude;
                Assert.AreEqual(target, distance, 0.4f, $"자리 {slot}");
            }
        }
    }
}
