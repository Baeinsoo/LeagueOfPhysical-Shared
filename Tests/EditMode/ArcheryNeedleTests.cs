using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class ArcheryNeedleTests
    {
        private static ArcheryRoundPlacement P(string id, int points)
            => new ArcheryRoundPlacement(id, points > 0, Vector2.zero, 0f, 0, points);

        [TestCase(1, 9)]
        [TestCase(2, 9)]
        [TestCase(4, 11)]
        [TestCase(8, 15)]
        public void 사람이_많을수록_바늘이_더_멀리서_시작한다(int players, int steps)
            => Assert.AreEqual(steps, ArcheryNeedle.StartSteps(players));

        [TestCase(10, 10, 0)]
        [TestCase(8, 10, 2)]
        [TestCase(1, 10, 3)]
        [TestCase(0, 2, 2)]
        [TestCase(0, 0, 0)]
        public void 일등보다_못_쏜_만큼_최대_세_칸(int mine, int best, int loss)
            => Assert.AreEqual(loss, ArcheryNeedle.LossOf(mine, best));

        [Test]
        public void 가장_잘_쏜_사람은_안_잃는다()
        {
            var round = new[] { P("a", 4), P("b", 7), P("c", 0) };
            int best = ArcheryNeedle.BestOf(round, 3);
            Assert.AreEqual(7, best);
            Assert.AreEqual(0, ArcheryNeedle.LossOf(7, best));
        }

        [Test]
        public void 혼자면_10점과_견준다()
            => Assert.AreEqual(2, ArcheryNeedle.LossOf(8, ArcheryNeedle.BestOf(new[] { P("a", 8) }, 1)));

        [Test]
        public void 칸을_다_쓰면_탈락이고_남은_칸은_0_아래로_안_내려간다()
        {
            Assert.IsFalse(ArcheryNeedle.IsOut(2, 8));
            Assert.IsTrue(ArcheryNeedle.IsOut(2, 9));
            Assert.AreEqual(0, ArcheryNeedle.StepsLeft(2, 11));
        }
    }
}
