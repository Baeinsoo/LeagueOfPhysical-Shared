using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 움직이는 물체가 몸을 칠 때의 공통 규칙. 물체마다 무게(<see cref="IMovingPlatform.ImpactMass"/>)만 정하면 된다.
    /// <para>충격 = 부딪힌 점에서 물체가 몸 쪽으로 다가온 속도(몸이 멀어지던 만큼 뺌) × 무게 비율 M/(M+몸). 무거우면 다가온 속도 그대로, 깃털이면 거의 0
    /// (두 물체 충돌에서 가벼운 쪽이 받는 속도 변화와 같은 꼴). 밀려남·기절은 그 충격으로 정한다.</para>
    /// </summary>
    public static class MovingImpact
    {
        /// <summary>몸 무게(kg). 물체 무게는 이것과 견줘 정한다.</summary>
        public const float BodyMass = 80f;
        /// <summary>이보다 약하면 반응 없이 밀리기만 한다(m/s).</summary>
        public const float MinImpact = 4f;
        /// <summary>물체 자체가 이보다 느리게 다가오면 맞은 것이 아니다 — 몸이 달려들어 박은 것.</summary>
        public const float MinApproach = 1f;
        public const float KnockbackScale = 1.2f;
        public const float MaxKnockback = 30f;
        /// <summary>이 세기부터 기절이 붙는다 — 그 아래는 밀리기만.</summary>
        public const float StunFrom = 10f;
        public const float StunPerImpact = 1f / 24f;
        public const float MaxStunSeconds = 0.8f;
        /// <summary>한 번 맞은 뒤 이만큼은 다시 맞지 않는다. 닿아 있는 동안은 이 시간이 지나도 다시 맞지 않는다(떨어진 뒤에야).</summary>
        public const float CooldownSeconds = 0.5f;

        /// <param name="normal">물체 표면에서 몸 쪽으로 향하는 단위 방향.</param>
        public static float Strength(Vector3 objectVelocity, Vector3 bodyVelocity, Vector3 normal, float objectMass)
        {
            if (objectMass <= 0f || Vector3.Dot(objectVelocity, normal) < MinApproach)
            {
                return 0f;
            }
            //  몸이 물체 쪽으로 가던 속도는 더하지 않는다 — 더하면 올라오는 섬에 떨어진 몸이 낙하 속도만큼 튕긴다(리뷰).
            //  몸이 이미 물체에서 멀어지고 있었으면 그만큼만 뺀다.
            float closing = Vector3.Dot(objectVelocity, normal) - Mathf.Max(0f, Vector3.Dot(bodyVelocity, normal));
            if (closing <= 0f)
            {
                return 0f;
            }
            return closing * objectMass / (objectMass + BodyMass);
        }

        public static float Knockback(float impact)
            => impact < MinImpact ? 0f : Mathf.Min(MaxKnockback, impact * KnockbackScale);

        public static float StunSeconds(float impact)
            => impact < MinImpact ? 0f : Mathf.Clamp((impact - StunFrom) * StunPerImpact, 0f, MaxStunSeconds);
    }
}
