using System;

namespace LOP.TriGrab
{
    /// <summary>
    /// 원형 판 삼색 그랩 수치. 시안 단위 × 0.1 = 미터, 틱 0.02초.
    /// 맵(TriGrabMap.unity) 실측: 받침 반지름 4.6(원기둥 지름 9.2), 안쪽 울타리 중심 5.7(두께 0.4 → 면 5.5~5.9),
    /// 바깥 벽 중심 10.15(두께 0.5 → 안쪽 면 9.9), 바닥 반지름 10.5, 출발점 반지름 7.8.
    /// 스펙 값과 0.5 m 넘게 다르면 맵을 따른다(맵은 고치지 않는다).
    /// </summary>
    public static class TriGrabConfig
    {
        public const float TickSeconds = 0.02f;

        // 맵 실측: 안쪽 울타리 안쪽 면 5.5(스펙 6.0, 차이 0.5라 맵을 따름). 카드 벽 = 원판 - 1.0.
        public const float DiscRadius = 5.5f;
        public const float CardWallRadius = 4.5f;
        // 몸 중심이 걸을 수 있는 길: 울타리 바깥 면 5.9 + 몸 0.7 ~ 바깥 벽 안쪽 면 8.1 - 몸 0.7.
        // 폭 0.8 m는 V32 시안의 둘레길 폭과 같다. 맵의 벽은 9.9에 구워져 있어 TriGrabArenaFit이 불러온 뒤 안으로 옮긴다.
        public const float LaneMin = 6.6f;
        public const float LaneMax = 7.4f;
        public const float ArenaOuterRadius = 8.1f;

        public const float BodyRadius = 0.7f;
        // 시안은 0.35였으나 폰·에디터 화면에서 글자·그림이 안 읽혀 키웠다(12-02 사용자 판단).
        public const float CoinRadius = 0.45f;
        public const float CardBumpRadius = 0.64f;
        public const float HookSlack = 0.09f;
        /// <summary>시안(v32) 길이 단위 → 미터. 시안 카드 지름 한 변 78칸이 카드 벽 4.5 m.</summary>
        public const float FormationScale = 0.0577f;
        /// <summary>자리(몸이 서는 곳) 반지름. 구역 좌표의 원점.</summary>
        public const float SeatRadius = 6.43f;
        // 동전을 키우며 줄였다(0.37) — 0.45 동전과 0.37 원이면 4·8인 판에서 자리 배치가 자주 실패한다.
        /// <summary>카드 한 장이 자기 자리 좌표에서 그리는 작은 원의 반지름.</summary>
        public const float LoopRadius = 0.25f;
        public const float MoleRadius = 0.42f;
        // 둘레길 바깥(9.2)에서 반대편 카드 벽(4.5)까지 = 13.7 (스펙 12.5, 맵이 더 넓어 맵을 따름).
        public const float HookRange = 13.7f;
        public const float MoveSpeed = 7f;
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
