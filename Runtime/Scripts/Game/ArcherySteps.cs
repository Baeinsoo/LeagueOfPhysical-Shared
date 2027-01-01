using System;
using System.Collections.Generic;

namespace LOP
{
    /// <summary>
    /// 절벽 양궁의 규칙. 두 발판 사이가 몇 칸 더 벌어질 수 있나가 곧 목숨이다 — 라운드마다 1등보다 못 쏜 점수만큼
    /// (최대 <see cref="MaxLoss"/>칸) 벌어지고, 다 벌어지면 바다에 빠진다. 숫자는 맵마다 데이터가 정한다.
    /// 벌어진 칸의 합은 <see cref="ArcheryScore.Lost"/>가 들고 스냅샷으로 간다. 클·서가 이 함수들을 같이 쓴다.
    /// </summary>
    public sealed class ArcherySteps
    {
        public const int TopPoints = 10;

        /// <summary>1등과의 점수 차이로 한 라운드에 잃는 칸의 최대. 10점 밀기와 막판 벌칙은 여기에 더해진다.</summary>
        public int MaxLoss { get; }

        /// <summary>누가 10점을 쏘면 못 쏜 사람이 더 잃는 칸.</summary>
        public int TenPush { get; }

        /// <summary>몇 번째 라운드(1부터)부터 막판인가. 0이면 막판이 없다.</summary>
        public int FinalFrom { get; }

        private readonly int startBase;
        private readonly int finalExtra;
        private readonly int soloTarget;

        /// <param name="finalExtra">막판 첫 라운드에 1등이 아니면 더 잃는 칸. 다음 라운드마다 이만큼씩 커진다.</param>
        /// <param name="soloTarget">혼자 하는 판이 견주는 점수 — 1등이 없어서 정해 둔 점수와 견준다.</param>
        public ArcherySteps(int startBase = 7, int maxLoss = 3, int tenPush = 0, int finalFrom = 0, int finalExtra = 0,
                            int soloTarget = TopPoints)
        {
            this.startBase = startBase;
            MaxLoss = maxLoss;
            TenPush = tenPush;
            FinalFrom = finalFrom;
            this.finalExtra = finalExtra;
            this.soloTarget = soloTarget;
        }

        /// <summary>시작할 때 남은 칸 수. 사람이 많을수록 1등 점수가 높아 더 빨리 깎이므로 더 준다.</summary>
        public int StartSteps(int playerCount) => startBase + Math.Max(2, playerCount);

        public int StepsLeft(int playerCount, int lost) => Math.Max(0, StartSteps(playerCount) - lost);

        public bool IsOut(int playerCount, int lost) => lost >= StartSteps(playerCount);

        /// <summary>이 라운드에 견줄 점수 — 가장 잘 쏜 사람의 점수.</summary>
        public int BestOf(IReadOnlyList<ArcheryRoundPlacement> placements, int playerCount)
        {
            if (playerCount <= 1)
            {
                return soloTarget;
            }
            int best = 0;
            for (int i = 0; i < placements.Count; i++)
            {
                best = Math.Max(best, placements[i].Points);
            }
            return best;
        }

        /// <summary>
        /// 누가 10점을 쏘면 10점을 못 쏜 사람이 더 잃는 칸. 아무도 못 쏘았으면 0이고, 여럿이 쏘아도 한 번만 더 잃는다.
        /// </summary>
        public int TenPushOf(IReadOnlyList<ArcheryRoundPlacement> placements, int playerCount)
        {
            if (playerCount <= 1)
            {
                return 0;
            }
            for (int i = 0; i < placements.Count; i++)
            {
                if (placements[i].Points >= TopPoints) { return TenPush; }
            }
            return 0;
        }

        /// <summary>막판에 1등이 아니면 더 잃는 칸(0부터 세는 라운드). 막판이 아니면 0.</summary>
        public int ExtraAt(int round)
            => FinalFrom > 0 && round + 1 >= FinalFrom ? (round + 2 - FinalFrom) * finalExtra : 0;

        /// <summary>그 라운드에 한 사람이 잃을 수 있는 가장 많은 칸.</summary>
        public int MostLossAt(int round) => MaxLoss + TenPush + ExtraAt(round);

        public int LossOf(int points, int best, int round, int tenPush = 0)
            => Math.Min(MaxLoss, Math.Max(0, best - points))
             + (points < best ? ExtraAt(round) : 0)
             + (points >= TopPoints ? 0 : tenPush);

        /// <summary>아슬아슬하게 버텼나 — 잃고도 한두 칸이 남았거나 한 번에 최대로 벌어졌다. 세트 결과가 한 명을 크게 비춘다.</summary>
        public bool IsCloseCall(int left, int loss) => left > 0 && loss > 0 && (left <= 2 || loss >= MaxLoss);

        /// <summary>다음 라운드 앞에 예고가 필요한가 — 처음으로 둘만 남았거나 다음부터 막판이다.</summary>
        public bool NeedsHeadsUp(int round, int aliveBefore, int aliveAfter)
            => aliveAfter > 1 && ((aliveAfter == 2 && aliveBefore > 2) || round + 2 == FinalFrom);
    }
}
