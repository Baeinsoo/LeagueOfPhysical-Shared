using System;

namespace LOP
{
    /// <summary>
    /// 절벽 양궁에서 한 라운드의 결과 시간표 — 닫힌 뒤 몇 초에 점수가 드러나고, 발판이 벌어지고, 떨어지나.
    /// 서버는 이만큼 기다렸다가 다음 과녁을 세우고, 클라는 같은 때에 그린다.
    /// <para><b>한 발</b>: 평범한 라운드는 과녁 앞에 머문 채 짧게 넘어가고, 큰일이 난 라운드(<see cref="Full"/>)만 카메라가 물러나
    /// 모두를 보여 준다. <b>세트</b>(<see cref="ArcherySetStory"/>): 늘 잠깐 물러나 합계와 벌어지는 발판을 한 번에 보여 주고, 누가 떨어지거나
    /// 아슬아슬하게 버틴 세트만 길게 본다.</para>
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

        //  세트: 마지막 화살을 보고 → 물러나 → 합계를 한꺼번에 → 한 번에 벌어진다. 큰일이 난 세트만 뜸을 들인다.
        private const float SetPullBackAt = 0.18f;
        /// <summary>만점이 나오면 큰 글자를 볼 시간을 준다.</summary>
        private const float SetPerfectHold = 0.5f;
        private const float SetSumsAfter = 0.26f;
        private const float SetSumsShown = 0.46f;
        //  둘이 겨루는 중요한 세트는 낮은 쪽부터 한 명씩.
        private const float SetFirstSumAfter = 0.34f;
        private const float SetTopSumAfter = 0.35f;
        private const float SetLastSumShown = 0.34f;
        private const float SetBrace = 0.06f;
        private const float SetKeyBrace = 0.17f;
        private const float SetStepEvery = 0.07f;
        private const float SetStepsWithin = 0.34f;
        private const float SetFall = 1.5f;
        private const float SetHero = 1.2f;
        private const float SetCalm = 0.42f;
        private const float SetNobodyLost = 0.2f;
        /// <summary>둘만 남았을 때 마주 보는 시간.</summary>
        public const float DuelSeconds = 0.85f;
        /// <summary>세트는 늦게 온 소식에 주는 여유도 짧다. 늦으면 끝의 여운이 그만큼 잘린다.</summary>
        private const float SetLateSeconds = 0.25f;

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
        private readonly bool set;
        private readonly bool oneByOne;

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
            set = false;
            oneByOne = false;
        }

        /// <summary>세트의 시간표.</summary>
        public ArcheryResultShow(in ArcherySetStory story)
        {
            Shooters = story.Shooters;
            MostLost = story.MostLost;
            SomeoneFalls = story.Falls > 0;
            pushSteps = 0;
            TenPush = false;
            Full = true;
            set = true;
            oneByOne = story.OneByOne;
            PushAt = SetPullBackAt + (story.Perfect ? SetPerfectHold : 0f);
            float summed = oneByOne ? SetFirstSumAfter + SetTopSumAfter + SetLastSumShown : SetSumsAfter + SetSumsShown;
            stepsFrom = PushAt + summed + (MostLost == 0 ? 0f : story.IsKey ? SetKeyBrace : SetBrace);
            stepEvery = Math.Min(SetStepEvery, SetStepsWithin / Math.Max(1, MostLost));
            tail = (SomeoneFalls ? SetFall : story.Hero != ArcherySetHero.None ? SetHero : MostLost > 0 ? SetCalm : SetNobodyLost)
                 + (story.Duel ? DuelSeconds : 0f);
        }

        /// <summary>세트: 합계가 낮은 순서로 <paramref name="index"/>번째(0부터) 사람의 합계가 드러나는 때.</summary>
        public float SumAt(int index)
            => PushAt + (oneByOne == false ? SetSumsAfter : SetFirstSumAfter + (index > 0 ? SetTopSumAfter : 0f));

        /// <summary>세트: 모두의 합계가 드러난 때.</summary>
        public float SumsDoneAt => SumAt(Shooters - 1);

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
            float seconds = Length + (set ? SetLateSeconds : LateSeconds) + (decided ? WinSeconds : 0f);
            return (int)Math.Ceiling(seconds / tickInterval - 0.01f) + ArcheryCourse.LeadTicksOf(set);
        }

        /// <summary>가장 긴 결과 — 여덟 명이 쏘고, 가장 많이 벌어지고, 떨어지고, 승부까지 난 라운드.</summary>
        public static int LongestGapTicks(float tickInterval, int mostLoss, int tenPush, bool set)
            => (set ? LongestSet : new ArcheryResultShow(8, mostLoss, true, tenPush, true)).GapTicks(true, tickInterval);

        //  세트의 길이는 몇 칸을 잃든 비슷하다. 둘만 남는 예고와 승부는 함께 안 오지만 상한이라 둘 다 담는다.
        private static readonly ArcheryResultShow LongestSet
            = new ArcheryResultShow(new ArcherySetStory(new[]
            {
                new ArcherySetEnd("1", 1, 0, 1), new ArcherySetEnd("2", 1, 0, 1), new ArcherySetEnd("3", 0, LongestSetLoss, 0),
            }, 1, decided: false));
        private const int LongestSetLoss = 5;
    }
}
