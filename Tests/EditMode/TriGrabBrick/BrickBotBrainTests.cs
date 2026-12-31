using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickBotBrainTests
    {
        static (double seconds, double wrong) Play(uint seed, uint who = 13)
        {
            var m = new BrickMatch(seed); m.AddPlayer("b"); m.Start(0);
            var p = m.Players[0]; var brain = new BrickBotBrain(seed * who);
            long t = 0; bool first = true;
            while (!p.Done && t < 100000)
            {
                t = brain.NextStrikeTick(m.Sequence, p, t, first); first = false;
                Assert.AreNotEqual(BrickStrikeResult.Ignored, m.TryStrike("b", brain.ChooseDir(m.Sequence, p), t, t), "봇이 막힌 때 치면 안 된다");
            }
            Assert.IsTrue(p.Done);
            return (p.DoneTick * BrickConfig.TickSeconds, p.Miss / (double)(p.Hits + p.Miss));
        }

        // 봇 셋과 겨뤄 한 문제를 1초쯤(±30%)에 읽는 사람이 반쯤은 이기고, 거의 늘 끝까지 깬다(첫 완주 뒤 10초 안).
        [Test]
        public void AnOrdinaryReader_CanBeatThreeBots_AndGetsToTheTop()
        {
            const int runs = 400;
            int wins = 0, tops = 0;
            for (uint s = 1; s <= runs; s++)
            {
                double bot = System.Math.Min(Play(s, 13).seconds, System.Math.Min(Play(s, 7919).seconds, Play(s, 104729).seconds));
                double human = BrickMatchTests.Solo(s, 1.0, 0.04).seconds;
                if (human < bot) wins++;
                if (human < bot + BrickConfig.EndAfterFirstFinishTicks * BrickConfig.TickSeconds) tops++;
            }
            TestContext.WriteLine($"1등 {wins / (double)runs:P0}, 완주 {tops / (double)runs:P0}");
            Assert.That(wins / (double)runs, Is.InRange(0.35, 0.65));
            Assert.Greater(tops / (double)runs, 0.85);
        }

        [Test]
        public void Bot_FinishesAtAHumanPace()
        {
            double sec = 0, wrong = 0;
            for (uint s = 1; s <= 60; s++) { var r = Play(s); sec += r.seconds; wrong += r.wrong; }
            TestContext.WriteLine($"봇 평균 {sec / 60:0.0}초, 틀림 {wrong / 60:P0}");
            Assert.That(sec / 60, Is.InRange(60, 90));
            Assert.That(wrong / 60, Is.InRange(0.05, 0.15));
        }

        [Test]
        public void SameSeed_SamePlay() => Assert.AreEqual(Play(4), Play(4));
    }
}
