using System.Collections.Generic;
using LOP.TriGrab;
using LOP.TriGrab.Brick;
using LOP.TriGrab.Palm;
using NUnit.Framework;

namespace LOP.Tests.TriGrabPalm
{
    public class PalmTests
    {
        static int Wrong(PalmQuestion q) => (q.Answer + 1) % 3;

        static PalmQuestion Now(PalmMatch m, PalmPlayer p) => m.Current(p).Value;

        // ---- 문제 ----

        [Test]
        public void Questions_HaveExactlyOneRightAnswer_AndNoHonestPaint()
        {
            for (uint seed = 1; seed <= 60; seed++)
            {
                var s = new PalmSequence(seed, PalmConfig.Height);
                for (int i = 0; i < s.Count; i++)
                    for (int t = 0; t < 3; t++)
                    {
                        var q = s.Question(i, t);
                        int expected = q.LeftWord == q.Ink ? PalmDir.Left : q.RightWord == q.Ink ? PalmDir.Right : PalmDir.Up;
                        Assert.AreEqual(expected, q.Answer, $"seed {seed} idx {i} tries {t}");
                        Assert.AreNotEqual(q.LeftWord, q.RightWord, "두 보기는 서로 다르다");
                        if (q.LeftWord != q.Ink) Assert.AreNotEqual(q.LeftWord, q.LeftInk, "오답 보기를 자기 색으로 칠하지 않는다");
                        if (q.RightWord != q.Ink) Assert.AreNotEqual(q.RightWord, q.RightInk, "오답 보기를 자기 색으로 칠하지 않는다");
                    }
            }
        }

        //  0.7처럼 뽑는 값보다 결과가 조금 높다 — 안 뽑혀도 다른 까닭으로 같은 모양이 나올 수 있어서다. 그래서 뽑는 값 이상만 본다.
        [TestCase(0, 10, 0.50, 0.60, 0.20, 0.40)]
        [TestCase(10, 25, 0.70, 0.75, 0.28, 0.60)]
        [TestCase(25, 40, 0.85, 0.90, 0.33, 0.75)]
        public void Questions_GetHarderTowardTheEnd(int from, int to, double conflictWant, double decoyWant, double noneWant, double paintWant)
        {
            int n = 0, none = 0, conflict = 0, decoy = 0, painted = 0;
            for (uint seed = 1; seed <= 300; seed++)
            {
                var s = new PalmSequence(seed, PalmConfig.Height);
                for (int i = from; i < to; i++)
                    for (int t = 0; t < 2; t++)
                    {
                        var q = s.Question(i, t);
                        n++;
                        if (q.Answer == PalmDir.Up) none++;
                        if (q.LeftWord != q.Ink && q.LeftInk == q.Ink || q.RightWord != q.Ink && q.RightInk == q.Ink) painted++;
                        if (!q.Conflict) continue;
                        conflict++;
                        if (q.LeftWord == q.Word || q.RightWord == q.Word) decoy++;
                    }
            }
            Assert.AreEqual(conflictWant, conflict / (double)n, 0.025);
            Assert.AreEqual(noneWant, none / (double)n, 0.025);
            Assert.That(decoy / (double)conflict, Is.InRange(decoyWant - 0.02, decoyWant + 0.12));
            Assert.That(painted / (double)n, Is.InRange(paintWant - 0.02, paintWant + 0.14));
        }

        [Test]
        public void Questions_SameSeedSameQuestion_RetryLooksDifferent()
        {
            var a = new PalmSequence(7, PalmConfig.Height);
            var b = new PalmSequence(7, PalmConfig.Height);
            for (int i = 0; i < a.Count; i++)
                for (int t = 0; t < 4; t++)
                {
                    Assert.IsTrue(a.Question(i, t).Equals(b.Question(i, t)));
                    if (t > 0) Assert.IsFalse(a.Question(i, t).Equals(a.Question(i, t - 1)), "틀리면 문제가 눈에 보이게 바뀐다");
                }
            Assert.IsFalse(a.Question(0, 0).Equals(new PalmSequence(8, 40).Question(0, 0))
                && a.Question(1, 0).Equals(new PalmSequence(8, 40).Question(1, 0)), "씨앗이 다르면 다른 판");
        }

        [Test]
        public void FirstQuestions_SameDirectionAtMostFourInARow()
        {
            int longest = 0;
            for (uint seed = 1; seed <= 200; seed++)
            {
                var s = new PalmSequence(seed, PalmConfig.Height);
                int run = 0, last = -1;
                for (int i = 0; i < s.Count; i++)
                {
                    int d = s.Question(i, 0).Answer;
                    run = d == last ? run + 1 : 1;
                    last = d;
                    longest = System.Math.Max(longest, run);
                }
            }
            Assert.AreEqual(PalmConfig.MaxSameDir, longest);
        }

        // ---- 판정 ----

        static PalmMatch Live(uint seed, params string[] ids)
        {
            var m = new PalmMatch(seed);
            foreach (var id in ids) m.AddPlayer(id);
            m.Start(0);
            return m;
        }

        [Test]
        public void Hit_AdvancesAtOnce_NoWait()
        {
            var m = Live(3, "a");
            var p = m.Get("a");
            Assert.AreEqual(PalmSwipeResult.Hit, m.TrySwipe("a", Now(m, p).Answer, 10));
            Assert.AreEqual(PalmSwipeResult.Hit, m.TrySwipe("a", Now(m, p).Answer, 11));
            Assert.AreEqual(2, p.Idx);
            Assert.AreEqual(2, p.Streak);
        }

        [Test]
        public void Miss_StunsShort_ThenLongWhenNear_AndSwapsQuestion()
        {
            var m = Live(3, "a");
            var p = m.Get("a");
            var before = Now(m, p);
            Assert.AreEqual(PalmSwipeResult.Miss, m.TrySwipe("a", Wrong(before), 10));
            Assert.AreEqual(10 + PalmConfig.StunTicks, p.StunUntilTick);
            Assert.IsFalse(p.LongStun);
            Assert.AreEqual(0, p.Idx, "같은 제자가 그대로 서 있다");
            Assert.IsFalse(before.Equals(Now(m, p)));
            Assert.AreEqual(PalmSwipeResult.Ignored, m.TrySwipe("a", Now(m, p).Answer, 10 + PalmConfig.StunTicks - 1));

            long t = p.StunUntilTick;
            for (int i = 0; i < PalmConfig.LongStunNear; i++) m.TrySwipe("a", Now(m, p).Answer, t++);
            m.TrySwipe("a", Wrong(Now(m, p)), t);
            Assert.IsTrue(p.LongStun, "5명 안에 또 틀림");
            Assert.AreEqual(t + PalmConfig.LongStunTicks, p.StunUntilTick);

            t = p.StunUntilTick;
            for (int i = 0; i <= PalmConfig.LongStunNear; i++) m.TrySwipe("a", Now(m, p).Answer, t++);
            m.TrySwipe("a", Wrong(Now(m, p)), t);
            Assert.IsFalse(p.LongStun, "6명을 지나면 다시 짧은 멈춤");
        }

        [Test]
        public void DownSwipe_IsIgnored_NotAMiss()
        {
            var m = Live(3, "a");
            Assert.AreEqual(PalmSwipeResult.Ignored, m.TrySwipe("a", 3, 10));
            Assert.AreEqual(0, m.Get("a").Miss);
        }

        [Test]
        public void Finish_EndsTenSecondsLater_PlacesByFinishThenProgress()
        {
            var m = Live(5, "a", "b", "c", "d");
            var a = m.Get("a");
            m.TrySwipe("b", Now(m, m.Get("b")).Answer, 1);
            long t = 10;
            while (!a.Done) m.TrySwipe("a", Now(m, a).Answer, t++);
            Assert.IsNull(m.Current(a));
            Assert.AreEqual(PalmSwipeResult.Ignored, m.TrySwipe("a", 0, t));
            Assert.AreEqual(a.DoneTick + PalmConfig.EndAfterFirstFinishTicks, m.EndTick);
            m.Tick(m.EndTick - 1);
            Assert.AreEqual(PalmPhase.Live, m.Phase);
            Assert.AreEqual(PalmSwipeResult.Ignored, m.TrySwipe("b", Now(m, m.Get("b")).Answer, m.EndTick));
            m.Tick(m.EndTick);
            Assert.AreEqual(PalmPhase.Over, m.Phase);
            var places = m.Placements();
            Assert.AreEqual(("a", 1), places[0]);
            Assert.AreEqual(("b", 2), places[1]);
            Assert.AreEqual(3, places[2].place);
            Assert.AreEqual(3, places[3].place, "똑같이 지나갔으면 공동 등수");
        }

        [Test]
        public void AbsentPlayers_DoNotHoldTheMatch()
        {
            var m = Live(5, "a", "b");
            m.Get("b").Active = false;
            var a = m.Get("a");
            long t = 1;
            while (!a.Done) m.TrySwipe("a", Now(m, a).Answer, t++);
            m.Tick(t);
            Assert.AreEqual(PalmPhase.Over, m.Phase);
        }

        // ---- 예측 · 와이어 ----

        //  서버는 늦게 닿은 쓸기를 도착한 틱으로 처리한다 — 멈춤이 내 예측보다 늦게 풀린다.
        [Test]
        public void Prediction_LateMiss_ServerStillStunned_ClientFallsBackToServer()
        {
            var m = Live(11, "me");
            var server = m.Get("me");
            var mine = new PalmPlayer();
            mine.CopyFrom(server);
            var local = new List<(long tick, int dir)>();
            int wrong = Wrong(m.Sequence.Question(0, 0));
            PalmMatch.ApplySwipe(m.Sequence, mine, wrong, 10);
            Assert.AreEqual(PalmSwipeResult.Miss, m.TrySwipe("me", wrong, 18));

            long free = mine.StunUntilTick;
            int right = m.Sequence.Question(0, 1).Answer;
            Assert.AreNotEqual(PalmSwipeResult.Ignored, PalmMatch.ApplySwipe(m.Sequence, mine, right, free));
            local.Add((free, right));
            Assert.AreEqual(PalmSwipeResult.Ignored, m.TrySwipe("me", right, free));
            Assert.AreEqual(1, mine.Idx, "예측은 앞서 갔다");

            server.InputTick = free;
            PalmPrediction.Reconcile(m.Sequence, mine, server, free, local);
            Assert.AreEqual(0, mine.Idx);
            Assert.AreEqual(server.StunUntilTick, mine.StunUntilTick);
            Assert.IsEmpty(local);
        }

        [Test]
        public void Prediction_ReplayEqualsServer_WithMissesAndSwaps()
        {
            var rng = new BrickRng(99);
            var m = Live(11, "me");
            var server = m.Get("me");
            var mine = new PalmPlayer();
            mine.CopyFrom(server);
            var local = new List<(long tick, int dir)>();
            var pending = new Queue<(long tick, int dir)>();
            int misses = 0;
            for (long t = 1; t < 4000 && !mine.Done; t++)
            {
                if (rng.NextDouble() < 0.2 && t >= mine.StunUntilTick)
                {
                    var q = m.Sequence.Question(mine.Idx, mine.Tries);
                    int dir = rng.NextDouble() < 0.3 ? Wrong(q) : q.Answer;
                    if (PalmMatch.ApplySwipe(m.Sequence, mine, dir, t) != PalmSwipeResult.Ignored)
                    {
                        local.Add((t, dir));
                        pending.Enqueue((t, dir));
                    }
                }
                //  서버는 12틱 늦게 같은 틱 번호로 처리한다.
                while (pending.Count > 0 && pending.Peek().tick <= t - 12)
                {
                    var s = pending.Dequeue();
                    if (m.TrySwipe("me", s.dir, s.tick) == PalmSwipeResult.Miss) misses++;
                }
                server.InputTick = t - 12;
                var check = new PalmPlayer();
                PalmPrediction.Reconcile(m.Sequence, check, server, t - 12, local);
                Assert.AreEqual(mine.Idx, check.Idx, $"tick {t}");
                Assert.AreEqual(mine.Tries, check.Tries);
                Assert.AreEqual(mine.StunUntilTick, check.StunUntilTick);
                Assert.AreEqual(mine.LongStun, check.LongStun);
                Assert.AreEqual(mine.Streak, check.Streak);
            }
            Assert.IsTrue(mine.Done);
            Assert.Greater(misses, 3, "틀림이 섞인 순서여야 시험이 뜻이 있다");
        }

        [Test]
        public void Prediction_DropsSwipesServerRefused_AndAfterEnd()
        {
            var m = Live(11, "me");
            var server = m.Get("me");
            var mine = new PalmPlayer();
            mine.CopyFrom(server);
            int dir = Now(m, server).Answer;
            PalmMatch.ApplySwipe(m.Sequence, mine, dir, 5);
            var local = new List<(long, int)> { (5, dir) };
            server.InputTick = 6;
            PalmPrediction.Reconcile(m.Sequence, mine, server, 6, local);
            Assert.AreEqual(0, mine.Idx, "서버가 본 뒤에도 안 움직였으면 되돌린다");
            Assert.AreEqual(0, local.Count);

            local.Add((20, dir));
            PalmPrediction.Reconcile(m.Sequence, mine, server, 6, local, false, 20);
            Assert.AreEqual(0, mine.Idx, "끝 틱의 쓸기는 얹지 않는다");
        }

        [Test]
        public void Wire_RoundTrip_KeepsEverythingAQuestionNeeds()
        {
            var m = Live(21, "a", "b");
            m.ShuffleSeats();
            var a = m.Get("a");
            m.TrySwipe("a", Now(m, a).Answer, 5);
            m.TrySwipe("a", Wrong(Now(m, a)), 6);
            m.TrySwipe("a", Wrong(Now(m, a)), a.StunUntilTick);
            a.InputTick = 77;
            var bytes = PalmTrainingWire.ToWire(m, 90).Serialize();
            var w = new PalmTrainingStateToC();
            w.Deserialize(bytes);
            var back = PalmTrainingWire.FromWire(w);
            var x = back.Get("a");
            Assert.AreEqual(90, w.Tick);
            Assert.AreEqual(m.Version, back.Version);
            Assert.AreEqual(m.Phase, back.Phase);
            Assert.AreEqual(m.StartTick, back.StartTick);
            Assert.AreEqual(m.EndTick, back.EndTick);
            foreach (var f in typeof(PalmPlayer).GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public))
                Assert.AreEqual(f.GetValue(a), f.GetValue(x), f.Name);
            Assert.AreEqual(2, x.Tries);
            Assert.IsTrue(x.LongStun);
            Assert.IsTrue(Now(m, a).Equals(back.Current(x).Value));
        }

        // ---- 막 찍기와 봇 ----

        [Test]
        public void BlindGuessing_PassesFewPupils_BotBeatsIt()
        {
            const int Seeds = 60;
            double guess = 0, bot = 0;
            for (uint seed = 1; seed <= Seeds; seed++)
            {
                guess += RunMinute(seed, 0) / (double)Seeds;
                bot += RunMinute(seed, 1) / (double)Seeds;
            }
            Assert.LessOrEqual(guess, 20, "막 찍기는 1분에 평균 절반 이하");
            Assert.Greater(bot, guess * 1.5, "읽고 고르는 쪽이 훨씬 빠르다");
        }

        //  who 0: 0.2초마다 왼쪽·오른쪽·위를 아무렇게나. 1: 봇.
        static int RunMinute(uint seed, int who)
        {
            var m = Live(seed, "p");
            var p = m.Get("p");
            var rng = new BrickRng(seed * 31 + 7);
            var brain = new PalmBotBrain(seed * 17 + 3);
            long next = who == 0 ? 0 : brain.NextSwipeTick(p, 0);
            for (long t = 0; t < 3000 && !p.Done; t++)
            {
                if (t < next || t < p.StunUntilTick) continue;
                m.TrySwipe("p", who == 0 ? rng.Next(3) : brain.ChooseDir(Now(m, p)), t);
                next = who == 0 ? t + 10 : brain.NextSwipeTick(p, t);
            }
            return p.Idx;
        }
    }
}
