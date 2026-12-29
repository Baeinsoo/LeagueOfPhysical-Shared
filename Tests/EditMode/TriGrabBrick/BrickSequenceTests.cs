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
                            Assert.That(v, Is.InRange(0, BrickConfig.ColorCount - 1));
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

        // 색을 안 보는 꾀가 통하면 안 된다. 반반(0.5)보다 조금 나은 정도까지만 봐준다.
        [Test]
        public void NoShortcut_BeatsReadingTheColor()
        {
            int n = 0, word = 0, notWord = 0, swap = 0, stay = 0, left = 0, ignored = 0, plain = 0, both = 0;
            for (uint seed = 1; seed <= 400; seed++)
            {
                var s = new BrickSequence(seed, H);
                for (int i = 6; i < H; i++)
                {
                    var p = s.At(i - 1, 0);
                    var c = s.At(i, 0);
                    if (c.Big || p.Big) continue;
                    n += 2;
                    int w = c.Options[0] == c.Word ? 0 : c.Options[1] == c.Word ? 1 : -1;
                    word += w < 0 ? 1 : w == c.Answer ? 2 : 0;
                    notWord += w < 0 ? 1 : w != c.Answer ? 2 : 0;
                    swap += c.Answer != p.Answer ? 2 : 0;
                    stay += c.Answer == p.Answer ? 2 : 0;
                    left += c.Answer == 0 ? 2 : 0;
                    int old = p.Options[1 - p.Answer];
                    int g = c.Options[0] == old ? 0 : c.Options[1] == old ? 1 : -1;
                    ignored += g < 0 ? 1 : g == c.Answer ? 2 : 0;
                    int inked = c.Paints[0] == c.Ink ? 0 : c.Paints[1] == c.Ink ? 1 : -1;
                    plain += inked < 0 ? 1 : inked != c.Answer ? 2 : 0;
                    int skip = w >= 0 ? w : inked;
                    both += skip < 0 ? 1 : skip != c.Answer ? 2 : 0;
                }
            }
            double R(int hit) => hit / (double)n;
            TestContext.WriteLine($"글자 {R(word):0.00} 반대 {R(notWord):0.00} 바꾸기 {R(swap):0.00} 그대로 {R(stay):0.00} 왼쪽 {R(left):0.00} 무시한 말 {R(ignored):0.00} 같은 칠 피하기 {R(plain):0.00} 둘 다 피하기 {R(both):0.00}");
            foreach (int hit in new[] { word, notWord, plain, both }) Assert.Less(R(hit), 0.65);
            foreach (int hit in new[] { swap, stay, left }) Assert.That(R(hit), Is.InRange(0.46, 0.54));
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
            Assert.Less(best / (double)n, 0.65);
        }

        // 손이 달리기 시작할 때 한 번 걸리게: 쉬운 문제 2~4개 뒤에 센 함정 하나.
        // 네 층이 한꺼번에 깨지면 안 본 층이 생긴다 — 층 순서가 아니라 실제로 치면서 본 문제들로 잰다.
        struct Seen { public BrickCell Cell; public bool Fresh; }

        static System.Collections.Generic.List<Seen> Play(uint seed, double wrong)
        {
            var m = new BrickMatch(seed);
            var p = m.AddPlayer("a");
            m.Start(0);
            var g = new BrickRng(seed * 977 + 5);
            var seen = new System.Collections.Generic.List<Seen>();
            long t = 0;
            bool fresh = true;
            while (!p.Done && t < 100000)
            {
                var c = m.Current(p);
                t = System.Math.Max(t, System.Math.Max(p.StunUntilTick, p.LockUntilTick)) + (c.Big ? 5 : 20);
                bool miss = !c.Big && g.NextDouble() < wrong;
                if (!c.Big) seen.Add(new Seen { Cell = c, Fresh = fresh });
                m.TryStrike("a", c.Big ? 0 : miss ? 1 - c.Answer : c.Answer, t, t);
                fresh = c.Big || miss;
            }
            Assert.IsTrue(p.Done, "준비: 끝까지 간다");
            return seen;
        }

        [TestCase(0.0)]
        [TestCase(0.08)]
        [TestCase(0.25)]
        public void Traps_ComeAfterAFewCalmOnes_InWhatThePlayerActuallySees(double wrong)
        {
            int n = 0, traps = 0, first = 0;
            var runs = new int[5];
            var firstAt = new int[20];
            for (uint seed = 1; seed <= 400; seed++)
            {
                int calm = 0;
                bool counted = false, any = false;
                var seen = Play(seed, wrong);
                for (int i = 0; i < seen.Count; i++)
                {
                    var c = seen[i].Cell;
                    if (seen[i].Fresh) { counted = false; calm = 0; }
                    if (c.Level == 2) n++;
                    if (!c.Trap) { calm++; continue; }
                    Assert.IsFalse(seen[i].Fresh, "큰 장독이나 틀린 뒤 첫 문제는 쉬운 문제");
                    traps++;
                    if (counted) { Assert.That(calm, Is.InRange(2, 4), $"씨앗 {seed} {i}번째"); runs[calm]++; }
                    if (!any && i < firstAt.Length) { firstAt[i]++; first++; }
                    any = counted = true;
                    calm = 0;
                }
            }
            TestContext.WriteLine($"함정 {traps / (double)n:P1}, 사이 {string.Join("/", runs)}, 처음 {string.Join("/", firstAt)}");
            Assert.That(traps / (double)n, Is.InRange(0.15, 0.30));
            int all = runs[2] + runs[3] + runs[4];
            for (int k = 2; k <= 4; k++) Assert.Greater(runs[k], all / 6, $"쉬운 문제 {k}개 뒤에도 나온다");
            foreach (int at in firstAt) Assert.Less(at, first * 0.6, "첫 함정 자리를 외울 수 없다");
        }

        [TestCase(0.0)]
        [TestCase(0.08)]
        [TestCase(0.25)]
        public void Trap_IsTheWordJustIgnored_AndCalmOnesAreNot_InWhatThePlayerActuallySees(double wrong)
        {
            for (uint seed = 1; seed <= 400; seed++)
            {
                var seen = Play(seed, wrong);
                for (int i = 1; i < seen.Count; i++)
                {
                    BrickCell p = seen[i - 1].Cell, c = seen[i].Cell;
                    int bad = 1 - c.Answer, ignored = p.Options[1 - p.Answer];
                    string where = $"씨앗 {seed} {i}번째";
                    if (c.Trap)
                    {
                        Assert.AreEqual(ignored, c.Ink, where);
                        Assert.AreEqual((c.Word, c.Ink), (c.Options[bad], c.Paints[bad]), "오답이 가운데와 똑같이 생겼다");
                        Assert.AreEqual(p.Answer, bad, "방금 친 자리에 있다");
                    }
                    else if (c.Level == 2)
                    {
                        Assert.AreNotEqual(ignored, c.Ink, where);
                        Assert.IsFalse(c.Options[bad] == p.Ink && bad == p.Answer, "방금 정답이 같은 자리에 오답으로 남지 않는다");
                    }
                }
            }
        }

        [Test]
        public void AfterAMiss_TheQuestionLooksDifferent()
        {
            for (uint seed = 1; seed <= 400; seed++)
            {
                var seen = Play(seed, 0.4);
                for (int i = 1; i < seen.Count; i++)
                    if (seen[i].Fresh) Assert.IsFalse(Same(seen[i - 1].Cell, seen[i].Cell), $"씨앗 {seed} {i}번째");
            }
        }
    }
}
