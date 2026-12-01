using System;
using System.Collections.Generic;
using System.Numerics;

namespace LOP.TriGrab
{
    public sealed class TriGrabPlayerScore
    {
        public int Score;
        public int Correct;
        public int Wrong;
        public long StunUntilTick;
        public long CooldownUntilTick;
    }

    public enum TriGrabFxKind { Correct, Wrong, MoleBonk, Range }

    /// <summary>클라 연출용 한 번짜리 사건. 틱마다 비운다.</summary>
    public sealed class TriGrabFx
    {
        public TriGrabFxKind Kind;
        public Vector2 Pos;
        public string Owner;
        /// <summary>MoleBonk일 때만: 두더지 대사 번호.</summary>
        public int LineIndex;
    }

    public sealed class TriGrabMatchState
    {
        public TriGrabPhase Phase = TriGrabPhase.Waiting;
        public long PhaseEndTick;
        public int Round;
        public int TotalRounds = TriGrabConfig.TotalRounds;
        public TriGrabRule Rule;
        public long LiveStartTick;
        /// <summary>와이어 호환용 고정값 1(주문마다 정답 카드는 한 장).</summary>
        public int Quota;
        /// <summary>와이어 호환용 고정값 1.</summary>
        public int OkSpawned;
        /// <summary>이번 주문에서 대형이 도는 빠르기(rad/s, 부호가 방향). 주문마다 새로 정한다.</summary>
        public float FormOmega;
        /// <summary>이번 주문의 카드를 깐 틱. 대형 회전·카드 돌기가 여기서 시작한다.</summary>
        public long RoundStartTick;
        public int SeatCount;
        /// <summary>자리마다 지금까지 쌓인 유불리(정답 칸이 가까웠던 만큼 +). 정답 칸을 고를 때 고르게 맞춘다.</summary>
        public float[] Adv;
        /// <summary>Gone 포함. 라운드마다 비운다.</summary>
        public List<TriGrabCard> Cards = new List<TriGrabCard>();
        public List<TriGrabHook> Hooks = new List<TriGrabHook>();
        public List<TriGrabMole> Moles = new List<TriGrabMole>();
        public Dictionary<string, TriGrabPlayerScore> Players = new Dictionary<string, TriGrabPlayerScore>();
        public List<string> PlayerOrder = new List<string>();
        public HashSet<string> Inactive = new HashSet<string>();
        public List<TriGrabFx> Fx = new List<TriGrabFx>();
        /// <summary>정체가 바뀔 때만 오른다(위치만 변한 건 제외). 클라가 목록을 다시 받을지 가르는 표.</summary>
        public int Version;
    }

    /// <summary>시안(trigrab-ring3d-v32)의 주문 흐름(sectorOrder·update·collect)을 한 판 진행으로 묶은 것. 난수는 하나(seed)로만 쓴다.</summary>
    public sealed class TriGrabMatch
    {
        const int LayoutTries = 12;
        const int RoundTries = 50;
        const double TrapShare = 0.75;

        public readonly TriGrabMatchState State = new TriGrabMatchState();
        readonly Random _rng;
        int _nextCardId;
        bool _roundWon;
        TriGrabRule? _previousRule;

        readonly Func<TriGrabRule, Random, Func<TriGrabFace, bool>, TriGrabFace?> _sample;

        /// <param name="sample">얼굴 뽑기. 시험에서 실패를 흉내 낼 때만 바꾼다.</param>
        public TriGrabMatch(int seed, Func<TriGrabRule, Random, Func<TriGrabFace, bool>, TriGrabFace?> sample = null)
        {
            _rng = new Random(seed);
            _sample = sample ?? TriGrabCards.Sample;
        }

        public List<TriGrabFx> Fx => State.Fx;

        public void AddPlayer(string id)
        {
            if (State.Players.ContainsKey(id)) return;
            State.Players[id] = new TriGrabPlayerScore();
            State.PlayerOrder.Add(id);
        }

        public void SetActive(string id, bool active)
        {
            if (active)
            {
                State.Inactive.Remove(id);
                return;
            }
            State.Inactive.Add(id);
            DropHookOf(id);
        }

        // 나간 사람의 손은 지우고, 끌던 카드는 점수 없이 사라진다(라운드 끝과 같은 처리) — 몸이 없어도 손이 점수를 내지 않게.
        void DropHookOf(string id)
        {
            var h = HookOf(id);
            if (h == null) return;
            State.Hooks.Remove(h);
            if (h.CardId >= 0)
            {
                for (int i = 0; i < State.Cards.Count; i++)
                {
                    var c = State.Cards[i];
                    if (c.Id != h.CardId || c.CarriedBy != id) continue;
                    c.CarriedBy = null;
                    c.Gone = true;
                }
            }
            State.Version++;
        }

        /// <summary>bodyPosOf로 각 몸의 자리를 알아야 모두에게 공정한 정답 칸을 고른다.</summary>
        public void Start(long tick, Func<string, Vector2> bodyPosOf)
        {
            State.Round = 0;
            NextRound(tick, bodyPosOf);
        }

        /// <summary>몸 자리를 모를 때: 모두 자기 자리(SeatPoint)에 선 것으로 본다.</summary>
        public void Start(long tick) => Start(tick, SeatBody);

        Func<string, Vector2> SeatBody => id =>
        {
            int i = State.PlayerOrder.IndexOf(id);
            return TriGrabFormation.SeatPoint(Math.Max(i, 0), Math.Max(State.PlayerOrder.Count, 1));
        };

        public TriGrabHook HookOf(string id)
        {
            for (int i = 0; i < State.Hooks.Count; i++)
                if (State.Hooks[i].Owner == id) return State.Hooks[i];
            return null;
        }

        public bool TryFire(string id, Vector2 bodyPos, float yawDegrees, long tick)
        {
            if (State.Phase != TriGrabPhase.Live) return false;
            if (!State.Players.TryGetValue(id, out var p)) return false;
            if (State.Inactive.Contains(id)) return false;
            if (tick < p.StunUntilTick || tick < p.CooldownUntilTick) return false;
            if (HookOf(id) != null) return false;
            State.Hooks.Add(TriGrabHook.Fire(id, bodyPos, yawDegrees, tick));
            State.Version++;
            return true;
        }

        public void Tick(long tick, Func<string, Vector2> bodyPosOf)
        {
            State.Fx.Clear();
            switch (State.Phase)
            {
                case TriGrabPhase.Prep:
                    MoveCards(tick);
                    if (tick >= State.PhaseEndTick) StartLive(tick);
                    break;
                case TriGrabPhase.Live:
                    TickLive(tick, bodyPosOf);
                    break;
                case TriGrabPhase.Resolved:
                    if (tick >= State.PhaseEndTick) NextRound(tick, bodyPosOf);
                    break;
            }
        }

        // 카드는 대형 식이 매 틱 정한 자리에 있다. 끌려가는 카드는 손끝을 따라간다.
        void MoveCards(long tick)
        {
            var cards = State.Cards;
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                if (c.Gone || c.CarriedBy != null) continue;
                c.Pos = TriGrabFormation.Pos(c, State.SeatCount, State.FormOmega, State.RoundStartTick, tick);
                var next = TriGrabFormation.Pos(c, State.SeatCount, State.FormOmega, State.RoundStartTick, tick + 1);
                c.Vel = (next - c.Pos) / TriGrabConfig.TickSeconds;
            }
        }

        void SetPhase(TriGrabPhase phase, long endTick)
        {
            State.Phase = phase;
            State.PhaseEndTick = endTick;
            State.Version++;
        }

        void NextRound(long tick, Func<string, Vector2> bodyPosOf)
        {
            State.Round++;
            State.Hooks.Clear();
            State.Cards.Clear();
            State.Moles.Clear();
            _roundWon = false;
            if (State.Round > State.TotalRounds)
            {
                State.Round = State.TotalRounds;
                SetPhase(TriGrabPhase.Over, tick);
                return;
            }
            State.Quota = 1;
            State.OkSpawned = 1;
            // 정답 한 장을 못 깔면 규칙을 다시 뽑아 처음부터 — 정답 없는 주문은 시작하지 않는다.
            for (int attempt = 0; attempt < RoundTries; attempt++)
            {
                State.Rule = TriGrabCards.PickRule(_rng, _previousRule);
                State.FormOmega = (_rng.NextDouble() < 0.5 ? -1f : 1f) * (0.22f + (float)_rng.NextDouble() * 0.20f);
                State.RoundStartTick = tick;
                if (LayOut(tick, bodyPosOf)) break;
                State.Cards.Clear();
            }
            _previousRule = State.Rule;
            SetPhase(TriGrabPhase.Prep, tick + TriGrabConfig.AskTicks);
        }

        // 자리 수 × 구역당 칸 수만큼 카드를 깔고, 그중 정답 한 장을 모두에게 공정한 칸에 둔다.
        bool LayOut(long tick, Func<string, Vector2> bodyPosOf)
        {
            int n = State.PlayerOrder.Count;
            State.SeatCount = n;
            if (n == 0) return true;
            if (State.Adv == null || State.Adv.Length != n) State.Adv = new float[n];
            var robots = new List<Vector2>(n);
            foreach (var id in State.PlayerOrder) robots.Add(bodyPosOf(id));
            int k = TriGrabFormation.SlotsPerSector(n);

            List<TriGrabCard> laid = null;
            int okIndex = -1;
            var advTry = new float[n];
            for (int attempt = 0; attempt < LayoutTries; attempt++)
            {
                var slots = TriGrabFormation.Template(n, k, _rng);
                if (slots == null) continue;
                var list = new List<TriGrabCard>(n * k);
                for (int i = 0; i < n; i++)
                    for (int j = 0; j < k; j++)
                    {
                        var c = new TriGrabCard { Sector = i, Lf = slots[j].Lf, Ll = slots[j].Ll, Phase = slots[j].Phase };
                        c.Pos = TriGrabFormation.Pos(c, n, State.FormOmega, tick, tick);
                        list.Add(c);
                    }
                Array.Copy(State.Adv, advTry, n);
                int idx = TriGrabFormation.PickFairSlot(list, robots, advTry, _rng);
                laid = list;
                okIndex = idx;
                bool clear = true;
                for (int p = 0; p < n && clear; p++)
                    if (TriGrabFormation.FirstHit(list, robots[p], list[idx].Pos) != list[idx]) clear = false;
                if (clear) break;
            }
            if (laid == null || okIndex < 0) return false;

            var rule = State.Rule;
            var faces = new TriGrabFace[laid.Count];
            for (int i = 0; i < laid.Count; i++)
            {
                TriGrabFace? face;
                if (i == okIndex) face = _sample(rule, _rng, f => TriGrabCards.IsOk(f, rule));
                else
                {
                    face = _rng.NextDouble() < TrapShare
                        ? _sample(rule, _rng, f => !TriGrabCards.IsOk(f, rule) && TriGrabCards.IsTrap(f, rule))
                        : null;
                    if (face == null) face = _sample(rule, _rng, f => !TriGrabCards.IsOk(f, rule));
                }
                if (face == null) return false;
                faces[i] = face.Value;
            }

            // 얼굴이 다 뽑힌 뒤에만 상태에 반영한다.
            Array.Copy(advTry, State.Adv, n);
            for (int i = 0; i < laid.Count; i++)
            {
                var c = laid[i];
                var fc = faces[i];
                c.Id = _nextCardId++;
                c.Word = fc.Word; c.Ink = fc.Ink; c.Fill = fc.Fill; c.Pic = fc.Pic; c.WordType = fc.WordType;
                c.Ok = TriGrabCards.IsOk(fc, rule);
                c.BornTick = tick;
                State.Cards.Add(c);
            }
            State.Version++;
            return true;
        }

        void StartLive(long tick)
        {
            State.LiveStartTick = tick;
            SetPhase(TriGrabPhase.Live, tick + TriGrabConfig.LiveLimitTicks);
        }

        List<TriGrabCard> OnDisc()
        {
            var list = new List<TriGrabCard>();
            var cards = State.Cards;
            for (int i = 0; i < cards.Count; i++)
                if (!cards[i].Gone && cards[i].CarriedBy == null) list.Add(cards[i]);
            return list;
        }

        void TickLive(long tick, Func<string, Vector2> bodyPosOf)
        {
            float dt = TriGrabConfig.TickSeconds;
            MoveCards(tick);
            StepHooks(tick, dt, bodyPosOf);
            if (_roundWon || tick >= State.PhaseEndTick) EndLive(tick);
        }

        void StepHooks(long tick, float dt, Func<string, Vector2> bodyPosOf)
        {
            var byId = new Dictionary<int, TriGrabCard>();
            for (int i = 0; i < State.Cards.Count; i++) byId[State.Cards[i].Id] = State.Cards[i];

            var hooks = State.Hooks;
            for (int i = hooks.Count - 1; i >= 0; i--)
            {
                var h = hooks[i];
                if (h.State == TriGrabHookState.Out)
                {
                    TriGrabHook.StepOut(h, OnDisc(), State.Moles, tick, dt);
                    if (h.State == TriGrabHookState.Back)
                    {
                        State.Version++;
                        if (h.End == TriGrabHookEnd.Mole)
                        {
                            var mole = State.Moles.Find(m => m.Id == h.MoleId);
                            State.Fx.Add(new TriGrabFx { Kind = TriGrabFxKind.MoleBonk, Pos = mole != null ? mole.Pos : h.Tip, Owner = h.Owner, LineIndex = mole != null ? mole.BonkLineIndex : 0 });
                        }
                        else if (h.End == TriGrabHookEnd.Range)
                            State.Fx.Add(new TriGrabFx { Kind = TriGrabFxKind.Range, Pos = h.Tip, Owner = h.Owner });
                    }
                }
                else if (h.State == TriGrabHookState.Back)
                {
                    var body = bodyPosOf(h.Owner);
                    if (TriGrabHook.StepBack(h, body, byId, dt))
                        Finish(h, body, tick, byId);
                }
                if (h.State == TriGrabHookState.Done) hooks.RemoveAt(i);
            }
        }

        void Finish(TriGrabHook h, Vector2 body, long tick, Dictionary<int, TriGrabCard> byId)
        {
            var p = State.Players[h.Owner];
            p.CooldownUntilTick = tick + TriGrabConfig.HookCooldownTicks;
            State.Version++;
            if (h.CardId < 0 || !byId.TryGetValue(h.CardId, out var card)) return;
            card.Gone = true;
            card.CarriedBy = null;
            if (card.Ok)
            {
                p.Score++;
                p.Correct++;
                _roundWon = true;
                State.Fx.Add(new TriGrabFx { Kind = TriGrabFxKind.Correct, Pos = body, Owner = h.Owner });
            }
            else
            {
                p.Score--;
                p.Wrong++;
                p.StunUntilTick = tick + TriGrabConfig.StunTicks;
                State.Fx.Add(new TriGrabFx { Kind = TriGrabFxKind.Wrong, Pos = body, Owner = h.Owner });
            }
        }

        // 라운드가 끝나면 남은 손과 끌려가던 카드는 점수 없이 사라진다.
        void EndLive(long tick)
        {
            State.Hooks.Clear();
            for (int i = 0; i < State.Cards.Count; i++)
                if (State.Cards[i].CarriedBy != null)
                {
                    State.Cards[i].CarriedBy = null;
                    State.Cards[i].Gone = true;
                }
            SetPhase(TriGrabPhase.Resolved, tick + TriGrabConfig.ResolvedTicks);
        }

        /// <summary>점수 높은 순. 같은 점수는 같은 등수(3,3,1 → 1,1,3).</summary>
        public IReadOnlyList<(string id, int place)> Placements()
        {
            var list = new List<(string id, int place)>();
            foreach (var id in State.PlayerOrder)
            {
                int s = State.Players[id].Score, better = 0;
                foreach (var o in State.PlayerOrder)
                    if (State.Players[o].Score > s) better++;
                list.Add((id, better + 1));
            }
            list.Sort((a, b) => a.place.CompareTo(b.place));
            return list;
        }
    }
}
