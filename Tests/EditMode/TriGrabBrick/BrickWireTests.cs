using LOP.TriGrab;
using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickWireTests
    {
        static BrickMatch Resend(BrickMatch m, long tick, BrickMatch previous = null)
        {
            var wire = new BrickWallStateToC();
            wire.Deserialize(BrickWallWire.ToWire(m, tick).Serialize());
            Assert.AreEqual(tick, wire.Tick);
            return BrickWallWire.FromWire(wire, previous);
        }

        [Test]
        public void MessageId_Is29()
        {
            Assert.AreEqual(29, MessageIds.BrickWallStateToC);
            Assert.AreEqual(29, new BrickWallStateToC().messageId);
        }

        [Test]
        public void RoundTrip_EveryField()
        {
            var m = new BrickMatch(77, 30);
            m.AddPlayer("a"); m.AddPlayer("b");
            m.Start(100);
            // 값이 모두 달라 칸을 바꿔 담으면 걸린다
            var a = m.Get("a");
            a.Seat = 5; a.Idx = 11; a.Combo = 12; a.BestCombo = 13; a.Charge = 3; a.Hits = 14; a.Miss = 15; a.Megas = 16;
            a.MissHere = 2; a.HitsSinceMiss = 17; a.BigHp = 9; a.StunUntilTick = 201; a.LockUntilTick = 202; a.FuseUntilTick = 203;
            a.LastDir = 1; a.LastOk = true; a.LastTick = 204; a.InputTick = 205;
            m.Restore(BrickPhase.Live, 100, 700, 42);

            var r = Resend(m, 260);
            Assert.AreEqual((m.Seed, m.Height, m.Phase, m.StartTick, m.EndTick, m.Version),
                (r.Seed, r.Height, r.Phase, r.StartTick, r.EndTick, r.Version));
            foreach (var field in typeof(BrickPlayer).GetFields())
                foreach (var id in new[] { "a", "b" })
                    if (field.Name != nameof(BrickPlayer.Active))
                        Assert.AreEqual(field.GetValue(m.Get(id)), field.GetValue(r.Get(id)), $"{id}.{field.Name}");
        }

        // 틀려서 새로 나온 문제를 따로 안 보내도 같아야 한다(끊겼다 돌아온 사람 포함).
        [Test]
        public void ProblemAfterMisses_IsRebuiltTheSame()
        {
            var m = new BrickMatch(9); m.AddPlayer("a"); m.Start(0);
            var a = m.Get("a");
            for (int i = 0; i < 3; i++)
            {
                long t = a.StunUntilTick + 1;
                m.TryStrike("a", 1 - m.Current(a).Answer, t, t);
            }
            var r = Resend(m, 500);
            var x = m.Current(a); var y = r.Current(r.Get("a"));
            Assert.AreEqual(3, a.MissHere);
            Assert.AreEqual((x.Ink, x.Word, x.Answer, x.Options[0], x.Options[1]), (y.Ink, y.Word, y.Answer, y.Options[0], y.Options[1]));
        }

        [Test]
        public void SameMatch_ReusesProblems_NewSeedDoesNot()
        {
            var m = new BrickMatch(9); m.AddPlayer("a");
            var first = Resend(m, 1);
            Assert.AreSame(first.Sequence, Resend(m, 2, first).Sequence);
            Assert.AreNotSame(first.Sequence, Resend(new BrickMatch(10), 3, first).Sequence);
        }
    }
}
