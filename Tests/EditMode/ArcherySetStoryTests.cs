using System.Collections.Generic;
using NUnit.Framework;

namespace LOP.Tests
{
    public class ArcherySetStoryTests
    {
        private static ArcherySetStory Story(params (int points, int loss, int left)[] ends) => Story(false, ends);

        private static ArcherySetStory Story(bool decided, params (int points, int loss, int left)[] ends)
        {
            var list = new List<ArcherySetEnd>();
            foreach (var e in ends) { list.Add(new ArcherySetEnd("p" + list.Count, e.points, e.loss, e.left)); }
            return new ArcherySetStory(list, 30, decided);
        }

        [Test]
        public void 대부분의_세트는_그냥_지나간다()
        {
            var story = Story((28, 0, 8), (26, 2, 2), (20, 5, 4));
            Assert.IsFalse(story.IsKey, "잃고 두 칸이 남은 것과 한 번에 다섯 칸을 잃은 것은 흔하다");
            Assert.AreEqual(5, story.MostLost);
            Assert.IsNull(story.HeroId);
        }

        [Test]
        public void 잃고_딱_한_칸이_남으면_비춘다()
        {
            var story = Story((28, 0, 8), (26, 2, 1), (26, 2, 6));
            Assert.AreEqual(("p1", ArcherySetHero.NearMiss), (story.HeroId, story.Hero));
            Assert.IsTrue(story.IsKey);
        }

        [Test]
        public void 벼랑_끝에서_1등을_하면_먼저_비춘다()
        {
            var story = Story((20, 2, 1), (30, 0, 2), (30, 0, 1));
            Assert.AreEqual(("p2", ArcherySetHero.Clutch), (story.HeroId, story.Hero), "더 몰린 사람");
        }

        [Test]
        public void 아무도_안_잃었으면_벼랑_끝이어도_조용하다()
            => Assert.IsFalse(Story((28, 0, 1), (28, 0, 2)).IsKey);

        [Test]
        public void 누가_떨어지면_그쪽을_본다()
        {
            var story = Story((28, 0, 1), (20, 3, 0), (26, 2, 1));
            Assert.AreEqual(1, story.Falls);
            Assert.IsNull(story.HeroId);
            Assert.IsTrue(story.IsKey);
        }

        [Test]
        public void 떨어진_사람이_있어_둘만_남을_때_마주_본다()
        {
            Assert.IsTrue(Story((28, 0, 5), (20, 3, 0), (26, 2, 3)).Duel);
            Assert.IsFalse(Story((28, 0, 5), (26, 2, 3)).Duel, "처음부터 둘이다");
            Assert.IsFalse(Story(true, (28, 0, 5), (20, 3, 0), (26, 2, 3)).Duel, "판이 끝났다");
            Assert.IsFalse(Story((28, 0, 5), (20, 3, 0)).Duel);
        }

        [Test]
        public void 중요한_둘의_세트만_한_명씩_공개한다()
        {
            Assert.IsTrue(Story((28, 0, 5), (20, 3, 1)).OneByOne);
            Assert.IsFalse(Story((28, 0, 5), (20, 3, 3)).OneByOne);
            Assert.IsFalse(Story((28, 0, 5), (20, 3, 1), (26, 2, 3)).OneByOne);
        }

        [Test]
        public void 세_발_모두_10점이면_만점이다()
        {
            Assert.IsTrue(Story((30, 0, 5), (20, 5, 3)).Perfect);
            Assert.IsFalse(Story((29, 0, 5), (20, 5, 3)).Perfect);
        }

        [Test]
        public void 혼자_해도_아슬아슬하면_비춘다()
        {
            Assert.AreEqual(ArcherySetHero.NearMiss, Story((24, 3, 1)).Hero);
            Assert.AreEqual(ArcherySetHero.None, Story((28, 0, 1)).Hero);
        }
    }
}
