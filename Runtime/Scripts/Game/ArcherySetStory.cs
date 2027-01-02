using System.Collections.Generic;

namespace LOP
{
    /// <summary>한 사람이 이번 세트를 어떻게 마쳤나.</summary>
    public readonly struct ArcherySetEnd
    {
        public readonly string Id;
        /// <summary>세 발 합계.</summary>
        public readonly int Points;
        /// <summary>실제로 벌어진 칸(남은 칸까지만).</summary>
        public readonly int Loss;
        /// <summary>벌어지고 남은 칸. 0이면 떨어진다.</summary>
        public readonly int Left;

        public ArcherySetEnd(string id, int points, int loss, int left)
        {
            Id = id;
            Points = points;
            Loss = loss;
            Left = left;
        }
    }

    /// <summary>카메라가 다가가 비추는 한 명의 사연.</summary>
    public enum ArcherySetHero
    {
        None,
        /// <summary>잃고 딱 한 칸이 남았다.</summary>
        NearMiss,
        /// <summary>두 칸 이하로 몰린 사람이 1등을 해서 버텼다.</summary>
        Clutch,
    }

    /// <summary>
    /// 절벽 양궁 세트 하나의 결과에 무엇을 크게 보여 줄지 고른다. 대부분의 세트는 한 번에 지나가고, 누가 떨어지거나
    /// 아슬아슬하게 버텼을 때만 길게 본다. 서버는 여기서 기다릴 시간을, 클라는 그림을 얻는다.
    /// <para>모두에게 같은 시간이어야 하므로 "내가 어떤가"는 재료로 쓰지 않는다.</para>
    /// </summary>
    public readonly struct ArcherySetStory
    {
        private const int CornerLeft = 2;

        public readonly int Shooters;
        /// <summary>가장 많이 벌어진 사람의 칸.</summary>
        public readonly int MostLost;
        public readonly int Falls;
        /// <summary>크게 비추는 한 명. 누가 떨어지면 그쪽을 보므로 없다(null).</summary>
        public readonly string HeroId;
        public readonly ArcherySetHero Hero;
        /// <summary>떨어진 사람이 있어 둘만 남았다.</summary>
        public readonly bool Duel;
        /// <summary>세 발 모두 10점을 쏜 사람이 있다.</summary>
        public readonly bool Perfect;

        /// <summary>길게 보여 줄 세트인가.</summary>
        public bool IsKey => Falls > 0 || Hero != ArcherySetHero.None;

        /// <summary>둘이 겨루는 중요한 세트라 합계를 한 명씩 공개하나.</summary>
        public bool OneByOne => IsKey && Shooters == 2;

        /// <param name="perfectPoints">만점 합계.</param>
        /// <param name="decided">이 결과로 승부가 나나.</param>
        public ArcherySetStory(IReadOnlyList<ArcherySetEnd> ends, int perfectPoints, bool decided)
        {
            Shooters = ends.Count;
            MostLost = 0;
            Falls = 0;
            Perfect = false;
            for (int i = 0; i < ends.Count; i++)
            {
                MostLost = System.Math.Max(MostLost, ends[i].Loss);
                if (ends[i].Left <= 0) { Falls++; }
                Perfect |= perfectPoints > 0 && ends[i].Points >= perfectPoints;
            }
            HeroId = null;
            Hero = ArcherySetHero.None;
            int heroLeft = 0;
            for (int i = 0; i < ends.Count && Falls == 0; i++)
            {
                var hero = HeroOf(ends[i], MostLost);
                if (hero == ArcherySetHero.None || hero < Hero || (hero == Hero && ends[i].Left >= heroLeft))
                {
                    continue;
                }
                Hero = hero;
                HeroId = ends[i].Id;
                heroLeft = ends[i].Left;
            }
            Duel = decided == false && Falls > 0 && Shooters - Falls == 2;
        }

        private static ArcherySetHero HeroOf(in ArcherySetEnd end, int mostLost)
            => end.Loss == 0 && mostLost > 0 && end.Left <= CornerLeft ? ArcherySetHero.Clutch
             : end.Loss > 0 && end.Left == 1 ? ArcherySetHero.NearMiss
             : ArcherySetHero.None;
    }
}
