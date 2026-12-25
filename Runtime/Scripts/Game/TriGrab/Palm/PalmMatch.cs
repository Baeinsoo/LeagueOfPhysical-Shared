using System.Collections.Generic;
using LOP.TriGrab.Brick;

namespace LOP.TriGrab.Palm
{
    public enum PalmPhase { Waiting, Live, Over }

    public enum PalmSwipeResult { Ignored, Hit, Miss }

    public sealed class PalmPlayer
    {
        public string EntityId;
        public int Seat;
        /// <summary>지나간 제자 수.</summary>
        public int Idx;
        /// <summary>지금 제자에게서 틀린 횟수 — 문제가 이만큼 바뀌어 있다.</summary>
        public int Tries;
        /// <summary>마지막으로 틀린 제자. 아직 없으면 <see cref="NoMiss"/>.</summary>
        public int LastMissIdx = NoMiss;
        public long StunUntilTick;
        public bool LongStun;
        public int Streak, Hits, Miss;
        public long DoneTick = -1;
        public int LastDir = -1;
        public bool LastOk;
        public long LastTick = -1;
        /// <summary>자리를 지키는 중인가. 나간 사람은 "모두 완주" 판정에서 빠진다.</summary>
        public bool Active = true;
        /// <summary>서버가 이 선수의 입력을 어느 틱 것까지 봤나. 클라 보정이 이 틱 이하의 내 쓸기는 다시 얹지 않는다.</summary>
        public long InputTick = -1;

        public const int NoMiss = -1000;

        public bool Done => DoneTick >= 0;

        public void CopyFrom(PalmPlayer o)
        {
            EntityId = o.EntityId; Seat = o.Seat;
            Idx = o.Idx; Tries = o.Tries; LastMissIdx = o.LastMissIdx;
            StunUntilTick = o.StunUntilTick; LongStun = o.LongStun;
            Streak = o.Streak; Hits = o.Hits; Miss = o.Miss;
            DoneTick = o.DoneTick;
            LastDir = o.LastDir; LastOk = o.LastOk; LastTick = o.LastTick;
            Active = o.Active; InputTick = o.InputTick;
        }
    }

    /// <summary>손바닥 수련 한 판. 클라 예측과 서버 권위가 같은 코드를 돌린다.</summary>
    public sealed class PalmMatch
    {
        readonly List<PalmPlayer> _players = new List<PalmPlayer>();

        public uint Seed { get; }
        public int Height { get; }
        public PalmSequence Sequence { get; }
        public PalmPhase Phase { get; private set; } = PalmPhase.Waiting;
        public long StartTick { get; private set; } = -1;
        public long EndTick { get; private set; } = -1;
        public int Version { get; private set; }
        public IReadOnlyList<PalmPlayer> Players => _players;

        public PalmMatch(uint seed, int height = PalmConfig.Height)
        {
            Seed = seed;
            Height = height;
            Sequence = new PalmSequence(seed, height);
        }

        public PalmPlayer AddPlayer(string entityId)
        {
            var p = new PalmPlayer { EntityId = entityId, Seat = _players.Count };
            _players.Add(p);
            Version++;
            return p;
        }

        public PalmPlayer Get(string entityId)
        {
            foreach (var p in _players) if (p.EntityId == entityId) return p;
            return null;
        }

        public int Remaining(PalmPlayer p) => Height - p.Idx;

        /// <summary>이 선수가 지금 푸는 문제. 완주했으면 null.</summary>
        public PalmQuestion? Current(PalmPlayer p) =>
            p.Idx < Height ? Sequence.Question(p.Idx, p.Tries) : (PalmQuestion?)null;

        public void ShuffleSeats()
        {
            var rng = new BrickRng(Seed ^ 0x5EA75EA7u);
            for (int i = _players.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (_players[i], _players[j]) = (_players[j], _players[i]);
            }
            for (int i = 0; i < _players.Count; i++) _players[i].Seat = i;
            Version++;
        }

        /// <summary>와이어에서 받은 진행 상태로 덮는다(클라 복원용).</summary>
        public void Restore(PalmPhase phase, long startTick, long endTick, int version)
        {
            Phase = phase; StartTick = startTick; EndTick = endTick; Version = version;
        }

        public void Start(long tick)
        {
            Phase = PalmPhase.Live;
            StartTick = tick;
            Version++;
        }

        public PalmSwipeResult TrySwipe(string entityId, int dir, long tick)
        {
            if (Phase != PalmPhase.Live) return PalmSwipeResult.Ignored;
            if (EndTick >= 0 && tick >= EndTick) return PalmSwipeResult.Ignored;
            var p = Get(entityId);
            if (p == null) return PalmSwipeResult.Ignored;
            var r = ApplySwipe(Sequence, p, dir, tick);
            if (r == PalmSwipeResult.Ignored) return r;
            Version++;
            if (p.Done && EndTick < 0) EndTick = tick + PalmConfig.EndAfterFirstFinishTicks;
            return r;
        }

        public void Tick(long tick)
        {
            if (Phase != PalmPhase.Live) return;
            bool anyActive = false, allDone = true;
            foreach (var p in _players)
            {
                if (!p.Active) continue;
                anyActive = true;
                if (!p.Done) { allDone = false; break; }
            }
            if ((anyActive && allDone)
                || (EndTick >= 0 && tick >= EndTick)
                || (StartTick >= 0 && tick - StartTick >= PalmConfig.MatchCapTicks))
            {
                Phase = PalmPhase.Over;
                Version++;
            }
        }

        /// <summary>한 선수에게만 쓸기를 적용한다. 끝 판정은 하지 않는다(클라 재생용).</summary>
        public static PalmSwipeResult ApplySwipe(PalmSequence sequence, PalmPlayer p, int dir, long tick)
        {
            if (!PalmDir.IsValid(dir) || p.Done || p.Idx >= sequence.Count || tick < p.StunUntilTick) return PalmSwipeResult.Ignored;
            p.LastDir = dir;
            p.LastTick = tick;

            if (dir == sequence.Question(p.Idx, p.Tries).Answer)
            {
                p.LastOk = true;
                p.Streak++;
                p.Hits++;
                p.Tries = 0;
                p.Idx++;
                if (p.Idx >= sequence.Count) p.DoneTick = tick;
                return PalmSwipeResult.Hit;
            }

            p.LastOk = false;
            p.Streak = 0;
            p.Miss++;
            p.Tries++;
            p.LongStun = p.Idx - p.LastMissIdx <= PalmConfig.LongStunNear;
            p.LastMissIdx = p.Idx;
            p.StunUntilTick = tick + (p.LongStun ? PalmConfig.LongStunTicks : PalmConfig.StunTicks);
            return PalmSwipeResult.Miss;
        }

        /// <summary>완주자는 완주 틱 순, 미완주는 많이 지나간 순. 같으면 공동 등수.</summary>
        public List<(string entityId, int place)> Placements()
        {
            var order = new List<PalmPlayer>(_players);
            order.Sort((a, b) =>
            {
                int c = Key(a).CompareTo(Key(b));
                return c != 0 ? c : a.Seat.CompareTo(b.Seat);
            });
            var res = new List<(string, int)>();
            for (int i = 0; i < order.Count; i++)
            {
                int place = i > 0 && Key(order[i]) == Key(order[i - 1]) ? res[i - 1].Item2 : i + 1;
                res.Add((order[i].EntityId, place));
            }
            return res;
        }

        long Key(PalmPlayer p) => p.Done ? p.DoneTick : 1000000000L + Remaining(p);
    }
}
