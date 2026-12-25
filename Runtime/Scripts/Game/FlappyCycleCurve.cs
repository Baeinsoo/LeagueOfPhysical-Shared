namespace LOP
{
    /// <summary>
    /// 정해진 박자를 되풀이하는 장애물의 높이와 회전. 틱만 보고 답한다 — 누적하지 않아서 클·서가 각자 계산해도 같고,
    /// 되감아 지난 틱을 물어도 그때 값이 나온다.
    /// </summary>
    public static class FlappyCycleCurve
    {
        /// <summary>
        /// 이 틱이 한 주기 안의 몇 초째인가(0 이상, 주기 미만). 주기를 틱 수로 바꿔 정수로 나눈다 — 넘어오는 틱 간격이 float라
        /// 정확한 0.02가 아니어서, 초로 나누면 큰 틱에서 박자가 조금씩 밀린다(<see cref="FlappyRockfallCurve"/>와 같은 이유).
        /// </summary>
        public static double SecondsInCycle(float periodSeconds, float phaseSeconds, long tick, float tickSeconds)
        {
            double dt = ExactSeconds(tickSeconds);
            long period = System.Math.Max(1L, (long)System.Math.Round(ExactSeconds(periodSeconds) / dt));
            long u = (tick + (long)System.Math.Round(phaseSeconds / dt)) % period;
            return (u < 0 ? u + period : u) * dt;
        }

        /// <summary>
        /// (시각, 높이) 표를 이은 높이. 두 점 사이는 천천히 떠나 천천히 닿는다(3u² − 2u³).
        /// 첫 점 앞·마지막 점 뒤에서는 그 점의 높이에 머문다.
        /// </summary>
        public static float OffsetAt(UnityEngine.Vector2[] keys, float periodSeconds, float phaseSeconds, long tick, float tickSeconds)
        {
            if (keys == null || keys.Length == 0)
            {
                return 0f;
            }
            if (periodSeconds <= 0f)
            {
                return keys[0].y;
            }
            double s = SecondsInCycle(periodSeconds, phaseSeconds, tick, tickSeconds);
            if (s <= keys[0].x)
            {
                return keys[0].y;
            }
            for (int i = 1; i < keys.Length; i++)
            {
                if (s < keys[i].x)
                {
                    double u = (s - keys[i - 1].x) / (keys[i].x - keys[i - 1].x);
                    return (float)(keys[i - 1].y + (keys[i].y - keys[i - 1].y) * (u * u * (3.0 - 2.0 * u)));
                }
            }
            return keys[keys.Length - 1].y;
        }

        /// <summary>일정한 빠르기로 도는 각도(도, 0 이상 360 미만).</summary>
        public static float AngleAt(float degreesPerSecond, long tick, float tickSeconds)
        {
            double a = tick * ExactSeconds(tickSeconds) * degreesPerSecond;
            return (float)(a - System.Math.Floor(a / 360.0) * 360.0);
        }

        /// <summary>float로 넘어온 시간을 소수 여섯째 자리에서 다듬는다 — 0.02f는 0.0199999996이라 큰 틱을 곱하면 어긋난다.</summary>
        internal static double ExactSeconds(float seconds) => System.Math.Round((double)seconds, 6);
    }
}
