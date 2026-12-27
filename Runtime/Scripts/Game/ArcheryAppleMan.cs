namespace LOP
{
    /// <summary>
    /// 머리에 사과를 인 스턴트 선수("사과맨") — 사과를 맞히면 큰 점수, 몸을 맞히면 벌점. 과녁 두 개(사과·몸)로 다룬다.
    /// 크기·점수·거리·머무는 시간은 데이터(종류 두 줄)가 정하고, 언제 몇 명이 어떤 걸음으로 나오는지는 여기서 정한다.
    /// </summary>
    public sealed class ArcheryAppleMan
    {
        public const string AppleCode = "AppleManApple";
        public const string BodyCode = "AppleManBody";

        /// <summary>라운드의 몇 번째 무리에 나오나(0부터). 황금 타임(마지막 셋)과 안 겹치는 자리다.</summary>
        public const int VolleyInRound = 2;

        /// <summary>이 인원부터 둘이 나온다(좌우 거울).</summary>
        public const int PlayersForTwo = 6;

        /// <summary>사과와 몸 사이의 빈틈(m). 두 판정이 겹치지 않아 "사과를 맞혔는데 벌점"이 안 생긴다.</summary>
        public const float GapM = 0.12f;

        //  자리 번호 — 이 무리에는 대박·금지물이 안 나오므로 그 자리(6·7)를 쓴다.
        public const int FirstAppleSlot = 6;

        public ArcheryTargetKind Apple { get; }
        public ArcheryTargetKind Body { get; }

        public ArcheryAppleMan(ArcheryTargetKind apple, ArcheryTargetKind body)
        {
            Apple = apple;
            Body = body;
        }

        public static int AppleSlot(int man) => FirstAppleSlot + man * 2;
        public static int BodySlot(int man) => AppleSlot(man) + 1;

        public static int CountFor(int players) => players >= PlayersForTwo ? 2 : 1;

        /// <summary>사과 중심이 몸 중심보다 얼마나 높은가(m).</summary>
        public float AppleRise => Body.Radius + GapM + Apple.Radius;

        /// <summary>걷는 빠르기(m/s). 라운드마다 걷기 → 종종걸음 → 외발자전거로 빨라진다.</summary>
        public static float SpeedAt(int round) => round <= 0 ? 1.2f : round == 1 ? 1.8f : 2.2f;

        /// <summary>그 무리에 사과맨이 나오나.</summary>
        public static bool AppearsAt(ArcheryCatapultSettings s, int volley)
            => volley >= 0 && volley < s.VolleyCount && volley % s.VolleysPerRound == VolleyInRound;
    }
}
