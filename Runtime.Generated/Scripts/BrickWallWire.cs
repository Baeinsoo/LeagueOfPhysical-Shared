using LOP.TriGrab.Brick;

namespace LOP.TriGrab
{
    /// <summary>장독 와장창 판 ↔ 와이어 메시지. 문제는 싣지 않고 씨앗과 틀린 횟수로 다시 짓는다.</summary>
    public static class BrickWallWire
    {
        public static BrickWallStateToC ToWire(BrickMatch m, long tick)
        {
            var msg = new BrickWallStateToC
            {
                Version = m.Version, Phase = (int)m.Phase,
                StartTick = m.StartTick, EndTick = m.EndTick,
                Seed = m.Seed, Height = m.Height, Tick = tick,
            };
            foreach (var p in m.Players)
                msg.Players.Add(new BrickPlayerWire
                {
                    EntityId = p.EntityId, Seat = p.Seat, Idx = p.Idx,
                    Combo = p.Combo, BestCombo = p.BestCombo, Charge = p.Charge,
                    Hits = p.Hits, Miss = p.Miss, Megas = p.Megas,
                    MissHere = p.MissHere, HitsSinceMiss = p.HitsSinceMiss, BigHp = p.BigHp,
                    StunUntilTick = p.StunUntilTick, LockUntilTick = p.LockUntilTick, FuseUntilTick = p.FuseUntilTick,
                    DoneTick = p.DoneTick, LastDir = p.LastDir, LastOk = p.LastOk, LastTick = p.LastTick,
                    InputTick = p.InputTick,
                });
            return msg;
        }

        /// <summary>복원한 판은 표시·예측용일 뿐 권위가 아니다. previous가 같은 판이면 문제 순서를 다시 짓지 않고 물려받는다.</summary>
        public static BrickMatch FromWire(BrickWallStateToC w, BrickMatch previous = null)
        {
            var m = previous != null && previous.Seed == w.Seed && previous.Height == w.Height
                ? new BrickMatch(w.Seed, previous.Sequence)
                : new BrickMatch(w.Seed, w.Height);
            foreach (var pw in w.Players)
            {
                var p = m.AddPlayer(pw.EntityId);
                p.Seat = pw.Seat; p.Idx = pw.Idx;
                p.Combo = pw.Combo; p.BestCombo = pw.BestCombo; p.Charge = pw.Charge;
                p.Hits = pw.Hits; p.Miss = pw.Miss; p.Megas = pw.Megas;
                p.MissHere = pw.MissHere; p.HitsSinceMiss = pw.HitsSinceMiss; p.BigHp = pw.BigHp;
                p.StunUntilTick = pw.StunUntilTick; p.LockUntilTick = pw.LockUntilTick; p.FuseUntilTick = pw.FuseUntilTick;
                p.DoneTick = pw.DoneTick;
                p.LastDir = pw.LastDir; p.LastOk = pw.LastOk; p.LastTick = pw.LastTick;
                p.InputTick = pw.InputTick;
            }
            m.Restore((BrickPhase)w.Phase, w.StartTick, w.EndTick, w.Version);
            return m;
        }
    }
}
