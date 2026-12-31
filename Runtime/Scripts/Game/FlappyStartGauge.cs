namespace LOP
{
    /// <summary>
    /// 출발 높이가 달라 생기는 게이지 차이를 메운다. 높은 자리는 첫 문까지 떨어지며 게이지를 거저 얻으므로,
    /// 낮은 자리는 그 차이만큼 들고 출발한다: (맨 위 자리가 첫 문 아래 끝까지 떨어지며 얻는 양) − (내 자리에서 얻는 양).
    ///
    /// <para>기준을 "첫 문 아래 끝"으로 둔 이유: 조심스러운 비행부터 욕심내는 비행까지 흉내 내 재면 맨 위 자리가 평균 0.14칸 더 받는데,
    /// 이 기준이 그 값과 맞는다(문 한가운데로 두면 0.05칸, 맨 아래 자리로 두면 0.18칸이라 덜 메우거나 넘친다).</para>
    /// 자리 번호가 아니라 높이로 정하므로 인원·자리 수가 바뀌어도 그대로다. 주고받는 값도 없다 — 클·서가 같은 높이에서 같은 답을 낸다.
    /// </summary>
    public static class FlappyStartGauge
    {
        private const int MaxTicks = 500;   // 잘못 놓인 자리 때문에 끝없이 돌지 않게(10초)

        public static float For(FlappyConfig config, FlappyMapRulesField rules, float feetY, float deltaTime)
        {
            float top = FreeFall(config, rules, rules.StartTopY - rules.FirstGateLow, deltaTime);
            float mine = FreeFall(config, rules, feetY - rules.FirstGateLow, deltaTime);
            return System.Math.Max(0f, System.Math.Min(FlappyDash.MaxCharge, top - mine));
        }

        /// <summary>멈춘 채로 <paramref name="drop"/> m를 그냥 떨어지는 동안 차는 양. 마지막 틱은 지난 거리만큼만 쳐서 높이에 따라 매끄럽게 변한다.</summary>
        internal static float FreeFall(FlappyConfig config, FlappyMapRulesField rules, float drop, float deltaTime)
        {
            float gauge = 0f, fallen = 0f, vy = 0f;
            int diveTicks = 0;
            for (int i = 0; i < MaxTicks && fallen < drop && deltaTime > 0f; i++)
            {
                vy = FlappyVerticalKernel.Next(vy, false, FlappyAirflowKind.None, 0f, config.Gravity, config.MaxFallSpeed, deltaTime, 0f, 0f, 1f);
                float step = -vy * deltaTime;
                if (step <= 0f) { break; }
                if (FlappyDashSystem.DiveCounts(config, rules, -vy))
                {
                    diveTicks++;
                    gauge += FlappyDashSystem.DiveGain(config, rules, -vy, diveTicks, deltaTime) * System.Math.Min(1f, (drop - fallen) / step);
                }
                fallen += step;
            }
            return gauge;
        }
    }
}
