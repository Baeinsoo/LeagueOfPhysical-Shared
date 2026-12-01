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

        static Vector2 Rot(Vector2 v, double a)
        {
            double co = Math.Cos(a), si = Math.Sin(a);
            return new Vector2((float)(v.X * co - v.Y * si), (float)(v.X * si + v.Y * co));
        }

        [Test]
        public void Pos_IsRotationallySymmetric()
        {
            const int n = 4, k = 3;
            var cards = Lay(n, k, new Random(1), 0.3f, 100);
            for (long t = 100; t <= 600; t += 7)
                for (int i = 1; i < n; i++)
                    for (int j = 0; j < k; j++)
                    {
                        var a = TriGrabFormation.Pos(cards[i * k + j], n, 0.3f, 100, t);
                        var b = TriGrabFormation.Pos(cards[j], n, 0.3f, 100, t);
                        var back = Rot(a, -i * 2.0 * Math.PI / n);
                        Assert.AreEqual(b.X, back.X, 1e-4f);
                        Assert.AreEqual(b.Y, back.Y, 1e-4f);
                    }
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
        [TestCase(8, 2)]
        public void Template_NoOverlap_Over1000Ticks(int n, int k)
        {
            for (int seed = 0; seed < 5; seed++)
            {
                var cards = Lay(n, k, new Random(seed), 0.4f, 0);
                float min = float.MaxValue;
                for (long t = 0; t <= 1000; t += 5)
                {
                    var p = new List<Vector2>();
                    foreach (var c in cards) p.Add(TriGrabFormation.Pos(c, n, 0.4f, 0, t));
                    for (int a = 0; a < p.Count; a++)
                        for (int b = a + 1; b < p.Count; b++) min = Math.Min(min, Vector2.Distance(p[a], p[b]));
                }
                Assert.GreaterOrEqual(min, 2 * TriGrabConfig.CoinRadius, $"seed {seed}");
            }
        }

        [TestCase(4, 3)]
        [TestCase(8, 2)]
        public void Template_InsideWall(int n, int k)
        {
            var cards = Lay(n, k, new Random(2), -0.3f, 0);
            for (long t = 0; t <= 1000; t += 5)
                foreach (var c in cards)
                    Assert.LessOrEqual(TriGrabFormation.Pos(c, n, -0.3f, 0, t).Length(), TriGrabConfig.CardWallRadius);
        }

        [TestCase(4, 3)]
        [TestCase(8, 2)]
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
            for (int seed = 0; seed < 20; seed++)
            {
                var cards = Lay(n, 3, new Random(seed), 0.3f, 0);
                var seats = Seats(n);
                bool anyClear = false;
                foreach (var c in cards)
                {
                    bool all = true;
                    foreach (var s in seats) if (TriGrabFormation.FirstHit(cards, s, c.Pos) != c) all = false;
                    anyClear |= all;
                }
                if (!anyClear) continue;
                checkedSeeds++;
                var pick = cards[TriGrabFormation.PickFairSlot(cards, seats, new float[n], new Random(seed))];
                foreach (var s in seats) Assert.AreSame(pick, TriGrabFormation.FirstHit(cards, s, pick.Pos), $"seed {seed}");
            }
            Assert.Greater(checkedSeeds, 0, "가려지지 않는 칸이 있는 판이 하나는 있어야 시험이 의미가 있다");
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
            const int n = 4;
            var seats = Seats(n);
            var adv = new float[n];
            var rng = new Random(4);
            for (int r = 0; r < 25; r++)
            {
                var cards = Lay(n, 3, rng, 0.3f, 0);
                int idx = TriGrabFormation.PickFairSlot(cards, seats, adv, rng);
                Assert.GreaterOrEqual(idx, 0);
            }
            float worst = 0;
            foreach (var a in adv) worst = Math.Max(worst, Math.Abs(a));
            Assert.Less(worst, 1.0f);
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
