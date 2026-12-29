namespace LOP.TriGrab.Brick
{
    /// <summary>장독 와장창(맵 24) 규칙 값. 클·서가 같은 상수를 본다.</summary>
    public static class BrickConfig
    {
        public const float TickSeconds = 0.02f;
        public const int Height = 60;
        /// <summary>빨강·노랑·파랑·초록·하양.</summary>
        public const int ColorCount = 5;

        /// <summary>틀리면 0.9초, 세 번 맞히기 전에 또 틀리면 1.8초 — 막 치기가 읽는 것보다 느려지게.</summary>
        public const int StunTicks = 45, LongStunTicks = 90;
        public const int ForgiveHits = 3;

        /// <summary>빠르게 이만큼 맞히면 다음 한 방에 <see cref="SmashFloors"/>층이 깨진다.</summary>
        public const int FullCharge = 4;
        public const int SmashFloors = 4;

        /// <summary>네 층을 한 번 터뜨리기까지의 콤보(별 넷 + 터뜨리는 한 방).</summary>
        public const int CombosPerMega = FullCharge + 1;
        /// <summary>맞힌 뒤 이 안에 또 맞혀야 콤보가 안 식는다. 콤보를 이은 채 네 층을 터뜨릴 때마다 한 칸씩 짧아진다.</summary>
        static readonly int[] FuseByStage = { 90, 62, 48, 40, 36, 32 };
        /// <summary>네 층을 깬 뒤, 큰 장독을 깬 뒤에 더 주는 시간. 깨지는 장면이 지나가고 연타하던 손이 멈춰야 읽을 수 있다.</summary>
        public const int MegaRestTicks = 44, BigRestTicks = 40;
        /// <summary>문제가 한 단계 어려워지는 첫 층에서 더 주는 읽을 시간.</summary>
        public const int LevelUpTicks = 75;

        public const int HitLockTicks = 6;
        /// <summary>네 층을 터뜨린 뒤 못 치는 시간(0.6초). 터지는 장면을 볼 틈이고, 그동안 콤보도 안 식는다. 봇도 같이 쉰다.</summary>
        public const int MegaLockTicks = 30;
        public const int BigHits = 16;
        /// <summary>큰 장독을 치는 가장 짧은 간격. 자동 연타를 막는다.</summary>
        public const int BigHitGapTicks = 3;
        public const int BigBreakLockTicks = 18;
        /// <summary>한 번에 네 층을 깰 힘이 큰 장독에 걸려 남으면, 남은 한 층마다 큰 장독을 이만큼 친 것으로 친다.</summary>
        public const int BigHitsPerSpareFloor = 2;

        public const int EndAfterFirstFinishTicks = 500;
        public const int MatchCapTicks = 9000;
        public const int EndGraceTicks = 150;
        public const int MinPlayersWithBots = 4;
        /// <summary>서버에 늦게 닿은 입력을 몇 틱까지 받아 주나(200 ms). 더 늦으면 버린다.</summary>
        public const int LateSwipeTicks = 10;
        /// <summary>출발 뒤 입장 연출이 도는 틱(2.6초). 이 동안은 쳐도 받지 않는다.</summary>
        public const int IntroTicks = 130;

        /// <summary>판을 여는 틱 = 출발 틱 + 입장 연출. 출발 틱을 아직 모르면(long.MaxValue) 넘치지 않고 그대로 MaxValue.</summary>
        public static long MatchStartTick(long gameplayStartTick) =>
            gameplayStartTick >= long.MaxValue - IntroTicks ? long.MaxValue : gameplayStartTick + IntroTicks;

        public static bool IsBigFloor(int idx) => idx == 20 || idx == 43;

        /// <summary>0 글자와 색이 같다, 1 글자와 색이 다르다, 2 보기 글씨에도 속임 색.</summary>
        public static int LevelAt(int idx) => idx < 2 ? 0 : idx < 5 ? 1 : 2;

        /// <summary>이 콤보에서 네 층을 몇 번 터뜨렸나. 충전은 콤보와 함께 오르고 함께 0이 되므로 콤보만으로 안다.</summary>
        public static int FuseStage(int combo) => System.Math.Max(0, combo) / CombosPerMega;

        /// <summary>맞힌 뒤 콤보가 식기까지. 처음 터뜨릴 때까지는 넉넉해 천천히 읽어도 한 번은 터뜨린다.</summary>
        public static int FuseTicks(int combo) => FuseByStage[System.Math.Min(FuseStage(combo), FuseByStage.Length - 1)];
    }
}
