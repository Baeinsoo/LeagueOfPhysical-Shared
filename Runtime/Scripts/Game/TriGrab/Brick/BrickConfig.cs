namespace LOP.TriGrab.Brick
{
    /// <summary>벽 허물기 규칙 값. 클·서가 같은 상수를 본다.</summary>
    public static class BrickConfig
    {
        public const float TickSeconds = 0.02f;
        public const int Height = 40;
        public const int StunTicks = 30;
        public const double CongruentRatio = 0.4;
        public const int SegmentMin = 6;
        public const int SegmentExtra = 3;
        public const int JunkEvery = 5;
        public const int JunkHp = 2;
        public const int JunkFlightTicks = 40;
        public const int EndAfterFirstFinishTicks = 500;
        public const int MatchCapTicks = 9000;
        public const int EndGraceTicks = 150;
        public const int MinPlayersWithBots = 4;
        /// <summary>서버에 늦게 닿은 쓸기를 몇 틱까지 쓴 틱 그대로 받아 주나(200 ms). 더 늦으면 버린다.</summary>
        public const int LateSwipeTicks = 10;
        public static readonly string[] JunkEmojis = { "🍌", "🧦", "🚽" };
    }
}
