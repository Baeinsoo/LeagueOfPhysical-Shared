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
                default: return KnockbackSkill.None;
            }
        }
    }
}
