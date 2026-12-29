using System.Collections.Generic;

namespace LOP
{
    /// <summary>
    /// 물풍선 양궁의 규칙. 머리 위 바늘이 물풍선에서 몇 칸 떨어져 있나가 곧 목숨이다 —
    /// 한 발마다 그 라운드 1등보다 못 쏜 점수만큼(최대 <see cref="MaxLossPerArrow"/>칸) 내려오고, 닿으면 탈락이다.
    /// 내려온 칸의 합은 <see cref="ArcheryScore.Lost"/>가 들고 스냅샷으로 간다. 클·서가 이 함수들을 같이 쓴다.
    /// </summary>
    public static class ArcheryNeedle
    {
        public const int MaxLossPerArrow = 3;

        /// <summary>혼자 하는 판은 견줄 1등이 없어 10점과 견준다.</summary>
        public const int SoloTarget = 10;

        /// <summary>시작할 때 바늘까지의 칸 수. 사람이 많을수록 1등 점수가 높아 더 빨리 깎이므로 더 준다(2명 9칸 ~ 8명 15칸).</summary>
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

        public static int LossOf(int points, int best)
            => System.Math.Min(MaxLossPerArrow, System.Math.Max(0, best - points));
    }
}
