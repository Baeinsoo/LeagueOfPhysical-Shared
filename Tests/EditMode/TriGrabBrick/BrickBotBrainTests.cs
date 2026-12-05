using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickBotBrainTests
    {
        static BrickPlayer NewPlayer(uint seed = 7)
        {
            var m = new BrickMatch(seed);
            return m.AddPlayer("b");
        }

        [Test]
        public void SameSeed_SameDecisions()
        {
            var p = NewPlayer();
            var a = new BrickBotBrain(5);
            var b = new BrickBotBrain(5);
            for (int i = 0; i < 20; i++)
            {
                Assert.AreEqual(a.NextSwipeTick(p, 100, false), b.NextSwipeTick(p, 100, false));
                Assert.AreEqual(a.ChooseDir(p), b.ChooseDir(p));
            }
        }

        [Test]
        public void AverageDelay_InHumanRange()
        {
            var p = NewPlayer();
            // 같은 배치 안(앞 벽돌과 Layout 같음)의 벽돌만 센다
            p.Idx = 1;
            while (p.Queue[0].Layout != p.Queue[1].Layout) { p = NewPlayer((uint)p.Queue.Count + 100u); p.Idx = 1; }
            var brain = new BrickBotBrain(3);
            double sum = 0; int n = 2000;
            for (int i = 0; i < n; i++) sum += (brain.NextSwipeTick(p, 0, false)) * BrickConfig.TickSeconds;
            double mean = sum / n;
            Assert.That(mean, Is.InRange(0.45, 0.75));
        }

        [Test]
        public void LayoutChange_AddsDelay_FirstAddsDelay_JunkIsFaster()
        {
            var p = NewPlayer();
            int n = 2000;
            double Mean(BrickPlayer pl, bool first)
            {
                var br = new BrickBotBrain(11);
                double s = 0;
                for (int i = 0; i < n; i++) s += br.NextSwipeTick(pl, 0, first);
                return s / n;
            }
            p.Idx = 1;
            var same = NewPlayer(); same.Idx = 1;
            same.Queue[1].Layout = same.Queue[0].Layout;
            var diff = NewPlayer(); diff.Idx = 1;
            diff.Queue[1].Layout = diff.Queue[0].Layout + 1;
            var junk = NewPlayer(); junk.Idx = 1;
            junk.Queue[1].Layout = junk.Queue[0].Layout;
            junk.Queue[1].Junk = true; junk.Queue[1].Hp = 2;

            Assert.Greater(Mean(diff, false), Mean(same, false) + 10);
            Assert.Greater(Mean(same, true), Mean(same, false) + 5);
            Assert.Less(Mean(junk, false), Mean(same, false));
        }

        [Test]
        public void NextSwipeTick_NeverBeforeStunEnds()
        {
            var p = NewPlayer();
            p.StunUntilTick = 500;
            var brain = new BrickBotBrain(2);
            for (int i = 0; i < 50; i++) Assert.GreaterOrEqual(brain.NextSwipeTick(p, 100, false), 500);
        }

        [Test]
        public void TrapWrongRate_HigherThanCongruent()
        {
            var brain = new BrickBotBrain(9);
            var p = NewPlayer();
            int trapWrong = 0, congWrong = 0, n = 4000;
            for (int i = 0; i < n; i++)
            {
                p.Queue[0].Answer = 2;
                p.Queue[0].Congruent = false;
                if (brain.ChooseDir(p) != 2) trapWrong++;
                p.Queue[0].Congruent = true;
                if (brain.ChooseDir(p) != 2) congWrong++;
            }
            Assert.Greater(trapWrong, congWrong * 2);
            Assert.Greater(trapWrong, 0);
        }

        [Test]
        public void Junk_AnyDirection_InRange()
        {
            var brain = new BrickBotBrain(1);
            var p = NewPlayer();
            p.Queue[0].Junk = true; p.Queue[0].Hp = 2;
            for (int i = 0; i < 50; i++) Assert.That(brain.ChooseDir(p), Is.InRange(0, 3));
        }
    }
}
