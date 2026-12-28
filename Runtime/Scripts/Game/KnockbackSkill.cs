namespace LOP
{
    /// <summary>스킬 칸에 드는 것. 한 몸은 하나만 든다. 번호는 와이어(EntitySnap.knockback_skill)와 같다.</summary>
    public enum KnockbackSkill
    {
        None = 0,
        /// <summary>다음 한 발이 충격파 폭탄.</summary>
        Bomb = 1,
        /// <summary>다음 한 발이 세 갈래로 나간다.</summary>
        Spread = 2,
        /// <summary>다음 한 번 밀림을 통째로 막는다.</summary>
        Shield = 3,
        /// <summary>다음 발사부터 정해진 시간 동안 충전이 빨라진다.</summary>
        Rapid = 4,
    }
}
