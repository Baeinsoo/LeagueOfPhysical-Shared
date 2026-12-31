using NUnit.Framework;

namespace LOP.Tests
{
    public class ArcheryResultShowTests
    {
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
            Assert.Greater(ArcheryResultShow.PushAt(shooters), last + 0.5f);
            Assert.Greater(ArcheryResultShow.StepAt(shooters, 0), ArcheryResultShow.PushAt(shooters));
            Assert.LessOrEqual(ArcheryResultShow.PushAt(shooters), 3f, "사람이 많아도 지루하지 않게");
        }

        [Test]
        public void 누가_떨어지면_더_오래_보고_승부가_나면_더_본다()
        {
            int calm = ArcheryResultShow.GapTicks(5, 3, false, false, 0.02f);
            int fall = ArcheryResultShow.GapTicks(5, 3, true, false, 0.02f);
            int end = ArcheryResultShow.GapTicks(5, 3, true, true, 0.02f);
            Assert.Greater(fall, calm + 100);
            Assert.Greater(end, fall + 100);
            Assert.LessOrEqual(end, ArcheryResultShow.LongestGapTicks(0.02f));
        }

        [Test]
        public void 다음_과녁이_설_때는_연출이_끝나_있다()
        {
            float seconds = (ArcheryResultShow.GapTicks(8, 3, true, false, 0.02f) - ArcheryCourse.ResultLeadTicks) * 0.02f;
            Assert.GreaterOrEqual(seconds, ArcheryResultShow.Length(8, 3, true));
        }

        [Test]
        public void 누가_10점을_쏘면_첫_칸_뒤에_뜸을_들이고_전체도_그만큼_길다()
        {
            float pause = ArcheryResultShow.AfterPushSeconds;
            Assert.AreEqual(ArcheryResultShow.StepAt(4, 0), ArcheryResultShow.StepAt(4, 0, tenPush: true), 1e-4f);
            Assert.AreEqual(ArcheryResultShow.StepAt(4, 1) + pause, ArcheryResultShow.StepAt(4, 1, tenPush: true), 1e-4f);
            Assert.AreEqual(ArcheryResultShow.Length(4, 3, true) + pause, ArcheryResultShow.Length(4, 3, true, tenPush: true), 1e-4f);
            Assert.AreEqual(ArcheryResultShow.Length(4, 1, true), ArcheryResultShow.Length(4, 1, true, tenPush: true), 1e-4f, "더 벌어질 칸이 없으면 뜸도 없다");
        }

        [Test]
        public void 가장_긴_결과는_10점에_밀린_칸까지_담는다()
            => Assert.LessOrEqual(ArcheryResultShow.GapTicks(8, 4, true, true, 0.02f, tenPush: true),
                                  ArcheryResultShow.LongestGapTicks(0.02f, tenPushSteps: 1));
    }
}
