using NUnit.Framework;

namespace LOP.Tests
{
    public class ArcheryResultShowTests
    {
        private const float Tick = 0.02f;

        private static ArcheryResultShow Quiet(int shooters, int lost) => new ArcheryResultShow(shooters, lost, false, 0, false);
        private static ArcheryResultShow Ten(int shooters, int lost, bool falls = false) => new ArcheryResultShow(shooters, lost, falls, 1, false);

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(8)]
        public void 화살을_다_보여_준_다음에_발판이_벌어진다(int shooters)
        {
            float last = 0f;
            for (int i = 0; i < shooters - 1; i++)
            {
                float at = ArcheryResultShow.RevealAt(i, shooters - 1);
                Assert.Greater(at, last);
                last = at;
            }
            foreach (var show in new[] { Quiet(shooters, 2), Ten(shooters, 2) })
            {
                Assert.Greater(show.PushAt, last + 0.3f);
                Assert.Greater(show.StepAt(0), show.PushAt);
                Assert.LessOrEqual(show.PushAt, 2.5f, "사람이 많아도 지루하지 않게");
            }
        }

        [Test]
        public void 큰일이_난_라운드만_모두를_비춘다()
        {
            Assert.IsFalse(Quiet(4, 3).Full);
            Assert.IsTrue(Ten(4, 1).Full);
            Assert.IsFalse(Ten(4, 0).Full, "모두 10점이라 아무도 안 잃었다");
            Assert.IsTrue(new ArcheryResultShow(4, 1, true, 0, false).Full);
            Assert.IsTrue(new ArcheryResultShow(4, 0, false, 0, true).Full);
        }

        [TestCase(2)]
        [TestCase(4)]
        [TestCase(8)]
        public void 평범한_라운드는_쏘는_시간만큼만_기다린다(int shooters)
            => Assert.LessOrEqual(Quiet(shooters, 3).GapTicks(false, Tick) * Tick, 4.8f);

        [Test]
        public void 누가_떨어지면_더_오래_보고_승부가_나면_더_본다()
        {
            int calm = Ten(5, 3).GapTicks(false, Tick);
            int fall = Ten(5, 3, true).GapTicks(false, Tick);
            int end = Ten(5, 3, true).GapTicks(true, Tick);
            Assert.Greater(fall, calm + 100);
            Assert.Greater(end, fall + 100);
            Assert.LessOrEqual(end, ArcheryResultShow.LongestGapTicks(Tick, 4, 1, false));
        }

        [Test]
        public void 다음_과녁이_설_때는_연출이_끝나_있다()
        {
            var show = Ten(8, 3, true);
            Assert.GreaterOrEqual((show.GapTicks(false, Tick) - ArcheryCourse.LeadTicksOf(false)) * Tick, show.Length);
        }

        [Test]
        public void 함께_벌어지는_칸이_둘이면_그_둘_뒤에_뜸을_들인다()
        {
            var plain = new ArcheryResultShow(4, 4, false, 0, true);
            var two = new ArcheryResultShow(4, 4, false, 2, true);
            Assert.AreEqual(plain.StepAt(1), two.StepAt(1), 1e-4f, "함께 벌어지는 두 칸은 이어진다");
            Assert.AreEqual(plain.StepAt(2) + ArcheryResultShow.AfterPushSeconds, two.StepAt(2), 1e-4f);
            Assert.AreEqual(plain.Length, new ArcheryResultShow(4, 2, false, 2, true).Length + (plain.StepAt(2) - plain.StepAt(0)), 1e-4f, "더 벌어질 칸이 없으면 뜸도 없다");
        }

        [Test]
        public void 누가_10점을_쏘면_첫_칸_뒤에_뜸을_들인다()
        {
            var plain = new ArcheryResultShow(4, 3, false, 0, true);
            var ten = new ArcheryResultShow(4, 3, false, 1, true);
            Assert.AreEqual(plain.StepAt(0), ten.StepAt(0), 1e-4f);
            Assert.AreEqual(plain.StepAt(1) + ArcheryResultShow.AfterPushSeconds, ten.StepAt(1), 1e-4f);
            Assert.AreEqual(plain.Length + ArcheryResultShow.AfterPushSeconds, ten.Length, 1e-4f);
        }

        private static ArcheryResultShow Set(params (int points, int loss, int left)[] ends)
        {
            var list = new System.Collections.Generic.List<ArcherySetEnd>();
            foreach (var e in ends) { list.Add(new ArcherySetEnd("p" + list.Count, e.points, e.loss, e.left)); }
            return new ArcheryResultShow(new ArcherySetStory(list, 30, decided: false));
        }

        private static float GapOf(in ArcheryResultShow show) => show.GapTicks(false, Tick) * Tick;

        [Test]
        public void 평범한_세트는_2초_반_안에_다시_쏜다()
        {
            Assert.LessOrEqual(GapOf(Set((28, 0, 8), (26, 2, 6))), 2.5f);
            Assert.LessOrEqual(GapOf(Set((28, 0, 8), (26, 2, 6), (20, 5, 4), (27, 1, 7))), 2.5f);
            Assert.LessOrEqual(GapOf(Set((28, 0, 8), (26, 2, 6), (20, 5, 4), (27, 1, 7), (28, 0, 8), (26, 2, 6), (20, 5, 4), (27, 11, 2))), 2.5f);
        }

        [Test]
        public void 평범한_세트는_합계를_한꺼번에_보이고_바로_벌어진다()
        {
            var show = Set((28, 0, 8), (26, 2, 6), (20, 5, 4));
            Assert.Greater(show.SumAt(0), show.PushAt);
            Assert.AreEqual(show.SumAt(0), show.SumAt(2), 1e-4f);
            Assert.Greater(show.StepAt(0), show.SumsDoneAt + 0.4f, "합계를 읽을 틈");
            Assert.LessOrEqual(show.StepsDoneAt - show.StepAt(0), 0.36f, "몇 칸을 잃든 한 번에");
        }

        [Test]
        public void 둘이_겨루는_중요한_세트만_낮은_쪽부터_공개한다()
        {
            var show = Set((28, 0, 8), (20, 7, 1));
            Assert.Greater(show.SumAt(1), show.SumAt(0) + 0.3f);
            Assert.Greater(show.StepAt(0), show.SumsDoneAt);
            var calm = Set((28, 0, 8), (26, 2, 6));
            Assert.AreEqual(calm.SumAt(0), calm.SumAt(1), 1e-4f);
        }

        [Test]
        public void 떨어지거나_아슬아슬하면_더_오래_보지만_5초를_안_넘는다()
        {
            float calm = GapOf(Set((28, 0, 8), (26, 2, 6), (26, 2, 6)));
            float hero = GapOf(Set((28, 0, 8), (26, 2, 1), (26, 2, 6)));
            float fall = GapOf(Set((28, 0, 8), (26, 2, 0), (26, 2, 6)));
            Assert.Greater(hero, calm + 0.7f);
            Assert.Greater(fall, calm + 1f);
            Assert.LessOrEqual(fall, 5f, "떨어져서 둘만 남는 예고까지");
            Assert.LessOrEqual(GapOf(Set((30, 0, 2), (20, 7, 1))), 5f);
        }

        [Test]
        public void 만점이_나오면_큰_글자를_볼_시간을_준다()
            => Assert.AreEqual(Set((28, 0, 8), (26, 2, 6)).Length + 0.5f, Set((30, 0, 8), (28, 2, 6)).Length, 1e-4f);

        [Test]
        public void 세트_시간표도_가장_긴_결과_안에_든다()
        {
            int longest = ArcheryResultShow.LongestGapTicks(Tick, 21, 0, true);
            Assert.LessOrEqual(Set((30, 0, 8), (0, 11, 0), (0, 11, 0), (0, 9, 1), (0, 9, 1)).GapTicks(true, Tick), longest);
            Assert.LessOrEqual(Set((30, 0, 2), (0, 9, 0)).GapTicks(true, Tick), longest);
            Assert.LessOrEqual(Set((30, 0, 2), (0, 5, 0), (0, 5, 1)).GapTicks(true, Tick), longest);
            Assert.LessOrEqual(longest * Tick, 7.5f);
        }

        [Test]
        public void 가장_긴_결과는_10점에_밀린_칸까지_담는다()
            => Assert.LessOrEqual(Ten(8, 4, true).GapTicks(true, Tick), ArcheryResultShow.LongestGapTicks(Tick, 4, 1, false));
    }
}
