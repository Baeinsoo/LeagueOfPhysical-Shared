using LOP;
using NUnit.Framework;

/// <summary>전원이 준비된 뒤 출발까지의 시간 — 서버(출발 틱)와 클라(소개 시작)가 같은 값을 쓴다.</summary>
public class MatchOpeningTests
{
    [TestCase(11, 8, 375)]
    [TestCase(12, 8, 375)]
    [TestCase(11, 3, 150)]
    [TestCase(11, 2, 105)]
    [TestCase(11, 1, 100)]
    [TestCase(11, 0, 100)]
    [TestCase(13, 8, 100)]
    [TestCase(0, 8, 100)]
    public void 소개_시간은_종목과_인원으로_정해진다(int gameModeId, int players, long expected)
    {
        Assert.AreEqual(expected, MatchOpening.IntroTicks(gameModeId, players));
        Assert.AreEqual(expected + 150, MatchOpening.LeadTicks(gameModeId, players));
    }

    [Test]
    public void 소개가_있는_종목은_넉백_둘뿐()
    {
        Assert.IsTrue(MatchOpening.HasLineup(11));
        Assert.IsTrue(MatchOpening.HasLineup(12));
        Assert.IsFalse(MatchOpening.HasLineup(6));
    }
}
