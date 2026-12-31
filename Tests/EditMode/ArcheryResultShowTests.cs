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
    }
}
