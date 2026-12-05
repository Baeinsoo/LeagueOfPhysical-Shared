using System.Linq;
using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickMatchTests
    {
        static BrickMatch Make(int players, int height = 40)
        {
            var m = new BrickMatch(42, height);
            for (int i = 0; i < players; i++) m.AddPlayer("p" + i);
            return m;
        }

        static int Wrong(BrickPlayer p) => (p.Current.Answer + 1) % 4;

        static void Hit(BrickMatch m, string id, ref long tick)
        {
            var p = m.Get(id);
            Assert.AreEqual(BrickSwipeResult.Hit, m.TrySwipe(id, p.Current.Answer, tick));
            tick++;
        }

        [Test]
        public void Swipe_BeforeStart_Ignored()
        {
            var m = Make(2);
            int v = m.Version;
            Assert.AreEqual(BrickSwipeResult.Ignored, m.TrySwipe("p0", m.Get("p0").Current.Answer, 0));
            Assert.AreEqual(0, m.Get("p0").Idx);
            Assert.AreEqual(v, m.Version);
        }

        [Test]
        public void Swipe_Correct_AdvancesAndStreak()
        {
            var m = Make(2); m.Start(0);
            var p = m.Get("p0");
            m.TrySwipe("p0", p.Current.Answer, 1);
            Assert.AreEqual(1, p.Idx);
            Assert.AreEqual(1, p.Streak);
            Assert.AreEqual(1, p.Hits);
            Assert.IsTrue(p.LastOk);
            Assert.AreEqual(1, p.LastTick);
        }

        [Test]
        public void Swipe_Wrong_Stuns30Ticks_AndResetsStreak()
        {
            var m = Make(2); m.Start(0);
            var p = m.Get("p0");
            m.TrySwipe("p0", p.Current.Answer, 1);
            Assert.AreEqual(BrickSwipeResult.Miss, m.TrySwipe("p0", Wrong(p), 2));
            Assert.AreEqual(0, p.Streak);
            Assert.AreEqual(1, p.Idx);
            Assert.AreEqual(32, p.StunUntilTick);
            Assert.AreEqual(1, p.Miss);
            Assert.IsFalse(p.LastOk);
        }

        [Test]
        public void Swipe_WhileStunned_Ignored()
        {
            var m = Make(2); m.Start(0);
            var p = m.Get("p0");
            m.TrySwipe("p0", Wrong(p), 2);
            Assert.AreEqual(BrickSwipeResult.Ignored, m.TrySwipe("p0", p.Current.Answer, 31));
            Assert.AreEqual(0, p.Idx);
            Assert.AreEqual(BrickSwipeResult.Hit, m.TrySwipe("p0", p.Current.Answer, 32));
            Assert.AreEqual(1, p.Idx);
        }

        static void FiveStreak(BrickMatch m, string id, ref long t) { for (int i = 0; i < 5; i++) Hit(m, id, ref t); }

        [Test]
        public void FiveStreak_DoesNotSendJunk_WhenDisabled()
        {
            Assert.IsFalse(BrickConfig.JunkEnabled);
            var m = Make(3); m.Start(0);
            long t = 1;
            FiveStreak(m, "p0", ref t);
            m.Tick(t + BrickConfig.JunkFlightTicks + 5);
            Assert.AreEqual(0, m.Incoming.Count);
            Assert.AreEqual(0, m.Get("p0").Sent);
            Assert.AreEqual(0, m.Get("p1").Queue.Count(c => c.Junk));
        }

        [Test]
        public void Streak_StillCounts()
        {
            var m = Make(2); m.Start(0);
            long t = 1;
            for (int i = 0; i < 7; i++) Hit(m, "p0", ref t);
            Assert.AreEqual(7, m.Get("p0").Streak);
        }

        [Test]
        public void MatchStartTick_UnsetStart_StaysMaxValue_NoOverflow()
        {
            Assert.AreEqual(long.MaxValue, BrickConfig.MatchStartTick(long.MaxValue));
            Assert.AreEqual(long.MaxValue, BrickConfig.MatchStartTick(long.MaxValue - BrickConfig.IntroTicks));
            Assert.AreEqual(long.MaxValue - 1, BrickConfig.MatchStartTick(long.MaxValue - BrickConfig.IntroTicks - 1));
        }

        [Test]
        public void MatchStartTick_AddsIntroTicks()
        {
            Assert.AreEqual(130, BrickConfig.IntroTicks);
            Assert.AreEqual(1000 + BrickConfig.IntroTicks, BrickConfig.MatchStartTick(1000));
        }

        [Test]
        public void Junk_FiveStreak_SendsToLeader_NotSelf_NotDone()
        {
            var m = Make(3); m.Start(0);
            long t = 1;
            Hit(m, "p1", ref t); Hit(m, "p1", ref t); // p1이 앞선다
            FiveStreak(m, "p0", ref t);
            m.SendJunk(m.Get("p0"), t - 1);
            Assert.AreEqual(1, m.Incoming.Count);
            Assert.AreEqual("p1", m.Incoming[0].To);
            Assert.AreEqual("p0", m.Incoming[0].From);
            Assert.AreEqual(1, m.Get("p0").Sent);

            // 완주자는 받지 않는다: 두 사람 판에서 상대가 이미 완주
            var m2 = Make(2, 6); m2.Start(0);
            long t2 = 1;
            for (int i = 0; i < 6; i++) Hit(m2, "p1", ref t2);
            Assert.IsTrue(m2.Get("p1").Done);
            m2.Incoming.Clear(); // p1이 보낸 방해는 따로 치운다
            for (int i = 0; i < 5; i++) Hit(m2, "p0", ref t2);
            m2.SendJunk(m2.Get("p0"), t2 - 1);
            Assert.AreEqual(0, m2.Incoming.Count);
            Assert.AreEqual(0, m2.Get("p0").Sent);
        }

        [Test]
        public void Junk_Lands_AfterFlight_NextCell()
        {
            var m = Make(2); m.Start(0);
            long t = 1;
            FiveStreak(m, "p0", ref t);
            long sent = t - 1;
            m.SendJunk(m.Get("p0"), sent);
            var q = m.Get("p1");
            int idx = q.Idx, count = q.Queue.Count;
            m.Tick(sent + 39);
            Assert.AreEqual(1, m.Incoming.Count);
            m.Tick(sent + 40);
            Assert.AreEqual(0, m.Incoming.Count);
            Assert.AreEqual(count + 1, q.Queue.Count);
            Assert.IsTrue(q.Queue[idx + 1].Junk);
            Assert.AreEqual(2, q.Queue[idx + 1].Hp);
        }

        [Test]
        public void Junk_TwoHitsAnyDir_NoStun()
        {
            var m = Make(2); m.Start(0);
            var p = m.Get("p0");
            BrickMatch.InsertJunk(p, 1);
            p.Idx = 0; p.Queue.RemoveAt(0); // 지금 칸을 방해 벽돌로
            p.Queue.Insert(0, new BrickCell { Junk = true, Hp = 2 });
            Assert.AreEqual(BrickSwipeResult.JunkHit, m.TrySwipe("p0", 0, 5));
            Assert.AreEqual(0, p.Idx);
            Assert.AreEqual(BrickSwipeResult.JunkBroke, m.TrySwipe("p0", 3, 6));
            Assert.AreEqual(1, p.Idx);
            Assert.AreEqual(0, p.StunUntilTick);
            Assert.AreEqual(0, p.Miss);
        }

        [Test]
        public void Finish_SetsDoneTick_AndEndTick500()
        {
            var m = Make(2, 3); m.Start(0);
            long t = 10;
            for (int i = 0; i < 3; i++) Hit(m, "p0", ref t);
            var p = m.Get("p0");
            Assert.IsTrue(p.Done);
            Assert.AreEqual(12, p.DoneTick);
            Assert.AreEqual(512, m.EndTick);
        }

        [Test]
        public void AllDone_Over()
        {
            var m = Make(2, 2); m.Start(0);
            long t = 1;
            for (int i = 0; i < 2; i++) Hit(m, "p0", ref t);
            m.Tick(t);
            Assert.AreEqual(BrickPhase.Live, m.Phase);
            for (int i = 0; i < 2; i++) Hit(m, "p1", ref t);
            m.Tick(t);
            Assert.AreEqual(BrickPhase.Over, m.Phase);
        }

        [Test]
        public void FirstFinish_EndTick_Over()
        {
            var m = Make(2, 2); m.Start(0);
            long t = 1;
            for (int i = 0; i < 2; i++) Hit(m, "p0", ref t);
            m.Tick(m.EndTick - 1);
            Assert.AreEqual(BrickPhase.Live, m.Phase);
            m.Tick(m.EndTick);
            Assert.AreEqual(BrickPhase.Over, m.Phase);
        }

        [Test]
        public void Cap9000_Over()
        {
            var m = Make(2); m.Start(100);
            m.Tick(9099);
            Assert.AreEqual(BrickPhase.Live, m.Phase);
            m.Tick(9100);
            Assert.AreEqual(BrickPhase.Over, m.Phase);
        }

        [Test]
        public void Placements_DoneByTick_ThenRemaining_Ties()
        {
            var m = Make(4, 3); m.Start(0);
            long t = 1;
            for (int i = 0; i < 3; i++) Hit(m, "p2", ref t); // 먼저 완주
            for (int i = 0; i < 3; i++) Hit(m, "p0", ref t);
            Hit(m, "p1", ref t);                              // 남은 2
            // p3 남은 3
            var pl = m.Placements().ToDictionary(x => x.entityId, x => x.place);
            Assert.AreEqual(1, pl["p2"]);
            Assert.AreEqual(2, pl["p0"]);
            Assert.AreEqual(3, pl["p1"]);
            Assert.AreEqual(4, pl["p3"]);

            var m2 = Make(3, 3); m2.Start(0);
            long t2 = 1;
            Hit(m2, "p0", ref t2); Hit(m2, "p1", ref t2);
            var pl2 = m2.Placements().ToDictionary(x => x.entityId, x => x.place);
            Assert.AreEqual(1, pl2["p0"]);
            Assert.AreEqual(1, pl2["p1"]);
            Assert.AreEqual(3, pl2["p2"]);
        }

        [Test]
        public void Version_ChangesOnEveryStateChange()
        {
            var m = new BrickMatch(1);
            int v = m.Version;
            m.AddPlayer("a"); m.AddPlayer("b");
            Assert.Greater(m.Version, v); v = m.Version;
            m.ShuffleSeats();
            Assert.Greater(m.Version, v); v = m.Version;
            m.Start(0);
            Assert.Greater(m.Version, v); v = m.Version;
            var p = m.Get("a");
            m.TrySwipe("a", p.Current.Answer, 1);
            Assert.Greater(m.Version, v); v = m.Version;
            m.TrySwipe("a", (p.Current.Answer + 1) % 4, 2);
            Assert.Greater(m.Version, v); v = m.Version;
            m.TrySwipe("a", 0, 3); // 기절 중 — 무시
            Assert.AreEqual(v, m.Version);
            m.Tick(m.StartTick + 9000);
            Assert.Greater(m.Version, v);
        }

        [Test]
        public void ApplySwipe_MatchesTrySwipe_ForSinglePlayer()
        {
            var m = Make(1); m.Start(0);
            var solo = new BrickPlayer();
            solo.CopyFrom(m.Get("p0"));
            var rng = new BrickRng(77);
            for (long t = 1; t < 120; t++)
            {
                int dir = rng.Next(4);
                var r1 = m.TrySwipe("p0", dir, t);
                var r2 = BrickMatch.ApplySwipe(solo, dir, t);
                Assert.AreEqual(r1, r2);
                var p = m.Get("p0");
                Assert.AreEqual(p.Idx, solo.Idx);
                Assert.AreEqual(p.Streak, solo.Streak);
                Assert.AreEqual(p.StunUntilTick, solo.StunUntilTick);
                Assert.AreEqual(p.Miss, solo.Miss);
                Assert.AreEqual(p.DoneTick, solo.DoneTick);
                Assert.AreEqual(p.LastDir, solo.LastDir);
            }
        }

        [Test]
        public void ShuffleSeats_Deterministic()
        {
            var a = Make(4); var b = Make(4);
            a.ShuffleSeats(); b.ShuffleSeats();
            CollectionAssert.AreEqual(a.Players.Select(p => p.EntityId).ToArray(), b.Players.Select(p => p.EntityId).ToArray());
            for (int i = 0; i < 4; i++) Assert.AreEqual(i, a.Players[i].Seat);
            CollectionAssert.AreEquivalent(new[] { "p0", "p1", "p2", "p3" }, a.Players.Select(p => p.EntityId).ToArray());
        }

        [Test]
        public void Rng_MatchesMulberry32Reference()
        {
            // 시안 JS mulberry(1)의 첫 값들과 같은지(독립 계산)
            var r = new BrickRng(1);
            uint a = 1;
            for (int i = 0; i < 5; i++)
            {
                unchecked
                {
                    a += 0x6D2B79F5u;
                    uint t = (a ^ (a >> 15)) * (1u | a);
                    t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                    Assert.AreEqual(t ^ (t >> 14), r.NextU());
                }
            }
        }

        [Test]
        public void Swipe_AtOrAfterEndTick_Ignored()
        {
            var m = Make(2);
            m.Start(0);
            m.Restore(BrickPhase.Live, 0, 100, m.Version);
            int idx = m.Get("p1").Idx;
            Assert.AreEqual(BrickSwipeResult.Ignored, m.TrySwipe("p1", m.Get("p1").Current.Answer, 100));
            Assert.AreEqual(idx, m.Get("p1").Idx);
            Assert.AreNotEqual(BrickSwipeResult.Ignored, m.TrySwipe("p1", m.Get("p1").Current.Answer, 99));
        }

        [Test]
        public void Junk_SkipsInactiveLeader_GoesToNextBest()
        {
            var m = Make(3); m.Start(0);
            // p1이 1등(남은 수 가장 적음)이지만 나갔다
            var p1 = m.Get("p1");
            for (int i = 0; i < 6; i++) p1.Idx++;
            m.SetActive("p1", false);
            long t = 1;
            for (int i = 0; i < BrickConfig.JunkEvery; i++) Hit(m, "p0", ref t);
            m.SendJunk(m.Get("p0"), t - 1);
            Assert.AreEqual(1, m.Incoming.Count);
            Assert.AreEqual("p2", m.Incoming[0].To, "나간 1등 대신 다음 사람에게");
        }

        [Test]
        public void Junk_ActiveLeader_StillTargeted_PositiveControl()
        {
            var m = Make(3); m.Start(0);
            for (int i = 0; i < 6; i++) m.Get("p1").Idx++;
            long t = 1;
            for (int i = 0; i < BrickConfig.JunkEvery; i++) Hit(m, "p0", ref t);
            m.SendJunk(m.Get("p0"), t - 1);
            Assert.AreEqual("p1", m.Incoming[0].To);
        }

        [Test]
        public void Over_WhenEveryActivePlayerDone_EvenIfAbsentOneIsNot()
        {
            var m = Make(3, 2); m.Start(0);
            m.SetActive("p2", false);
            long t = 1;
            foreach (var id in new[] { "p0", "p1" })
                while (!m.Get(id).Done) Hit(m, id, ref t);
            m.Tick(t);
            Assert.AreEqual(BrickPhase.Over, m.Phase);
        }

        [Test]
        public void NotOver_WhenActivePlayerStillPlaying()
        {
            var m = Make(3, 2); m.Start(0);
            m.SetActive("p2", false);
            long t = 1;
            while (!m.Get("p0").Done) Hit(m, "p0", ref t);
            m.Tick(t);
            Assert.AreEqual(BrickPhase.Live, m.Phase);
        }
    }
}
