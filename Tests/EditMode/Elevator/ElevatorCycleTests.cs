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
            // 3600~3999는 차 0의 마지막 열림(주기 6, 닫힘 4000)이다.
            Assert.AreEqual(ElevatorCarPhase.Open, ElevatorCycle.PhaseAt(0, Start + 3999, Start));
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

        [Test] public void LastCycle_ThatWouldCloseAfterMatchEnd_NeverOpens()
        {
            // 차 0 주기 7은 4200에 열려 4600에 닫히지만 판은 4500에 끝난다 — 열지 않는다(타도 출발이 없다).
            Assert.IsTrue(ElevatorCycle.Opens(0, 6, Start));
            Assert.IsFalse(ElevatorCycle.Opens(0, 7, Start));
            Assert.IsTrue(ElevatorCycle.Opens(1, 6, Start));    // 3900 열림, 4300 닫힘
            Assert.IsFalse(ElevatorCycle.Opens(1, 7, Start));   // 4500 열림
            Assert.AreEqual(ElevatorCarPhase.Arriving, ElevatorCycle.PhaseAt(0, Start + 4200, Start));
            Assert.AreEqual(ElevatorCarPhase.Arriving, ElevatorCycle.PhaseAt(0, Start + 4499, Start));
            Assert.AreEqual(-1, ElevatorCycle.TicksToClose(0, Start + 4250, Start));
            Assert.IsTrue(ElevatorCycle.DoorClosed(0, Start + 4250, Start));   // 닫힌 문 그대로
            Assert.AreEqual(ElevatorCarPhase.Open, ElevatorCycle.PhaseAt(1, Start + 4299, Start));  // 2호기는 마지막 기회가 있다
        }
    }
}
