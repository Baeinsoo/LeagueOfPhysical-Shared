using System;

namespace LOP
{
    /// <summary>
    /// 절벽 양궁에서 한 라운드의 결과 시간표 — 닫힌 뒤 몇 초에 점수가 드러나고, 발판이 벌어지고, 떨어지나.
    /// 서버는 이만큼 기다렸다가 다음 과녁을 세우고, 클라는 같은 때에 그린다.
    /// <para><b>한 발</b>: 평범한 라운드는 과녁 앞에 머문 채 짧게 넘어가고, 큰일이 난 라운드(<see cref="Full"/>)만 카메라가 물러나
    /// 모두를 보여 준다. <b>세트</b>(<see cref="ForSet"/>): 늘 물러나 합계를 하나씩 공개하고, 발판은 빠르게 연달아 벌어진다.</para>
    /// </summary>
    public readonly struct ArcheryResultShow
    {
        /// <summary>남의 화살이 날아와 꽂히는 데 걸리는 시간.</summary>
        public const float FlightSeconds = 0.22f;
        private const float RevealFrom = 0.25f;
        private const float RevealEvery = 0.26f;
        private const float RevealWithin = 1.1f;
        /// <summary>가장 잘 쏜 마지막 화살은 조금 더 뜸을 들인다.</summary>
        private const float LastPause = 0.24f;

        private const float StepEvery = 0.3f;
        /// <summary>
        /// 카메라가 물러난 뒤 점수와 잃을 칸을 읽을 시간. 누가 10점을 쏜 라운드는 이 사이가 정적이다 — 쏜 사람은 씩 웃고
        /// 나머지는 아래를 본다. 카메라가 물러나는 데만 0.5초쯤 걸린다.
        /// </summary>
        private const float ReadSeconds = 1.2f;
        /// <summary>누가 10점을 쏘면 처음 몇 칸이 모두 함께 벌어진다. 그 뒤 각자 모자란 만큼 벌어지기 전에 두는 뜸.</summary>
        public const float AfterPushSeconds = 0.35f;
        /// <summary>떨어진 사람이 바다에서 떠올라 손을 흔들 때까지.</summary>
        private const float AfterFall = 3.5f;
        private const float WinSeconds = 2.5f;
        /// <summary>결과 소식이 늦게 닿은 만큼 연출도 늦게 시작한다 — 그 몫.</summary>
        private const float LateSeconds = 0.3f;

        //  세트: 마지막 화살을 보고 → 물러나 → 합계를 낮은 사람부터 하나씩 → 한 번에 벌어진다.
        private const float SetPullBackAt = 0.45f;
        private const float SumFrom = SetPullBackAt + 0.55f;
        private const float SumEvery = 0.3f;
        private const float SumWithin = 1.4f;
        private const float SumLastPause = 0.3f;
        private const float SetStepsAfterSums = 0.72f;
        private const float SetStepEvery = 0.17f;
        private const float SetStepsWithin = 1f;
        private const float SetFall = 2.15f;
        private const float SetCloseCall = 1.65f;
        private const float SetCalm = 0.9f;
        /// <summary>맨 끝에 다음 세트 예고를 보여 주는 시간.</summary>
        public const float HeadsUpSeconds = 1.3f;

        /// <summary>이 라운드를 쏜 사람 수(나 포함).</summary>
        public readonly int Shooters;
        /// <summary>가장 많이 잃은 사람의 칸(남은 칸까지만).</summary>
        public readonly int MostLost;
        public readonly bool SomeoneFalls;
        /// <summary>누군가의 10점 때문에 처음 몇 칸이 모두 함께 벌어지나.</summary>
        public readonly bool TenPush;
        /// <summary>카메라가 물러나 모두를 보여 주는 라운드인가.</summary>
        public readonly bool Full;

        /// <summary>과녁을 다 보고 발판 차례로 넘어가는 때. 모두를 비추는 라운드면 카메라가 물러나기 시작한다.</summary>
        public readonly float PushAt;

        //  누군가의 10점 때문에 모두 함께 벌어지는 칸 수. 없으면 0.
        private readonly int pushSteps;
        private readonly float stepsFrom;
        private readonly float stepEvery;
        private readonly float tail;

        /// <summary>한 발 승부의 시간표.</summary>
        /// <param name="tenPush">누가 10점을 쏴서 못 쏜 사람이 더 잃는 칸. 없으면 0.</param>
        /// <param name="firstOrLast">첫 라운드(규칙을 눈으로 배운다)이거나 마지막 라운드인가.</param>
        public ArcheryResultShow(int shooters, int mostLost, bool someoneFalls, int tenPush, bool firstOrLast)
        {
            Shooters = shooters;
            MostLost = mostLost;
            SomeoneFalls = someoneFalls;
            pushSteps = mostLost > 0 ? tenPush : 0;
            TenPush = pushSteps > 0;
            Full = firstOrLast || someoneFalls || TenPush;
            PushAt = RevealedAt(shooters) + (Full ? 0.6f : 0.35f);
            stepsFrom = PushAt + (Full ? ReadSeconds : 0.1f);
            stepEvery = StepEvery;
            tail = someoneFalls ? AfterFall : Full ? 0.95f : 0.35f;
        }

        private ArcheryResultShow(int shooters, int mostLost, bool someoneFalls, float stepsFrom, float stepEvery, float tail)
        {
            Shooters = shooters;
            MostLost = mostLost;
            SomeoneFalls = someoneFalls;
            pushSteps = 0;
            TenPush = false;
            Full = true;
            PushAt = SetPullBackAt;
            this.stepsFrom = stepsFrom;
            this.stepEvery = stepEvery;
            this.tail = tail;
        }

        /// <summary>세트의 시간표.</summary>
        /// <param name="closeCall">아슬아슬하게 버틴 한 명을 크게 비추나(<see cref="ArcherySteps.IsCloseCall"/>).</param>
        /// <param name="headsUp">다음 세트 앞에 예고를 보여 주나(<see cref="ArcherySteps.NeedsHeadsUp"/>).</param>
        public static ArcheryResultShow ForSet(int shooters, int mostLost, bool someoneFalls, bool closeCall, bool headsUp)
            => new ArcheryResultShow(shooters, mostLost, someoneFalls,
                                     SumAt(shooters - 1, shooters) + SetStepsAfterSums,
                                     Math.Min(SetStepEvery, SetStepsWithin / Math.Max(1, mostLost)),
                                     (someoneFalls ? SetFall : closeCall ? SetCloseCall : SetCalm) + (headsUp ? HeadsUpSeconds : 0f));

        /// <summary>세트: 합계가 낮은 순서로 <paramref name="index"/>번째(0부터) 사람의 합계가 드러나는 때.</summary>
        public static float SumAt(int index, int count)
            => SumFrom + Math.Max(0, index) * Math.Min(SumEvery, SumWithin / Math.Max(1, count))
             + (index > 0 && index == count - 1 ? SumLastPause : 0f);

        /// <summary>못 쏜 순서로 <paramref name="index"/>번째(0부터) 화살이 꽂히는 때. <paramref name="count"/>는 보여 줄 화살 수.</summary>
        public static float RevealAt(int index, int count)
            => RevealFrom + index * Math.Min(RevealEvery, RevealWithin / Math.Max(1, count))
             + (index > 0 && index == count - 1 ? LastPause : 0f);

        /// <summary>남의 화살을 다 보여 준 때.</summary>
        public static float RevealedAt(int shooters) => shooters > 1 ? RevealAt(shooters - 2, shooters - 1) : 0.2f;

        /// <summary>발판이 <paramref name="index"/>번째(0부터) 벌어지는 때.</summary>
        public float StepAt(int index) => stepsFrom + index * stepEvery + (TenPush && index >= pushSteps ? AfterPushSeconds : 0f);

        /// <summary>발판이 다 벌어진 때.</summary>
        public float StepsDoneAt => stepsFrom + MostLost * stepEvery + (TenPush && MostLost > pushSteps ? AfterPushSeconds : 0f);

        /// <summary>발판이 다 벌어진 뒤 다음으로 넘어갈 때까지 본 전체 길이.</summary>
        public float Length => StepsDoneAt + tail;

        /// <summary>라운드가 닫힌 뒤 다음 과녁이 설 때까지의 틱.</summary>
        public int GapTicks(bool decided, float tickInterval)
        {
            float seconds = Length + LateSeconds + (decided ? WinSeconds : 0f);
            return (int)Math.Ceiling(seconds / tickInterval - 0.01f) + ArcheryCourse.ResultLeadTicks;
        }

        /// <summary>가장 긴 결과 — 여덟 명이 쏘고, 가장 많이 벌어지고, 떨어지고, 승부까지 난 라운드.</summary>
        public static int LongestGapTicks(float tickInterval, int mostLoss, int tenPush, bool set)
            => (set ? ForSet(8, mostLoss, true, true, true)
                    : new ArcheryResultShow(8, mostLoss, true, tenPush, true)).GapTicks(true, tickInterval);
    }
}
