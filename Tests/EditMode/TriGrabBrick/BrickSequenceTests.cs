using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickSequenceTests
    {
        const int H = BrickConfig.Height;

        static bool Same(BrickCell a, BrickCell b) =>
            a.Big == b.Big && a.Level == b.Level && a.Ink == b.Ink && a.Word == b.Word && a.Answer == b.Answer
            && a.Options[0] == b.Options[0] && a.Options[1] == b.Options[1] && a.Paints[0] == b.Paints[0] && a.Paints[1] == b.Paints[1];

        [Test]
        public void SameSeed_SameProblems_RetriesToo()
        {
            var a = new BrickSequence(123, H);
            var b = new BrickSequence(123, H);
            // 물어보는 순서가 달라도 같아야 한다(서버와 내 화면은 서로 다른 때에 묻는다)
            for (int i = H - 1; i >= 0; i--) b.At(i, 2);
            for (int i = 0; i < H; i++)
                for (int miss = 0; miss < 4; miss++)
                    Assert.IsTrue(Same(a.At(i, miss), b.At(i, miss)), $"{i}층 {miss}번 틀림");
        }

        [Test]
        public void DifferentSeed_Differs()
        {
            var a = new BrickSequence(1, H);
            var b = new BrickSequence(2, H);
            int diff = 0;
            for (int i = 0; i < H; i++) if (!Same(a.At(i, 0), b.At(i, 0))) diff++;
            Assert.Greater(diff, 30);
        }

        [Test]
        public void ExactlyOneAnswer_Always()
        {
            for (uint seed = 1; seed <= 200; seed++)
            {
                var s = new BrickSequence(seed, H);
                for (int i = 0; i < H; i++)
                    for (int miss = 0; miss < 3; miss++)
                    {
                        var c = s.At(i, miss);
                        if (c.Big) continue;
                        Assert.AreEqual(c.Ink, c.Options[c.Answer]);
                        Assert.AreNotEqual(c.Ink, c.Options[1 - c.Answer]);
                        foreach (int v in new[] { c.Ink, c.Word, c.Options[0], c.Options[1], c.Paints[0], c.Paints[1] })
                            Assert.That(v, Is.InRange(0, BrickConfig.ColorCount + BrickConfig.RareColorCount - 1));
                    }
            }
        }

        [Test]
        public void BigJars_AtFixedFloors()
        {
            var s = new BrickSequence(5, H);
            for (int i = 0; i < H; i++) Assert.AreEqual(i == 20 || i == 43, s.At(i, 0).Big, $"{i}");
        }

        [Test]
        public void EasyFloors_ComeFirst()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                var s = new BrickSequence(seed, H);
                for (int i = 0; i < 2; i++) Assert.AreEqual(s.At(i, 0).Ink, s.At(i, 0).Word, "처음 두 층은 글자와 색이 같다");
                for (int i = 0; i < 5; i++)
                {
                    var c = s.At(i, 0);
                    Assert.AreEqual(c.Options[0], c.Paints[0], "다섯 층까지 보기는 자기 색");
                    Assert.AreEqual(c.Options[1], c.Paints[1]);
                }
                Assert.AreEqual(2, s.At(5, 0).Level);
            }
        }

        [Test]
        public void Retry_LooksDifferentFromTheOneJustMissed()
        {
            for (uint seed = 1; seed <= 100; seed++)
            {
                var s = new BrickSequence(seed, H);
                for (int i = 0; i < H; i++)
                    if (!s.At(i, 0).Big)
                        for (int miss = 1; miss < 5; miss++)
                            Assert.IsFalse(Same(s.At(i, miss - 1), s.At(i, miss)), $"씨앗 {seed} {i}층 {miss}");
            }
        }

        // 정해 둔 요령 하나로만 치면 어느 것이든 반반이어야 한다. 못 고르는 문제는 반만 맞힌 것으로 친다.
        [Test]
        public void EveryFixedTrick_IsACoinFlip()
        {
            var tricks = new (string name, System.Func<BrickCell, BrickCell, int, bool> pick)[]
            {
                ("왼쪽", (c, p, k) => k == 0),
                ("방금과 반대쪽", (c, p, k) => k != p.Answer),
                ("가운데와 같은 색 칠", (c, p, k) => c.Paints[k] == c.Ink),
                ("제 색으로 칠한 쪽", (c, p, k) => c.Paints[k] == c.Options[k]),
                ("가운데 글자와 같은 말", (c, p, k) => c.Options[k] == c.Word),
                ("방금 무시한 가운데 글자", (c, p, k) => p.Word != p.Ink && c.Options[k] == p.Word),
                ("방금 안 고른 말", (c, p, k) => c.Options[k] == p.Options[1 - p.Answer]),
                ("방금 정답이던 말", (c, p, k) => c.Options[k] == p.Ink),
            };
            var hits = new double[tricks.Length];
            int n = 0;
            for (uint seed = 1; seed <= 1000; seed++)
            {
                var s = new BrickSequence(seed, H);
                for (int i = 6; i < H; i++)
                {
                    BrickCell p = s.At(i - 1, 0), c = s.At(i, 0);
                    if (c.Big || p.Big) continue;
                    n++;
                    for (int t = 0; t < tricks.Length; t++)
                    {
                        bool a = tricks[t].pick(c, p, 0), b = tricks[t].pick(c, p, 1);
                        hits[t] += a == b ? 0.5 : (a ? 0 : 1) == c.Answer ? 1 : 0;
                    }
                }
            }
            for (int t = 0; t < tricks.Length; t++) TestContext.WriteLine($"{tricks[t].name} {hits[t] / n:P1}");
            for (int t = 0; t < tricks.Length; t++) Assert.That(hits[t] / n, Is.InRange(0.46, 0.54), tricks[t].name);
        }

        // 문제의 색을 안 보고 글자와 작은 장독의 칠만으로 가장 잘 찍어도(어떤 요령이든) 통하지 않는다.
        // "제 색으로 칠해진 장독이 늘 정답" 같은 틈을 하나하나 적는 대신, 보이는 모양마다 더 잦은 쪽을 골라 본다.
        [Test]
        public void EveryTrickWithoutTheQuestionColor_StaysNearAGuess()
        {
            var seen = new System.Collections.Generic.Dictionary<(int, int, int), int[]>();
            int n = 0;
            for (uint seed = 1; seed <= 400; seed++)
            {
                var s = new BrickSequence(seed, H);
                for (int i = 6; i < H; i++)
                {
                    var c = s.At(i, 0);
                    if (c.Big) continue;
                    n++;
                    int Look(int k) => c.Paints[k] == c.Options[k] ? 0 : c.Paints[k] == c.Options[1 - k] ? 1 : c.Paints[k] == c.Word ? 2 : 3;
                    int at = c.Options[0] == c.Word ? 0 : c.Options[1] == c.Word ? 1 : -1;
                    var key = (at, Look(0), Look(1));
                    if (!seen.TryGetValue(key, out var hits)) seen[key] = hits = new int[2];
                    hits[c.Answer]++;
                }
            }
            int best = 0;
            foreach (var hits in seen.Values) best += System.Math.Max(hits[0], hits[1]);
            TestContext.WriteLine($"{best / (double)n:P1}");
            Assert.Less(best / (double)n, 0.60);
        }

        // 네 층이 한꺼번에 깨지면 안 본 층이 생긴다 — 층 순서가 아니라 실제로 치면서 본 문제들로 잰다.
        static System.Collections.Generic.List<BrickCell> Play(uint seed, double wrong)
        {
            var m = new BrickMatch(seed);
            var p = m.AddPlayer("a");
            m.Start(0);
            var g = new BrickRng(seed * 977 + 5);
            var seen = new System.Collections.Generic.List<BrickCell>();
            long t = 0;
            while (!p.Done && t < 100000)
            {
                var c = m.Current(p);
                t = System.Math.Max(t, System.Math.Max(p.StunUntilTick, p.LockUntilTick)) + (c.Big ? 5 : 20);
                bool miss = !c.Big && g.NextDouble() < wrong;
                if (!c.Big) seen.Add(c);
                m.TryStrike("a", c.Big ? 0 : miss ? 1 - c.Answer : c.Answer, t, t);
            }
            Assert.IsTrue(p.Done, "준비: 끝까지 간다");
            return seen;
        }

        // 헷갈리는 것은 "방금 무시한 가운데 글자가 이번 정답"일 때다. 오답으로도 똑같이 자주 내야 외워서 고를 수 없다.
        [TestCase(0.0)]
        [TestCase(0.08)]
        [TestCase(0.25)]
        public void WordJustIgnored_ComesBackAsOftenRightAsWrong_InWhatThePlayerActuallySees(double wrong)
        {
            int n = 0, right = 0, asWrong = 0, all = 0, ownInk = 0, sameWord = 0;
            for (uint seed = 1; seed <= 400; seed++)
            {
                var seen = Play(seed, wrong);
                for (int i = 1; i < seen.Count; i++)
                {
                    BrickCell p = seen[i - 1], c = seen[i];
                    if (p.Level != 2 || c.Level != 2) continue;
                    all++;
                    if (c.Paints[c.Answer] == c.Ink) ownInk++;
                    if (c.Word == c.Ink) sameWord++;
                    if (p.Word == p.Ink) continue;
                    n++;
                    if (c.Ink == p.Word) right++;
                    if (c.Options[1 - c.Answer] == p.Word) asWrong++;
                }
            }
            TestContext.WriteLine($"정답 {right / (double)n:P1}, 오답 {asWrong / (double)n:P1}, 정답이 제 색 {ownInk / (double)all:P1}, 가운데 글자 = 색 {sameWord / (double)all:P1}");
            Assert.That(right / (double)n, Is.InRange(0.37, 0.43));
            Assert.That(asWrong / (double)n, Is.InRange(0.37, 0.43));
            Assert.Less(ownInk / (double)all, 0.12, "색만 맞춰 찾는 쉬운 문제는 드물다");
            Assert.That(sameWord / (double)all, Is.InRange(0.10, 0.20));
        }

        // 새 색은 가끔만 나오고, 보여도 그게 답인지는 알 수 없어야 한다.
        [Test]
        public void RareColors_ShowUpNowAndThen_AndGiveNothingAway()
        {
            int all = 0, shown = 0, option = 0, right = 0;
            var each = new int[BrickConfig.RareColorCount];
            for (uint seed = 1; seed <= 400; seed++)
                foreach (var c in Play(seed, 0.08))
                {
                    if (c.Level != 2) continue;
                    all++;
                    bool Rare(int v) => v >= BrickConfig.ColorCount;
                    if (Rare(c.Ink) || Rare(c.Word) || Rare(c.Options[1 - c.Answer]) || Rare(c.Paints[0]) || Rare(c.Paints[1])) shown++;
                    Assert.IsFalse(Rare(c.Options[0]) && Rare(c.Options[1]), "두 보기가 다 새 색이면 답이 새 색인 것이 뻔하다");
                    if (!Rare(c.Options[0]) && !Rare(c.Options[1])) continue;
                    option++;
                    if (Rare(c.Ink)) { right++; each[c.Ink - BrickConfig.ColorCount]++; }
                }
            TestContext.WriteLine($"어디든 {shown / (double)all:P1}, 보기 {option / (double)all:P1}, 그중 정답 {right / (double)option:P1}");
            Assert.That(shown / (double)all, Is.InRange(0.15, 0.40));
            Assert.That(right / (double)option, Is.InRange(0.46, 0.54));
            foreach (int n in each) Assert.That(n / (double)right, Is.InRange(0.27, 0.40), "세 색이 고루");
        }

        [Test]
        public void NextQuestion_AlwaysLooksDifferent()
        {
            for (uint seed = 1; seed <= 400; seed++)
            {
                var seen = Play(seed, 0.4);
                for (int i = 1; i < seen.Count; i++)
                {
                    BrickCell p = seen[i - 1], c = seen[i];
                    Assert.IsFalse(p.Ink == c.Ink && p.Options[0] == c.Options[0] && p.Options[1] == c.Options[1], $"씨앗 {seed} {i}번째");
                }
            }
        }
    }
}
