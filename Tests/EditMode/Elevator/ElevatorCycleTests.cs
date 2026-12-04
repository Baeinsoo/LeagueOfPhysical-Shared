using NUnit.Framework;

namespace LOP.Elevator.Tests
{
    public class ElevatorCycleTests
    {
        const long Start = 1000;

        [Test] public void Car0_OpenUntil399_ClosedAt400_ReopensAt600()
        {
            Assert.AreEqual(ElevatorCarPhase.Open, ElevatorCycle.PhaseAt(0, Start, Start));
            Assert.AreEqual(ElevatorCarPhase.Open, ElevatorCycle.PhaseAt(0, Start + 399, Start));
            Assert.AreEqual(ElevatorCarPhase.Closed, ElevatorCycle.PhaseAt(0, Start + 400, Start));
            Assert.AreEqual(ElevatorCarPhase.Closed, ElevatorCycle.PhaseAt(0, Start + 599, Start));
            Assert.AreEqual(ElevatorCarPhase.Open, ElevatorCycle.PhaseAt(0, Start + 600, Start));
        }

        [Test] public void Car1_ArrivingUntil299_OpenAt300_ClosedAt700()
        {
            Assert.AreEqual(ElevatorCarPhase.Arriving, ElevatorCycle.PhaseAt(1, Start, Start));
            Assert.AreEqual(ElevatorCarPhase.Arriving, ElevatorCycle.PhaseAt(1, Start + 299, Start));
            Assert.AreEqual(ElevatorCarPhase.Open, ElevatorCycle.PhaseAt(1, Start + 300, Start));
            Assert.AreEqual(ElevatorCarPhase.Open, ElevatorCycle.PhaseAt(1, Start + 699, Start));
            Assert.AreEqual(ElevatorCarPhase.Closed, ElevatorCycle.PhaseAt(1, Start + 700, Start));
            Assert.AreEqual(-1, ElevatorCycle.CycleAt(1, Start + 299, Start));
            Assert.AreEqual(0, ElevatorCycle.CycleAt(1, Start + 300, Start));
        }

        [Test] public void BeforeStart_Closed()
        {
            Assert.AreEqual(ElevatorCarPhase.Closed, ElevatorCycle.PhaseAt(0, Start - 1, Start));
            Assert.IsTrue(ElevatorCycle.DoorClosed(0, Start - 1, Start));
        }

        [Test] public void AfterMatchEnd_Closed()
        {
            // 4200은 차 0의 열림 구간(주기 7 시작)이라 끝 처리가 없으면 Open이 나온다.
            Assert.AreEqual(ElevatorCarPhase.Open, ElevatorCycle.PhaseAt(0, Start + 4499 - 200, Start));
            Assert.AreEqual(ElevatorCarPhase.Closed, ElevatorCycle.PhaseAt(0, Start + 4500, Start));
            Assert.AreEqual(ElevatorCarPhase.Closed, ElevatorCycle.PhaseAt(1, Start + 4800, Start));
        }

        [Test] public void TicksToClose_CountsDown()
        {
            Assert.AreEqual(75, ElevatorCycle.TicksToClose(0, Start + 325, Start));
            Assert.AreEqual(1, ElevatorCycle.TicksToClose(0, Start + 399, Start));
            Assert.AreEqual(-1, ElevatorCycle.TicksToClose(0, Start + 400, Start));
            Assert.AreEqual(-1, ElevatorCycle.TicksToClose(1, Start + 100, Start));
        }

        [Test] public void CloseTick_Cycle2()
        {
            Assert.AreEqual(Start + 300 + 1200 + 400, ElevatorCycle.CloseTick(1, 2, Start));
            Assert.AreEqual(Start + 300 + 1200, ElevatorCycle.OpenTick(1, 2, Start));
            Assert.AreEqual(Start + 400, ElevatorCycle.CloseTick(0, 0, Start));
        }
    }
}
