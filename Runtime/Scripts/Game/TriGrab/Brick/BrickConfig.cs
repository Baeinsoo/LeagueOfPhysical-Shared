namespace LOP.TriGrab.Brick
{
    /// <summary>장독 와장창(맵 24) 규칙 값. 클·서가 같은 상수를 본다.</summary>
    public static class BrickConfig
    {
        public const float TickSeconds = 0.02f;
        public const int Height = 60;
        /// <summary>빨강·노랑·파랑·초록·하양.</summary>
        public const int ColorCount = 5;
        /// <summary>가끔 튀어나오는 색: 주황·보라·분홍. 번호는 <see cref="ColorCount"/>부터.</summary>
        public const int RareColorCount = 3;

        /// <summary>틀리면 0.9초, 세 번 맞히기 전에 또 틀리면 2.2초 — 막 치기가 읽는 것보다 느려지게.</summary>
        public const int StunTicks = 45, LongStunTicks = 110;
        public const int ForgiveHits = 3;

        /// <summary>처음 터뜨리려면 모아야 하는 별. 콤보를 이은 채 터뜨릴 때마다 하나씩 늘어 <see cref="MaxCharge"/>까지.</summary>
        public const int FullCharge = 4;
        public const int MaxCharge = 6;
        /// <summary>
        /// 콤보를 이은 채 터뜨린 횟수마다 한 번에 깨지는 층. 오래 이은 보상이 작거나 그때의 시간이 너무 짧으면
        /// 콤보를 일부러 끊고 쉬운 첫 단계로 돌아가는 것이 이득이 된다 — <see cref="FuseTable"/>과 함께만 고친다.
        /// </summary>
        static readonly int[] FloorsByStage = { 2, 4, 6 };
        public const int MaxSmashFloors = 6;

        /// <summary>
        /// 맞힌 뒤 이 안에 또 맞혀야 콤보가 안 식는다. [콤보를 이은 채 터뜨린 횟수][모은 별 - 1]
        /// 별이 찰수록 짧아지고, 터뜨리면 조금 풀린다.
        /// </summary>
        static readonly int[][] FuseTable =
        {
            new[] { 80, 72, 64, 57 },
            new[] { 75, 68, 61, 55, 49 },
            new[] { 72, 66, 60, 55, 50, 45 },
            new[] { 69, 63, 57, 52, 47, 42 },
            new[] { 65, 59, 54, 49, 44, 39 },
        };
        /// <summary>여러 층을 터뜨린 뒤, 큰 장독을 깬 뒤에 더 주는 시간. 깨지는 장면이 지나가고 연타하던 손이 멈춰야 읽을 수 있다. 클라에서 다음 글자가 뜨는 때와 함께만 고친다.</summary>
        public const int MegaRestTicks = 16, BigRestTicks = 18;
        /// <summary>문제가 한 단계 어려워지는 첫 층에서 더 주는 읽을 시간.</summary>
        public const int LevelUpTicks = 75;

        public const int HitLockTicks = 6;
        public const int BigHits = 16;
        /// <summary>큰 장독을 치는 가장 짧은 간격. 자동 연타를 막는다.</summary>
        public const int BigHitGapTicks = 3;
        /// <summary>큰 장독을 깬 뒤 이만큼은 못 친다. 다음 글자가 내려앉을 때쯤 풀린다 — 더 길면 보이는데 안 쳐진다.</summary>
        public const int BigBreakLockTicks = 12;
        /// <summary>한 번에 여러 층을 깰 힘이 큰 장독에 걸려 남으면, 남은 한 층마다 큰 장독을 이만큼 친 것으로 친다.</summary>
        public const int BigHitsPerSpareFloor = 4;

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

        /// <summary>이 콤보에서 몇 번 터뜨렸나. 별은 콤보와 함께 오르고 함께 0이 되므로 콤보만으로 안다.</summary>
        public static int FuseStage(int combo) => Split(combo, out _);

        /// <summary>이 콤보에서 별을 몇 개 모아야 터지나.</summary>
        public static int StarsAt(int combo) => StarsOfStage(FuseStage(combo));

        /// <summary>이 콤보에서 별이 다 찼을 때 한 번에 몇 층이 깨지나.</summary>
        public static int SmashFloorsAt(int combo) => FloorsByStage[System.Math.Min(FuseStage(combo), FloorsByStage.Length - 1)];

        /// <summary>맞힌 뒤 콤보가 식기까지.</summary>
        public static int FuseTicks(int combo)
        {
            int stage = Split(combo, out int stars);
            return FuseTable[System.Math.Min(stage, FuseTable.Length - 1)][System.Math.Max(0, stars - 1)];
        }

        static int StarsOfStage(int stage) => System.Math.Min(MaxCharge, FullCharge + stage);

        // 한 단계 = 별을 다 모으는 콤보 + 터뜨리는 한 방.
        static int Split(int combo, out int stars)
        {
            int stage = 0;
            stars = System.Math.Max(0, combo);
            for (int need; stars >= (need = StarsOfStage(stage) + 1); stage++) stars -= need;
            return stage;
        }
    }
}
