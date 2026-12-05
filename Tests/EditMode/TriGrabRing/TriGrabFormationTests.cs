using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace LOP.TriGrab.Tests
{
    public class TriGrabFormationTests
    {
        static List<TriGrabCard> Lay(int n, int k, Random rng, float omega, long start)
        {
            // n=4,k=3은 200번에 한 번쯤 못 찾는다(실제 판은 다시 시도한다).
            TriGrabFormation.Slot[] sl = null;
            for (int t = 0; t < 12 && sl == null; t++) sl = TriGrabFormation.Template(n, k, rng);
            Assert.IsNotNull(sl, "템플릿을 못 찾음");
            var list = new List<TriGrabCard>();
            for (int i = 0; i < n; i++)
                for (int j = 0; j < k; j++)
                {
                    var c = new TriGrabCard { Sector = i, Lf = sl[j].Lf, Ll = sl[j].Ll, Phase = sl[j].Phase };
                    c.Pos = TriGrabFormation.Pos(c, n, omega, start, start);
                    list.Add(c);
                }
            return list;
        }

        [Test]
        public void 모든_구역이_같은_모양이다()
        {
            const int n = 4, k = 3;
            var cards = Lay(n, k, new Random(1), 0.6f, 100);
            for (long t = 100; t <= 600; t += 7)
                for (int i = 1; i < n; i++)
                    for (int j = 0; j < k; j++)
                    {
                        var a = TriGrabFormation.Pos(cards[i * k + j], n, 0.6f, 100, t);
                        // 구역 i는 구역 0을 길 따라 i·둘레/n만큼 옮긴 자리다.
                        var c = cards[j];
                        var shifted = new TriGrabCard { Sector = 0, Lf = c.Lf, Ll = c.Ll + (float)(i * TriGrabTrack.Perimeter / n), Phase = c.Phase };
                        var want = TriGrabFormation.Pos(shifted, n, 0.6f, 100, t);
                        Assert.AreEqual(want.X, a.X, 1e-3f);
                        Assert.AreEqual(want.Y, a.Y, 1e-3f);
                    }
        }

        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(8)]
        public void 자리는_길을_n등분한다(int n)
        {
            double step = TriGrabTrack.Perimeter / n;
            for (int i = 0; i < n; i++)
            {
                var a = TriGrabFormation.SeatPoint(i, n);
                var b = TriGrabFormation.SeatPoint((i + 1) % n, n);
                Assert.AreEqual(TriGrabTrack.Seat, TriGrabTrack.SpineDistance(a), 1e-4f);
                double d = TriGrabTrack.PathS(b) - TriGrabTrack.PathS(a);
                d = ((d % TriGrabTrack.Perimeter) + TriGrabTrack.Perimeter) % TriGrabTrack.Perimeter;
                Assert.AreEqual(step, d, 1e-3, $"n={n} i={i}");
            }
        }

        [Test]
        public void 미끄러짐은_같은_입력에_같은_자리이고_한_바퀴를_넘어도_끊기지_않는다()
        {
            var c = new TriGrabCard { Sector = 1, Lf = 1.2f, Ll = 0.4f, Phase = 2.5f };
            const float slide = 0.9f;
            // 한 바퀴 = 둘레 / 빠르기 초.
            long lap = (long)Math.Ceiling(TriGrabTrack.Perimeter / slide / TriGrabConfig.TickSeconds);
            var prev = TriGrabFormation.Pos(c, 4, slide, 0, 0L);
            double travelled = 0;
            for (long t = 1; t <= lap + 200; t++)
            {
                var p = TriGrabFormation.Pos(c, 4, slide, 0, t);
                Assert.AreEqual(p, TriGrabFormation.Pos(c, 4, slide, 0, t), "결정론");
                float step = Vector2.Distance(prev, p);
                Assert.Less(step, 0.06f, $"t={t}");
                travelled += step;
                prev = p;
            }
            Assert.Greater(travelled, 0.5 * TriGrabTrack.Perimeter, "실제로 미끄러졌다");
        }

        [Test]
        public void Template_Deterministic()
        {
            var a = TriGrabFormation.Template(4, 3, new Random(9));
            var b = TriGrabFormation.Template(4, 3, new Random(9));
            Assert.AreEqual(a.Length, b.Length);
            for (int i = 0; i < a.Length; i++)
                Assert.AreEqual((a[i].Lf, a[i].Ll, a[i].Phase), (b[i].Lf, b[i].Ll, b[i].Phase));
        }

        [TestCase(4, 3)]
        [TestCase(5, 2)]
        [TestCase(6, 2)]
        [TestCase(8, 1)]
        public void 한_주문_동안_대형이_미끄러져도_동전이_안_겹친다(int n, int k)
        {
            // 둥근 끝에서는 안쪽 카드끼리 간격이 줄어든다 — 한 주문(주문·잡기·결과) 동안 어느 쪽으로 가장 빨리 미끄러져도
            // 겹치지 않는 배치만 받아야 한다.
            long round = TriGrabConfig.AskTicks + TriGrabConfig.LiveLimitTicks + TriGrabConfig.ResolvedTicks;
            foreach (float slide in new[] { TriGrabConfig.MaxSlideSpeed, -TriGrabConfig.MaxSlideSpeed })
                for (int seed = 0; seed < 5; seed++)
                {
                    var cards = Lay(n, k, new Random(seed), slide, 0);
                    float min = float.MaxValue;
                    for (long t = 0; t <= round; t += 2)
                    {
                        var p = new List<Vector2>();
                        foreach (var c in cards) p.Add(TriGrabFormation.Pos(c, n, slide, 0, t));
                        for (int a = 0; a < p.Count; a++)
                            for (int b = a + 1; b < p.Count; b++) min = Math.Min(min, Vector2.Distance(p[a], p[b]));
                    }
                    Assert.GreaterOrEqual(min, 2 * TriGrabConfig.CoinRadius, $"slide {slide} seed {seed}");
                }
        }

        [TestCase(4, 3)]
        [TestCase(5, 2)]
        [TestCase(8, 1)]
        public void Template_InsideWall(int n, int k)
        {
            var cards = Lay(n, k, new Random(2), -0.6f, 0);
            for (long t = 0; t <= 1000; t += 5)
                foreach (var c in cards)
                    Assert.LessOrEqual(TriGrabTrack.SpineDistance(TriGrabFormation.Pos(c, n, -0.6f, 0, t)), TriGrabConfig.CardWallRadius);
        }

        [TestCase(4, 3)]
        [TestCase(5, 2)]
        [TestCase(8, 1)]
        public void Template_OwnSeatNoOcclusion(int n, int k)
        {
            for (int seed = 0; seed < 5; seed++)
            {
                var cards = Lay(n, k, new Random(seed), 0f, 0);
                foreach (var c in cards)
                    Assert.AreSame(c, TriGrabFormation.FirstHit(cards, TriGrabFormation.SeatPoint(c.Sector, n), c.Pos), $"seed {seed}");
            }
        }

        static List<Vector2> Seats(int n)
        {
            var r = new List<Vector2>();
            for (int i = 0; i < n; i++) r.Add(TriGrabFormation.SeatPoint(i, n));
            return r;
        }

        [Test]
        public void PickFairSlot_PrefersUnblocked()
        {
            const int n = 4;
            int checkedSeeds = 0;
            for (int seed = 0; seed < 300 && checkedSeeds < 5; seed++)
            {
                var cards = Lay(n, 3, new Random(seed), 0.3f, 0);
                var seats = Seats(n);
                if (!AnyClear(cards, seats)) continue;
                checkedSeeds++;
                var pick = cards[TriGrabFormation.PickFairSlot(cards, seats, new float[n], new Random(seed))];
                foreach (var s in seats) Assert.AreSame(pick, TriGrabFormation.FirstHit(cards, s, pick.Pos), $"seed {seed}");
            }
            Assert.Greater(checkedSeeds, 0, "가려지지 않는 칸이 있는 판이 하나는 있어야 시험이 의미가 있다");
        }

        static bool AnyClear(List<TriGrabCard> cards, List<Vector2> seats)
        {
            foreach (var c in cards)
            {
                bool all = true;
                foreach (var s in seats) if (TriGrabFormation.FirstHit(cards, s, c.Pos) != c) all = false;
                if (all) return true;
            }
            return false;
        }

        [Test]
        public void PickFairSlot_AlwaysReturns()
        {
            // 한 줄로 늘어선 카드: 로봇에서 보면 앞 카드가 나머지를 모두 가린다.
            var cards = new List<TriGrabCard>();
            for (int i = 0; i < 4; i++) cards.Add(new TriGrabCard { Pos = new Vector2(i * 0.3f, 0) });
            var robots = new List<Vector2> { new Vector2(-5, 0), new Vector2(-6, 0) };
            for (int s = 0; s < 50; s++)
            {
                int idx = TriGrabFormation.PickFairSlot(cards, robots, new float[2], new Random(s));
                Assert.That(idx, Is.InRange(0, cards.Count - 1));
            }
        }

        [Test]
        public void PickFairSlot_BalancesAdv()
        {
            // 트랙은 곧은 쪽 자리가 둥근 끝 자리보다 필드에 가까워 유불리가 0으로 모이지 않는다.
            // 그래서 같은 배치 묶음에서, 쌓인 유불리를 보고 고를 때가 안 볼 때보다 덜 치우치는지만 본다.
            const int n = 4;
            var seats = Seats(n);
            var layouts = new List<List<TriGrabCard>>();
            var rng = new Random(4);
            for (int tries = 0; layouts.Count < 25 && tries < 3000; tries++)
            {
                var cards = Lay(n, 3, rng, 0.3f, 0);
                if (AnyClear(cards, seats)) layouts.Add(cards);
            }
            Assert.AreEqual(25, layouts.Count);

            float Worst(bool remember)
            {
                var adv = new float[n];
                var pickRng = new Random(5);
                foreach (var cards in layouts)
                {
                    var used = remember ? adv : new float[n];
                    var before = (float[])used.Clone();
                    int idx = TriGrabFormation.PickFairSlot(cards, seats, used, pickRng);
                    Assert.GreaterOrEqual(idx, 0);
                    if (!remember) for (int p = 0; p < n; p++) adv[p] += used[p] - before[p];
                }
                float w = 0;
                foreach (var a in adv) w = Math.Max(w, Math.Abs(a));
                return w;
            }

            float balanced = Worst(true), blind = Worst(false);
            TestContext.Out.WriteLine($"[trigrab-adv] balanced={balanced:F2} blind={blind:F2}");
            Assert.Less(balanced, blind);
        }

        [Test]
        public void PickFairSlot_UpdatesAdv()
        {
            var cards = new List<TriGrabCard> { new TriGrabCard { Pos = new Vector2(1, 0) } };
            var robots = new List<Vector2> { new Vector2(0, 0), new Vector2(5, 0) };
            var adv = new float[2];
            TriGrabFormation.PickFairSlot(cards, robots, adv, new Random(1));
            Assert.Greater(adv[0], 0f, "가까웠던 쪽이 +");
            Assert.Less(adv[1], 0f);
        }
    }
}
