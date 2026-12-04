using System.Collections.Generic;

namespace LOP.TriGrab.Brick
{
    /// <summary>내 선수의 예측 보정. 서버 상태로 덮고, 서버가 아직 못 본 내 쓸기만 다시 쓴다.</summary>
    public static class BrickPrediction
    {
        public static void Reconcile(BrickPlayer mine, BrickPlayer server, long serverTick, IList<(long tick, int dir)> localSwipes)
        {
            mine.CopyFrom(server);
            for (int i = localSwipes.Count - 1; i >= 0; i--)
                if (localSwipes[i].tick <= serverTick) localSwipes.RemoveAt(i);
            foreach (var s in localSwipes)
                BrickMatch.ApplySwipe(mine, s.dir, s.tick);
        }
    }
}
