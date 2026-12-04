using LOP.TriGrab;
using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickWireTests
    {
        [Test]
        public void MessageId_Is29()
        {
            Assert.AreEqual(29, MessageIds.BrickWallStateToC);
            Assert.AreEqual(29, new BrickWallStateToC().messageId);
        }

        [Test]
        public void RoundTrip_SameState()
        {
            var m = new BrickMatch(77, 30);
            m.AddPlayer("a"); m.AddPlayer("b"); m.AddPlayer("c");
            m.ShuffleSeats();
            m.Start(100);
            var a = m.Get("a");
            // 방해 두 칸(하나는 뒤쪽), 상태 값들
            BrickMatch.InsertJunk(a, 1);
            a.Idx = 4;
            BrickMatch.InsertJunk(a, 2);
            a.Queue[a.Idx + 1].Hp = 1;
            a.StunUntilTick = 250; a.Streak = 3; a.Hits = 7; a.Miss = 2; a.Sent = 1;
            a.LastDir = 2; a.LastOk = true; a.LastTick = 240; a.InputTick = 258;
            var b = m.Get("b");
            b.Idx = b.Queue.Count; b.DoneTick = 500;
            m.Incoming.Add(new BrickIncoming { From = "a", To = "c", Emoji = 2, LandTick = 300 });

            var wire = BrickWallWire.ToWire(m, 260);
            var bytes = wire.Serialize();
            var wire2 = new BrickWallStateToC();
            wire2.Deserialize(bytes);
            var r = BrickWallWire.FromWire(wire2);

            Assert.AreEqual(m.Seed, r.Seed);
            Assert.AreEqual(m.Height, r.Height);
            Assert.AreEqual(m.Phase, r.Phase);
            Assert.AreEqual(m.StartTick, r.StartTick);
            Assert.AreEqual(m.EndTick, r.EndTick);
            Assert.AreEqual(m.Version, r.Version);
            Assert.AreEqual(m.Players.Count, r.Players.Count);
            for (int i = 0; i < m.Players.Count; i++)
            {
                var x = m.Players[i]; var y = r.Players[i];
                Assert.AreEqual(x.EntityId, y.EntityId);
                Assert.AreEqual(x.Seat, y.Seat);
                Assert.AreEqual(x.Idx, y.Idx);
                Assert.AreEqual(x.StunUntilTick, y.StunUntilTick);
                Assert.AreEqual(x.Streak, y.Streak);
                Assert.AreEqual(x.Hits, y.Hits);
                Assert.AreEqual(x.Miss, y.Miss);
                Assert.AreEqual(x.Sent, y.Sent);
                Assert.AreEqual(x.DoneTick, y.DoneTick);
                Assert.AreEqual(x.LastDir, y.LastDir);
                Assert.AreEqual(x.LastOk, y.LastOk);
                Assert.AreEqual(x.LastTick, y.LastTick);
                Assert.AreEqual(x.InputTick, y.InputTick);
                Assert.AreEqual(x.Queue.Count, y.Queue.Count);
                for (int k = 0; k < x.Queue.Count; k++)
                {
                    Assert.AreEqual(x.Queue[k].Junk, y.Queue[k].Junk, "junk@" + k);
                    Assert.AreEqual(x.Queue[k].Answer, y.Queue[k].Answer, "answer@" + k);
                    Assert.AreEqual(x.Queue[k].Emoji, y.Queue[k].Emoji, "emoji@" + k);
                    Assert.AreEqual(x.Queue[k].Hp, y.Queue[k].Hp, "hp@" + k);
                    Assert.AreEqual(x.Queue[k].Layout, y.Queue[k].Layout, "layout@" + k);
                }
            }
            Assert.AreEqual(1, r.Incoming.Count);
            Assert.AreEqual("c", r.Incoming[0].To);
            Assert.AreEqual(2, r.Incoming[0].Emoji);
            Assert.AreEqual(300, r.Incoming[0].LandTick);
            Assert.AreEqual(2, r.Get("a").Queue.FindAll(c => c.Junk).Count);
        }
    }
}
