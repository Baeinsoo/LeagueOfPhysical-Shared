namespace LOP
{
    /// <summary>
    /// 한 발 승부의 자리. 모두 한 과녁을 쏘되 각자 실제 자리에 나란히 서고, 판 내내 안 움직인다.
    /// 일자로 서면 가장자리가 과녁에서 더 멀어지므로 활처럼 살짝 휘어 세워 거리를 맞춘다.
    /// </summary>
    public static class ArcheryShootOffSeats
    {
        public const float SpacingMeters = 1.6f;

        /// <summary>저마다 과녁이 있을 때 이웃한 과녁 사이(m). 과녁 지름이 3.4 m까지라 사람 간격보다 넓다.</summary>
        public const float LaneSpacingMeters = 3.9f;

        //  줄이 휘는 반지름(m) = 과녁이 주로 서는 거리. 8명이면 맨 끝이 0.6 m 앞에 선다.
        private const float ArcRadius = 26f;

        /// <summary>그 자리가 사대 가운데에서 사수 기준 오른쪽으로 몇 미터인가. 가운데를 중심으로 좌우 대칭이다.</summary>
        public static float LateralOffset(int slot, int count) => (slot - (count - 1) * 0.5f) * SpacingMeters;

        /// <summary>그 자리 사람의 과녁이 가운데에서 사수 기준 오른쪽으로 몇 미터인가.</summary>
        public static float LaneOffset(int slot, int count) => (slot - (count - 1) * 0.5f) * LaneSpacingMeters;

        /// <summary>옆으로 <paramref name="side"/>미터 떨어진 자리를 과녁 쪽으로 얼마나 당기나(m).</summary>
        public static float ForwardOffset(float side)
            => ArcRadius - UnityEngine.Mathf.Sqrt(ArcRadius * ArcRadius - side * side);
    }
}
