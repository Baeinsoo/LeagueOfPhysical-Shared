using System.Linq;
using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickMatchTests
    {
        const long Start = 100;

        static BrickMatch NewMatch(int players = 1, uint seed = 7, int height = BrickConfig.Height)
        {
            var m = new BrickMatch(seed, height);
            for (int i = 0; i < players; i++) m.AddPlayer("p" + i);
            m.Start(Start);
            return m;
        }

        static int Right(BrickMatch m, BrickPlayer p) => m.Current(p).Answer;
        static BrickStrikeResult Hit(BrickMatch m, BrickPlayer p, long t) => m.TryStrike(p.EntityId, Right(m, p), t, t);
        static BrickStrikeResult Fail(BrickMatch m, BrickPlayer p, long t) => m.TryStrike(p.EntityId, 1 - Right(m, p), t, t);

        // 빠르게 n번 맞힌다. 마지막으로 친 틱을 돌려준다
        static long Combo(BrickMatch m, BrickPlayer p, int n, long t)
        {
            for (int i = 0; i < n; i++) { t += 10; Assert.AreEqual(BrickStrikeResult.Hit, Hit(m, p, t)); }
            return t;
        }

        [Test]
        public void Hit_BreaksOneFloor_AndCharges()
        {
            var m = NewMatch(); var p = m.Players[0];
            Assert.AreEqual(BrickStrikeResult.Hit, Hit(m, p, Start));
            Assert.AreEqual((1, 1, 1, 1), (p.Idx, p.Combo, p.Charge, p.Hits));
            Assert.AreEqual(BrickConfig.Height - 1, m.Remaining(p));
        }

        [Test]
        public void FourQuickHits_ThenOneBreaksFour()
        {
            var m = NewMatch(); var p = m.Players[0];
            long t = Combo(m, p, 4, Start);
            Assert.AreEqual((4, 4, 0), (p.Idx, p.Charge, p.Megas));
            Assert.AreEqual(BrickStrikeResult.Mega, Hit(m, p, t + 10));
            Assert.AreEqual((8, 0, 5, 1), (p.Idx, p.Charge, p.Combo, p.Megas));
            Assert.AreEqual(t + 10 + BrickConfig.MegaRestTicks + BrickConfig.FuseTicks(5) + BrickConfig.LevelUpTicks, p.FuseUntilTick, "깨지는 장면만큼 더 준다");
            Assert.AreEqual(BrickStrikeResult.Ignored, Fail(m, p, t + 10 + 29), "터지는 동안 친 것은 벌도 없다");
            Assert.AreEqual(BrickStrikeResult.Hit, Hit(m, p, t + 10 + 30));
        }

        [Test]
        public void Fuse_CoolsOneTickAfterTheEnd()
        {
            foreach (int late in new[] { 0, 1 })
            {
                var m = NewMatch(); var p = m.Players[0];
                Combo(m, p, 4, Start);
                long end = p.FuseUntilTick;
                Assert.IsFalse(BrickMatch.IsCooled(p, end));
                Assert.IsTrue(BrickMatch.IsCooled(p, end + 1));
                Assert.AreEqual(late == 0 ? BrickStrikeResult.Mega : BrickStrikeResult.Hit, Hit(m, p, end + late));
                Assert.AreEqual(late == 0 ? 5 : 1, p.Combo);
                Assert.AreEqual(late == 0 ? 5 : 4, p.BestCombo);
            }
        }

        [Test]
        public void FuseLength_GivesReadingTimeWhenItGetsHarder()
        {
            var m = NewMatch(); var p = m.Players[0];
            Hit(m, p, Start);
            Assert.AreEqual(Start + BrickConfig.FuseTicks(1), p.FuseUntilTick);
            Hit(m, p, Start + 10);
            Assert.AreEqual(Start + 10 + BrickConfig.FuseTicks(2) + BrickConfig.LevelUpTicks, p.FuseUntilTick);
        }

        [Test]
        public void FuseLength_StepsDownWithEveryMega_AndResetsWithTheCombo()
        {
            int[] steps = { 90, 62, 48, 40, 36, 32, 32 };
            for (int stage = 0; stage < steps.Length; stage++)
                for (int k = 0; k < BrickConfig.CombosPerMega; k++)
                    Assert.AreEqual(steps[stage], BrickConfig.FuseTicks(stage * BrickConfig.CombosPerMega + k), $"{stage}단계 {k}");

            foreach (bool miss in new[] { true, false })
            {
                var m = NewMatch(); var p = m.Players[0];
                long t = Start;
                for (int i = 0; i < 10; i++) Hit(m, p, t += 32);
                Assert.AreEqual(10, p.Combo);
                if (miss)
                {
                    Fail(m, p, t += 32);
                    t = p.StunUntilTick;
                }
                else t = p.FuseUntilTick + 1;
                while (m.Current(p).Big) Hit(m, p, t += 20);
                Hit(m, p, t += 200);
                Assert.AreEqual((1, t + 90), (p.Combo, p.FuseUntilTick), miss ? "틀린 뒤" : "식은 뒤");
            }
        }

        [Test]
        public void FuseStage_CountsMegasInThisCombo()
        {
            var m = NewMatch(); var p = m.Players[0];
            long t = Start;
            int megas = 0;
            for (int i = 0; i < 10; i++)
            {
                Assert.AreEqual(megas, BrickConfig.FuseStage(p.Combo), $"콤보 {p.Combo}");
                if (Hit(m, p, t) == BrickStrikeResult.Mega) megas++;
                t += 32;
            }
            Assert.AreEqual(2, megas);
            Assert.AreEqual(2, BrickConfig.FuseStage(p.Combo));
            Assert.AreEqual(0, BrickConfig.FuseStage(0));
        }

        [Test]
        public void Miss_StunsAndClears_AndGivesANewProblem()
        {
            var m = NewMatch(); var p = m.Players[0];
            long t = Combo(m, p, 3, Start) + 10;
            var before = m.Current(p);
            Assert.AreEqual(BrickStrikeResult.Miss, Fail(m, p, t));
            Assert.AreEqual((3, 0, 0, 1), (p.Idx, p.Combo, p.Charge, p.Miss));
            Assert.AreEqual(t + 45, p.StunUntilTick);
            Assert.AreNotSame(before, m.Current(p));
            Assert.AreEqual(BrickStrikeResult.Ignored, Hit(m, p, t + 44));
            Assert.AreEqual(BrickStrikeResult.Hit, Hit(m, p, t + 45));
        }

        [TestCase(0, 90)]
        [TestCase(2, 90)]
        [TestCase(3, 45)]
        public void MissAgainTooSoon_StunsTwiceAsLong(int hitsBetween, int expected)
        {
            var m = NewMatch(); var p = m.Players[0];
            Fail(m, p, Start);
            Assert.AreEqual(Start + 45, p.StunUntilTick, "첫 실수는 짧다");
            long t = Combo(m, p, hitsBetween, p.StunUntilTick) + 10;
            Fail(m, p, t);
            Assert.AreEqual(t + expected, p.StunUntilTick);
        }

        [Test]
        public void AfterHit_ShortLock()
        {
            var m = NewMatch(); var p = m.Players[0];
            Hit(m, p, Start);
            Assert.AreEqual(BrickStrikeResult.Ignored, Hit(m, p, Start + 5));
            Assert.AreEqual(BrickStrikeResult.Hit, Hit(m, p, Start + 6));
        }

        [Test]
        public void WrongDirectionCode_IsIgnored_NotAMiss()
        {
            var m = NewMatch(); var p = m.Players[0];
            Assert.AreEqual(BrickStrikeResult.Ignored, m.TryStrike("p0", 2, Start, Start));
            Assert.AreEqual(BrickStrikeResult.Ignored, m.TryStrike("p0", 3, Start, Start));
            Assert.AreEqual(0, p.Miss);
        }

        [Test]
        public void BigJar_AnyDirection_SixteenHits_ComboKept()
        {
            var m = NewMatch(); var p = m.Players[0];
            p.Idx = 20; p.Combo = 3; p.Charge = 3; p.FuseUntilTick = -1;
            long t = Start;
            for (int i = 0; i < 15; i++, t += 3)
                Assert.AreEqual(BrickStrikeResult.BigHit, m.TryStrike("p0", i % 4, t, t));
            Assert.AreEqual(BrickStrikeResult.Ignored, m.TryStrike("p0", 0, t - 1, t - 1), "너무 빠른 연타는 안 센다");
            Assert.AreEqual(BrickStrikeResult.BigBreak, m.TryStrike("p0", 1, t, t));
            Assert.AreEqual((21, 3, 3, BrickConfig.BigHits), (p.Idx, p.Combo, p.Charge, p.BigHp));
            Assert.AreEqual(0, p.Hits, "큰 장독은 정확도에 안 들어간다");
            Assert.AreEqual(t + 18 + BrickConfig.BigRestTicks + BrickConfig.FuseTicks(3), p.FuseUntilTick);
            Assert.AreEqual(BrickStrikeResult.Ignored, Hit(m, p, t + 17));
            Assert.AreEqual(BrickStrikeResult.Hit, Hit(m, p, t + 18));
        }

        [Test]
        public void Mega_StopsAtBigJar_AndDentsIt()
        {
            var m = NewMatch(); var p = m.Players[0];
            p.Idx = 18; p.Charge = BrickConfig.FullCharge; p.FuseUntilTick = Start + 50;
            Assert.AreEqual(BrickStrikeResult.Mega, Hit(m, p, Start));
            Assert.AreEqual((20, 16 - 4), (p.Idx, p.BigHp));
            Assert.AreEqual(-1, p.FuseUntilTick, "큰 장독 앞에서는 안 식는다");
        }

        [Test]
        public void Mega_NearTheTop_Finishes()
        {
            var m = NewMatch(); var p = m.Players[0];
            p.Idx = 58; p.Charge = BrickConfig.FullCharge; p.FuseUntilTick = Start + 50;
            Hit(m, p, Start);
            Assert.IsTrue(p.Done);
            Assert.AreEqual(0, m.Remaining(p));
            Assert.AreEqual(BrickStrikeResult.Ignored, m.TryStrike("p0", 0, Start + 20, Start + 20));
        }

        [Test]
        public void LateStrike_JudgedByPressedTick_FinishedByArrivedTick()
        {
            var m = NewMatch(); var p = m.Players[0];
            p.Idx = 58; p.Charge = BrickConfig.FullCharge; p.FuseUntilTick = Start + 50;
            Assert.AreEqual(BrickStrikeResult.Mega, m.TryStrike("p0", Right(m, p), Start + 50, Start + 58));
            Assert.AreEqual(Start + 58, p.DoneTick);
            Assert.AreEqual(Start + 58 + BrickConfig.EndAfterFirstFinishTicks, m.EndTick);
        }

        [Test]
        public void MatchEnds_WhenAllActiveDone_OrAfterFirstFinish_OrAtCap()
        {
            var m = NewMatch(2); m.Players[0].Idx = 59;
            Hit(m, m.Players[0], Start);
            m.Tick(m.EndTick - 1); Assert.AreEqual(BrickPhase.Live, m.Phase);
            m.Tick(m.EndTick); Assert.AreEqual(BrickPhase.Over, m.Phase);

            m = NewMatch(2); m.Players[0].Idx = 59; m.SetActive("p1", false);
            Hit(m, m.Players[0], Start); m.Tick(Start);
            Assert.AreEqual(BrickPhase.Over, m.Phase, "나간 사람은 기다리지 않는다");

            m = NewMatch(2);
            m.Tick(Start + BrickConfig.MatchCapTicks - 1); Assert.AreEqual(BrickPhase.Live, m.Phase);
            m.Tick(Start + BrickConfig.MatchCapTicks); Assert.AreEqual(BrickPhase.Over, m.Phase);
        }

        [Test]
        public void Placements_FinishOrder_ThenRemaining_TiesShare()
        {
            var m = NewMatch(5);
            m.Players[0].Idx = 10; m.Players[1].Idx = 60; m.Players[1].DoneTick = 500;
            m.Players[2].Idx = 30; m.Players[3].Idx = 60; m.Players[3].DoneTick = 400; m.Players[4].Idx = 30;
            var r = m.Placements().ToDictionary(x => x.entityId, x => x.place);
            Assert.AreEqual((5, 2, 3, 1, 3), (r["p0"], r["p1"], r["p2"], r["p3"], r["p4"]));
        }

        [Test]
        public void NotLive_Ignored()
        {
            var m = new BrickMatch(1); m.AddPlayer("a");
            Assert.AreEqual(BrickStrikeResult.Ignored, m.TryStrike("a", 0, 1, 1));
            Assert.AreEqual(BrickStrikeResult.Ignored, NewMatch().TryStrike("없는 사람", 0, Start, Start));
        }

        // 막 치기가 읽는 사람을 못 이긴다(설계 2절). 막 치기는 받아 주는 가장 빠른 속도로 친다.
        [Test]
        public void Mashing_LosesClearlyToReading()
        {
            double Average(System.Func<BrickRng, (int wait, double wrong)> who)
            {
                long sum = 0;
                const int runs = 200;
                for (uint r = 1; r <= runs; r++)
                {
                    var m = NewMatch(1, r); var p = m.Players[0];
                    var rng = new BrickRng(r * 977);
                    long t = Start;
                    while (!p.Done && t < Start + 100000)
                    {
                        var (wait, wrong) = who(rng);
                        rng.NextU();
                        bool big = m.Current(p).Big;
                        t = System.Math.Max(System.Math.Max(t, p.StunUntilTick), p.LockUntilTick) + (big ? 6 : wait);
                        bool miss = !big && rng.NextDouble() < wrong;
                        m.TryStrike("p0", big ? 0 : miss ? 1 - Right(m, p) : Right(m, p), t, t);
                    }
                    Assert.IsTrue(p.Done);
                    sum += p.DoneTick - Start;
                }
                return sum / (double)runs * BrickConfig.TickSeconds;
            }
            double mash = Average(_ => (1, 0.5));
            double read = Average(g => (40 + g.Next(20), 0.08));
            double slow = Average(g => (55 + g.Next(30), 0.10));
            TestContext.WriteLine($"막 치기 {mash:0.0}초, 보통 {read:0.0}초, 느리게 {slow:0.0}초");
            Assert.Greater(mash, read * 1.5);
            Assert.Greater(mash, slow * 1.1);
        }

        // 네 층 깨기는 가끔 나오는 한 방이어야 한다. 한 판에 많아야 일곱 번이고, 천천히 읽어도 서너 번은 본다. 어려운 것은 이어서 터뜨리기다.
        [TestCase(0.60, 0.03, 5.5, 7.0)]
        [TestCase(0.95, 0.08, 4.5, 6.3)]
        [TestCase(1.40, 0.10, 3.5, 5.5)]
        public void MegasPerRun_AreSpecialButReachable(double read, double wrong, double least, double most)
        {
            double sum = 0;
            const int runs = 300;
            for (uint r = 1; r <= runs; r++)
            {
                var m = NewMatch(1, r); var p = m.Players[0];
                var rng = new BrickRng(r * 977);
                long t = Start;
                bool mega = false;
                while (!p.Done)
                {
                    bool big = m.Current(p).Big;
                    double sec = big ? 0.13 : read * (0.7 + 0.6 * rng.NextDouble()) + (mega ? 0.35 : 0);
                    t = System.Math.Max(System.Math.Max(t, p.StunUntilTick), p.LockUntilTick) + (long)System.Math.Round(sec / BrickConfig.TickSeconds);
                    bool miss = !big && rng.NextDouble() < wrong;
                    mega = m.TryStrike("p0", big ? 0 : miss ? 1 - Right(m, p) : Right(m, p), t, t) == BrickStrikeResult.Mega;
                }
                sum += p.Megas;
            }
            TestContext.WriteLine($"읽기 {read}초, 틀림 {wrong:P0}: {sum / runs:0.0}번");
            Assert.That(sum / runs, Is.InRange(least, most));
        }
    }
}
