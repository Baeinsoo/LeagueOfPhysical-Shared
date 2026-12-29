using System.Collections.Generic;

namespace LOP.TriGrab.Brick
{
    public enum BrickPhase { Waiting, Live, Over }

    public enum BrickStrikeResult { Ignored, Hit, Mega, Miss, BigHit, BigBreak }

    public sealed class BrickPlayer
    {
        public string EntityId;
        public int Seat;
        public int Idx;
        public int Combo, BestCombo, Charge;
        public int Hits, Miss, Megas;
        /// <summary>이 층에서 틀린 횟수 — 새 문제를 정한다.</summary>
        public int MissHere;
        /// <summary>마지막으로 틀린 뒤 맞힌 횟수.</summary>
        public int HitsSinceMiss;
        /// <summary>다음 큰 장독을 깨려면 더 쳐야 하는 횟수.</summary>
        public int BigHp = BrickConfig.BigHits;
        public long StunUntilTick, LockUntilTick;
        /// <summary>이 틱이 지나면 콤보와 충전이 식는다. -1이면 안 식는다. 식은 값은 다음에 칠 때 지워지니 읽을 때 <see cref="BrickMatch.IsCooled"/>를 본다.</summary>
        public long FuseUntilTick = -1;
        public long DoneTick = -1;
        public int LastDir = -1;
        public bool LastOk;
        public long LastTick = -1;
        /// <summary>자리를 지키는 중인가. 나간 사람은 "모두 완주" 판정에서 빠진다.</summary>
        public bool Active = true;
        /// <summary>서버가 이 선수의 입력을 어느 틱 것까지 봤나(받았든 늦어서 버렸든). 클라 보정이 이 틱 이하의 내 입력은 다시 얹지 않는다.</summary>
        public long InputTick = -1;

        public bool Done => DoneTick >= 0;

        public void CopyFrom(BrickPlayer o)
        {
            EntityId = o.EntityId; Seat = o.Seat; Idx = o.Idx;
            Combo = o.Combo; BestCombo = o.BestCombo; Charge = o.Charge;
            Hits = o.Hits; Miss = o.Miss; Megas = o.Megas;
            MissHere = o.MissHere; HitsSinceMiss = o.HitsSinceMiss; BigHp = o.BigHp;
            StunUntilTick = o.StunUntilTick; LockUntilTick = o.LockUntilTick; FuseUntilTick = o.FuseUntilTick;
            DoneTick = o.DoneTick;
            LastDir = o.LastDir; LastOk = o.LastOk; LastTick = o.LastTick;
            Active = o.Active; InputTick = o.InputTick;
        }
    }

    /// <summary>장독 와장창 한 판. 클라 예측과 서버 권위가 같은 코드를 돌린다.</summary>
    public sealed class BrickMatch
    {
        readonly List<BrickPlayer> _players = new List<BrickPlayer>();

        public uint Seed { get; }
        public int Height => Sequence.Height;
        public BrickSequence Sequence { get; }
        public BrickPhase Phase { get; private set; } = BrickPhase.Waiting;
        public long StartTick { get; private set; } = -1;
        public long EndTick { get; private set; } = -1;
        public int Version { get; private set; }
        public IReadOnlyList<BrickPlayer> Players => _players;

        public BrickMatch(uint seed, int height = BrickConfig.Height) : this(seed, new BrickSequence(seed, height)) { }

        /// <summary>이미 만든 문제 순서를 다시 쓴다(같은 씨앗일 때만).</summary>
        public BrickMatch(uint seed, BrickSequence sequence)
        {
            Seed = seed;
            Sequence = sequence;
        }

        public BrickPlayer AddPlayer(string entityId)
        {
            var p = new BrickPlayer { EntityId = entityId, Seat = _players.Count };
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

        public int Remaining(BrickPlayer p) => Height - p.Idx;

        /// <summary>지금 풀 문제. 다 깼으면 null.</summary>
        public BrickCell Current(BrickPlayer p) => Sequence.At(p.Idx, p.MissHere);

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

        /// <summary>
        /// 식기·잠금·기절은 누른 틱으로 잰다 — 늦게 닿아도 내 화면과 같은 답이 나온다.
        /// 완주만 도착한 틱으로 적는다 — 이미 알린 순위가 뒤집히지 않게.
        /// 받지 않은 한 방도 판본을 올린다 — 내 화면은 이미 깨뜨렸을 테니 곧장 바로잡게.
        /// </summary>
        public BrickStrikeResult TryStrike(string entityId, int dir, long pressedTick, long arrivedTick, int question = BrickAim.AnyQuestion)
        {
            if (Phase != BrickPhase.Live) return BrickStrikeResult.Ignored;
            if (EndTick >= 0 && arrivedTick >= EndTick) return BrickStrikeResult.Ignored;
            var p = Get(entityId);
            if (p == null) return BrickStrikeResult.Ignored;

            bool wasDone = p.Done;
            var r = ApplyStrike(Sequence, p, dir, pressedTick, arrivedTick, question);
            if (!wasDone) Version++;
            if (r == BrickStrikeResult.Ignored) return r;
            if (p.Done && EndTick < 0) EndTick = arrivedTick + BrickConfig.EndAfterFirstFinishTicks;
            return r;
        }

        /// <summary>규칙은 그대로인데 상태를 한 번 더 알려야 할 때(너무 늦어 버린 입력).</summary>
        public void Announce() => Version++;

        public void Tick(long tick)
        {
            if (Phase != BrickPhase.Live) return;

            bool anyActive = false, allDone = true;
            foreach (var p in _players)
            {
                if (!p.Active) continue;
                anyActive = true;
                if (!p.Done) { allDone = false; break; }
            }
            if ((allDone && anyActive)
                || (EndTick >= 0 && tick >= EndTick)
                || (StartTick >= 0 && tick - StartTick >= BrickConfig.MatchCapTicks))
            {
                Phase = BrickPhase.Over;
                Version++;
            }
        }

        public static bool IsCooled(BrickPlayer p, long tick) => p.FuseUntilTick >= 0 && tick > p.FuseUntilTick;

        /// <summary>
        /// 한 선수에게만 적용한다. 끝 판정은 하지 않는다(클라 예측용).
        /// <paramref name="question"/>은 무슨 문제를 보고 쳤나(<see cref="BrickAim"/>). 지금 문제가 아니면 틀린 것이 아니라 없던 일로 한다.
        /// </summary>
        public static BrickStrikeResult ApplyStrike(BrickSequence sequence, BrickPlayer p, int dir, long pressedTick, long arrivedTick,
            int question = BrickAim.AnyQuestion)
        {
            if (p.Done || pressedTick < p.StunUntilTick || pressedTick < p.LockUntilTick) return BrickStrikeResult.Ignored;
            var cell = sequence.At(p.Idx, p.MissHere);
            if (cell == null || (!cell.Big && dir != 0 && dir != 1)) return BrickStrikeResult.Ignored;
            if (!cell.Big && question != BrickAim.AnyQuestion && question != BrickAim.QuestionOf(p)) return BrickStrikeResult.Ignored;

            p.LastDir = dir;
            p.LastTick = pressedTick;
            p.LastOk = cell.Big || dir == cell.Answer;
            if (cell.Big) return StrikeBig(sequence, p, pressedTick, arrivedTick);

            if (IsCooled(p, pressedTick)) { p.Combo = 0; p.Charge = 0; }
            if (!p.LastOk)
            {
                bool again = p.Miss > 0 && p.HitsSinceMiss < BrickConfig.ForgiveHits;
                p.StunUntilTick = pressedTick + (again ? BrickConfig.LongStunTicks : BrickConfig.StunTicks);
                p.Miss++; p.MissHere++;
                p.HitsSinceMiss = 0; p.Combo = 0; p.Charge = 0; p.FuseUntilTick = -1;
                return BrickStrikeResult.Miss;
            }

            bool mega = p.Charge >= BrickConfig.FullCharge;
            p.Hits++; p.HitsSinceMiss++; p.Combo++;
            if (p.Combo > p.BestCombo) p.BestCombo = p.Combo;
            p.Charge = mega ? 0 : p.Charge + 1;
            if (mega) p.Megas++;

            int power = mega ? BrickConfig.SmashFloors : 1;
            while (power > 0 && p.Idx < sequence.Height && !BrickConfig.IsBigFloor(p.Idx)) { p.Idx++; power--; }
            if (power > 0 && p.Idx < sequence.Height)
                p.BigHp = System.Math.Max(1, p.BigHp - power * BrickConfig.BigHitsPerSpareFloor);
            p.MissHere = 0;
            p.LockUntilTick = pressedTick + (mega ? BrickConfig.MegaLockTicks : BrickConfig.HitLockTicks);
            LightFuse(sequence, p, pressedTick + (mega ? BrickConfig.MegaRestTicks : 0), cell.Level);
            FinishIfTop(sequence, p, arrivedTick);
            return mega ? BrickStrikeResult.Mega : BrickStrikeResult.Hit;
        }

        static BrickStrikeResult StrikeBig(BrickSequence sequence, BrickPlayer p, long pressedTick, long arrivedTick)
        {
            p.BigHp--;
            if (p.BigHp > 0)
            {
                p.LockUntilTick = pressedTick + BrickConfig.BigHitGapTicks;
                return BrickStrikeResult.BigHit;
            }
            p.BigHp = BrickConfig.BigHits;
            p.Idx++;
            p.LockUntilTick = pressedTick + BrickConfig.BigBreakLockTicks;
            LightFuse(sequence, p, p.LockUntilTick + BrickConfig.BigRestTicks, 2);
            FinishIfTop(sequence, p, arrivedTick);
            return BrickStrikeResult.BigBreak;
        }

        static void LightFuse(BrickSequence sequence, BrickPlayer p, long from, int brokenLevel)
        {
            var next = sequence.At(p.Idx, 0);
            p.FuseUntilTick = next == null || next.Big ? -1
                : from + BrickConfig.FuseTicks(p.Combo) + (next.Level > brokenLevel ? BrickConfig.LevelUpTicks : 0);
        }

        static void FinishIfTop(BrickSequence sequence, BrickPlayer p, long arrivedTick)
        {
            if (p.Idx >= sequence.Height) p.DoneTick = arrivedTick;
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

        long Key(BrickPlayer p) => p.Done ? p.DoneTick : 1000000000L + Remaining(p);
    }
}
