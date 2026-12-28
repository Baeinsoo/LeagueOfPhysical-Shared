using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickBotBrainTests
    {
        static (double seconds, double wrong) Play(uint seed)
        {
            var m = new BrickMatch(seed); m.AddPlayer("b"); m.Start(0);
            var p = m.Players[0]; var brain = new BrickBotBrain(seed * 13);
            long t = 0; bool first = true;
            while (!p.Done && t < 100000)
            {
                t = brain.NextStrikeTick(m.Sequence, p, t, first); first = false;
                Assert.AreNotEqual(BrickStrikeResult.Ignored, m.TryStrike("b", brain.ChooseDir(m.Sequence, p), t, t), "봇이 막힌 때 치면 안 된다");
            }
            Assert.IsTrue(p.Done);
            return (p.DoneTick * BrickConfig.TickSeconds, p.Miss / (double)(p.Hits + p.Miss));
        }

        [Test]
        public void Bot_FinishesAtAHumanPace()
        {
            double sec = 0, wrong = 0;
            for (uint s = 1; s <= 60; s++) { var r = Play(s); sec += r.seconds; wrong += r.wrong; }
            TestContext.WriteLine($"봇 평균 {sec / 60:0.0}초, 틀림 {wrong / 60:P0}");
            Assert.That(sec / 60, Is.InRange(40, 75));
            Assert.That(wrong / 60, Is.InRange(0.05, 0.15));
        }

        [Test]
        public void SameSeed_SamePlay() => Assert.AreEqual(Play(4), Play(4));
    }
}
