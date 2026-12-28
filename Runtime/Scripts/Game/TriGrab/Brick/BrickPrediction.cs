using System.Collections.Generic;

namespace LOP.TriGrab.Brick
{
    /// <summary>내 선수의 예측 보정. 서버 상태로 덮고, 서버가 아직 못 본 내 입력을 다시 얹는다.</summary>
    public static class BrickPrediction
    {
        /// <summary>
        /// 어느 입력을 서버가 이미 반영했는지는 상태의 틱이 아니라 서버가 본 내 입력 틱(<see cref="BrickPlayer.InputTick"/>)으로 가른다 —
        /// 늦게 닿은 입력은 그 틱이 지난 뒤에 처리되기 때문이다. 판이 끝났거나 끝 틱 이후인 입력은 버린다.
        /// </summary>
        public static void Reconcile(BrickSequence sequence, BrickPlayer mine, BrickPlayer server, long serverTick,
            List<(long tick, int dir, int question)> localStrikes, bool over = false, long endTick = -1)
        {
            mine.CopyFrom(server);
            long seen = server.InputTick >= 0 ? server.InputTick : serverTick;
            localStrikes.RemoveAll(s => s.tick <= seen || over || (endTick >= 0 && s.tick >= endTick));
            foreach (var s in localStrikes) BrickMatch.ApplyStrike(sequence, mine, s.dir, s.tick, s.tick, s.question);
        }
    }
}
