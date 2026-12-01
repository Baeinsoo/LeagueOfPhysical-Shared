using NUnit.Framework;

namespace LOP.Tests
{
    public class StormJitterTests
    {
        // 지워진 옛 함수가 낸 값(분자/2^24)을 그대로 박아 둔다 — 해시가 바뀌면 배치가 달라진다.
        [TestCase(0, 0, 16573778)]
        [TestCase(1234, 5, 14282019)]
        [TestCase(7, 3, 5344310)]
        [TestCase(-5, 12, 13367639)]
        [TestCase(606, 31, 11947375)]
        public void Jitter_옛_함수와_같은_값(int seed, int i, int numerator)
        {
            Assert.AreEqual(numerator / 16777216f, StormJitter.Jitter(seed, i));
        }
    }
}
