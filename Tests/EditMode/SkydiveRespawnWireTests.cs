using NUnit.Framework;

namespace LOP.Tests
{
    /// <summary>스카이다이브 되돌림 사건이 와이어를 오가도 같은 값인가.</summary>
    public class SkydiveRespawnWireTests
    {
        [TestCase(SkydiveRespawnCause.Laser)]
        [TestCase(SkydiveRespawnCause.Landing)]
        [TestCase(SkydiveRespawnCause.Door)]
        [TestCase(SkydiveRespawnCause.Retry)]
        public void RespawnEvent_RoundTripsThroughWire(SkydiveRespawnCause cause)
        {
            var sent = new SkydiveRespawnEvent("e7", cause, 2);

            var got = WorldEventWire.FromWire(WorldEventWire.ToWire(sent));

            Assert.AreEqual(sent, got);
        }

        [Test]
        public void RespawnEvent_NonePadId_RoundTrips()
        {
            var sent = new SkydiveRespawnEvent("e7", SkydiveRespawnCause.Laser, SkydiveSave.None);

            var got = (SkydiveRespawnEvent)WorldEventWire.FromWire(WorldEventWire.ToWire(sent));

            Assert.AreEqual(SkydiveSave.None, got.padId);
        }
    }
}
