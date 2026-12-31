using NUnit.Framework;

namespace LOP.Tests
{
    public class ArcheryResultShowTests
    {
        private const float Tick = 0.02f;

        private static ArcheryResultShow Quiet(int shooters, int lost) => new ArcheryResultShow(shooters, lost, false, false, false);
        private static ArcheryResultShow Ten(int shooters, int lost, bool falls = false) => new ArcheryResultShow(shooters, lost, falls, true, false);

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
            Assert.IsTrue(new ArcheryResultShow(4, 1, true, false, false).Full);
            Assert.IsTrue(new ArcheryResultShow(4, 0, false, false, true).Full);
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
            Assert.LessOrEqual(end, ArcheryResultShow.LongestGapTicks(Tick, 1));
        }

        [Test]
        public void 다음_과녁이_설_때는_연출이_끝나_있다()
        {
            var show = Ten(8, 3, true);
            Assert.GreaterOrEqual((show.GapTicks(false, Tick) - ArcheryCourse.ResultLeadTicks) * Tick, show.Length);
        }

        [Test]
        public void 누가_10점을_쏘면_조용해졌다가_첫_칸_뒤에_뜸을_들인다()
        {
            var plain = new ArcheryResultShow(4, 3, false, false, true);
            var ten = new ArcheryResultShow(4, 3, false, true, true);
            float hush = ten.StepAt(0) - plain.StepAt(0);
            Assert.Greater(hush, 0.3f);
            Assert.AreEqual(plain.StepAt(1) + hush + ArcheryResultShow.AfterPushSeconds, ten.StepAt(1), 1e-4f);
            Assert.AreEqual(plain.Length + hush + ArcheryResultShow.AfterPushSeconds, ten.Length, 1e-4f);
        }

        [Test]
        public void 가장_긴_결과는_10점에_밀린_칸까지_담는다()
            => Assert.LessOrEqual(Ten(8, 4, true).GapTicks(true, Tick), ArcheryResultShow.LongestGapTicks(Tick, tenPushSteps: 1));
    }
}
