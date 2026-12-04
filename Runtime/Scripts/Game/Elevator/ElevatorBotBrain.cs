using System;
using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator
{
    /// <summary>봇 한 마리의 두뇌. 순수 계산이라 서버가 사람 입력과 같은 길로 넣어 준다.</summary>
    public sealed class ElevatorBotBrain
    {
        const float GrabRange = 0.63f;
        const int GrabRestTicks = 20;
        const long LastSecondTicks = 50;
        const float Arrive = 0.12f;
        const double NoticeChance = 0.032;
        const float WaitZ = 2.6f, ApproachZ = 3.0f, SeatZ = 5.6f, SeatSpacing = 0.63f;

        ElevatorRng _rng;
        long _nextGrabTick;
        // 정원이 모자란 걸 한 번 알아채면, 해결될 때까지 계속 안다.
        bool _aware;

        public ElevatorBotBrain(uint seed) { _rng = new ElevatorRng(seed); }

        public void Think(string botId, Vector2 pos, long tick, ElevatorMatchState s, out Vector2 move, out bool grab)
        {
            move = Vector2.Zero;
            grab = false;
            if (s.Phase != ElevatorPhase.Live || !s.Players.TryGetValue(botId, out var me)) return;
            if (ElevatorRules.MoveLocked(me, pos, tick, s.StartTick)) return;

            bool canGrab = tick >= _nextGrabTick;
            ElevatorBox held = me.CarriedBoxId >= 0 ? s.Box(me.CarriedBoxId) : null;
            if (held == null) ThinkEmptyHanded(pos, tick, s, canGrab, out move, out grab);
            else ThinkHolding(me, held, pos, tick, s, canGrab, out move, out grab);

            if (grab) _nextGrabTick = tick + GrabRestTicks;
        }

        void ThinkEmptyHanded(Vector2 pos, long tick, ElevatorMatchState s, bool canGrab, out Vector2 move, out bool grab)
        {
            move = Vector2.Zero;
            grab = false;
            _aware = false;

            ElevatorBox best = null;
            float bestScore = 0f, bestDist = 0f;
            foreach (var b in s.Boxes)
            {
                if (b.Held || !FloorHasOpenCar(s, b.Floor, tick)) continue;
                float d = Vector2.Distance(b.Pos, pos);
                float score = b.Weight / (d + 1.7f);
                if (best == null || score > bestScore) { best = b; bestScore = score; bestDist = d; }
            }
            if (best == null) return;
            if (bestDist < GrabRange) { grab = canGrab; return; }
            move = Toward(pos, best.Pos);
        }

        void ThinkHolding(ElevatorPlayer me, ElevatorBox held, Vector2 pos, long tick, ElevatorMatchState s, bool canGrab, out Vector2 move, out bool grab)
        {
            move = Vector2.Zero;
            grab = false;

            int c = CarOfFloor(s, held.Floor);
            if (c < 0) { grab = canGrab; _aware = false; return; }

            float centerX = ElevatorLayout.Car(c).CenterX;
            bool inside = ElevatorLayout.InCar(c, pos);
            long toClose = ElevatorCycle.TicksToClose(c, tick, s.StartTick);
            bool open = toClose >= 0;

            if (!open || (toClose < LastSecondTicks && !inside))
            {
                move = Toward(pos, new Vector2(centerX, WaitZ));
                return;
            }

            int remaining = s.Capacity - s.Cars[c].Load + (inside ? held.Weight : 0);
            if (remaining >= held.Weight) _aware = false;
            else if (!_aware && _rng.NextDouble() < NoticeChance) _aware = true;

            if (_aware)
            {
                if (inside) move = Toward(pos, new Vector2(centerX, WaitZ));
                else grab = canGrab;
                return;
            }

            if (!inside && Math.Abs(pos.X - centerX) > 0.5f)
            {
                move = Toward(pos, new Vector2(centerX, ApproachZ));
                return;
            }
            move = Toward(pos, new Vector2(centerX + (me.Seat % 4 - 1.5f) * SeatSpacing, SeatZ));
        }

        static bool FloorHasOpenCar(ElevatorMatchState s, int floor, long tick)
        {
            for (int c = 0; c < ElevatorConfig.Cars; c++)
                if (s.Cars[c].Floor == floor && ElevatorCycle.PhaseAt(c, tick, s.StartTick) == ElevatorCarPhase.Open) return true;
            return false;
        }

        static int CarOfFloor(ElevatorMatchState s, int floor)
        {
            for (int c = 0; c < ElevatorConfig.Cars; c++)
                if (s.Cars[c].Floor == floor) return c;
            return -1;
        }

        static Vector2 Toward(Vector2 from, Vector2 to)
        {
            var d = to - from;
            float len = d.Length();
            if (len <= Arrive) return Vector2.Zero;
            return d / len;
        }
    }
}
