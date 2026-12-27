using System.Collections.Generic;
using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickPredictionTests
    {
        const long Start = 100;

        internal static void AssertSame(BrickPlayer a, BrickPlayer b, string when, bool doneTick = true)
        {
            Assert.AreEqual((a.Idx, a.Combo, a.BestCombo, a.Charge, a.Hits, a.Miss), (b.Idx, b.Combo, b.BestCombo, b.Charge, b.Hits, b.Miss), when);
            Assert.AreEqual((a.MissHere, a.HitsSinceMiss, a.BigHp, a.Megas, a.Done), (b.MissHere, b.HitsSinceMiss, b.BigHp, b.Megas, b.Done), when);
            Assert.AreEqual((a.StunUntilTick, a.FuseUntilTick, a.LockUntilTick), (b.StunUntilTick, b.FuseUntilTick, b.LockUntilTick), when);
            Assert.AreEqual((a.LastDir, a.LastOk, a.LastTick), (b.LastDir, b.LastOk, b.LastTick), when);
            if (doneTick) Assert.AreEqual(a.DoneTick, b.DoneTick, when);
        }

        // 내 화면은 누른 틱에 바로, 서버는 0~10틱 늦게 받는다. 완주 틱 말고는 끝까지 같아야 한다.
        [Test]
        public void LateArrival_ServerEndsUpWhereMyScreenWas([Range(1, 12)] int seed)
        {
            var rng = new BrickRng((uint)seed * 31);
            var server = new BrickMatch((uint)seed); server.AddPlayer("me"); server.Start(Start);
            var mine = new BrickPlayer { EntityId = "me" };
            var srv = server.Players[0];
            long t = Start, arrived = Start;
            int megas = 0, cooled = 0;
            while (!mine.Done)
            {
                var cell = server.Sequence.At(mine.Idx, mine.MissHere);
                // 식는 경계를 자주 밟게 한다
                if (!cell.Big && mine.FuseUntilTick >= 0 && rng.Next(4) == 0) t = System.Math.Max(t + 1, mine.FuseUntilTick + rng.Next(2));
                else t += 1 + rng.Next(cell.Big ? 5 : 35);
                if (BrickMatch.IsCooled(mine, t) && mine.Combo > 0) cooled++;
                int dir = cell.Big ? 0 : rng.Next(10) == 0 ? 1 - cell.Answer : cell.Answer;
                BrickMatch.ApplyStrike(server.Sequence, mine, dir, t, t);
                arrived = System.Math.Max(arrived, t + rng.Next(BrickConfig.LateSwipeTicks + 1));
                server.TryStrike("me", dir, t, arrived);
                AssertSame(mine, srv, $"틱 {t}", doneTick: false);
                megas = mine.Megas;
            }
            Assert.Greater(megas, 0); Assert.Greater(cooled, 0); Assert.Greater(mine.Miss, 0);
            Assert.AreEqual(arrived, srv.DoneTick);
        }

        [Test]
        public void Reconcile_KeepsStrikesServerHasNotSeen()
        {
            var server = new BrickMatch(3); server.AddPlayer("me"); server.Start(Start);
            var mine = new BrickPlayer(); mine.CopyFrom(server.Players[0]);
            var local = new List<(long, int)>();
            var snapshots = new List<BrickPlayer>();
            long t = Start;
            for (int i = 0; i < 12; i++, t += 12)
            {
                int a = server.Sequence.At(mine.Idx, mine.MissHere).Answer;
                int dir = i == 6 ? 1 - a : a;
                if (i == 7) t = mine.StunUntilTick;
                a = server.Sequence.At(mine.Idx, mine.MissHere).Answer;
                dir = i == 6 ? 1 - a : a;
                BrickMatch.ApplyStrike(server.Sequence, mine, dir, t, t);
                local.Add((t, dir));
            }
            // 서버는 앞의 다섯 번만 봤다
            for (int i = 0; i < 5; i++) server.TryStrike("me", local[i].Item2, local[i].Item1, local[i].Item1);
            server.Players[0].InputTick = local[4].Item1;

            var view = new BrickPlayer();
            BrickPrediction.Reconcile(server.Sequence, view, server.Players[0], local[4].Item1 + 3, local);
            Assert.AreEqual(7, local.Count);
            AssertSame(mine, view, "다시 얹은 뒤");
            Assert.AreEqual(5, server.Players[0].Hits, "서버 값은 건드리지 않는다");
        }

        [Test]
        public void Reconcile_DropsEverythingAfterTheEnd()
        {
            var server = new BrickMatch(3); server.AddPlayer("me"); server.Start(Start);
            var view = new BrickPlayer();
            var local = new List<(long, int)> { (Start + 5, 0), (Start + 60, 1) };
            BrickPrediction.Reconcile(server.Sequence, view, server.Players[0], Start, local, endTick: Start + 60);
            Assert.AreEqual(1, local.Count);
            BrickPrediction.Reconcile(server.Sequence, view, server.Players[0], Start, local, over: true);
            Assert.AreEqual(0, local.Count);
            Assert.AreEqual(0, view.Hits + view.Miss);
        }
    }
}
