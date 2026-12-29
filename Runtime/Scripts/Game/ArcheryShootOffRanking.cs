using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>한 라운드에서 한 사수가 남긴 결과. 거리·좌표는 미터다.</summary>
    public readonly struct ArcheryRoundShot
    {
        public readonly string ShooterId;
        public readonly bool Hit;
        public readonly Vector2 FaceOffset;
        public readonly float Distance;

        /// <summary>과녁 띠 점수(0~10). 못 맞혔으면 0.</summary>
        public readonly int Points;

        public ArcheryRoundShot(string shooterId, bool hit, Vector2 faceOffset, float distance, int points)
        {
            ShooterId = shooterId;
            Hit = hit;
            FaceOffset = faceOffset;
            Distance = distance;
            Points = points;
        }
    }

    /// <summary>순위가 매겨진 결과. <see cref="Rank"/>는 0이 1등이다.</summary>
    public readonly struct ArcheryRoundPlacement
    {
        public readonly string ShooterId;
        public readonly bool Hit;
        public readonly Vector2 FaceOffset;
        public readonly float Distance;
        public readonly int Rank;
        public readonly int Points;

        public ArcheryRoundPlacement(string shooterId, bool hit, Vector2 faceOffset, float distance,
                                     int rank, int points)
        {
            ShooterId = shooterId;
            Hit = hit;
            FaceOffset = faceOffset;
            Distance = distance;
            Rank = rank;
            Points = points;
        }
    }

    /// <summary>
    /// 한 라운드의 순위. 가운데에 가까운 순서이고, 못 맞힌 사람은 맞힌 사람 모두의 뒤에서 공동 꼴찌다.
    /// 점수는 과녁에 적힌 그대로다 — 바늘이 얼마나 내려오나는 <see cref="ArcheryNeedle"/>이 이 점수로 정한다.
    /// </summary>
    public static class ArcheryShootOffRanking
    {
        public static List<ArcheryRoundPlacement> Rank(IReadOnlyList<ArcheryRoundShot> shots)
        {
            var sorted = new List<ArcheryRoundShot>(shots);
            //  결과 순서가 입력 순서(엔티티 순회)에 기대지 않게 id로 끝까지 가른다.
            sorted.Sort((a, b) =>
            {
                if (a.Hit != b.Hit)
                {
                    return a.Hit ? -1 : 1;
                }
                int byDistance = a.Hit ? a.Distance.CompareTo(b.Distance) : 0;
                return byDistance != 0 ? byDistance : string.CompareOrdinal(a.ShooterId, b.ShooterId);
            });

            int count = sorted.Count;
            var result = new List<ArcheryRoundPlacement>(count);
            for (int i = 0; i < count; i++)
            {
                var shot = sorted[i];
                int rank;
                if (shot.Hit)
                {
                    //  공동 순위: 나보다 확실히 가까운 사람 수가 내 순위다.
                    rank = 0;
                    while (rank < i && sorted[rank].Distance < shot.Distance)
                    {
                        rank++;
                    }
                }
                else
                {
                    rank = count - 1;
                }
                result.Add(new ArcheryRoundPlacement(shot.ShooterId, shot.Hit, shot.FaceOffset,
                                                     shot.Distance, rank, shot.Points));
            }
            return result;
        }
    }
}
