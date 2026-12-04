using System.Collections.Generic;
using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickPredictionTests
    {
        static (BrickMatch m, BrickPlayer server, BrickPlayer mine) Make()
        {
            var m = new BrickMatch(42, 40);
            var s = m.AddPlayer("me");
            m.AddPlayer("other");
            m.Start(0);
            var mine = new BrickPlayer();
            mine.CopyFrom(s);
            return (m, s, mine);
        }

        [Test]
        public void Replay_LocalAhead_MatchesServerLater()
        {
            var (m, server, mine) = Make();
            var swipes = new List<(long tick, int dir)>();
            // 로컬은 앞서 3번(맞음, 맞음, 틀림) 쓴다
            long t = 10;
            foreach (var step in new[] { 0, 1, 2 })
            {
                int dir = mine.Current.Answer;
                if (step == 2) dir = (dir + 1) % 4;
                BrickMatch.ApplySwipe(mine, dir, t);
                swipes.Add((t, dir));
                t += 12;
            }
            // 서버는 첫 쓸기만 처리한 상태(서버 틱 10)
            m.TrySwipe("me", swipes[0].dir, swipes[0].tick);
            var list = new List<(long, int)>(swipes);
            BrickPrediction.Reconcile(mine, server, 10, list);
            // 서버가 나머지도 처리하면 같아진다
            m.TrySwipe("me", swipes[1].dir, swipes[1].tick);
            m.TrySwipe("me", swipes[2].dir, swipes[2].tick);
            Assert.AreEqual(server.Idx, mine.Idx);
            Assert.AreEqual(server.Hits, mine.Hits);
            Assert.AreEqual(server.Miss, mine.Miss);
            Assert.AreEqual(server.StunUntilTick, mine.StunUntilTick);
            Assert.AreEqual(server.Streak, mine.Streak);
            Assert.AreEqual(2, mine.Idx);
        }

        [Test]
        public void Replay_ServerInsertedJunk_Corrected()
        {
            var (m, server, mine) = Make();
            int d0 = mine.Queue[0].Answer;
            BrickMatch.ApplySwipe(mine, d0, 10);
            var swipes = new List<(long, int)> { (10, d0) };
            // 서버는 그 전에 방해를 끼웠다(지금 칸 바로 뒤)
            BrickMatch.InsertJunk(server, 0);
            BrickPrediction.Reconcile(mine, server, 5, swipes);
            // 서버 큐에는 방해가 있고, 로컬 재생은 첫 칸을 깬 뒤 방해 앞에 선다
            Assert.AreEqual(1, mine.Idx);
            Assert.IsTrue(mine.Current.Junk);
            Assert.AreEqual(server.Queue.Count, mine.Queue.Count);
            Assert.AreEqual(1, swipes.Count);
        }

        [Test]
        public void Replay_DropsConfirmedSwipes()
        {
            var (m, server, mine) = Make();
            var swipes = new List<(long, int)> { (5, 0), (8, 1), (30, 2) };
            BrickPrediction.Reconcile(mine, server, 8, swipes);
            Assert.AreEqual(1, swipes.Count);
            Assert.AreEqual(30, swipes[0].Item1);
        }
    }
}
