using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace LOP.TriGrab.Tests
{
    /// <summary>트랙 판에서 주문마다 깔리는 배치. 몸은 모두 자기 자리에 서 있다.</summary>
    public class TriGrabLayoutTests
    {
        // 판 하나를 끝까지 돌리며 주문마다 (정답 수, 정답이 모든 자리에서 첫 닿음인가, 모든 카드가 카드 벽 안인가)를 센다.
        static (int rounds, int bad, int fallbacks, int failures) Play(int n, int seed)
        {
            var m = new TriGrabMatch(seed);
            for (int i = 0; i < n; i++) m.AddPlayer("p" + i);
            Vector2 Body(string id) => TriGrabFormation.SeatPoint(m.State.PlayerOrder.IndexOf(id), n);
            long t = 0;
            int lastRound = -1, rounds = 0, bad = 0;
            m.Start(t, Body);
            while (m.State.Phase != TriGrabPhase.Over && t < 20000)
            {
                if (m.State.Phase == TriGrabPhase.Prep && m.State.Round != lastRound)
                {
                    lastRound = m.State.Round;
                    rounds++;
                    TriGrabCard ok = null;
                    int oks = 0;
                    foreach (var c in m.State.Cards)
                    {
                        if (c.Ok) { ok = c; oks++; }
                        Assert.Less(TriGrabTrack.SpineDistance(c.Pos), TriGrabConfig.CardWallRadius, $"n={n} seed={seed} 카드가 필드 밖");
                    }
                    bool clear = oks == 1;
                    for (int i = 0; i < n && clear; i++)
                        if (TriGrabFormation.FirstHit(m.State.Cards, TriGrabFormation.SeatPoint(i, n), ok.Pos) != ok) clear = false;
                    if (!clear) bad++;
                }
                t++;
                m.Tick(t, Body);
            }
            return (rounds, bad, m.SlotFallbacks, m.LayoutFailures);
        }

        [TestCase(4)]
        [TestCase(5)]
        public void 네다섯명은_200주문_내내_칸을_줄이지_않고_정답이_모든_자리에서_첫_닿음(int n)
        {
            int rounds = 0, bad = 0, fb = 0, fail = 0;
            for (int seed = 0; seed < 8; seed++)
            {
                var r = Play(n, seed);
                rounds += r.rounds; bad += r.bad; fb += r.fallbacks; fail += r.failures;
            }
            Assert.AreEqual(200, rounds);
            Assert.AreEqual(0, bad, "정답 없는/가려진 주문");
            Assert.AreEqual(0, fb, "칸 1로 줄임");
            Assert.AreEqual(0, fail, "배치 실패");
        }

        [TestCase(6)]
        [TestCase(8)]
        public void 여섯여덟명도_칸을_줄여서라도_정답_있는_주문만_낸다(int n)
        {
            int rounds = 0, bad = 0, fb = 0, fail = 0;
            for (int seed = 0; seed < 2; seed++)
            {
                var r = Play(n, seed);
                rounds += r.rounds; bad += r.bad; fb += r.fallbacks; fail += r.failures;
            }
            TestContext.Out.WriteLine($"[trigrab-layout] n={n} rounds={rounds} fallback={fb} failures={fail}");
            Assert.AreEqual(50, rounds);
            Assert.AreEqual(0, bad, "정답 없는/가려진 주문");
        }

        static float MaxAbsAdvAfterMatch(int n, int seed)
        {
            var m = new TriGrabMatch(seed);
            for (int i = 0; i < n; i++) m.AddPlayer("p" + i);
            Vector2 Body(string id) => TriGrabFormation.SeatPoint(m.State.PlayerOrder.IndexOf(id), n);
            long t = 0;
            m.Start(t, Body);
            while (m.State.Phase != TriGrabPhase.Over && t < 20000) m.Tick(++t, Body);
            Assert.AreEqual(TriGrabConfig.TotalRounds, m.State.Round);
            float worst = 0;
            foreach (var a in m.State.Adv) worst = Math.Max(worst, Math.Abs(a));
            return worst;
        }

        [Test]
        public void 네명은_25주문_뒤_자리별_유불리가_고르다()
        {
            foreach (int n in new[] { 4, 5 })
            {
                float sum = 0, worst = 0;
                for (int seed = 0; seed < 10; seed++)
                {
                    float w = MaxAbsAdvAfterMatch(n, seed);
                    sum += w;
                    worst = Math.Max(worst, w);
                }
                TestContext.Out.WriteLine($"[trigrab-adv] n={n} avg max|adv|={sum / 10:F2} worst={worst:F2}");
                if (n == 4) Assert.LessOrEqual(sum / 10, 2f, "4인 평균 max|adv|");
            }
        }

        [Test]
        public void 네명_배치는_잔디_가운데까지_고르게_퍼진다()
        {
            // 100주문의 카드 자리를 필드 넓이로 센다: 가로 4칸 중 가운데 두 칸, 가운데 선에서 카드 벽 절반 안의 띠.
            // 둘 다 넓이 몫의 0.7배 이상이어야 한다(12-03 사람 판: 잔디 한가운데가 비고 가장자리에 몰렸다).
            double h = TriGrabTrack.HalfLength, f = TriGrabTrack.Field, w = TriGrabTrack.CardWall;
            double fieldArea = 4 * h * f + Math.PI * f * f;
            double midHalf = (h + f) / 2;
            double midArea = 2 * midHalf * 2 * f;   // 가운데 두 칸은 곧은 쪽 안이라 직사각형
            double cardArea = 4 * h * w + Math.PI * w * w, inner = w / 2, innerArea = 4 * h * inner + Math.PI * inner * inner;
            int total = 0, mid = 0, band = 0;
            for (int seed = 0; seed < 4; seed++)
            {
                var m = new TriGrabMatch(seed);
                for (int i = 0; i < 4; i++) m.AddPlayer("p" + i);
                Vector2 Body(string id) => TriGrabFormation.SeatPoint(m.State.PlayerOrder.IndexOf(id), 4);
                long t = 0;
                int last = -1;
                m.Start(t, Body);
                while (m.State.Phase != TriGrabPhase.Over && t < 20000)
                {
                    if (m.State.Phase == TriGrabPhase.Prep && m.State.Round != last)
                    {
                        last = m.State.Round;
                        foreach (var c in m.State.Cards)
                        {
                            total++;
                            if (Math.Abs(c.Pos.X) < midHalf) mid++;
                            if (TriGrabTrack.SpineDistance(c.Pos) < inner) band++;
                        }
                    }
                    m.Tick(++t, Body);
                }
            }
            double midShare = (double)mid / total, bandShare = (double)band / total;
            TestContext.Out.WriteLine($"[trigrab-spread] cards={total} mid={midShare:F2}(넓이 {midArea / fieldArea:F2}) band={bandShare:F2}(넓이 {innerArea / cardArea:F2})");
            Assert.AreEqual(100 * 12, total, "100주문 × 12장");
            Assert.GreaterOrEqual(midShare, 0.7 * midArea / fieldArea, "곧은 쪽 가운데 두 칸");
            Assert.GreaterOrEqual(bandShare, 0.7 * innerArea / cardArea, "가운데 선 근처 띠");
        }

        static List<string> Order(int seed, int n)
        {
            var m = new TriGrabMatch(seed);
            for (int i = 0; i < n; i++) m.AddPlayer("p" + i);
            m.ShuffleSeats();
            return new List<string>(m.State.PlayerOrder);
        }

        [Test]
        public void 자리_섞기는_씨앗이_같으면_같고_다르면_달라진다()
        {
            CollectionAssert.AreEqual(Order(5, 6), Order(5, 6));
            var first = Order(0, 6);
            bool anyDiff = false;
            for (int seed = 1; seed < 10; seed++)
                if (!first.SequenceEqualTo(Order(seed, 6))) anyDiff = true;
            Assert.IsTrue(anyDiff, "씨앗이 다르면 다른 순서가 나온다");
            bool moved = false;
            for (int seed = 0; seed < 10; seed++)
            {
                var o = Order(seed, 6);
                for (int i = 0; i < 6; i++) if (o[i] != "p" + i) moved = true;
            }
            Assert.IsTrue(moved, "실제로 섞인다");
            CollectionAssert.AreEquivalent(new[] { "p0", "p1", "p2", "p3", "p4", "p5" }, Order(3, 6));
        }
    }

    static class ListCompare
    {
        public static bool SequenceEqualTo(this List<string> a, List<string> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
