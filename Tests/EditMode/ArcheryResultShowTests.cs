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
            Assert.GreaterOrEqual((show.GapTicks(false, Tick) - ArcheryCourse.ResultLeadTicks) * Tick, show.Length);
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

        [TestCase(1, 0)]
        [TestCase(2, 5)]
        [TestCase(4, 5)]
        [TestCase(8, 21)]
        public void 세트는_합계를_낮은_사람부터_다_보인_다음_한꺼번에_벌어진다(int shooters, int lost)
        {
            var show = ArcheryResultShow.ForSet(shooters, lost, false, false, false);
            float last = show.PushAt;
            for (int i = 0; i < shooters; i++)
            {
                float at = ArcheryResultShow.SumAt(i, shooters);
                Assert.Greater(at, last);
                last = at;
            }
            Assert.Greater(show.StepAt(0), last + 0.5f);
            Assert.LessOrEqual(show.StepsDoneAt - show.StepAt(0), 1.01f, "아무리 많이 잃어도 1초 안에");
            Assert.LessOrEqual(show.GapTicks(false, Tick) * Tick, 7f);
        }

        [Test]
        public void 세트도_떨어질_때와_예고가_있을_때만_길어진다()
        {
            float calm = ArcheryResultShow.ForSet(4, 5, false, false, false).Length;
            Assert.Greater(ArcheryResultShow.ForSet(4, 5, false, true, false).Length, calm);
            Assert.Greater(ArcheryResultShow.ForSet(4, 5, true, false, false).Length, calm + 1f);
            Assert.Greater(ArcheryResultShow.ForSet(4, 5, false, false, true).Length, calm + 1f);
            Assert.LessOrEqual(ArcheryResultShow.ForSet(8, 21, true, true, true).GapTicks(true, Tick),
                               ArcheryResultShow.LongestGapTicks(Tick, 21, 0, true));
        }

        [Test]
        public void 가장_긴_결과는_10점에_밀린_칸까지_담는다()
            => Assert.LessOrEqual(Ten(8, 4, true).GapTicks(true, Tick), ArcheryResultShow.LongestGapTicks(Tick, 4, 1, false));
    }
}
