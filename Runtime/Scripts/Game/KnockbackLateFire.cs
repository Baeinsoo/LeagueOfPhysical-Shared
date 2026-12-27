namespace LOP
{
    /// <summary>넉백의 늦은 발사 살리기 설정(spec 2026-12-27 §1).</summary>
    public static class KnockbackLateFire
    {
        /// <summary>이만큼(틱) 늦은 발사까지 살린다. 8틱 = 0.16초 — 서버가 빠진 이동 입력을 이어 쓰는 폭과 같다.</summary>
        public const int WindowTicks = 8;
    }

    /// <summary>내가 예측으로 쏜 한 발을 서버가 어떻게 했나.</summary>
    public enum KnockbackFireVerdict
    {
        /// <summary>서버가 아직 모른다. 곧 늦게라도 받아 줄 수 있다.</summary>
        Pending,
        /// <summary>탄이 나갔다(제때 또는 늦게).</summary>
        Shot,
        /// <summary>탄이 안 나갔다. 이제 받아 줄 수도 없다.</summary>
        Refused,
        /// <summary>결론 비트가 닿지 않는 틱이라 이 스냅으로는 말할 수 없다.</summary>
        Unknown,
    }

    /// <summary>스냅에 실려 온 발사 결론. 비트 i = (<see cref="Tick"/> - i) 틱에 누른 발사.</summary>
    public readonly struct KnockbackFireAcks
    {
        public readonly long Tick;
        private readonly uint settled;
        private readonly uint shot;

        public KnockbackFireAcks(long tick, uint settledBits, uint shotBits)
        {
            Tick = tick;
            settled = settledBits;
            shot = shotBits;
        }

        public KnockbackFireVerdict VerdictOf(long pressedTick)
        {
            long age = Tick - pressedTick;
            if (age < 0 || age >= LateOneShotSystem.HistoryTicks)
            {
                return KnockbackFireVerdict.Unknown;
            }
            uint bit = 1u << (int)age;
            if ((settled & bit) != 0)
            {
                return (shot & bit) != 0 ? KnockbackFireVerdict.Shot : KnockbackFireVerdict.Refused;
            }
            return age > KnockbackLateFire.WindowTicks ? KnockbackFireVerdict.Refused : KnockbackFireVerdict.Pending;
        }
    }
}
