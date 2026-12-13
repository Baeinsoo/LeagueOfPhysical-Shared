using System;

namespace LOP
{
    /// <summary>
    /// 새의 기울기(도, 부리 위가 +). 시뮬 상태라 클·서가 같은 식으로 계산하고, 머리 판정 원과 그림이 같은 값을 쓴다(spec 2026-12-10 §1.1).
    /// </summary>
    public static class FlappyTilt
    {
        public const float MaxDegrees = 25f;
        /// <summary>목표 각도를 따라가는 빠르기(1/초). 날갯짓 한 번에 50°가 한 틱에 꺾이지 않게 한다.</summary>
        public const float Sharpness = 18f;

        /// <summary>세로 속도로 정한 목표 각도. 날갯짓 속도면 +최대, 최대 낙하면 −최대, 그 사이는 비례.</summary>
        public static float Target(float verticalSpeed, float flapImpulse, float maxFallSpeed)
        {
            float t = verticalSpeed >= 0f
                ? (flapImpulse > 0f ? verticalSpeed / flapImpulse : 0f)
                : (maxFallSpeed > 0f ? verticalSpeed / maxFallSpeed : 0f);
            if (t > 1f) t = 1f;
            if (t < -1f) t = -1f;
            return t * MaxDegrees;
        }

        /// <summary>한 틱 동안 목표 쪽으로 따라간 각도.</summary>
        public static float Step(float current, float target, float deltaTime)
            => current + (target - current) * (1f - (float)Math.Exp(-Sharpness * deltaTime));
    }
}
