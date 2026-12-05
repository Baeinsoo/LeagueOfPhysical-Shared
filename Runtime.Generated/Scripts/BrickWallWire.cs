using LOP.TriGrab.Brick;

namespace LOP.TriGrab
{
    /// <summary>벽 허물기 판 ↔ 와이어 메시지. 벽돌 순서는 씨앗으로 다시 짓고 방해 칸만 싣는다.</summary>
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
            {
                var w = new BrickPlayerWire
                {
                    EntityId = p.EntityId, Seat = p.Seat, Idx = p.Idx,
                    StunUntilTick = p.StunUntilTick, Streak = p.Streak, Hits = p.Hits, Miss = p.Miss, Sent = p.Sent,
                    DoneTick = p.DoneTick, LastDir = p.LastDir, LastOk = p.LastOk, LastTick = p.LastTick,
                    InputTick = p.InputTick,
                };
                for (int i = 0; i < p.Queue.Count; i++)
                {
                    var c = p.Queue[i];
                    if (c.Junk) w.Junks.Add(new BrickJunkWire { At = i, Emoji = c.Emoji, Hp = c.Hp });
                }
                msg.Players.Add(w);
            }
            foreach (var j in m.Incoming)
                msg.Incoming.Add(new BrickIncomingWire { From = j.From, To = j.To, Emoji = j.Emoji, LandTick = j.LandTick });
            return msg;
        }

        // 복원한 판은 표시·예측용일 뿐 권위가 아니다(방해 난수는 복원하지 않는다).
        public static BrickMatch FromWire(BrickWallStateToC w)
        {
            var m = new BrickMatch(w.Seed, w.Height);
            foreach (var pw in w.Players)
            {
                var p = m.AddPlayer(pw.EntityId);
                p.Seat = pw.Seat;
                // 방해 칸은 큐 안 자리 순서대로 끼워 넣으면 원래 자리에 놓인다
                var junks = new System.Collections.Generic.List<BrickJunkWire>(pw.Junks);
                junks.Sort((a, b) => a.At.CompareTo(b.At));
                foreach (var j in junks)
                {
                    int at = System.Math.Min(j.At, p.Queue.Count);
                    p.Queue.Insert(at, new BrickCell { Junk = true, Emoji = j.Emoji, Hp = j.Hp });
                }
                p.Idx = pw.Idx;
                p.StunUntilTick = pw.StunUntilTick;
                p.Streak = pw.Streak; p.Hits = pw.Hits; p.Miss = pw.Miss; p.Sent = pw.Sent;
                p.DoneTick = pw.DoneTick;
                p.LastDir = pw.LastDir; p.LastOk = pw.LastOk; p.LastTick = pw.LastTick;
                p.InputTick = pw.InputTick;
            }
            foreach (var iw in w.Incoming)
                m.Incoming.Add(new BrickIncoming { From = iw.From, To = iw.To, Emoji = iw.Emoji, LandTick = iw.LandTick });
            m.Restore((BrickPhase)w.Phase, w.StartTick, w.EndTick, w.Version);
            return m;
        }
    }
}
