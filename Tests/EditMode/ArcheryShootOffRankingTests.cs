using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class ArcheryShootOffRankingTests
    {
        private static ArcheryRoundShot Hit(string id, float distance, int points = 5)
            => new ArcheryRoundShot(id, true, new Vector2(distance, 0f), distance, points);

        private static ArcheryRoundShot Miss(string id)
            => new ArcheryRoundShot(id, false, Vector2.zero, 0f, 0);

        private static ArcheryRoundPlacement Of(List<ArcheryRoundPlacement> result, string id)
            => result.Find(p => p.ShooterId == id);

        [Test]
        public void 가까운_순서로_서고_점수는_과녁_점수_그대로()
        {
            var result = ArcheryShootOffRanking.Rank(new[]
            {
                Hit("c", 0.30f, 4), Hit("a", 0.05f, 10), Hit("d", 0.50f, 1), Hit("b", 0.10f, 9),
            });

            Assert.AreEqual(new[] { "a", "b", "c", "d" }, result.ConvertAll(p => p.ShooterId).ToArray());
            Assert.AreEqual(new[] { 10, 9, 4, 1 }, result.ConvertAll(p => p.Points).ToArray());
            Assert.AreEqual(new[] { 0, 1, 2, 3 }, result.ConvertAll(p => p.Rank).ToArray());
        }

        [Test]
        public void 거리가_같으면_공동_순위()
        {
            var result = ArcheryShootOffRanking.Rank(new[] { Hit("a", 0.10f), Hit("b", 0.10f), Hit("c", 0.20f) });
            Assert.AreEqual(0, Of(result, "a").Rank);
            Assert.AreEqual(0, Of(result, "b").Rank);
            Assert.AreEqual(2, Of(result, "c").Rank);
        }

        [Test]
        public void 못_맞힌_사람은_맞힌_사람_뒤에서_공동_꼴찌()
        {
            var result = ArcheryShootOffRanking.Rank(new[] { Miss("a"), Hit("b", 0.40f), Miss("c"), Hit("d", 0.20f) });

            Assert.AreEqual(new[] { "d", "b", "a", "c" }, result.ConvertAll(p => p.ShooterId).ToArray());
            Assert.AreEqual(3, Of(result, "a").Rank);
            Assert.AreEqual(3, Of(result, "c").Rank);
            Assert.AreEqual(0, Of(result, "a").Points);
        }

        [Test]
        public void 빈_목록이면_빈_결과()
        {
            Assert.AreEqual(0, ArcheryShootOffRanking.Rank(new ArcheryRoundShot[0]).Count);
        }
    }
}
