using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace LOP.TriGrab.Tests
{
    public class TriGrabMatchTests
    {
        TriGrabMatch _m;
        long _t;
        int _n;

        // 몸은 모두 자기 자리(SeatPoint)에 서 있다.
        Vector2 BodyOf(string id) => TriGrabFormation.SeatPoint(_m.State.PlayerOrder.IndexOf(id), _n);

        // 두더지는 이 흐름에서 나오지 않는다(나오면 시험이 먼저 잡는다).
        void Step(int n = 1)
        {
            for (int i = 0; i < n; i++)
            {
                _t++;
                _m.Tick(_t, BodyOf);
                Assert.AreEqual(0, _m.State.Moles.Count, "두더지는 나오지 않는다");
            }
        }

        void Setup(int players = 2, int seed = 7)
        {
            _m = new TriGrabMatch(seed);
            _n = players;
            _m.AddPlayer("a");
            _m.AddPlayer("b");
            for (int i = 2; i < players; i++) _m.AddPlayer("p" + i);
            _t = 0;
            _m.Start(_t, BodyOf);
        }

        void ToLive()
        {
            for (int i = 0; i < 100 && _m.State.Phase != TriGrabPhase.Live; i++) Step();
            Assert.AreEqual(TriGrabPhase.Live, _m.State.Phase);
        }

        // 손이 닿을 때쯤 카드가 있을 자리를 노린다(카드는 대형 식으로 움직인다).
        float AimYaw(string id, TriGrabCard c)
        {
            var body = BodyOf(id);
            var target = c.Pos;
            for (int k = 0; k < 3; k++)
            {
                long ticks = (long)Math.Ceiling(Vector2.Distance(body, target) / (TriGrabConfig.HookOutSpeed * TriGrabConfig.TickSeconds));
                target = TriGrabFormation.Pos(c, _n, _m.State.FormSlide, _m.State.RoundStartTick, _t + ticks);
            }
            return TriGrabMath.YawFromDir(Vector2.Normalize(target - body));
        }

        // Live에서 카드를 목표 하나만 남긴다(다른 카드가 길을 가리지 않게).
        TriGrabCard SetupTarget(bool ok)
        {
            ToLive();
            var s = _m.State;
            TriGrabCard pick = null;
            foreach (var c in s.Cards)
                if (c.Ok == ok && pick == null) pick = c;
            Assert.IsNotNull(pick);
            s.Cards.RemoveAll(c => c != pick);
            //  카드는 판 어디에나 깔린다 — 사거리 안에서 시험하려고 "a" 자리 바로 앞 구역으로 옮긴다.
            pick.Sector = _m.State.PlayerOrder.IndexOf("a");
            pick.Lf = 2.6f;
            pick.Ll = 0f;
            pick.Pos = TriGrabFormation.Pos(pick, _n, s.FormSlide, s.RoundStartTick, _t);
            return pick;
        }

        void FireAt(string id, TriGrabCard c) => Assert.IsTrue(_m.TryFire(id, BodyOf(id), AimYaw(id, c), _t));

        [Test]
        public void Prep_LaysOutNtimesKCards_OneOk()
        {
            for (int players = 2; players <= 8; players++)
            {
                Setup(players, seed: 100 + players);
                var s = _m.State;
                // 칸 배치를 못 찾으면 칸 1로 줄인다(6인 이상에서 흔하다).
                int k = _m.SlotFallbacks > 0 ? 1 : TriGrabFormation.SlotsPerSector(players);
                Assert.AreEqual(TriGrabPhase.Prep, s.Phase);
                Assert.AreEqual(players * k, s.Cards.Count, $"{players}명");
                int ok = 0;
                var perSector = new int[players];
                foreach (var c in s.Cards) { if (c.Ok) ok++; perSector[c.Sector]++; Assert.AreEqual(0, c.BornTick); }
                Assert.AreEqual(1, ok, $"{players}명 정답 수");
                foreach (var cnt in perSector) Assert.AreEqual(k, cnt);
                Assert.AreEqual(1, s.Quota);
                Assert.AreEqual(1, s.OkSpawned);
                Assert.AreEqual(players, s.SeatCount);
            }
        }

        [Test]
        public void PrepFire_Ignored()
        {
            Setup();
            Assert.IsFalse(_m.TryFire("a", BodyOf("a"), 270f, _t), "Prep");
            ToLive();
            Assert.IsTrue(_m.TryFire("a", BodyOf("a"), 270f, _t), "Live(양성 대조)");
        }

        [Test]
        public void CorrectGrab_EndsRound_PlusOne()
        {
            Setup();
            var card = SetupTarget(true);
            FireAt("a", card);
            for (int i = 0; i < 80 && _m.State.Phase == TriGrabPhase.Live; i++) Step();
            var p = _m.State.Players["a"];
            Assert.IsTrue(card.Gone);
            Assert.AreEqual(TriGrabPhase.Resolved, _m.State.Phase);
            Assert.AreEqual(1, p.Score);
            Assert.AreEqual(1, p.Correct);
            Assert.Less(_t, TriGrabConfig.AskTicks + TriGrabConfig.LiveLimitTicks, "시간 상한 전에 끝난다");
            Assert.IsNull(_m.HookOf("a"));
        }

        [Test]
        public void WrongGrab_MinusOneStun_RoundContinues()
        {
            Setup();
            ToLive();
            var s = _m.State;
            // 정답 카드는 남기고, 손길을 가리지 않는 오답 카드 하나만 더 둔다.
            var ok = s.Cards.Find(c => c.Ok);
            TriGrabCard wrong = null;
            foreach (var c in s.Cards)
            {
                if (c.Ok) continue;
                var pair = new List<TriGrabCard> { c, ok };
                if (TriGrabFormation.FirstHit(pair, BodyOf("a"), c.Pos) == c && Vector2.Distance(c.Pos, ok.Pos) > 2f) { wrong = c; break; }
            }
            Assert.IsNotNull(wrong, "정답과 떨어진 오답 카드");
            s.Cards.RemoveAll(c => c != wrong && c != ok);
            Assert.IsTrue(s.Cards.Contains(ok));
            FireAt("a", wrong);
            for (int i = 0; i < 80 && !wrong.Gone; i++) Step();
            var p = s.Players["a"];
            Assert.IsTrue(wrong.Gone);
            Assert.IsFalse(ok.Gone, "정답 카드는 그대로 판 위에");
            Assert.AreEqual(-1, p.Score);
            Assert.AreEqual(1, p.Wrong);
            Assert.AreEqual(_t + TriGrabConfig.StunTicks, p.StunUntilTick);
            Step(5);
            Assert.AreEqual(TriGrabPhase.Live, s.Phase, "주문은 계속된다");
            Assert.IsTrue(s.Cards.Contains(ok) && !ok.Gone);
        }

        [Test]
        public void Adv_CarriesAcrossRounds()
        {
            Setup(4, seed: 21);
            var s = _m.State;
            var afterFirst = (float[])s.Adv.Clone();
            float sum = 0;
            foreach (var v in afterFirst) sum += Math.Abs(v);
            Assert.Greater(sum, 1e-4f, "정답 칸을 고르면 자리별 유불리가 쌓인다");
            int round = s.Round;
            for (int i = 0; i < 400 && s.Round == round; i++) Step();
            Assert.AreEqual(round + 1, s.Round);
            bool changed = false;
            for (int i = 0; i < afterFirst.Length; i++)
                if (Math.Abs(s.Adv[i] - afterFirst[i]) > 1e-5f) changed = true;
            Assert.IsTrue(changed, "다음 주문에서 이어서 갱신된다");
        }

        [Test]
        public void EveryRound_HasExactlyOneOkCard()
        {
            for (int seed = 1; seed <= 30; seed++)
            {
                int players = 2 + seed % 7;
                Setup(players, seed);
                for (int r = 0; r < 25 && _m.State.Phase != TriGrabPhase.Over; r++)
                {
                    int ok = 0;
                    foreach (var c in _m.State.Cards) if (c.Ok) ok++;
                    Assert.AreEqual(1, ok, $"seed {seed} round {_m.State.Round}");
                    int round = _m.State.Round;
                    for (int i = 0; i < 400 && _m.State.Round == round && _m.State.Phase != TriGrabPhase.Over; i++) Step();
                }
            }
        }

        [Test]
        public void FaceSamplingFailure_RetriesInsteadOfStartingWithoutOk()
        {
            int calls = 0;
            // 처음 몇 번의 얼굴 뽑기가 실패해도 정답 없는 주문이 시작되면 안 된다.
            _m = new TriGrabMatch(5, (rule, rng, want) => ++calls <= 3 ? (TriGrabFace?)null : TriGrabCards.Sample(rule, rng, want));
            _n = 4;
            for (int i = 0; i < 4; i++) _m.AddPlayer("p" + i);
            _t = 0;
            _m.Start(_t, BodyOf);
            int ok = 0;
            foreach (var c in _m.State.Cards) if (c.Ok) ok++;
            Assert.AreEqual(1, ok);
            Assert.AreEqual(4 * TriGrabFormation.SlotsPerSector(4), _m.State.Cards.Count);
            Assert.Greater(calls, 3, "실패한 만큼 다시 뽑았다");
        }

        [Test]
        public void Timeout_EndsRound_NoScore()
        {
            Setup();
            ToLive();
            long liveStart = _t;
            Step(TriGrabConfig.LiveLimitTicks + 2);
            Assert.AreEqual(TriGrabPhase.Resolved, _m.State.Phase);
            Assert.AreEqual(liveStart + TriGrabConfig.LiveLimitTicks, _m.State.PhaseEndTick - TriGrabConfig.ResolvedTicks);
            Assert.AreEqual(0, _m.State.Players["a"].Score);
            Assert.AreEqual(0, _m.State.Players["b"].Score);
        }

        [Test]
        public void Round_FlowsPrepLiveResolved()
        {
            Setup();
            long liveAt = -1, resolvedAt = -1, nextPrepAt = -1;
            for (int i = 0; i < 700 && nextPrepAt < 0; i++)
            {
                var before = _m.State.Phase;
                Step();
                var after = _m.State.Phase;
                if (before == TriGrabPhase.Prep && after == TriGrabPhase.Live) liveAt = _t;
                if (before == TriGrabPhase.Live && after == TriGrabPhase.Resolved) resolvedAt = _t;
                if (before == TriGrabPhase.Resolved && after == TriGrabPhase.Prep) nextPrepAt = _t;
            }
            Assert.AreEqual(50, TriGrabConfig.AskTicks);
            Assert.AreEqual(TriGrabConfig.AskTicks, liveAt);
            Assert.AreEqual(liveAt + TriGrabConfig.LiveLimitTicks, resolvedAt);
            Assert.AreEqual(resolvedAt + TriGrabConfig.ResolvedTicks, nextPrepAt);
            Assert.AreEqual(2, _m.State.Round);
            Assert.AreEqual(nextPrepAt, _m.State.RoundStartTick, "새 주문의 대형은 그 틱부터 돈다");
        }

        [Test]
        public void After25Rounds_Over()
        {
            Setup();
            int lastRound = 1, changes = 0;
            int cap = TriGrabConfig.TotalRounds * (TriGrabConfig.AskTicks + TriGrabConfig.LiveLimitTicks + TriGrabConfig.ResolvedTicks) + 50;
            for (int i = 0; i < cap && _m.State.Phase != TriGrabPhase.Over; i++)
            {
                Step();
                if (_m.State.Round != lastRound) { changes++; lastRound = _m.State.Round; }
            }
            Assert.AreEqual(TriGrabPhase.Over, _m.State.Phase);
            Assert.AreEqual(25, _m.State.Round);
            Assert.AreEqual(24, changes);
            Assert.LessOrEqual(_t, TriGrabConfig.MatchCapTicks);
        }

        [Test]
        public void CardPos_FollowsFormationEachTick()
        {
            Setup(4);
            var s = _m.State;
            for (int i = 0; i < 120; i++)
            {
                Step();
                if (s.Phase == TriGrabPhase.Resolved) break;
                foreach (var c in s.Cards)
                {
                    var want = TriGrabFormation.Pos(c, s.SeatCount, s.FormSlide, s.RoundStartTick, _t);
                    Assert.AreEqual(want.X, c.Pos.X, 1e-4f);
                    Assert.AreEqual(want.Y, c.Pos.Y, 1e-4f);
                }
            }
            Assert.AreEqual(TriGrabPhase.Live, s.Phase, "Prep과 Live 모두 지나갔다");
            float k = TriGrabTrack.Seat * 0.55f;
            Assert.That(Math.Abs(s.FormSlide), Is.InRange(0.22f * k - 1e-4f, 0.42f * k + 1e-4f));
            // 정말 움직였는지(초기 자리와 달라졌다).
            var c0 = s.Cards[0];
            var atStart = TriGrabFormation.Pos(c0, s.SeatCount, s.FormSlide, s.RoundStartTick, s.RoundStartTick);
            Assert.Greater(Vector2.Distance(atStart, c0.Pos), 0.1f);
        }

        [Test]
        public void Deterministic_SameSeed_SameCards()
        {
            Setup(4, seed: 33);
            var first = new List<(int, int, int, int, int, bool, Vector2)>();
            foreach (var c in _m.State.Cards) first.Add((c.Pic, c.Word, c.Ink, c.Fill, (int)c.WordType, c.Ok, c.Pos));
            Setup(4, seed: 33);
            Assert.AreEqual(first.Count, _m.State.Cards.Count);
            for (int i = 0; i < first.Count; i++)
            {
                var c = _m.State.Cards[i];
                Assert.AreEqual(first[i], (c.Pic, c.Word, c.Ink, c.Fill, (int)c.WordType, c.Ok, c.Pos));
            }
            Setup(4, seed: 34);
            bool same = true;
            for (int i = 0; i < first.Count && i < _m.State.Cards.Count; i++)
                if (first[i].Item7 != _m.State.Cards[i].Pos) same = false;
            Assert.IsFalse(same, "씨앗이 다르면 배치도 다르다(양성 대조)");
        }

        [Test]
        public void Stun_BlocksFireForOneSecond()
        {
            Setup();
            var card = SetupTarget(false);
            FireAt("a", card);
            for (int i = 0; i < 80 && !card.Gone; i++) Step();
            long until = _m.State.Players["a"].StunUntilTick;
            Assert.IsFalse(_m.TryFire("a", BodyOf("a"), 270f, until - 1), "기절 중");
            Assert.IsTrue(_m.TryFire("a", BodyOf("a"), 270f, until), "기절이 끝나면 쏜다");
        }

        [Test]
        public void Fire_ThenSecondFire_RejectedWhileHookAlive()
        {
            Setup();
            ToLive();
            Assert.IsTrue(_m.TryFire("a", BodyOf("a"), 270f, _t));
            Assert.IsFalse(_m.TryFire("a", BodyOf("a"), 270f, _t));
        }

        [Test]
        public void RoundEnd_DropsHooksWithoutScore()
        {
            Setup();
            var card = SetupTarget(true);
            FireAt("a", card);
            for (int i = 0; i < 80 && _m.HookOf("a").State != TriGrabHookState.Back; i++) Step();
            Assert.AreEqual("a", card.CarriedBy);
            _m.State.PhaseEndTick = _t + 1;
            Step();
            Assert.AreEqual(TriGrabPhase.Resolved, _m.State.Phase);
            Assert.AreEqual(0, _m.State.Hooks.Count);
            Assert.AreEqual(0, _m.State.Players["a"].Score);
            Assert.IsNull(card.CarriedBy);
            Assert.IsTrue(card.Gone);
        }

        [Test]
        public void Leaver_DropsHook_CarriedCardGoneWithoutScore()
        {
            Setup();
            var card = SetupTarget(true);
            FireAt("a", card);
            for (int i = 0; i < 80 && _m.HookOf("a").State != TriGrabHookState.Back; i++) Step();
            Assert.AreEqual("a", card.CarriedBy, "잡고 돌아오는 중(전제)");
            int v = _m.State.Version;
            _m.SetActive("a", false);
            Assert.IsNull(_m.HookOf("a"), "나간 사람 손은 지운다");
            Assert.IsNull(card.CarriedBy);
            Assert.IsTrue(card.Gone, "끌려가던 카드는 점수 없이 사라진다");
            Assert.Greater(_m.State.Version, v);
            Step(60);
            Assert.AreEqual(0, _m.State.Players["a"].Score);
            Assert.AreEqual(0, _m.State.Players["a"].Correct);
        }

        [Test]
        public void Leaver_OtherPlayersHookUntouched()
        {
            Setup();
            ToLive();
            Assert.IsTrue(_m.TryFire("b", BodyOf("b"), 90f, _t));
            _m.SetActive("a", false);
            Assert.IsNotNull(_m.HookOf("b"));
        }

        [Test]
        public void Inactive_CannotFire_StaysRanked()
        {
            Setup();
            ToLive();
            _m.SetActive("a", false);
            Assert.IsFalse(_m.TryFire("a", BodyOf("a"), 270f, _t));
            _m.SetActive("a", true);
            Assert.IsTrue(_m.TryFire("a", BodyOf("a"), 270f, _t), "다시 켜면 쏜다(양성 대조)");
            _m.SetActive("a", false);
            var ids = new List<string>();
            foreach (var pl in _m.Placements()) ids.Add(pl.id);
            CollectionAssert.Contains(ids, "a");
        }

        [Test]
        public void Placements_TiesShare()
        {
            _m = new TriGrabMatch(1);
            _m.AddPlayer("a"); _m.AddPlayer("b"); _m.AddPlayer("c");
            _m.State.Players["a"].Score = 3;
            _m.State.Players["b"].Score = 3;
            _m.State.Players["c"].Score = 1;
            var r = _m.Placements();
            Assert.AreEqual(3, r.Count);
            foreach (var x in r)
                Assert.AreEqual(x.id == "c" ? 3 : 1, x.place, x.id);
        }
    }
}
