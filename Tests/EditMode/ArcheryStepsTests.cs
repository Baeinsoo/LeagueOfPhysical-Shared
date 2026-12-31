using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class ArcheryStepsTests
    {
        private static ArcheryRoundPlacement P(string id, int points)
            => new ArcheryRoundPlacement(id, points > 0, Vector2.zero, 0f, 0, points);

        [TestCase(1, 9)]
        [TestCase(2, 9)]
        [TestCase(4, 11)]
        [TestCase(8, 15)]
        public void 사람이_많을수록_칸을_더_갖고_시작한다(int players, int steps)
            => Assert.AreEqual(steps, ArcherySteps.StartSteps(players));

        [TestCase(10, 10, 0)]
        [TestCase(8, 10, 2)]
        [TestCase(1, 10, 3)]
        [TestCase(0, 2, 2)]
        [TestCase(0, 0, 0)]
        public void 일등보다_못_쏜_만큼_최대_세_칸(int mine, int best, int loss)
            => Assert.AreEqual(loss, ArcherySteps.LossOf(mine, best));

        [Test]
        public void 가장_잘_쏜_사람은_안_잃는다()
        {
            var round = new[] { P("a", 4), P("b", 7), P("c", 0) };
            int best = ArcherySteps.BestOf(round, 3);
            Assert.AreEqual(7, best);
            Assert.AreEqual(0, ArcherySteps.LossOf(7, best));
        }

        [Test]
        public void 혼자면_10점과_견준다()
            => Assert.AreEqual(2, ArcherySteps.LossOf(8, ArcherySteps.BestOf(new[] { P("a", 8) }, 1)));

        [TestCase(10, 0)]
        [TestCase(9, 2)]
        [TestCase(8, 3)]
        [TestCase(0, 4, Description = "빗나감 3칸에 한 칸 더")]
        public void 누가_10점을_쏘면_못_쏜_사람은_한_칸_더_잃는다(int mine, int loss)
        {
            var round = new[] { P("a", 10), P("b", 10), P("c", mine) };
            int push = ArcherySteps.TenPushOf(round, 3, 1);
            Assert.AreEqual(1, push, "10점이 여럿이어도 한 번만");
            Assert.AreEqual(loss, ArcherySteps.LossOf(mine, ArcherySteps.BestOf(round, 3), push));
        }

        [Test]
        public void 아무도_10점이_아니거나_혼자거나_데이터에서_끄면_더_잃지_않는다()
        {
            Assert.AreEqual(0, ArcherySteps.TenPushOf(new[] { P("a", 9), P("b", 8) }, 2, 1));
            Assert.AreEqual(0, ArcherySteps.TenPushOf(new[] { P("a", 10) }, 1, 1));
            Assert.AreEqual(0, ArcherySteps.TenPushOf(new[] { P("a", 10), P("b", 8) }, 2, 0));
        }

        [Test]
        public void 칸을_다_쓰면_탈락이고_남은_칸은_0_아래로_안_내려간다()
        {
            Assert.IsFalse(ArcherySteps.IsOut(2, 8));
            Assert.IsTrue(ArcherySteps.IsOut(2, 9));
            Assert.AreEqual(0, ArcherySteps.StepsLeft(2, 11));
        }
    }
}
