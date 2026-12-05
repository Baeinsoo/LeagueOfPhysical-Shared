using System.Collections.Generic;

namespace LOP.TriGrab.Brick
{
    public enum BrickPhase { Waiting, Live, Over }

    public enum BrickSwipeResult { Ignored, Hit, Miss, JunkHit, JunkBroke }

    public sealed class BrickPlayer
    {
        public string EntityId;
        public int Seat;
        public List<BrickCell> Queue = new List<BrickCell>();
        public int Idx;
        public long StunUntilTick;
        public int Streak, Hits, Miss, Sent;
        public long DoneTick = -1;
        public int LastDir = -1;
        public bool LastOk;
        /// <summary>자리를 지키는 중인가. 나간 사람은 방해 벽돌 대상과 "모두 완주" 판정에서 빠진다.</summary>
        public bool Active = true;
        public long LastTick = -1;
        /// <summary>서버가 이 선수의 입력을 어느 틱 것까지 봤나(받았든 늦어서 버렸든). 클라 보정이 이 틱 이하의 내 쓸기는 다시 얹지 않는다.</summary>
        public long InputTick = -1;

        public int Remaining => Queue.Count - Idx;
        public BrickCell Current => Idx < Queue.Count ? Queue[Idx] : null;
        public bool Done => DoneTick >= 0;

        /// <summary>서버 상태로 덮어쓸 때 쓴다. 큐는 칸까지 복제해 서로 영향이 없게 한다.</summary>
        public void CopyFrom(BrickPlayer o)
        {
            EntityId = o.EntityId;
            Seat = o.Seat;
            Queue = new List<BrickCell>(o.Queue.Count);
            foreach (var c in o.Queue) Queue.Add(c.Clone());
            Idx = o.Idx;
            StunUntilTick = o.StunUntilTick;
            Streak = o.Streak; Hits = o.Hits; Miss = o.Miss; Sent = o.Sent;
            DoneTick = o.DoneTick;
            Active = o.Active;
            LastDir = o.LastDir; LastOk = o.LastOk; LastTick = o.LastTick;
            InputTick = o.InputTick;
        }
    }

    public sealed class BrickIncoming
    {
        public string From, To;
        public int Emoji;
        public long LandTick;
    }

    /// <summary>벽 허물기 한 판. 클라 예측과 서버 권위가 같은 코드를 돌린다.</summary>
    public sealed class BrickMatch
    {
        readonly List<BrickPlayer> _players = new List<BrickPlayer>();
        BrickRng _junkRng;

        public uint Seed { get; }
        public int Height { get; }
        public BrickSequence Sequence { get; }
        public BrickPhase Phase { get; private set; } = BrickPhase.Waiting;
        public long StartTick { get; private set; } = -1;
        public long EndTick { get; private set; } = -1;
        public int Version { get; private set; }
        public IReadOnlyList<BrickPlayer> Players => _players;
        public List<BrickIncoming> Incoming { get; } = new List<BrickIncoming>();

        public BrickMatch(uint seed, int height = BrickConfig.Height)
        {
            Seed = seed;
            Height = height;
            Sequence = BrickSequence.Build(seed, height);
            _junkRng = new BrickRng(seed ^ 0x1A2B3C4Du);
        }

        public BrickPlayer AddPlayer(string entityId)
        {
            var p = new BrickPlayer { EntityId = entityId, Seat = _players.Count };
            foreach (var c in Sequence.Cells) p.Queue.Add(c.Clone());
            _players.Add(p);
            Version++;
            return p;
        }

        public void SetActive(string entityId, bool active)
        {
            var p = Get(entityId);
            if (p != null) p.Active = active;
        }

        public BrickPlayer Get(string entityId)
        {
            foreach (var p in _players) if (p.EntityId == entityId) return p;
            return null;
        }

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
        public void Restore(BrickPhase phase, long startTick, long endTick, int version)
        {
            Phase = phase; StartTick = startTick; EndTick = endTick; Version = version;
        }

        public void Start(long tick)
        {
            Phase = BrickPhase.Live;
            StartTick = tick;
            Version++;
        }

        public BrickSwipeResult TrySwipe(string entityId, int dir, long tick)
        {
            if (Phase != BrickPhase.Live) return BrickSwipeResult.Ignored;
            if (EndTick >= 0 && tick >= EndTick) return BrickSwipeResult.Ignored;
            var p = Get(entityId);
            if (p == null) return BrickSwipeResult.Ignored;

            int streakBefore = p.Streak;
            var r = ApplySwipe(p, dir, tick);
            if (r == BrickSwipeResult.Ignored) return r;
            Version++;

            if (BrickConfig.JunkEnabled && r == BrickSwipeResult.Hit && streakBefore + 1 >= BrickConfig.JunkEvery)
                SendJunk(p, tick);

            if ((r == BrickSwipeResult.Hit || r == BrickSwipeResult.JunkBroke) && p.Done && EndTick < 0)
                EndTick = tick + BrickConfig.EndAfterFirstFinishTicks;
            return r;
        }

        public void Tick(long tick)
        {
            if (Phase != BrickPhase.Live) return;

            for (int i = Incoming.Count - 1; i >= 0; i--)
            {
                var j = Incoming[i];
                if (j.LandTick > tick) continue;
                Incoming.RemoveAt(i);
                var target = Get(j.To);
                if (target != null && !target.Done) InsertJunk(target, j.Emoji);
                Version++;
            }

            bool anyActive = false, allDone = true;
            foreach (var p in _players)
            {
                if (!p.Active) continue;
                anyActive = true;
                if (!p.Done) { allDone = false; break; }
            }
            allDone = allDone && anyActive;
            if (allDone
                || (EndTick >= 0 && tick >= EndTick)
                || (StartTick >= 0 && tick - StartTick >= BrickConfig.MatchCapTicks))
            {
                Phase = BrickPhase.Over;
                Version++;
            }
        }

        /// <summary>한 선수에게만 쓸기를 적용한다. 방해 보내기·끝 판정은 하지 않는다(클라 재생용).</summary>
        public static BrickSwipeResult ApplySwipe(BrickPlayer p, int dir, long tick)
        {
            if (p.Done || tick < p.StunUntilTick) return BrickSwipeResult.Ignored;
            var b = p.Current;
            if (b == null) return BrickSwipeResult.Ignored;

            p.LastDir = dir;
            p.LastTick = tick;

            if (b.Junk)
            {
                p.LastOk = true;
                b.Hp--;
                if (b.Hp > 0) return BrickSwipeResult.JunkHit;
                Knock(p, tick);
                return BrickSwipeResult.JunkBroke;
            }

            if (dir == b.Answer)
            {
                p.LastOk = true;
                p.Streak++;
                p.Hits++;
                if (BrickConfig.JunkEnabled && p.Streak >= BrickConfig.JunkEvery) p.Streak = 0;
                Knock(p, tick);
                return BrickSwipeResult.Hit;
            }

            p.LastOk = false;
            p.Streak = 0;
            p.Miss++;
            p.StunUntilTick = tick + BrickConfig.StunTicks;
            return BrickSwipeResult.Miss;
        }

        /// <summary>지금 칸 바로 다음에 방해 벽돌을 끼운다.</summary>
        public static void InsertJunk(BrickPlayer p, int emoji)
        {
            int at = System.Math.Min(p.Idx + 1, p.Queue.Count);
            p.Queue.Insert(at, new BrickCell { Junk = true, Emoji = emoji, Hp = BrickConfig.JunkHp });
        }

        static void Knock(BrickPlayer p, long tick)
        {
            p.Idx++;
            if (p.Idx >= p.Queue.Count) p.DoneTick = tick;
        }

        /// <summary>방해 상자를 1등에게 보낸다. 부르는 쪽이 JunkEnabled로 막는다(시험은 직접 부른다).</summary>
        public void SendJunk(BrickPlayer from, long tick)
        {
            // 1등 = 보낸 사람 제외, 미완주 중 남은 수가 가장 적은 사람. 같으면 자리 번호가 작은 쪽
            BrickPlayer target = null;
            foreach (var p in _players)
            {
                if (p == from || p.Done || !p.Active) continue;
                if (target == null || p.Remaining < target.Remaining
                    || (p.Remaining == target.Remaining && p.Seat < target.Seat)) target = p;
            }
            if (target == null) return;
            from.Sent++;
            Incoming.Add(new BrickIncoming
            {
                From = from.EntityId,
                To = target.EntityId,
                Emoji = _junkRng.Next(BrickConfig.JunkEmojis.Length),
                LandTick = tick + BrickConfig.JunkFlightTicks
            });
        }

        /// <summary>완주자는 완주 틱 순, 미완주는 남은 수 적은 순. 같으면 공동 등수.</summary>
        public List<(string entityId, int place)> Placements()
        {
            var order = new List<BrickPlayer>(_players);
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

        static long Key(BrickPlayer p) => p.Done ? p.DoneTick : 1000000000L + p.Remaining;
    }
}
