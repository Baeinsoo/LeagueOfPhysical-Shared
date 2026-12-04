namespace LOP.Elevator
{
    public enum ElevatorCarPhase { Arriving = 0, Open = 1, Closed = 2 }

    /// <summary>문 주기. (차 번호, 틱, 판 시작 틱)만 넣으면 답이 나오는 식이라 클라·서버가 따로 계산해도 같다.</summary>
    public static class ElevatorCycle
    {
        public static int OffsetTicks(int car) => car == 0 ? 0 : ElevatorConfig.Car2OffsetTicks;

        public static ElevatorCarPhase PhaseAt(int car, long tick, long startTick)
        {
            if (tick < startTick || tick >= startTick + ElevatorConfig.MatchTicks) return ElevatorCarPhase.Closed;
            long t = tick - startTick - OffsetTicks(car);
            if (t < 0) return ElevatorCarPhase.Arriving;
            if (!Opens(car, (int)(t / ElevatorConfig.CycleTicks), startTick)) return ElevatorCarPhase.Arriving;
            return t % ElevatorConfig.CycleTicks < ElevatorConfig.OpenTicks ? ElevatorCarPhase.Open : ElevatorCarPhase.Closed;
        }

        /// <summary>
        /// 이 주기에 문이 열리나. 닫힘 틱이 판 끝(포함) 이후면 열지 않는다 — 타도 출발이 없는 칸에 짐 든 사람을 태우지 않게.
        /// 열리지 않는 주기엔 칸이 "곧 도착"으로 남는다.
        /// </summary>
        public static bool Opens(int car, int cycle, long startTick)
            => CloseTick(car, cycle, startTick) < startTick + ElevatorConfig.MatchTicks;

        public static int CycleAt(int car, long tick, long startTick)
        {
            long t = tick - startTick - OffsetTicks(car);
            if (t < 0) return -1;
            return (int)(t / ElevatorConfig.CycleTicks);
        }

        public static long OpenTick(int car, int cycle, long startTick)
            => startTick + OffsetTicks(car) + (long)ElevatorConfig.CycleTicks * cycle;

        public static long CloseTick(int car, int cycle, long startTick)
            => OpenTick(car, cycle, startTick) + ElevatorConfig.OpenTicks;

        /// <summary>열림일 때만 의미가 있다. 아니면 -1.</summary>
        public static long TicksToClose(int car, long tick, long startTick)
        {
            if (PhaseAt(car, tick, startTick) != ElevatorCarPhase.Open) return -1;
            return CloseTick(car, CycleAt(car, tick, startTick), startTick) - tick;
        }

        public static bool DoorClosed(int car, long tick, long startTick)
            => PhaseAt(car, tick, startTick) != ElevatorCarPhase.Open;
    }
}
