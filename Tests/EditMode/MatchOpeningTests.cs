using LOP;
using NUnit.Framework;

/// <summary>전원이 준비된 뒤 출발까지의 시간 — 서버(출발 틱)와 클라(소개 시작)가 같은 값을 쓴다.</summary>
public class MatchOpeningTests
{
    [TestCase(11, 8, 315)]
    [TestCase(12, 8, 315)]
    [TestCase(11, 7, 315)]
    [TestCase(11, 3, 165)]
    [TestCase(11, 2, 100)]
    [TestCase(11, 1, 100)]
    [TestCase(11, 0, 100)]
    [TestCase(5, 8, 315)]
    [TestCase(7, 4, 165)]
    [TestCase(14, 1, 100)]
    [TestCase(1, 8, 100)]
    [TestCase(0, 8, 100)]
    public void 소개_시간은_종목과_인원으로_정해진다(int gameModeId, int players, long expected)
    {
        Assert.AreEqual(expected, MatchOpening.IntroTicks(gameModeId, players));
        Assert.AreEqual(expected + 150, MatchOpening.LeadTicks(gameModeId, players));
    }

    [Test]
    public void 지금_고를_수_있는_종목은_모두_소개가_있다()
    {
        for (int id = 5; id <= 14; id++) Assert.IsTrue(MatchOpening.HasLineup(id), id.ToString());
        for (int id = 0; id <= 4; id++) Assert.IsFalse(MatchOpening.HasLineup(id), id.ToString());
        Assert.IsFalse(MatchOpening.HasLineup(15), "아직 없는 종목은 자리를 마련한 뒤에 켠다");
    }
}
