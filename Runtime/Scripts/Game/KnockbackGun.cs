using System.Collections.Generic;

namespace LOP
{
    /// <summary>넉백 생존전 몸이 든 총의 상태. 남은 탄·다음 충전 틱·다음 발사 가능 틱만 있다.</summary>
    public sealed class KnockbackGun : GameFramework.World.Component
    {
        public int Ammo;
        //  탄이 가득이면 충전할 게 없어 long.MaxValue
        public long NextReloadTick = long.MaxValue;
        public long CooldownEndTick;
        //  스킬 칸(폭탄·산탄·방패 중 하나). 아이템 없는 맵의 상자 폭탄도 여기 든다 — 그 몸엔 KnockbackLoadout이 없다.
        public KnockbackSkill Skill;
        /// <summary>이 틱 전까지 충전이 빠르다(속사). 0이면 쓴 적 없음.</summary>
        public long RapidEndTick;

        /// <summary>
        /// 최근에 실제로 나간 발사: 누른 틱 → 그때 쓴 스킬. 서버는 스냅에 "탄이 나갔다"를 싣는 데,
        /// 클라는 서버가 아직 모르는 내 발사를 가려내는 데 쓴다.
        /// </summary>
        public readonly SortedDictionary<long, KnockbackSkill> RecentFires = new SortedDictionary<long, KnockbackSkill>();

        /// <summary>비트 i = (tick - i) 틱에 누른 발사로 탄이 나갔다.</summary>
        public uint FiredBits(long tick)
        {
            uint bits = 0;
            for (int i = 0; i < LateOneShotSystem.HistoryTicks; i++)
            {
                if (RecentFires.ContainsKey(tick - i)) bits |= 1u << i;
            }
            return bits;
        }

        public KnockbackGun(int ammoMax)
        {
            Ammo = ammoMax;
        }
    }
}
