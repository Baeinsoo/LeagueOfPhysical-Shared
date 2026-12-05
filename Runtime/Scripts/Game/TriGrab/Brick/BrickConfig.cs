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
        /// <summary>방해 상자 보내기 켜짐 여부. 꺼도 연속 수(Streak)는 그대로 올라가 HUD 콤보가 쓴다.</summary>
        public const bool JunkEnabled = false;
        public const int JunkEvery = 5;
        public const int JunkHp = 2;
        public const int JunkFlightTicks = 40;
        public const int EndAfterFirstFinishTicks = 500;
        public const int MatchCapTicks = 9000;
        public const int EndGraceTicks = 150;
        public const int MinPlayersWithBots = 4;
        /// <summary>서버에 늦게 닿은 쓸기를 몇 틱까지 쓴 틱 그대로 받아 주나(200 ms). 더 늦으면 버린다.</summary>
        public const int LateSwipeTicks = 10;
        /// <summary>출발 뒤 입장 연출이 도는 틱(2.6초). 이 동안은 쓸어도 받지 않는다.</summary>
        public const int IntroTicks = 130;
        /// <summary>판을 여는 틱 = 출발 틱 + 입장 연출. 서버와 클라 예측이 같은 값을 본다. 출발 틱을 아직 모르면(long.MaxValue) 넘치지 않고 그대로 MaxValue.</summary>
        public static long MatchStartTick(long gameplayStartTick) =>
            gameplayStartTick >= long.MaxValue - IntroTicks ? long.MaxValue : gameplayStartTick + IntroTicks;
        public static readonly string[] JunkEmojis = { "🍌", "🧦", "🚽" };
    }
}
