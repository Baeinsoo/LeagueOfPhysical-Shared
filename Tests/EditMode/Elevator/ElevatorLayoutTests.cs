using NUnit.Framework;
using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator.Tests
{
    public class ElevatorLayoutTests
    {
        [Test] public void InCar_DoorLineBoundary()
        {
            Assert.IsFalse(ElevatorLayout.InCar(0, new Vector2(-5f, 4.15f)));
            Assert.IsTrue(ElevatorLayout.InCar(0, new Vector2(-5f, 4.16f)));
            Assert.IsTrue(ElevatorLayout.InCar(0, new Vector2(-5f, 7.0f)));
            Assert.IsFalse(ElevatorLayout.InCar(0, new Vector2(-5f, 7.01f)));
        }

        [Test] public void InCar_XEdges()
        {
            Assert.IsTrue(ElevatorLayout.InCar(0, new Vector2(-8.0f, 5f)));
            Assert.IsTrue(ElevatorLayout.InCar(0, new Vector2(-2.6f, 5f)));
            Assert.IsFalse(ElevatorLayout.InCar(0, new Vector2(-8.01f, 5f)));
            Assert.IsFalse(ElevatorLayout.InCar(0, new Vector2(-2.59f, 5f)));
            Assert.IsTrue(ElevatorLayout.InCar(1, new Vector2(2.6f, 5f)));
            Assert.IsFalse(ElevatorLayout.InCar(1, new Vector2(-5f, 5f)));
            Assert.AreEqual(1, ElevatorLayout.CarAt(new Vector2(5f, 5f)));
            Assert.AreEqual(0, ElevatorLayout.CarAt(new Vector2(-5f, 5f)));
        }

        [Test] public void CarAt_Hallway_MinusOne()
        {
            Assert.AreEqual(-1, ElevatorLayout.CarAt(new Vector2(0f, 0f)));
            Assert.AreEqual(-1, ElevatorLayout.CarAt(new Vector2(-5f, 3.9f)));
            Assert.AreEqual(-1, ElevatorLayout.CarAt(new Vector2(0f, 5f)));
        }

        [TestCase(0, 1)] [TestCase(0, 5)] [TestCase(1, 8)] [TestCase(1, 1)]
        public void EjectPosition_InFrontAndInsideCarX(int car, int count)
        {
            var r = ElevatorLayout.Car(car);
            for (int i = 0; i < count; i++)
            {
                var p = ElevatorLayout.EjectPosition(car, i, count);
                Assert.AreEqual(3.0f, p.Y, 1e-5f);
                Assert.GreaterOrEqual(p.X, r.MinX + 0.5f - 1e-4f);
                Assert.LessOrEqual(p.X, r.MaxX - 0.5f + 1e-4f);
                Assert.IsFalse(ElevatorLayout.InCar(car, p));
            }
            if (count == 1) Assert.AreEqual(r.CenterX, ElevatorLayout.EjectPosition(car, 0, 1).X, 1e-5f);
            if (count == 5) Assert.AreEqual(0.9f, ElevatorLayout.EjectPosition(car, 3, 5).X - ElevatorLayout.EjectPosition(car, 2, 5).X, 1e-4f);
        }

        [Test] public void Seats_InsideHall_Distinct()
        {
            var seen = new System.Collections.Generic.HashSet<float>();
            for (int s = 0; s < 8; s++)
            {
                var p = ElevatorLayout.SeatPosition(s);
                Assert.GreaterOrEqual(p.X, ElevatorLayout.HallMinX);
                Assert.LessOrEqual(p.X, ElevatorLayout.HallMaxX);
                Assert.GreaterOrEqual(p.Y, ElevatorLayout.HallMinZ);
                Assert.LessOrEqual(p.Y, ElevatorLayout.HallMaxZ);
                Assert.IsTrue(seen.Add(p.X));
            }
            Assert.AreEqual(-9f, ElevatorLayout.SeatPosition(0).X, 1e-5f);
            Assert.AreEqual(9f, ElevatorLayout.SeatPosition(7).X, 1e-4f);
        }
    }
}
