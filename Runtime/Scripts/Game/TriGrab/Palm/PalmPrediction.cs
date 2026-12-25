using System.Collections.Generic;

namespace LOP.TriGrab.Palm
{
    /// <summary>내 선수의 예측 보정. 서버 상태로 덮고, 서버가 아직 못 본 내 쓸기를 다시 얹는다.</summary>
    public static class PalmPrediction
    {
        /// <summary>
        /// 어느 쓸기를 서버가 이미 반영했는지는 상태의 틱이 아니라 서버가 본 내 입력 틱(<see cref="PalmPlayer.InputTick"/>)으로 가른다 —
        /// 늦게 닿은 입력은 그 틱이 지난 뒤에 처리되기 때문이다. 판이 끝났거나 끝 틱 이후인 쓸기는 버린다.
        /// </summary>
        public static void Reconcile(PalmSequence sequence, PalmPlayer mine, PalmPlayer server, long serverTick,
            List<(long tick, int dir)> localSwipes, bool over = false, long endTick = -1)
        {
            mine.CopyFrom(server);
            long seen = server.InputTick >= 0 ? server.InputTick : serverTick;
            for (int i = localSwipes.Count - 1; i >= 0; i--)
                if (localSwipes[i].tick <= seen || over || (endTick >= 0 && localSwipes[i].tick >= endTick))
                    localSwipes.RemoveAt(i);
            foreach (var s in localSwipes) PalmMatch.ApplySwipe(sequence, mine, s.dir, s.tick);
        }
    }
}
