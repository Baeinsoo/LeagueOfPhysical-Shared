using NUnit.Framework;
using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator.Tests
{
    public class ElevatorWireTests
    {
        [Test]
        public void RoundTrip_SameState()
        {
            var m = new ElevatorMatch(77);
            m.AddPlayer("a"); m.AddPlayer("b"); m.AddPlayer("c");
            m.Start(100);
            var s = m.State;
            var held = s.Boxes[0];
            held.Holder = "b";
            s.Players["b"].CarriedBoxId = held.Id;
            s.Players["a"].Score = 7;
            s.Players["a"].Delivered = 2;
            s.Players["a"].LastGain = 3;
            s.Players["a"].LastGainTick = 555;
            s.Players["c"].FreezeUntilTick = 640;
            s.Cars[0].Load = 4; s.Cars[0].Cycle = 2;
            s.Cars[0].LastResult = ElevatorCloseResult.Overload; s.Cars[0].LastCloseTick = 700; s.Cars[0].LastScored = 0;
            s.Cars[1].LastResult = ElevatorCloseResult.Departed; s.Cars[1].LastCloseTick = 900; s.Cars[1].LastScored = 9;
            s.Version = 12;

            var back = ElevatorWire.FromWire(ElevatorWire.ToWire(s, 321));

            Assert.AreEqual(s.Version, back.Version);
            Assert.AreEqual(s.Phase, back.Phase);
            Assert.AreEqual(s.StartTick, back.StartTick);
            Assert.AreEqual(s.EndTick, back.EndTick);
            Assert.AreEqual(s.Seed, back.Seed);
            Assert.AreEqual(s.Capacity, back.Capacity);
            for (int c = 0; c < 2; c++)
            {
                Assert.AreEqual(s.Cars[c].Floor, back.Cars[c].Floor);
                Assert.AreEqual(s.Cars[c].Cycle, back.Cars[c].Cycle);
                Assert.AreEqual(s.Cars[c].Load, back.Cars[c].Load);
                Assert.AreEqual(s.Cars[c].LastResult, back.Cars[c].LastResult);
                Assert.AreEqual(s.Cars[c].LastCloseTick, back.Cars[c].LastCloseTick);
                Assert.AreEqual(s.Cars[c].LastScored, back.Cars[c].LastScored);
            }
            Assert.AreEqual(s.Boxes.Count, back.Boxes.Count);
            for (int i = 0; i < s.Boxes.Count; i++)
            {
                Assert.AreEqual(s.Boxes[i].Id, back.Boxes[i].Id);
                Assert.AreEqual(s.Boxes[i].Pos, back.Boxes[i].Pos);
                Assert.AreEqual(s.Boxes[i].Weight, back.Boxes[i].Weight);
                Assert.AreEqual(s.Boxes[i].Floor, back.Boxes[i].Floor);
                Assert.AreEqual(s.Boxes[i].Holder, back.Boxes[i].Holder);
            }
            Assert.AreEqual("b", back.Boxes[0].Holder);
            Assert.AreEqual("", back.Boxes[1].Holder);
            Assert.AreEqual(s.PlayerOrder, back.PlayerOrder);
            foreach (var id in s.PlayerOrder)
            {
                var x = s.Players[id]; var y = back.Players[id];
                Assert.AreEqual(x.Seat, y.Seat); Assert.AreEqual(x.Score, y.Score);
                Assert.AreEqual(x.CarriedBoxId, y.CarriedBoxId);
                Assert.AreEqual(x.FreezeUntilTick, y.FreezeUntilTick);
                Assert.AreEqual(x.Delivered, y.Delivered); Assert.AreEqual(x.LastGain, y.LastGain);
                Assert.AreEqual(x.LastGainTick, y.LastGainTick);
            }
            Assert.AreEqual(-1, back.Players["a"].CarriedBoxId);
            Assert.AreEqual(321, ElevatorWire.ToWire(s, 321).Tick);
        }

        [Test]
        public void RoundTrip_ThroughBytes()
        {
            var m = new ElevatorMatch(5);
            m.AddPlayer("a"); m.Start(10);
            var w = ElevatorWire.ToWire(m.State, 99);
            var parsed = ElevatorStateToC.Parser.ParseFrom(Google.Protobuf.MessageExtensions.ToByteArray(w));
            Assert.AreEqual(m.State.Boxes.Count, ElevatorWire.FromWire(parsed).Boxes.Count);
            Assert.AreEqual(99, parsed.Tick);
        }

        [Test] public void MessageId_Is30() => Assert.AreEqual(30, MessageIds.ElevatorStateToC);

        [Test]
        public void ExistingIds_Unchanged()
        {
            // 26(비움)·29(미사용)는 없다. 나머지는 번호가 밀리지 않았는지 전부 못 박는다.
            Assert.AreEqual(1, MessageIds.WorldEventBatchToC);
            Assert.AreEqual(2, MessageIds.MatchEndedToC);
            Assert.AreEqual(3, MessageIds.PanchigiStrikeToS);
            Assert.AreEqual(4, MessageIds.EntityDespawnToC);
            Assert.AreEqual(5, MessageIds.EntitySnapsToC);
            Assert.AreEqual(6, MessageIds.EntitySpawnToC);
            Assert.AreEqual(7, MessageIds.GameInfoToC);
            Assert.AreEqual(8, MessageIds.GameInfoToS);
            Assert.AreEqual(9, MessageIds.InputSequenceToC);
            Assert.AreEqual(10, MessageIds.InputCommandToS);
            Assert.AreEqual(11, MessageIds.StatAllocationToC);
            Assert.AreEqual(12, MessageIds.StatAllocationToS);
            Assert.AreEqual(13, MessageIds.UserEntitySnapToC);
            Assert.AreEqual(14, MessageIds.InputTimingToC);
            Assert.AreEqual(15, MessageIds.PanchigiStateToC);
            Assert.AreEqual(16, MessageIds.MatchStartToC);
            Assert.AreEqual(17, MessageIds.MatchReadyToS);
            Assert.AreEqual(18, MessageIds.EntityInputsToC);
            Assert.AreEqual(19, MessageIds.ArcheryStateToC);
            Assert.AreEqual(20, MessageIds.DodgeStateToC);
            Assert.AreEqual(21, MessageIds.PlayerPresenceToC);
            Assert.AreEqual(22, MessageIds.LeaveMatchToC);
            Assert.AreEqual(23, MessageIds.LeaveMatchToS);
            Assert.AreEqual(24, MessageIds.MountedArcheryStateToC);
            Assert.AreEqual(25, MessageIds.KnockbackStateToC);
            Assert.AreEqual(27, MessageIds.TriGrabRingStateToC);
            Assert.AreEqual(28, MessageIds.TriGrabCardsToC);
        }
    }
}
