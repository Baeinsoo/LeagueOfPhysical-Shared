namespace LOP
{
    /// <summary>
    /// 열차 꼬리 바람의 모양과 세기. 그림(클라의 바람 줄)과 판정이 이 식 하나를 같이 쓴다.
    /// 새마다 들고 다니는 값이 없다 — 자리만 알면 세기가 나오므로 스냅샷·되감기에 실을 것이 없다.
    /// </summary>
    public static class FlappyTailWind
    {
        /// <summary>바람 길이(m) — 마지막 칸 뒤끝에서 왼쪽으로.</summary>
        public const float Length = 9f;
        /// <summary>바람 한가운데의 전진 속도(m/s).</summary>
        public const float Speed = 6.3f;
        private const float EdgeFade = 0.6f;   // 위아래 가장자리에서 약해지는 폭(m)
        private const float TailFade = 1.5f;   // 꼬리 끝에서 약해지는 길이(m)
        private const float BodyReach = 0.3f;  // 몸이 이만큼 걸쳐도 탄다(m)
        private const float KeepAway = 0.7f;   // 칸 뒤끝에서 이보다 가까이 붙지 않게 붙잡는 거리(m)
        private const float CatchUpSeconds = 0.2f;

        /// <summary>칸 뒤끝에서 <paramref name="behind"/> m 뒤의 바람 아래·위 끝(길 높이 기준).</summary>
        public static void Band(float behind, out float low, out float high)
        {
            float u = UnityEngine.Mathf.Clamp01(behind / Length);
            low = -0.1f - 0.3f * u;
            high = 2.8f + 0.7f * u;
        }

        /// <summary>바람의 세기 0~1.</summary>
        /// <param name="behind">칸 뒤끝에서 몸 가운데까지 뒤로 떨어진 거리(m).</param>
        /// <param name="aboveRail">몸 가운데 높이 − 그 자리 길 높이(m).</param>
        public static float Strength(float behind, float aboveRail)
        {
            if (behind <= 0f || behind >= Length)
            {
                return 0f;
            }
            Band(behind, out float low, out float high);
            low -= BodyReach;
            high += BodyReach;
            float edge = System.Math.Min(aboveRail - low, high - aboveRail) / EdgeFade;
            float tail = (Length - behind) / TailFade;
            return Smooth(System.Math.Min(edge, tail));
        }

        /// <summary>바람 속에서 낼 수 있는 가장 빠른 전진 속도 — 칸 뒤끝을 들이받지 않게 가까울수록 칸 속도로 맞춘다.</summary>
        public static float SpeedCap(float behind, float carSpeed) => carSpeed + (behind - KeepAway) / CatchUpSeconds;

        private static float Smooth(float u)
        {
            if (u <= 0f) { return 0f; }
            if (u >= 1f) { return 1f; }
            return u * u * (3f - 2f * u);
        }
    }
}
