using System.Collections.Generic;

namespace LOP.TriGrab.Brick
{
    /// <summary>내 선수의 예측 보정. 서버 상태로 덮고, 서버가 아직 못 본 내 쓸기와 내게 오는 방해 착지를 서버 순서대로 다시 얹는다.</summary>
    public static class BrickPrediction
    {
        /// <summary>
        /// 서버 순서는 한 틱 안에서 "쓸기 먼저, 착지는 그 틱의 Tick에서"다. 그래서 틱 t의 쓸기 앞에는 착지 틱이 t보다
        /// 작은 방해만 끼운다. 쓸기에 쓰이지 않고 남은 방해(아직 착지 전이거나 뒤따르는 쓸기가 없는 것)를 돌려준다.
        /// 서버 단계가 Over거나 끝 틱 이후인 쓸기는 다시 얹지 않고 버린다.
        /// 어느 쓸기를 서버가 이미 반영했는지는 상태의 틱이 아니라 서버가 본 내 입력 틱(<see cref="BrickPlayer.InputTick"/>)으로
        /// 가른다 — 입력이 늦게 닿으면 서버는 그 틱을 지난 뒤에 받아 처리하므로, 그 사이 상태의 틱은 쓸기 틱보다 크다.
        /// </summary>
        public static List<BrickIncoming> Reconcile(BrickPlayer mine, BrickPlayer server, long serverTick,
            List<(long tick, int dir)> localSwipes, IReadOnlyList<BrickIncoming> incoming = null,
            bool over = false, long endTick = -1)
        {
            mine.CopyFrom(server);
            long seen = server.InputTick >= 0 ? server.InputTick : serverTick;
            for (int i = localSwipes.Count - 1; i >= 0; i--)
                if (localSwipes[i].tick <= seen || over || (endTick >= 0 && localSwipes[i].tick >= endTick))
                    localSwipes.RemoveAt(i);

            var pending = new List<BrickIncoming>();
            if (incoming != null && !over)
                foreach (var j in incoming)
                    if (j.To == mine.EntityId && j.LandTick > serverTick) pending.Add(j);
            pending.Sort((a, b) => a.LandTick.CompareTo(b.LandTick));

            foreach (var s in localSwipes)
            {
                LandBefore(mine, pending, s.tick);
                BrickMatch.ApplySwipe(mine, s.dir, s.tick);
            }
            return pending;
        }

        /// <summary>착지 틱이 tick보다 앞선 방해를 끼운다(이미 완주한 선수에겐 서버처럼 버린다).</summary>
        public static void LandBefore(BrickPlayer mine, List<BrickIncoming> pending, long tick)
        {
            while (pending.Count > 0 && pending[0].LandTick < tick)
            {
                if (!mine.Done) BrickMatch.InsertJunk(mine, pending[0].Emoji);
                pending.RemoveAt(0);
            }
        }
    }
}
