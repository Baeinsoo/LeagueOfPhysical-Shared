using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;

namespace LOP.TriGrab.Tests
{
    public class TriGrabBotBrainTests
    {
        const long Now = 1000;
        const int N = 4;
        // 규칙: 글씨 색 0이 정답. 미끼 색은 1.
        static readonly TriGrabRule Rule = new TriGrabRule(TriGrabRuleType.Ink, 0, 1);
        static readonly Vector2 BotPos = TriGrabFormation.SeatPoint(0, N);

        static TriGrabMatchState NewState()
        {
            var s = new TriGrabMatchState
            {
                Phase = TriGrabPhase.Live, Round = 1, Rule = Rule,
                SeatCount = N, FormOmega = 0f, RoundStartTick = Now, LiveStartTick = Now - 100,
            };
            s.Players["bot"] = new TriGrabPlayerScore();
            return s;
        }

        // 자리 0 기준 앞 lf·옆 ll에 있는 카드(돌기 위상 π/2라 Now 순간엔 옆으로 amp만큼).
        static TriGrabCard Card(int id, float lf, float ll, bool ok)
        {
            // 오답 카드는 함정(IsTrap)도 아니게 만든다: 글씨 색 2, 글자 3, 바탕 3.
            var c = new TriGrabCard
            {
                Id = id, Ok = ok, BornTick = -100, Sector = 0, Lf = lf, Ll = ll, Phase = (float)(Math.PI / 2),
                WordType = TriGrabWordType.Color,
                Ink = ok ? 0 : 2, Word = ok ? 1 : 3, Fill = ok ? 2 : 3,
            };
            c.Pos = TriGrabFormation.Pos(c, N, 0f, Now, Now);
            return c;
        }

        // 기다림·목표 고르기까지 충분히 돌리며 쏜 방향과 움직임을 모은다.
        static (int fires, float firstYaw, Vector2 maxMove) Run(TriGrabBotBrain brain, TriGrabMatchState s, Vector2? at = null, int calls = 300)
        {
            int fires = 0;
            float yaw = float.NaN;
            var mm = Vector2.Zero;
            for (int i = 0; i < calls; i++)
            {
                brain.Think("bot", at ?? BotPos, Now, s, out var move, out var fire);
                if (fire.HasValue) { fires++; if (float.IsNaN(yaw)) yaw = fire.Value; }
                if (move.Length() > mm.Length()) mm = move;
            }
            return (fires, yaw, mm);
        }

        [Test]
        public void ClearLane_Fires_TowardTarget()
        {
            var s = NewState();
            var c = Card(1, 4.5f, 0f, true);
            s.Cards.Add(c);
            var r = Run(new TriGrabBotBrain(1), s);
            Assert.Greater(r.fires, 0, "막힘이 없으면 쏜다");
            var want = Vector2.Normalize(c.Pos - BotPos);
            float cos = Vector2.Dot(TriGrabMath.DirFromYaw(r.firstYaw), want);
            Assert.Greater(cos, Math.Cos(10 * Math.PI / 180), "카드 쪽(앞지르기 포함 10° 안)");
        }

        [Test]
        public void BlockedLane_Strafes_NotFires()
        {
            var s = NewState();
            s.Cards.Add(Card(1, 4.5f, 0f, true));
            s.Cards.Add(Card(2, 2.5f, 0f, false));
            var r = Run(new TriGrabBotBrain(1), s);
            Assert.AreEqual(0, r.fires, "길을 막은 카드가 있으면 쏘지 않는다");
            Assert.Greater(r.maxMove.Length(), 0.5f, "옆으로 걷는다");
            var along = TriGrabTrack.Tangent(TriGrabTrack.PathS(BotPos));
            Assert.AreEqual(1f, Math.Abs(Vector2.Dot(Vector2.Normalize(r.maxMove), along)), 0.05f, "길을 따라 옆걸음");

            s.Cards.RemoveAt(1);
            Assert.Greater(Run(new TriGrabBotBrain(1), s).fires, 0, "막는 카드가 없으면 쏜다(양성 대조)");
        }

        [Test]
        public void Bot_FiresOnlyInLive_AfterSeeDelay()
        {
            var s = NewState();
            s.Cards.Add(Card(1, 4.5f, 0f, true));
            foreach (var phase in new[] { TriGrabPhase.Waiting, TriGrabPhase.Prep, TriGrabPhase.Resolved, TriGrabPhase.Over })
            {
                s.Phase = phase;
                var r = Run(new TriGrabBotBrain(1), s);
                Assert.AreEqual(0, r.fires, phase.ToString());
                Assert.AreEqual(0f, r.maxMove.Length(), 1e-4f, phase.ToString());
            }
            s.Phase = TriGrabPhase.Live;
            s.LiveStartTick = Now - 10;
            Assert.AreEqual(0, Run(new TriGrabBotBrain(1), s).fires, "알아보는 0.5초가 지나기 전");
            s.LiveStartTick = Now - 100;
            Assert.Greater(Run(new TriGrabBotBrain(1), s).fires, 0, "양성 대조");
        }

        [Test]
        public void IgnoresCarriedCards()
        {
            var s = NewState();
            var carried = Card(1, 4.5f, 0f, true);
            carried.CarriedBy = "other";
            s.Cards.Add(carried);
            Assert.AreEqual(0, Run(new TriGrabBotBrain(1), s).fires);
        }

        [Test]
        public void DoesNotFire_WhileHookOut_Stunned_OrCooling()
        {
            var s = NewState();
            s.Cards.Add(Card(1, 4.5f, 0f, true));
            s.Hooks.Add(new TriGrabHook { Owner = "bot" });
            Assert.AreEqual(0, Run(new TriGrabBotBrain(1), s).fires, "손이 나가 있음");
            s.Hooks.Clear();
            s.Players["bot"].StunUntilTick = Now + 1000;
            Assert.AreEqual(0, Run(new TriGrabBotBrain(1), s).fires, "기절");
            s.Players["bot"].StunUntilTick = 0;
            s.Players["bot"].CooldownUntilTick = Now + 1000;
            Assert.AreEqual(0, Run(new TriGrabBotBrain(1), s).fires, "쿨다운");
        }

        [Test]
        public void FarTarget_WalksAlongLane()
        {
            var s = NewState();
            s.SeatCount = 0;
            s.Cards.Add(new TriGrabCard { Id = 1, Ok = true, BornTick = -100, Pos = new Vector2(0f, 4.4f), Ink = 0, Word = 1, Fill = 2 });
            var r = Run(new TriGrabBotBrain(1), s, new Vector2(0f, -9f), 200);
            Assert.Greater(r.maxMove.Length(), 0.5f, "사거리 밖이면 다가간다");
        }

        // 한 판을 봇이 도는 모의. 봇 id 목록 중 active만 움직인다. 몸은 자기 자리에 서고 옆걸음만 한다.
        static TriGrabMatch PlayMatch(int seed, int bots, int players, out long ticks)
        {
            var match = new TriGrabMatch(seed);
            var ids = new List<string>();
            var pos = new Dictionary<string, Vector2>();
            var brains = new Dictionary<string, TriGrabBotBrain>();
            for (int i = 0; i < players; i++)
            {
                var id = "b" + i;
                ids.Add(id);
                match.AddPlayer(id);
                pos[id] = TriGrabFormation.SeatPoint(i, players);
                if (i < bots) brains[id] = new TriGrabBotBrain(seed * 31 + i);
            }
            match.Start(0, id => pos[id]);
            long t = 0;
            const int Cap = 12000;
            while (t < Cap && match.State.Phase != TriGrabPhase.Over)
            {
                t++;
                foreach (var kv in brains)
                {
                    var id = kv.Key;
                    kv.Value.Think(id, pos[id], t, match.State, out var move, out var fire);
                    var sc = match.State.Players[id];
                    if (fire.HasValue) match.TryFire(id, pos[id], fire.Value, t);
                    if (t >= sc.StunUntilTick && match.HookOf(id) == null && move.LengthSquared() > 0f)
                    {
                        var p = pos[id] + move * TriGrabConfig.MoveSpeed * TriGrabConfig.TickSeconds;
                        // 길 안에 가둔다(가운데 선분에서 LaneMin~LaneMax).
                        float r = TriGrabTrack.SpineDistance(p);
                        float cr = Math.Max(TriGrabConfig.LaneMin, Math.Min(TriGrabConfig.LaneMax, r));
                        var spine = new Vector2(Math.Max(-TriGrabTrack.HalfLength, Math.Min(TriGrabTrack.HalfLength, p.X)), 0f);
                        pos[id] = spine + TriGrabTrack.Outward(p) * cr;
                    }
                }
                match.Tick(t, id => pos[id]);
            }
            ticks = t;
            return match;
        }

        [Test]
        public void FourBotMatch_Completes25Rounds_PositiveTotal()
        {
            var match = PlayMatch(42, 4, 4, out long t);
            Assert.AreEqual(TriGrabPhase.Over, match.State.Phase, "판이 상한 안에 끝난다");
            int total = 0, correct = 0, wrong = 0;
            foreach (var id in match.State.PlayerOrder)
            {
                var p = match.State.Players[id];
                total += p.Score; correct += p.Correct; wrong += p.Wrong;
            }
            TestContext.Out.WriteLine($"[bot-match] ticks={t} total={total} correct={correct} wrong={wrong}");
            Assert.Greater(total, 0, "봇 점수 합");
            Assert.Greater(correct, wrong, "정답이 오답보다 많다");
            Assert.Greater(correct, 10, "25주문 중 상당수는 잡는다");
        }

        [Test]
        public void Bot_MostlyHitsOk()
        {
            // 봇 하나(나머지는 가만히)로 8판 × 25주문 = 200주문.
            int correct = 0, wrong = 0;
            for (int seed = 1; seed <= 8; seed++)
            {
                var match = PlayMatch(seed, 1, 4, out _);
                var p = match.State.Players["b0"];
                correct += p.Correct; wrong += p.Wrong;
            }
            TestContext.Out.WriteLine($"[bot-ok] correct={correct} wrong={wrong}");
            Assert.Greater(correct + wrong, 50, "충분히 잡아 본다");
            Assert.Greater(correct / (double)(correct + wrong), 0.6, "잡은 것 중 정답 비율");
        }
    }
}
