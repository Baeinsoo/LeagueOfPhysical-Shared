using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class FlappyCycleCurveTests
    {
        private const float Dt = 0.02f;
        //  멈칫 0.9초 → 1.1초 동안 −2로 → 멈칫 → 되돌아옴 (굴착기 덮치기)
        private static readonly Vector2[] Bite =
            { new Vector2(0f, 2f), new Vector2(0.9f, 2f), new Vector2(2f, -2f), new Vector2(2.9f, -2f), new Vector2(4f, 2f) };

        private static float At(long tick, float phase = 0f) => FlappyCycleCurve.OffsetAt(Bite, 4f, phase, tick, Dt);

        [Test]
        public void 멈칫하는_동안은_그대로_있는다()
        {
            Assert.AreEqual(2f, At(0), 1e-5f);
            Assert.AreEqual(2f, At(40), 1e-5f);
            Assert.AreEqual(-2f, At(120), 1e-5f);
        }

        [Test]
        public void 두_점의_한가운데_시각에_한가운데_높이를_지난다()
        {
            //  0.9~2초의 가운데 = 1.45초. 틱 72.5라 양옆 틱이 0을 사이에 둔다.
            Assert.Greater(At(72), 0f);
            Assert.Less(At(73), 0f);
        }

        [Test]
        public void 떠날_때_천천히_가운데서_빠르게_움직인다()
        {
            float first = Mathf.Abs(At(46) - At(45));
            float middle = Mathf.Abs(At(73) - At(72));
            Assert.Greater(middle, first * 5f);
        }

        [Test]
        public void 한_박자_뒤에는_같은_자리다()
        {
            for (long t = 0; t < 200; t += 7)
            {
                Assert.AreEqual(At(t), At(t + 200), 1e-4f, $"틱 {t}");
                Assert.AreEqual(At(t), At(t + 200L * 1000000L), 1e-3f, $"틱 {t} (아주 큰 틱)");
            }
        }

        [Test]
        public void 음수_틱에서도_박자가_이어진다()
        {
            Assert.AreEqual(At(130), At(-70), 1e-4f);
        }

        [Test]
        public void 위상은_박자를_앞으로_민다()
        {
            Assert.AreEqual(At(100), At(0, phase: 2f), 1e-4f);
        }

        [Test]
        public void 표가_비었거나_박자가_없으면_움직이지_않는다()
        {
            Assert.AreEqual(0f, FlappyCycleCurve.OffsetAt(null, 4f, 0f, 50, Dt));
            Assert.AreEqual(2f, FlappyCycleCurve.OffsetAt(Bite, 0f, 0f, 120, Dt));
        }

        [Test]
        public void 바퀴는_일정하게_돌고_한_바퀴를_넘으면_처음부터_센다()
        {
            Assert.AreEqual(90f, FlappyCycleCurve.AngleAt(45f, 100, Dt), 1e-3f);
            Assert.AreEqual(270f, FlappyCycleCurve.AngleAt(-45f, 100, Dt), 1e-3f);
            Assert.AreEqual(90f, FlappyCycleCurve.AngleAt(45f, 100 + 400L * 100000L, Dt), 0.1f);
        }
    }
}
