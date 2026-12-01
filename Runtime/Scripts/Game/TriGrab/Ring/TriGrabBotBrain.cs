using System;
using System.Numerics;

namespace LOP.TriGrab
{
    /// <summary>
    /// 봇 한 마리의 두뇌(시안 botThink, 실력 "보통"). 목표·쉬는 시간·옆걸음 방향을 직접 들고 있으니 봇마다 하나씩 만든다.
    /// 카드는 대형 식으로 움직이므로 손이 닿을 때쯤의 자리를 식으로 앞질러 겨눈다.
    /// </summary>
    public sealed class TriGrabBotBrain
    {
        /// <summary>잡기가 시작된 뒤 카드를 알아보는 데 걸리는 틱(0.5초).</summary>
        const int SeeTicks = 25;
        const int RestMaxTicks = 15;
        const float TrapChance = 0.18f;
        const float AimErrorDegrees = 4f;
        const float RangeFactor = 0.9f;
        const float LaneMargin = 0.5f;
        const float StrafeFlipSeconds = 1.2f;
        const float AroundAngle = 0.9f;

        readonly Random _rng;
        int _rest;
        TriGrabCard _target;
        int _side;
        int _strafeTicks;
        int _round = -1;

        public TriGrabBotBrain(int seed) { _rng = new Random(seed); }

        public void Think(string id, Vector2 pos, long tick, TriGrabMatchState s, out Vector2 move, out float? fireYawDegrees)
        {
            move = Vector2.Zero;
            fireYawDegrees = null;
            if (s.Phase != TriGrabPhase.Live) return;

            if (s.Round != _round)
            {
                _round = s.Round;
                _target = null;
                _rest = 0;
                _strafeTicks = 0;
            }
            if (tick - s.LiveStartTick < SeeTicks) return;
            if (_rest > 0) { _rest--; return; }

            if (_target == null || !Takeable(_target))
            {
                PickTarget(pos, s);
                return;
            }

            var c = _target;
            var q = Lead(c, pos, tick, s);
            if (Vector2.Distance(pos, q) > TriGrabConfig.HookRange * RangeFactor)
            {
                move = WalkAround(pos, q);
                return;
            }

            if (!CanFire(id, tick, s)) return;

            var toQ = q - pos;
            float qd = toQ.Length();
            if (qd < 1e-4f) return;
            var u = toQ / qd;

            if (Blocked(c, pos, u, qd, tick, s))
            {
                if (_side == 0) _side = _rng.Next(2) == 0 ? 1 : -1;
                _strafeTicks++;
                if (_strafeTicks > Ticks(StrafeFlipSeconds)) { _side = -_side; _strafeTicks = 0; }
                move = Tangent(pos) * _side;
                return;
            }

            float jitter = ((float)_rng.NextDouble() - 0.5f) * 2f * AimErrorDegrees;
            fireYawDegrees = TriGrabMath.YawFromDir(u) + jitter;
            _target = null;
            _rest = _rng.Next(RestMaxTicks + 1);
        }

        // 정답을 노리되 18%는 함정에 성급히 손이 나간다.
        void PickTarget(Vector2 pos, TriGrabMatchState s)
        {
            TriGrabCard best = null, bestTrap = null;
            float bestD = float.MaxValue, bestTrapD = float.MaxValue;
            for (int i = 0; i < s.Cards.Count; i++)
            {
                var c = s.Cards[i];
                if (!Takeable(c)) continue;
                float d = Vector2.Distance(pos, c.Pos);
                if (c.Ok) { if (d < bestD) { bestD = d; best = c; } }
                else if (TriGrabCards.IsTrap(TriGrabCards.FaceOf(c), s.Rule) && d < bestTrapD) { bestTrapD = d; bestTrap = c; }
            }
            bool slip = _rng.NextDouble() < TrapChance;
            _target = slip && bestTrap != null ? bestTrap : best;
            if (_target != null) _rest = _rng.Next(RestMaxTicks + 1);
        }

        // 이미 사라졌거나 누가 끌고 가는 카드는 노리지 않는다.
        static bool Takeable(TriGrabCard c) => !c.Gone && c.CarriedBy == null;

        static bool CanFire(string id, long tick, TriGrabMatchState s)
        {
            if (s.Players.TryGetValue(id, out var p) && (tick < p.StunUntilTick || tick < p.CooldownUntilTick)) return false;
            for (int i = 0; i < s.Hooks.Count; i++)
                if (s.Hooks[i].Owner == id) return false;
            return true;
        }

        // 손이 닿을 틱의 카드 자리를 대형 식으로 구한다(손 속도로 거리를 나눈 시간, 몇 번 되풀이해 수렴).
        static Vector2 Lead(TriGrabCard c, Vector2 pos, long tick, TriGrabMatchState s)
        {
            if (s.SeatCount <= 0) return c.Pos;
            var q = c.Pos;
            for (int k = 0; k < 3; k++)
            {
                float flight = Math.Min(Vector2.Distance(q, pos), TriGrabConfig.HookRange) / TriGrabConfig.HookOutSpeed;
                double arrive = tick + flight / TriGrabConfig.TickSeconds;
                q = TriGrabFormation.Pos(c, s.SeatCount, s.FormOmega, s.RoundStartTick, arrive);
            }
            return q;
        }

        // 손이 날아가는 동안 다른 카드가 손길(흔들림 폭 포함)에 걸리는지. 카드가 지나갈 때쯤의 자리를 식으로 구한다.
        static bool Blocked(TriGrabCard target, Vector2 pos, Vector2 u, float len, long tick, TriGrabMatchState s)
        {
            float reach = TriGrabConfig.CoinRadius + TriGrabConfig.HookSlack;
            float spread = (float)Math.Tan(AimErrorDegrees * Math.PI / 180.0);
            for (int i = 0; i < s.Cards.Count; i++)
            {
                var o = s.Cards[i];
                if (o == target || !Takeable(o)) continue;
                var p = o.Pos;
                for (int k = 0; k < 2 && s.SeatCount > 0; k++)
                {
                    float along0 = Math.Max(0f, Vector2.Dot(p - pos, u));
                    double pass = tick + along0 / TriGrabConfig.HookOutSpeed / TriGrabConfig.TickSeconds;
                    p = TriGrabFormation.Pos(o, s.SeatCount, s.FormOmega, s.RoundStartTick, pass);
                }
                var rel = p - pos;
                float along = Vector2.Dot(rel, u);
                if (along <= 0f || along > len + reach) continue;
                float side = Math.Abs(rel.X * u.Y - rel.Y * u.X);
                if (side < reach + along * spread) return true;
            }
            return false;
        }

        static Vector2 Tangent(Vector2 pos)
        {
            float pa = (float)Math.Atan2(pos.Y, pos.X);
            return new Vector2(-(float)Math.Sin(pa), (float)Math.Cos(pa));
        }

        static int Ticks(float seconds) => (int)Math.Round(seconds / TriGrabConfig.TickSeconds);

        // 카드 쪽 각도가 크게 다르면 둘레길을 따라 돌고, 가까워지면 둘레길 안쪽 가장자리의 카드 앞으로 곧장 간다.
        static Vector2 WalkAround(Vector2 pos, Vector2 cardPos)
        {
            float lane = TriGrabConfig.LaneMin + LaneMargin;
            float ca = (float)Math.Atan2(cardPos.Y, cardPos.X), pa = (float)Math.Atan2(pos.Y, pos.X);
            float df = WrapAngle(ca - pa);
            if (Math.Abs(df) > AroundAngle)
            {
                float sign = df >= 0f ? 1f : -1f;
                float rad = Math.Max(-1f, Math.Min(1f, (lane - pos.Length()) / 0.8f));
                var radial = new Vector2((float)Math.Cos(pa), (float)Math.Sin(pa));
                return Limit(Tangent(pos) * sign + radial * rad);
            }
            var goal = new Vector2((float)Math.Cos(ca), (float)Math.Sin(ca)) * lane;
            return Limit((goal - pos) / 0.5f);
        }

        static Vector2 Limit(Vector2 v)
        {
            float l = v.Length();
            return l > 1f ? v / l : v;
        }

        static float WrapAngle(float a)
        {
            const float TwoPi = (float)(Math.PI * 2.0);
            while (a > Math.PI) a -= TwoPi;
            while (a < -Math.PI) a += TwoPi;
            return a;
        }
    }
}
