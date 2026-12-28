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
        public const int FullCharge = 6;
        public const int SmashFloors = 4;

        /// <summary>맞힌 뒤 이 안에 또 맞혀야 콤보가 안 식는다. 위로 갈수록, 콤보가 쌓일수록 짧아진다.</summary>
        public const int FuseStartTicks = 95, FuseEndTicks = 75;
        /// <summary>처음 한 번 채운 뒤부터, 콤보 하나마다 식는 시간이 이만큼 준다(틱의 절반 단위). 아무리 쌓여도 <see cref="FuseMinTicks"/>보다 짧아지지 않는다.</summary>
        public const int FuseHalfTicksPerCombo = 7;
        public const int FuseMinTicks = 40;
        /// <summary>네 층을 깬 뒤, 큰 장독을 깬 뒤에 더 주는 시간. 깨지는 장면이 지나가고 연타하던 손이 멈춰야 읽을 수 있다.</summary>
        public const int MegaRestTicks = 18, BigRestTicks = 40;
        /// <summary>문제가 한 단계 어려워지는 첫 층에서 더 주는 읽을 시간.</summary>
        public const int LevelUpTicks = 75;

        public const int HitLockTicks = 6;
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

        /// <summary>맞힌 뒤 콤보가 식기까지. 위층일수록, 콤보가 높을수록 짧다 — 잘하는 사람일수록 서둘러야 한다. 처음 채울 때는 안 깎아 천천히 읽어도 한 번은 터뜨린다.</summary>
        public static int FuseTicks(int idx, int combo) => System.Math.Max(FuseMinTicks,
            FuseStartTicks - (FuseStartTicks - FuseEndTicks) * idx / Height - FuseHalfTicksPerCombo * System.Math.Max(0, combo - FullCharge) / 2);
    }
}
