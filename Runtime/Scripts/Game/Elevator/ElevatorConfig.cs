namespace LOP.Elevator
{
    /// <summary>엘리베이터 정원 초과 모드의 상수. 한 틱은 0.02초(50 Hz).</summary>
    public static class ElevatorConfig
    {
        public const float TickSeconds = 0.02f;

        public const int CycleTicks = 600;
        public const int OpenTicks = 400;
        public const int TravelTicks = 200;
        public const int Car2OffsetTicks = 300;
        public const int WarnTicks = 75;
        public const int MatchTicks = 4500;
        public const int EndGraceTicks = 150;
        public const int FreezeTicks = 30;
        public const int MinFloor = 2;
        public const int MaxFloor = 7;
        public const int BoxTarget = 11;
        public const int BoxMinWeight = 1;
        public const int BoxMaxWeight = 5;
        public const int MinPlayersWithBots = 4;
        public const int Cars = 2;

        public const float PickupRadius = 1.0f;
        public const float SlowPerKg = 0.08f;
        public const float MoveSpeed = 4.8f;
        public const float NewBoxOnCarFloorChance = 0.75f;
        public const float RefloorChance = 0.35f;

        public static int CapacityFor(int players)
        {
            if (players <= 3) return 7;
            if (players <= 5) return 10;
            return 13;
        }

        public static float SpeedFactor(int carriedKg)
        {
            if (carriedKg <= 0) return 1f;
            return 1f - SlowPerKg * carriedKg;
        }
    }
}
