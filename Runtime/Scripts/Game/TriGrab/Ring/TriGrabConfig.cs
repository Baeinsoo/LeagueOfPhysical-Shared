using System;

namespace LOP.TriGrab
{
    /// <summary>
    /// 트랙 판 삼색 그랩 수치. 틱 0.02초. 판의 모양(트랙 기하)은 <see cref="TriGrabTrack"/>에 있다.
    /// 맵(TriGrabMap.unity)은 원형으로 구워져 있어 <see cref="TriGrabArenaFit"/>이 원형 조각을 끄고 트랙 벽을 코드로 짓는다.
    /// </summary>
    public static class TriGrabConfig
    {
        public const float TickSeconds = 0.02f;

        /// <summary>울타리 두께. 필드(잔디) 가장자리 = 울타리 바깥 면 − 두께.</summary>
        public const float FenceThickness = TriGrabTrack.FenceThickness;
        public const float FieldRadius = TriGrabTrack.Field;
        public const float CardWallRadius = TriGrabTrack.CardWall;
        // 몸 중심이 걸을 수 있는 길: 울타리 바깥 면 + 몸 ~ 바깥 벽 안쪽 면 − 몸 (폭 0.8 m, V32와 같다).
        public const float LaneMin = TriGrabTrack.Seat - 0.4f;
        public const float LaneMax = TriGrabTrack.Seat + 0.4f;
        public const float ArenaOuterRadius = TriGrabTrack.WallInner;

        public const float BodyRadius = 0.7f;
        // 시안은 0.35였으나 폰·에디터 화면에서 글자·그림이 안 읽혀 키웠다(12-02 사용자 판단).
        public const float CoinRadius = 0.45f;
        public const float CardBumpRadius = 0.64f;
        public const float HookSlack = 0.09f;
        /// <summary>시안(v32) 길이 단위 → 미터. 시안 카드 지름 한 변 78칸이 카드 벽 4.5 m.</summary>
        public const float FormationScale = 0.0577f;
        // 동전을 키우며 줄였다(0.37) — 0.45 동전과 0.37 원이면 4·8인 판에서 자리 배치가 자주 실패한다.
        /// <summary>카드 한 장이 자기 자리 좌표에서 그리는 작은 원의 반지름.</summary>
        public const float LoopRadius = 0.25f;
        public const float MoleRadius = 0.42f;
        // 길 바깥(바깥 벽 안쪽 면)에서 반대편 카드 벽까지, 트랙 짧은 폭 기준(자리에서 반대편 카드 벽보다 넉넉하다).
        public const float HookRange = TriGrabTrack.WallInner + TriGrabTrack.CardWall;
        public const float MoveSpeed = 7f;
        /// <summary>대형이 트랙을 따라 미끄러지는 가장 빠른 속도(m/s) — 시안 (0.22..0.42) × SEAT × 0.55의 위쪽 끝.</summary>
        public const float MaxSlideSpeed = 0.42f * TriGrabTrack.Seat * 0.55f;
        public const float HookOutSpeed = 36f;
        public const float HookBackSpeed = 26f;
        public const float CardSpeed = 1.4f;

        public const int AskTicks = 50;
        public const int LiveLimitTicks = 250;
        public const int ResolvedTicks = 23;
        public const int TotalRounds = 25;

        public const int CardsOnDisc = 7;
        public const int RefillTicks = 18;
        public const int PopTicks = 15;

        public const int StunTicks = 50;
        public const int HookCooldownTicks = 8;

        public const int MinPlayersWithBots = 4;
        /// <summary>모든 라운드가 시간 상한까지 가는 길이 + 여유 500틱.</summary>
        public const int MatchCapTicks = TotalRounds * (AskTicks + LiveLimitTicks + ResolvedTicks) + 500;
        public const int EndGraceTicks = 150;

        /// <summary>한 라운드에 낼 정답 카드 수.</summary>
        public static int QuotaFor(int players) => (int)Math.Round((2 + players * 1.25) * 0.9);
    }
}
