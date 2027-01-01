using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class ArcheryStepsTests
    {
        private static readonly ArcherySteps OneShot = new ArcherySteps(tenPush: 1);
        private static readonly ArcherySteps Sets = new ArcherySteps(startBase: 5, maxLoss: 5, finalFrom: 4, finalExtra: 2, soloTarget: 27);

        private static ArcheryRoundPlacement P(string id, int points)
            => new ArcheryRoundPlacement(id, points > 0, Vector2.zero, 0f, 0, points);

        [TestCase(1, 9)]
        [TestCase(2, 9)]
        [TestCase(4, 11)]
        [TestCase(8, 15)]
        public void 사람이_많을수록_칸을_더_갖고_시작한다(int players, int steps)
            => Assert.AreEqual(steps, OneShot.StartSteps(players));

        [TestCase(10, 10, 0)]
        [TestCase(8, 10, 2)]
        [TestCase(1, 10, 3)]
        [TestCase(0, 2, 2)]
        [TestCase(0, 0, 0)]
        public void 일등보다_못_쏜_만큼_최대_세_칸(int mine, int best, int loss)
            => Assert.AreEqual(loss, OneShot.LossOf(mine, best, 0));

        [Test]
        public void 가장_잘_쏜_사람은_안_잃는다()
        {
            var round = new[] { P("a", 4), P("b", 7), P("c", 0) };
            int best = OneShot.BestOf(round, 3);
            Assert.AreEqual(7, best);
            Assert.AreEqual(0, OneShot.LossOf(7, best, 0));
        }

        [Test]
        public void 혼자면_10점과_견준다()
            => Assert.AreEqual(2, OneShot.LossOf(8, OneShot.BestOf(new[] { P("a", 8) }, 1), 0));

        [TestCase(10, 0)]
        [TestCase(9, 2)]
        [TestCase(8, 3)]
        [TestCase(0, 4, Description = "빗나감 3칸에 한 칸 더")]
        public void 누가_10점을_쏘면_못_쏜_사람은_한_칸_더_잃는다(int mine, int loss)
        {
            var round = new[] { P("a", 10), P("b", 10), P("c", mine) };
            int push = OneShot.TenPushOf(round, 3);
            Assert.AreEqual(1, push, "10점이 여럿이어도 한 번만");
            Assert.AreEqual(loss, OneShot.LossOf(mine, OneShot.BestOf(round, 3), 0, push));
        }

        [Test]
        public void 아무도_10점이_아니거나_혼자거나_데이터에서_끄면_더_잃지_않는다()
        {
            Assert.AreEqual(0, OneShot.TenPushOf(new[] { P("a", 9), P("b", 8) }, 2));
            Assert.AreEqual(0, OneShot.TenPushOf(new[] { P("a", 10) }, 1));
            Assert.AreEqual(0, new ArcherySteps().TenPushOf(new[] { P("a", 10), P("b", 8) }, 2));
        }

        [Test]
        public void 칸을_다_쓰면_탈락이고_남은_칸은_0_아래로_안_내려간다()
        {
            Assert.IsFalse(OneShot.IsOut(2, 8));
            Assert.IsTrue(OneShot.IsOut(2, 9));
            Assert.AreEqual(0, OneShot.StepsLeft(2, 11));
        }

        [TestCase(2, 7)]
        [TestCase(8, 13)]
        public void 세트는_처음_칸이_다르다(int players, int steps) => Assert.AreEqual(steps, Sets.StartSteps(players));

        [TestCase(30, 30, 2, 0)]
        [TestCase(28, 30, 2, 2)]
        [TestCase(12, 30, 2, 5)]
        [TestCase(30, 30, 3, 0, Description = "막판에도 1등은 무사하다")]
        [TestCase(29, 30, 3, 3, Description = "4세트부터 1등이 아니면 2칸 더")]
        [TestCase(29, 30, 4, 5)]
        [TestCase(12, 30, 5, 11)]
        [TestCase(0, 0, 5, 0, Description = "모두 0점이면 모두 1등이다")]
        public void 세트는_합계_차이만큼_잃고_막판엔_점점_더_잃는다(int mine, int best, int round, int loss)
        {
            Assert.AreEqual(loss, Sets.LossOf(mine, best, round));
            Assert.LessOrEqual(loss, Sets.MostLossAt(round));
        }

        [Test]
        public void 세트를_혼자_하면_정해_둔_합계와_견준다()
        {
            Assert.AreEqual(2, Sets.LossOf(25, Sets.BestOf(new[] { P("a", 25) }, 1), 0));
            Assert.AreEqual(0, Sets.LossOf(30, Sets.BestOf(new[] { P("a", 30) }, 1), 0));
        }

        [Test]
        public void 막판_앞과_둘만_남을_때_예고한다()
        {
            Assert.IsFalse(Sets.NeedsHeadsUp(1, 4, 4));
            Assert.IsTrue(Sets.NeedsHeadsUp(2, 4, 4), "다음이 4세트다");
            Assert.IsTrue(Sets.NeedsHeadsUp(0, 4, 2));
            Assert.IsFalse(Sets.NeedsHeadsUp(0, 2, 2), "처음부터 둘이다");
            Assert.IsFalse(Sets.NeedsHeadsUp(2, 4, 1), "판이 끝났다");
            Assert.IsFalse(OneShot.NeedsHeadsUp(2, 4, 4), "막판이 없는 맵");
        }

        [Test]
        public void 합계_순위는_같은_점수를_공동으로_둔다()
        {
            var ranked = ArcheryShootOffRanking.RankBySum(new[]
            {
                new ArcheryRoundShot("a", true, Vector2.zero, 0.3f, 20),
                new ArcheryRoundShot("b", true, Vector2.zero, 0.1f, 25),
                new ArcheryRoundShot("c", true, Vector2.zero, 0.2f, 20),
                new ArcheryRoundShot("d", false, Vector2.zero, 0f, 0),
            });
            CollectionAssert.AreEqual(new[] { "b", "c", "a", "d" }, ranked.ConvertAll(p => p.ShooterId));
            CollectionAssert.AreEqual(new[] { 0, 1, 1, 3 }, ranked.ConvertAll(p => p.Rank));
        }
    }
}
