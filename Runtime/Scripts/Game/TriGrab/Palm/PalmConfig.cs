namespace LOP.TriGrab.Palm
{
    /// <summary>손바닥 수련 규칙 값. 클·서가 같은 상수를 본다.</summary>
    public static class PalmConfig
    {
        public const float TickSeconds = 0.02f;
        public const int Height = 40;
        /// <summary>틀렸을 때 멈춤(0.6초).</summary>
        public const int StunTicks = 30;
        /// <summary>마지막으로 틀린 제자에게서 이만큼 안에 또 틀렸을 때 멈춤(1.8초).</summary>
        public const int LongStunTicks = 90;
        public const int LongStunNear = 5;

        public const double ConflictRatio = 0.6;
        /// <summary>글자와 색이 다를 때, 쓰인 글자를 오답 보기로 넣을 확률.</summary>
        public const double DecoyRatio = 0.7;
        /// <summary>두 손바닥 다 정답이 아닌 문제의 비율.</summary>
        public const double NoneRatio = 0.25;
        /// <summary>오답 보기를 문제와 같은 색으로 칠할 확률.</summary>
        public const double WrongPaintedRatio = 0.55;
        /// <summary>정답 보기를 문제와 같은 색으로 칠할 확률.</summary>
        public const double RightPaintedRatio = 0.2;
        public const int MaxSameDir = 4;

        public const int EndAfterFirstFinishTicks = 500;
        public const int MatchCapTicks = 9000;
        public const int EndGraceTicks = 150;
        public const int MinPlayersWithBots = 4;
        /// <summary>서버에 늦게 닿은 쓸기를 몇 틱까지 받아 주나(200 ms).</summary>
        public const int LateSwipeTicks = 10;
    }

    /// <summary>쓸기 방향. 입력의 AimYaw(방향 × 90도)와 같은 번호다.</summary>
    public static class PalmDir
    {
        public const int Left = 0, Right = 1, Up = 2;
        public static bool IsValid(int dir) => dir == Left || dir == Right || dir == Up;
    }
}
