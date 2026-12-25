using LOP.TriGrab.Palm;

namespace LOP.TriGrab
{
    /// <summary>손바닥 수련 판 ↔ 와이어 메시지. 문제는 보내지 않는다 — 씨앗과 지나간 수·틀린 횟수로 다시 만든다.</summary>
    public static class PalmTrainingWire
    {
        public static PalmTrainingStateToC ToWire(PalmMatch m, long tick)
        {
            var msg = new PalmTrainingStateToC
            {
                Version = m.Version, Phase = (int)m.Phase, StartTick = m.StartTick, EndTick = m.EndTick,
                Seed = m.Seed, Height = m.Height, Tick = tick,
            };
            foreach (var p in m.Players)
                msg.Players.Add(new PalmPlayerWire
                {
                    EntityId = p.EntityId, Seat = p.Seat, Idx = p.Idx, Tries = p.Tries, LastMissIdx = p.LastMissIdx,
                    StunUntilTick = p.StunUntilTick, LongStun = p.LongStun, Streak = p.Streak, Hits = p.Hits, Miss = p.Miss,
                    DoneTick = p.DoneTick, LastDir = p.LastDir, LastOk = p.LastOk, LastTick = p.LastTick, InputTick = p.InputTick,
                });
            return msg;
        }

        public static PalmMatch FromWire(PalmTrainingStateToC w)
        {
            var m = new PalmMatch(w.Seed, w.Height);
            foreach (var pw in w.Players)
            {
                var p = m.AddPlayer(pw.EntityId);
                p.Seat = pw.Seat; p.Idx = pw.Idx; p.Tries = pw.Tries; p.LastMissIdx = pw.LastMissIdx;
                p.StunUntilTick = pw.StunUntilTick; p.LongStun = pw.LongStun;
                p.Streak = pw.Streak; p.Hits = pw.Hits; p.Miss = pw.Miss;
                p.DoneTick = pw.DoneTick;
                p.LastDir = pw.LastDir; p.LastOk = pw.LastOk; p.LastTick = pw.LastTick; p.InputTick = pw.InputTick;
            }
            m.Restore((PalmPhase)w.Phase, w.StartTick, w.EndTick, w.Version);
            return m;
        }
    }
}
