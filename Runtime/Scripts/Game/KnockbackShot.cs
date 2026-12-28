using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 넉백 탄 한 발이 떠난 사실. 탄은 엔티티가 아니다 — 누가·언제·어디서·어느 쪽으로 쐈는지만 있으면
    /// 어느 틱의 위치든 계산되므로 이 값만 오가고 궤적은 양쪽이 각자 낸다. 평면(XZ)에서 움직여 y는 z로 쓴다.
    /// </summary>
    public readonly struct KnockbackShot
    {
        public readonly string ShooterId;
        public readonly long FireTick;
        public readonly Vector2 Origin;
        public readonly Vector2 Direction;
        //  충격파 폭탄 탄이다. 날아가는 식과 판정은 보통 탄과 같고, 터진 뒤의 일만 다르다.
        public readonly bool IsBomb;
        //  쏜 순간의 사거리(사거리 스탯이 오르면 길다). 0이면 설정 사거리 — 옛 와이어·옛 맵이 그대로 돈다.
        public readonly float Range;
        //  갈래: 0 가운데(보통 탄은 늘 0), 1·2 산탄 양옆. 같은 틱에 쏜 산탄 세 발을 가른다.
        public readonly int Lane;
        //  쏜 순간의 왕주먹 단계. 보통 탄에만 실린다(폭탄·산탄은 0). 크기와 미는 힘이 이 값으로 정해진다.
        public readonly int Glove;

        public KnockbackShot(string shooterId, long fireTick, Vector2 origin, Vector2 direction, bool isBomb = false, float range = 0f, int lane = 0, int glove = 0)
        {
            Glove = glove > 0 ? glove : 0;
            Lane = lane;
            IsBomb = isBomb;
            Range = range > 0f ? range : 0f;
            ShooterId = shooterId;
            FireTick = fireTick;
            Origin = origin;
            Direction = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;
        }

        /// <summary>탄 하나를 가리키는 열쇠 (쏜 사람, 발사 틱, 갈래).</summary>
        public (string shooterId, long fireTick, int lane) Key => (ShooterId, FireTick, Lane);

        public float RangeOr(KnockbackConfig cfg) => RangeOr(cfg.ShotRange);

        /// <summary>이 탄의 사거리. 탄에 실린 값이 없으면 <paramref name="configRange"/>.</summary>
        public float RangeOr(float configRange) => Range > 0f ? Range : configRange;

        public Vector2 PositionAt(long tick, float speed, float dt)
            => Origin + Direction * (speed * (tick - FireTick) * dt);

        /// <summary>그 틱의 자리를 사거리 끝에서 멈춘 것. 판정은 사거리까지만 본다. 탄에 사거리가 실려 있으면 <paramref name="configRange"/> 대신 그것을 쓴다.</summary>
        public Vector2 PositionWithinRange(long tick, float speed, float configRange, float dt)
            => Origin + Direction * Mathf.Min(speed * (tick - FireTick) * dt, RangeOr(configRange));

        /// <summary>
        /// 앞 틱에 이미 사거리 끝에 닿았으면 다 쓴 탄. 사거리를 넘는 그 틱은 아직 살려 두어
        /// 마지막 선분(앞 틱 자리 → 사거리 끝)도 판정되게 한다 — 서버 판정은 월드 틱의 정리 뒤에 돈다.
        /// </summary>
        public bool IsSpent(long tick, float speed, float configRange, float dt)
            => speed * (tick - 1 - FireTick) * dt >= RangeOr(configRange);

        /// <summary>이번 틱에 사거리 끝에 닿았나(또는 이미 지났나). 사거리 끝 금 내기·폭탄 터짐이 쓴다.</summary>
        public bool ReachedRangeEnd(long tick, float speed, float configRange, float dt)
            => speed * (tick - FireTick) * dt >= RangeOr(configRange);
    }
}
