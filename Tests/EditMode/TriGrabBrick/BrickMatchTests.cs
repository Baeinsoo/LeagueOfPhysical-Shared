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
        public void FourQuickHits_ThenOneBreaksTwo()
        {
            var m = NewMatch(); var p = m.Players[0];
            long t = Combo(m, p, 4, Start);
            Assert.AreEqual((4, 4, 0), (p.Idx, p.Charge, p.Megas));
            Assert.AreEqual(BrickStrikeResult.Mega, Hit(m, p, t + 10));
            Assert.AreEqual((6, 0, 5, 1), (p.Idx, p.Charge, p.Combo, p.Megas));
            Assert.AreEqual(t + 10 + BrickConfig.MegaRestTicks + BrickConfig.FuseTicks(5) + BrickConfig.LevelUpTicks, p.FuseUntilTick, "깨지는 장면만큼 더 준다");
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

        // 별이 찰수록 짧아지고, 터뜨리면 조금 풀리고, 다시 짧아진다. 이어서 터뜨릴 때마다 전체가 조금 짧다.
        static readonly int[][] FuseTable =
        {
            new[] { 80, 72, 64, 57 },
            new[] { 75, 68, 61, 55, 49 },
            new[] { 72, 66, 60, 55, 50, 45 },
            new[] { 69, 63, 57, 52, 47, 42 },
            new[] { 65, 59, 54, 49, 44, 39 },
            new[] { 65, 59, 54, 49, 44, 39 },
        };

        // 식기 직전마다 맞히며 끝까지 이어 간다. 층은 넉넉하게.
        [Test]
        public void KeepingTheCombo_FollowsTheTable_StarsAndFloorsGrow()
        {
            var m = NewMatch(height: 400); var p = m.Players[0];
            int[] floors = { 2, 4, 6, 6, 6, 6 };
            long t = Start;
            for (int stage = 0; stage < FuseTable.Length; stage++)
            {
                int stars = FuseTable[stage].Length;
                for (int k = 0; k <= stars; k++)
                {
                    while (m.Current(p).Big) m.TryStrike("p0", 0, t += 20, t);
                    Assert.AreEqual((stage, stars), (BrickConfig.FuseStage(p.Combo), BrickConfig.StarsAt(p.Combo)), $"콤보 {p.Combo}");
                    Assert.AreEqual(k, p.Charge);
                    Assert.AreEqual(FuseTable[stage][System.Math.Max(0, k - 1)], BrickConfig.FuseTicks(p.Combo), $"{stage}단계 별 {k}");
                    int from = p.Idx;
                    bool last = k == stars;
                    Assert.AreEqual(last ? BrickStrikeResult.Mega : BrickStrikeResult.Hit, Hit(m, p, t += 20));
                    if (from > 43) Assert.AreEqual(last ? floors[stage] : 1, p.Idx - from, $"{stage}단계 별 {k}");
                }
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void BreakingTheCombo_GoesBackToTheFirstRow(bool miss)
        {
            var m = NewMatch(); var p = m.Players[0];
            long t = Start;
            for (int i = 0; i < 11; i++) Hit(m, p, t += 30);
            Assert.AreEqual((11, 2), (p.Combo, p.Megas), "준비: 두 번 이어 터뜨렸다");
            if (miss)
            {
                Fail(m, p, t += 30);
                t = p.StunUntilTick;
            }
            else t = p.FuseUntilTick + 1;
            while (m.Current(p).Big) Hit(m, p, t += 20);
            Hit(m, p, t += 200);
            Assert.AreEqual((1, 1, t + 80), (p.Combo, p.Charge, p.FuseUntilTick));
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

        [TestCase(0, 110)]
        [TestCase(2, 110)]
        [TestCase(3, 45)]
        public void MissAgainTooSoon_StunsMuchLonger(int hitsBetween, int expected)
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
            Assert.AreEqual(t + 18 + 12 + BrickConfig.FuseTicks(3), p.FuseUntilTick, "깬 뒤 더 주는 시간은 0.24초. 길면 콤보가 공짜로 이어진다");
            Assert.AreEqual(BrickStrikeResult.Ignored, Hit(m, p, t + 17));
            Assert.AreEqual(BrickStrikeResult.Hit, Hit(m, p, t + 18));
        }

        [Test]
        public void Mega_StopsAtBigJar_AndDentsIt()
        {
            var m = NewMatch(); var p = m.Players[0];
            p.Idx = 19; p.Combo = p.Charge = BrickConfig.FullCharge; p.FuseUntilTick = Start + 50;
            Assert.AreEqual(BrickStrikeResult.Mega, Hit(m, p, Start));
            Assert.AreEqual((20, 16 - 4), (p.Idx, p.BigHp), "한 층 깨고 남은 한 층은 큰 장독 네 대");
            Assert.AreEqual(-1, p.FuseUntilTick, "큰 장독 앞에서는 안 식는다");
        }

        [Test]
        public void SixFloorMega_SpendsWhatIsLeftOnBigJar()
        {
            var m = NewMatch(); var p = m.Players[0];
            p.Idx = 19; p.Combo = 17; p.Charge = BrickConfig.StarsAt(17); p.FuseUntilTick = Start + 50;
            Assert.AreEqual(BrickStrikeResult.Mega, Hit(m, p, Start));
            Assert.AreEqual((20, 1), (p.Idx, p.BigHp), "한 층 깨고 남은 다섯 층이면 한 대만 남는다");
        }

        [Test]
        public void Mega_NearTheTop_Finishes()
        {
            var m = NewMatch(); var p = m.Players[0];
            p.Idx = 58; p.Combo = p.Charge = BrickConfig.FullCharge; p.FuseUntilTick = Start + 50;
            Hit(m, p, Start);
            Assert.IsTrue(p.Done);
            Assert.AreEqual(0, m.Remaining(p));
            Assert.AreEqual(BrickStrikeResult.Ignored, m.TryStrike("p0", 0, Start + 20, Start + 20));
        }

        [Test]
        public void LateStrike_JudgedByPressedTick_FinishedByArrivedTick()
        {
            var m = NewMatch(); var p = m.Players[0];
            p.Idx = 58; p.Combo = p.Charge = BrickConfig.FullCharge; p.FuseUntilTick = Start + 50;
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

        // 한 사람이 혼자 끝까지 하는 판.
        internal static (double seconds, int megas) Solo(uint seed, double read, double wrong)
        {
            var m = NewMatch(1, seed); var p = m.Players[0];
            var rng = new BrickRng(seed * 977);
            long t = Start;
            while (!p.Done)
            {
                bool big = m.Current(p).Big;
                double sec = big ? 0.13 : read * (0.7 + 0.6 * rng.NextDouble());
                t = System.Math.Max(System.Math.Max(t, p.StunUntilTick), p.LockUntilTick) + (long)System.Math.Round(sec / BrickConfig.TickSeconds);
                bool miss = !big && rng.NextDouble() < wrong;
                m.TryStrike("p0", big ? 0 : miss ? 1 - Right(m, p) : Right(m, p), t, t);
            }
            return ((p.DoneTick - Start) * BrickConfig.TickSeconds, p.Megas);
        }

        static (double seconds, double megas) Average(double read, double wrong)
        {
            const int runs = 1500;
            double seconds = 0, megas = 0;
            for (uint r = 1; r <= runs; r++)
            {
                var one = Solo(r, read, wrong);
                seconds += one.seconds;
                megas += one.megas;
            }
            return (seconds / runs, megas / runs);
        }

        // 빨리 읽을수록 더 자주 터뜨리고 더 먼저 끝낸다. 느린 사람도 두 판에 한 번은 터뜨려 본다.
        [Test]
        public void FasterReader_BurstsMore_AndFinishesSooner()
        {
            double[] reads = { 0.65, 0.85, 1.0, 1.15, 1.3 }, least = { 5.0, 4.4, 3.2, 1.7, 0.5 }, most = { 6.6, 5.9, 4.8, 3.2, 1.8 };
            double before = 0, more = 99;
            for (int i = 0; i < reads.Length; i++)
            {
                var (seconds, megas) = Average(reads[i], 0.04);
                TestContext.WriteLine($"읽기 {reads[i]}초: {seconds:0.0}초, {megas:0.0}번");
                Assert.Greater(seconds, before + 4);
                Assert.Less(megas, more);
                Assert.That(megas, Is.InRange(least[i], most[i]), $"읽기 {reads[i]}초");
                (before, more) = (seconds, megas);
            }
        }

        /// <summary>
        /// 남은 시간의 기댓값(틱). sly면 답을 떠올릴 때마다 "지금 칠까, 식을 때까지 기다려 첫 단계로 돌아갈까" 중 나은 쪽을 고른다 —
        /// 끊기로 얻을 수 있는 가장 큰 이득이다.
        /// </summary>
        sealed class Planner
        {
            const int Samples = 60;
            const double Wrong = 0.04;
            const double NoFuse = 1e9;
            readonly double[] _reads = new double[Samples];
            readonly double _read;
            readonly bool _sly;
            readonly System.Collections.Generic.Dictionary<(int, int, double), double> _seen = new System.Collections.Generic.Dictionary<(int, int, double), double>();

            public Planner(double readSeconds, bool sly)
            {
                _sly = sly;
                for (int i = 0; i < Samples; i++) _reads[i] = readSeconds / BrickConfig.TickSeconds * (0.7 + 0.6 * (i + 0.5) / Samples);
                _read = _reads.Average();
            }

            public double Run() => Ask(0, 0, NoFuse);

            double Ask(int idx, int combo, double fuse)
            {
                if (_seen.TryGetValue((idx, combo, fuse), out double known)) return known;
                double miss = BrickConfig.StunTicks + Fresh(idx), sum = 0;
                double keep = (1 - Wrong) * Hit(idx, combo) + Wrong * miss, reset = (1 - Wrong) * Hit(idx, 0) + Wrong * miss;
                foreach (double r in _reads)
                    sum += r > fuse ? r + reset : _sly ? System.Math.Min(r + keep, fuse + 1 + reset) : r + keep;
                return _seen[(idx, combo, fuse)] = sum / Samples;
            }

            // 콤보 없이 이 층을 풀기 시작했을 때. 틀리면 기절했다 같은 자리로 돌아온다.
            double Fresh(int idx) => (_read + (1 - Wrong) * Hit(idx, 0) + Wrong * BrickConfig.StunTicks) / (1 - Wrong);

            double Hit(int idx, int combo)
            {
                int level = BrickConfig.LevelAt(idx);
                bool mega = BrickConfig.FuseStage(combo + 1) > BrickConfig.FuseStage(combo);
                int power = mega ? BrickConfig.SmashFloorsAt(combo) : 1;
                while (power > 0 && idx < BrickConfig.Height && !BrickConfig.IsBigFloor(idx)) { idx++; power--; }
                double time = BrickConfig.HitLockTicks, left = BrickConfig.FuseTicks(combo + 1) + (mega ? BrickConfig.MegaRestTicks : 0) - BrickConfig.HitLockTicks;
                if (idx < BrickConfig.Height && BrickConfig.IsBigFloor(idx))
                {
                    time += (BrickConfig.BigHits - power * BrickConfig.BigHitsPerSpareFloor) * 6.5 + BrickConfig.BigBreakLockTicks;
                    left = BrickConfig.FuseTicks(combo + 1) + BrickConfig.BigRestTicks;
                    idx++;
                }
                if (idx >= BrickConfig.Height) return time;
                if (BrickConfig.LevelAt(idx) > level) left += BrickConfig.LevelUpTicks;
                return time + Ask(idx, combo + 1, left);
            }
        }

        // 콤보를 일부러 끊고 쉬운 첫 단계로 돌아가는 것이 이득이면 층과 시간의 짝이 잘못된 것이다.
        [Test]
        public void GivingUpTheComboOnPurpose_NeverPays()
        {
            for (double read = 0.55; read < 1.35; read += 0.05)
            {
                double gain = (new Planner(read, false).Run() - new Planner(read, true).Run()) * BrickConfig.TickSeconds;
                TestContext.WriteLine($"읽기 {read:0.00}초: 가장 영리하게 끊어도 {gain:0.00}초");
                Assert.Less(gain, 0.09, $"읽기 {read:0.00}초");
            }
        }
    }
}
