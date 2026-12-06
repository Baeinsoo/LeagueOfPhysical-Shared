namespace LOP
{
    /// <summary>
    /// 넉백 몸이 주워 쌓은 스탯·스킬과 필살기 게이지. 서버가 바꾸고 스냅샷으로 알린다.
    /// 폭탄 스킬은 여기 없고 <see cref="KnockbackGun.HasBomb"/>이다 — "스킬 칸이 찼다" = OneUp || HasBomb.
    /// 이 컴포넌트가 없는 몸(아이템 없는 맵)은 모두 0단계로 본다.
    /// </summary>
    public sealed class KnockbackLoadout : GameFramework.World.Component
    {
        public const int MaxSpeedLevel = 3;
        public const int MaxRangeLevel = 3;
        public const int MaxAmmoBonus = 1;
        public const int MaxSuperGauge = 100;

        public int SpeedLevel;
        public int RangeLevel;
        public int AmmoBonus;
        public bool OneUp;
        public int SuperGauge;

        public bool SkillSlotFull(KnockbackGun gun) => OneUp || (gun != null && gun.HasBomb);
    }
}
