using System.Collections.Generic;

namespace LOP
{
    /// <summary>
    /// 절벽 양궁의 규칙. 두 발판 사이가 몇 칸 더 벌어질 수 있나가 곧 목숨이다 —
    /// 한 발마다 그 라운드 1등보다 못 쏜 점수만큼(최대 <see cref="MaxLossPerArrow"/>칸) 벌어지고, 다 벌어지면 바다에 빠진다.
    /// 벌어진 칸의 합은 <see cref="ArcheryScore.Lost"/>가 들고 스냅샷으로 간다. 클·서가 이 함수들을 같이 쓴다.
    /// </summary>
    public static class ArcherySteps
    {
        /// <summary>1등과의 점수 차이로 잃는 칸의 최대. 누가 10점을 쏘면 여기에 <see cref="TenPushOf"/>만큼 더해진다.</summary>
        public const int MaxLossPerArrow = 3;

        public const int TopPoints = 10;

        /// <summary>혼자 하는 판은 견줄 1등이 없어 10점과 견준다.</summary>
        public const int SoloTarget = TopPoints;

        /// <summary>시작할 때 남은 칸 수. 사람이 많을수록 1등 점수가 높아 더 빨리 깎이므로 더 준다(2명 9칸 ~ 8명 15칸).</summary>
        public static int StartSteps(int playerCount) => 7 + System.Math.Max(2, playerCount);

        public static int StepsLeft(int playerCount, int lost) => System.Math.Max(0, StartSteps(playerCount) - lost);

        public static bool IsOut(int playerCount, int lost) => lost >= StartSteps(playerCount);

        /// <summary>이 라운드에 견줄 점수 — 가장 잘 쏜 사람의 점수. 혼자 하는 판이면 10점.</summary>
        public static int BestOf(IReadOnlyList<ArcheryRoundPlacement> placements, int playerCount)
        {
            if (playerCount <= 1)
            {
                return SoloTarget;
            }
            int best = 0;
            for (int i = 0; i < placements.Count; i++)
            {
                best = System.Math.Max(best, placements[i].Points);
            }
            return best;
        }

        /// <summary>
        /// 누가 10점을 쏘면 10점을 못 쏜 사람이 더 잃는 칸. 아무도 못 쏘았으면 0이고, 여럿이 쏘아도 한 번만 더 잃는다.
        /// <paramref name="configured"/>는 데이터에 적힌 칸 수(<see cref="ArcheryConfig.TenPushSteps"/>).
        /// </summary>
        public static int TenPushOf(IReadOnlyList<ArcheryRoundPlacement> placements, int playerCount, int configured)
        {
            if (playerCount <= 1)
            {
                return 0;
            }
            for (int i = 0; i < placements.Count; i++)
            {
                if (placements[i].Points >= TopPoints) { return configured; }
            }
            return 0;
        }

        public static int LossOf(int points, int best, int tenPush = 0)
            => System.Math.Min(MaxLossPerArrow, System.Math.Max(0, best - points)) + (points >= TopPoints ? 0 : tenPush);
    }
}
