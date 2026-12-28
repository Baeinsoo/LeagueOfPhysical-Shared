namespace LOP
{
    /// <summary>캡슐에서 나오는 아이템 종류. 번호는 와이어(KnockbackItemWire.kind)와 같다. 4는 옛 되살아남 자리라 비워 둔다.</summary>
    public enum KnockbackItemKind
    {
        None = 0,
        Speed = 1,
        Range = 2,
        Ammo = 3,
        Bomb = 5,
        Spread = 6,
        Shield = 7,
        /// <summary>왕주먹 — 보통 장갑이 커지고 조금 더 세진다.</summary>
        Glove = 8,
        /// <summary>속사 — 다음 발사부터 잠깐 충전이 빨라진다.</summary>
        Rapid = 9,
    }

    public static class KnockbackItemKinds
    {
        /// <summary>스킬 아이템이면 그 스킬, 스탯이면 None.</summary>
        public static KnockbackSkill SkillOf(KnockbackItemKind kind)
        {
            switch (kind)
            {
                case KnockbackItemKind.Bomb: return KnockbackSkill.Bomb;
                case KnockbackItemKind.Spread: return KnockbackSkill.Spread;
                case KnockbackItemKind.Shield: return KnockbackSkill.Shield;
                case KnockbackItemKind.Rapid: return KnockbackSkill.Rapid;
                default: return KnockbackSkill.None;
            }
        }
    }
}
