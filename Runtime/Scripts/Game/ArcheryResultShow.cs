using System;

namespace LOP
{
    /// <summary>
    /// 절벽 양궁의 결과 시간표 — 라운드가 닫힌 뒤 몇 초에 남의 화살이 하나씩 꽂히고, 발판이 벌어지고, 떨어지나.
    /// 서버는 이만큼 기다렸다가 다음 과녁을 세우고, 클라는 같은 때에 그린다.
    /// </summary>
    public static class ArcheryResultShow
    {
        /// <summary>남의 화살이 날아와 꽂히는 데 걸리는 시간.</summary>
        public const float FlightSeconds = 0.22f;
        private const float RevealFrom = 0.25f;
        private const float RevealEvery = 0.38f;
        private const float RevealWithin = 1.5f;
        /// <summary>가장 잘 쏜 마지막 화살은 조금 더 뜸을 들인다.</summary>
        private const float LastPause = 0.18f;
        private const float AfterReveal = 0.95f;

        private const float StepsFrom = 0.6f;
        private const float StepEvery = 0.34f;
        /// <summary>누가 10점을 쏜 라운드는 첫 칸이 모두 함께 벌어진다 — 그 뒤 각자 모자란 만큼 벌어지기 전에 두는 뜸.</summary>
        public const float AfterPushSeconds = 0.35f;
        private const float AfterSteps = 1.25f;
        /// <summary>떨어진 사람이 바다에서 떠올라 손을 흔들 때까지.</summary>
        private const float AfterFall = 3.9f;
        private const float WinSeconds = 2.5f;
        /// <summary>결과 소식이 늦게 닿은 만큼 연출도 늦게 시작한다 — 그 몫.</summary>
        private const float LateSeconds = 0.3f;

        /// <summary>못 쏜 순서로 <paramref name="index"/>번째(0부터) 화살이 꽂히는 때. <paramref name="count"/>는 보여 줄 화살 수.</summary>
        public static float RevealAt(int index, int count)
            => RevealFrom + index * Math.Min(RevealEvery, RevealWithin / Math.Max(1, count))
             + (index > 0 && index == count - 1 ? LastPause : 0f);

        /// <summary>화살을 다 보여 주고 카메라가 사람들 쪽으로 물러나는 때. <paramref name="shooters"/>는 이 라운드를 쏜 사람 수(나 포함).</summary>
        public static float PushAt(int shooters)
            => (shooters > 1 ? RevealAt(shooters - 2, shooters - 1) : 0.2f) + AfterReveal;

        /// <summary>발판이 <paramref name="index"/>번째(0부터) 벌어지는 때.</summary>
        public static float StepAt(int shooters, int index, bool tenPush = false)
            => PushAt(shooters) + StepsFrom + index * StepEvery + (tenPush && index > 0 ? AfterPushSeconds : 0f);

        /// <summary>발판이 다 벌어진 뒤 다음으로 넘어갈 때까지 본 전체 길이.</summary>
        public static float Length(int shooters, int mostLost, bool someoneFalls, bool tenPush = false)
            => PushAt(shooters) + StepsFrom + mostLost * StepEvery + (tenPush && mostLost > 1 ? AfterPushSeconds : 0f) + (someoneFalls ? AfterFall : AfterSteps);

        /// <summary>라운드가 닫힌 뒤 다음 과녁이 설 때까지의 틱.</summary>
        public static int GapTicks(int shooters, int mostLost, bool someoneFalls, bool decided, float tickInterval,
                                   bool tenPush = false)
        {
            float seconds = Length(shooters, mostLost, someoneFalls, tenPush) + LateSeconds + (decided ? WinSeconds : 0f);
            return (int)Math.Ceiling(seconds / tickInterval - 0.01f) + ArcheryCourse.ResultLeadTicks;
        }

        /// <summary>가장 긴 결과 — 여덟 명이 쏘고, 떨어지고, 승부까지 난 라운드.</summary>
        public static int LongestGapTicks(float tickInterval, int tenPushSteps = 0)
            => GapTicks(8, ArcherySteps.MaxLossPerArrow + tenPushSteps, someoneFalls: true, decided: true, tickInterval, tenPushSteps > 0);
    }
}
