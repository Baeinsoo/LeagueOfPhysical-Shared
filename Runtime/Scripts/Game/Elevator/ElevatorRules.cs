using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator
{
    /// <summary>서버 게이트·클라 조작판·봇이 같이 쓰는 규칙.</summary>
    public static class ElevatorRules
    {
        /// <summary>이 틱에 못 걷나: 비틀 중이거나 닫힌 칸 안.</summary>
        public static bool MoveLocked(ElevatorPlayer p, Vector2 pos, long tick, long startTick)
        {
            if (tick < p.FreezeUntilTick) return true;
            int car = ElevatorLayout.CarAt(pos);
            return car >= 0 && ElevatorCycle.DoorClosed(car, tick, startTick);
        }

        /// <summary>입력 길이를 SpeedFactor(kg) 이하로 자르기만 한다. 이미 작으면 그대로.</summary>
        public static Vector2 ClampMove(Vector2 move, int carriedKg)
        {
            float max = ElevatorConfig.SpeedFactor(carriedKg);
            float len = move.Length();
            if (float.IsNaN(len) || float.IsInfinity(len)) return Vector2.Zero;
            if (!(len > max)) return move;
            return move / len * max;
        }

        public static bool CanGrab(ElevatorPlayer p, Vector2 pos, long tick, long startTick)
            => !MoveLocked(p, pos, tick, startTick);
    }
}
