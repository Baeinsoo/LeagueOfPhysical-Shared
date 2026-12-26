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

        //  앞 10명에서 규칙을 익히고, 뒤로 갈수록 글자에 더 많이 속는다.
        static readonly PalmLevel Easy = new PalmLevel(0.50, 0.60, 0.20, 0.40);
        static readonly PalmLevel Middle = new PalmLevel(0.70, 0.75, 0.28, 0.60);
        static readonly PalmLevel Hard = new PalmLevel(0.85, 0.90, 0.33, 0.75);
        public const int MiddleFrom = 10, HardFrom = 25;

        /// <summary>몇 번째 제자(0부터)의 문제가 얼마나 어려운가.</summary>
        public static PalmLevel LevelOf(int idx) => idx < MiddleFrom ? Easy : idx < HardFrom ? Middle : Hard;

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

    /// <summary>문제 난이도 — 모두 확률이다.</summary>
    public readonly struct PalmLevel
    {
        /// <summary>글자와 칠해진 색이 다를 확률.</summary>
        public readonly double Conflict;
        /// <summary>글자와 색이 다를 때, 쓰인 글자를 오답 보기로 넣을 확률.</summary>
        public readonly double Decoy;
        /// <summary>두 손바닥 다 정답이 아닐 확률.</summary>
        public readonly double None;
        /// <summary>오답 보기를 문제와 같은 색으로 칠할 확률.</summary>
        public readonly double WrongPainted;

        public PalmLevel(double conflict, double decoy, double none, double wrongPainted)
        {
            Conflict = conflict; Decoy = decoy; None = none; WrongPainted = wrongPainted;
        }
    }

    /// <summary>쓸기 방향. 입력의 AimYaw(방향 × 90도)와 같은 번호다.</summary>
    public static class PalmDir
    {
        public const int Left = 0, Right = 1, Up = 2;
        public static bool IsValid(int dir) => dir == Left || dir == Right || dir == Up;
    }
}
