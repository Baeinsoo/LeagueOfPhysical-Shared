using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// Archery 튜닝값. MasterData(<c>TbArcheryConfig</c>/<c>TbArcheryTarget</c>)에서 사이드 provider가
    /// 채워 시뮬에 넘긴다(Shared는 MasterData 패키지를 참조하지 않는다 — <see cref="SkydiveConfig"/>와 같은 짝).
    ///
    /// <para><b>클·서가 반드시 같은 값을 들어야 한다.</b> 하나라도 다르면 웨이브 계산이 갈려
    /// 서로 다른 과녁을 보게 되는데, 화면은 멀쩡해 보이고 점수만 이상해진다.</para>
    /// </summary>
    public sealed class ArcheryConfig
    {
        /// <summary>웨이브 하나가 서 있는 틱 수. 과녁 수명도 이것과 같다 — 다음 웨이브가 오면 사라진다.</summary>
        public int WavePeriodTicks { get; }

        /// <summary>한 웨이브의 최소 과녁 수.</summary>
        public int MinTargets { get; }

        /// <summary>한 웨이브의 최대 과녁 수(이 값 포함).</summary>
        public int MaxTargets { get; }

        /// <summary>과녁이 뜨는 원기둥의 반지름(m). 가운데는 원점이다.</summary>
        public float SpawnRadius { get; }

        /// <summary>과녁이 뜨는 가장 낮은 높이(m).</summary>
        public float SpawnMinY { get; }

        /// <summary>과녁이 뜨는 가장 높은 높이(m).</summary>
        public float SpawnMaxY { get; }

        /// <summary>같은 웨이브의 과녁 중심끼리 최소한 이만큼은 떨어뜨린다(m).</summary>
        public float MinSeparation { get; }

        /// <summary>뽑을 수 있는 과녁 종류. 비어 있으면 과녁이 안 뜬다.</summary>
        public IReadOnlyList<ArcheryTargetKind> Kinds { get; }

        /// <summary>
        /// 종류 중 가장 큰 과녁의 반경(m). 종류가 없으면 0이다.
        ///
        /// <para>겹침을 따질 때 기준이 된다 — <see cref="MinSeparation"/>은 중심 사이 거리 <b>하나로</b>
        /// 모든 조합을 막으므로, 가장 큰 둘이 맞닿는 거리(이 값의 두 배)보다 짧으면 간격을 지켜도
        /// 겹칠 수 있다. 배포 데이터가 그 관계를 지키는지는 MasterData 쪽 테스트가 본다.</para>
        /// </summary>
        public float MaxTargetRadius { get; }

        /// <summary>과녁이 솟아오르는 높이의 하한(m).</summary>
        public float RiseHeightMin { get; }

        /// <summary>
        /// 과녁이 솟아오르는 높이의 상한(m). <b>과녁마다 이 사이에서 뽑는다</b> — 고정이면 몇 번
        /// 보고 나서 "언제쯤 정점"이 몸에 배어 리듬만으로 쏘게 된다.
        ///
        /// <para>⚠️ 너무 높이 잡으면 과녁이 한 틱에 자기 반지름보다 많이 움직여 판정이 뚫린다.
        /// 중력 9.81·가장 작은 과녁 반지름 0.2m에서 상한은 약 5.1m다 — 배포 데이터 검사가 지킨다.</para>
        /// </summary>
        public float RiseHeightMax { get; }

        /// <summary>묶음 안에서 다음 과녁이 솟기까지의 간격(틱). 일정해야 리듬이 생긴다.</summary>
        public int StaggerTicks { get; }

        /// <summary>
        /// 실제 쉼을 정하는 값이 아니다 — 아무 런타임 코드도 이 값을 읽지 않는다.
        /// 실제 쉼은 <see cref="WavePeriodTicks"/> − <see cref="BurstTicks"/>이고, 이 값은 배포
        /// 데이터 검사가 "그 쉼이 최소 이만큼은 남아야 한다"고 요구하는 하한일 뿐이다.
        /// </summary>
        public int RestTicks { get; }

        /// <summary>
        /// 묶음이 다 끝나기까지 걸리는 틱 수 — <b>가장 높이 솟는 과녁</b> 기준이다.
        /// <see cref="WavePeriodTicks"/>가 이보다 짧으면 마지막 과녁이 공중에서 잘려 사라진다 —
        /// 에러는 안 나므로 배포 데이터 검사가 지킨다.
        /// </summary>
        public int BurstTicks { get; }

        /// <summary>한 웨이브에서 함정이 차지하는 비율의 하한(0~1).</summary>
        public float TrapRatioMin { get; }

        /// <summary>
        /// 한 웨이브에서 함정이 차지하는 비율의 상한(0~1). 웨이브마다 이 사이에서 하나를 뽑는다 —
        /// 그래야 "전부 함정인 웨이브"의 빈도를 전체 함정 빈도와 <b>따로</b> 조절할 수 있다.
        /// </summary>
        public float TrapRatioMax { get; }

        /// <summary>
        /// 이 시간(초)까지는 피로로 인한 흔들림이 자라기 시작하지 않는다(당긴 순간부터가
        /// 아니라 이 시간이 지난 뒤부터 <see cref="ShakeRampSeconds"/>에 걸쳐 자란다).
        /// 0으로 두면 잡은 즉시 자라기 시작한다 — 배포 값은 0이다(실제 손처럼 완전히 가만있는
        /// 구간은 없다).
        /// </summary>
        public float ShakeFreeSeconds { get; }

        /// <summary>흔들림이 0에서 최대까지 자라는 데 걸리는 시간(초).</summary>
        public float ShakeRampSeconds { get; }

        /// <summary>가장 심할 때의 흔들림 폭(도).</summary>
        public float ShakeMaxDegrees { get; }

        /// <summary>
        /// 피로와 무관하게 항상 실리는 흔들림의 몫(0~1) — 실제 손은 방금 잡았어도(피로=0)
        /// 완전히 안 떨리지는 않는다. 예를 들어 0.4면 잡자마자 이미 <see cref="ShakeMaxDegrees"/>의
        /// 40%가 실리고, 나머지 60%는 피로가 다 찼을 때(<see cref="ShakeRampSeconds"/> 경과) 더해져
        /// 그제서야 100%(=<see cref="ShakeMaxDegrees"/>)에 닿는다. 0이면 이 슬라이스 이전과 같이
        /// 순수 피로만으로 자란다.
        /// </summary>
        public float ShakeBaseRatio { get; }

        /// <summary>
        /// 막 당겼을 때 출렁이는 폭(도). <see cref="ShakeSettleFromSeconds"/>부터 가라앉아 <see cref="ShakeSettleEndSeconds"/>에 멎는다 —
        /// 그때부터 <see cref="ShakeFreeSeconds"/>까지가 쏘기 좋은 순간이다. 0이면 이 단계가 없다.
        /// </summary>
        public float ShakeSettleDegrees { get; }

        public float ShakeSettleFromSeconds { get; }

        public float ShakeSettleEndSeconds { get; }

        /// <summary>좌우 흔들림이 1초에 몇 번 오가나.</summary>
        public float ShakeYawHz { get; }

        /// <summary>위아래 흔들림이 1초에 몇 번 오가나.</summary>
        public float ShakePitchHz { get; }

        /// <summary>좌우 폭을 1로 본 위아래 폭.</summary>
        public float ShakePitchRatio { get; }

        /// <summary>
        /// 흔들림 폭(도)을 적을 때 기준으로 삼은 과녁의 겉보기 반지름(도). 과녁이 이보다 작아 보이면 그만큼 덜 흔들린다 —
        /// 멀고 작은 과녁도 가까운 과녁과 똑같이 "과녁의 몇 분의 일"만 흔들린다. 0이면 과녁 크기와 상관없이 늘 같은 폭이다.
        /// </summary>
        public float ShakeFaceDegrees { get; }

        /// <summary>한 발 승부: 누가 10점을 쏘면 10점을 못 쏜 사람이 더 잃는 칸. 0이면 이 규칙이 없다.</summary>
        public int TenPushSteps { get; }

        /// <summary>함정이 아닌 종류만. 비어 있으면 성한 과녁이 안 뜬다.</summary>
        public IReadOnlyList<ArcheryTargetKind> CleanKinds { get; }

        /// <summary>함정 종류만. 비어 있으면 함정이 안 뜬다(비율을 아무리 올려도).</summary>
        public IReadOnlyList<ArcheryTargetKind> TrapKinds { get; }

        /// <summary>투석기 사냥: 성하고 대박이 아닌 종류(무리의 짝). 웨이브 생성기는 이것을 안 쓴다(<see cref="CleanKinds"/>).</summary>
        public IReadOnlyList<ArcheryTargetKind> NormalKinds { get; }

        /// <summary>투석기 사냥: 대박 종류. 비어 있으면 대박이 안 낀다(확률을 아무리 올려도).</summary>
        public IReadOnlyList<ArcheryTargetKind> JackpotKinds { get; }

        /// <summary>이 맵의 과녁이 뜨는 방식. 안 적으면 웨이브다 — 원형 맵이 기본값 자리다.</summary>
        public ArcheryCourseKind CourseKind { get; }

        /// <summary>시간으로 판을 끝내는 길이(틱). <b>0 이하면 시간으로는 안 끝낸다</b>(사거리는 코스가 끝낸다).</summary>
        public int MatchDurationTicks { get; }

        /// <summary>사거리 코스에만 쓰이는 값들. 웨이브 맵에서는 <see cref="ArcheryRangeSettings.None"/>이다.</summary>
        public ArcheryRangeSettings Range { get; }

        /// <summary>투석기 사냥에만 쓰이는 값들. 다른 코스에서는 <see cref="ArcheryCatapultSettings.None"/>이다.</summary>
        public ArcheryCatapultSettings Catapult { get; }

        /// <summary>투석기 사냥의 사과맨. 없으면(null) 그 무리도 여느 무리와 같다.</summary>
        public ArcheryAppleMan AppleMan { get; }

        /// <summary>
        /// 살짝 당겨 쐈을 때의 화살 속도(m/s). 맵이 안 정하면(0) <see cref="ArcheryAimSystem.MinSpeed"/>.
        /// </summary>
        public float ArrowMinSpeed { get; }

        /// <summary>
        /// 끝까지 당겨 쐈을 때의 화살 속도(m/s). 맵이 안 정하면(0) <see cref="ArcheryAimSystem.MaxSpeed"/>.
        /// <para>한 발 승부는 느리게 둔다 — 남의 화살이 날아가는 게 <b>보여야</b> 긴장이 생기는데,
        /// 150m/s면 20m 과녁까지 0.13초라 눈에 거의 안 걸린다.</para>
        /// </summary>
        public float ArrowMaxSpeed { get; }

        public ArcheryConfig(int wavePeriodTicks, int minTargets, int maxTargets,
                             float spawnRadius, float spawnMinY, float spawnMaxY, float minSeparation,
                             float trapRatioMin, float trapRatioMax,
                             float shakeFreeSeconds, float shakeRampSeconds, float shakeMaxDegrees,
                             float riseHeightMin, float riseHeightMax, int staggerTicks, int restTicks,
                             IReadOnlyList<ArcheryTargetKind> kinds,
                             ArcheryCourseKind courseKind = ArcheryCourseKind.Wave,
                             int matchDurationTicks = 0,
                             ArcheryRangeSettings range = null,
                             //  개념상으로는 다른 shake_* 옆(shakeMaxDegrees 다음)이 맞지만, C#은
                             //  기본값 있는 매개변수를 없는 것보다 앞에 두지 못한다(뒤의 riseHeightMin
                             //  등은 기본값이 없다) — 그래서 기본값 있는 매개변수들 맨 끝에 둔다.
                             //  기존 호출부(주로 이름 있는 인수)는 이 필드를 안 적으면 0(=피로만으로
                             //  자라는 예전 모양)을 받으므로 그대로 컴파일된다.
                             float shakeBaseRatio = 0f,
                             float arrowMinSpeedMps = 0f,
                             float arrowMaxSpeedMps = 0f,
                             ArcheryCatapultSettings catapult = null,
                             ArcheryAppleMan appleMan = null,
                             float shakeSettleDegrees = 0f,
                             float shakeSettleFromSeconds = 0f,
                             float shakeSettleEndSeconds = 0f,
                             //  아래 셋은 0이면 기본값(호흡 빠르기의 8자)이다.
                             float shakeYawHz = 0f,
                             float shakePitchHz = 0f,
                             float shakePitchRatio = 0f,
                             float shakeFaceDegrees = 0f,
                             int tenPushSteps = 0)
        {
            WavePeriodTicks = wavePeriodTicks;
            MinTargets = minTargets;
            MaxTargets = maxTargets;
            SpawnRadius = spawnRadius;
            SpawnMinY = spawnMinY;
            SpawnMaxY = spawnMaxY;
            MinSeparation = minSeparation;
            TrapRatioMin = trapRatioMin;
            TrapRatioMax = trapRatioMax;
            ShakeFreeSeconds = shakeFreeSeconds;
            ShakeRampSeconds = shakeRampSeconds;
            ShakeMaxDegrees = shakeMaxDegrees;
            ShakeBaseRatio = shakeBaseRatio;
            ShakeSettleDegrees = shakeSettleDegrees;
            ShakeSettleFromSeconds = shakeSettleFromSeconds;
            ShakeSettleEndSeconds = shakeSettleEndSeconds;
            ShakeYawHz = shakeYawHz > 0f ? shakeYawHz : ArcheryShake.DefaultYawHz;
            ShakePitchHz = shakePitchHz > 0f ? shakePitchHz : ArcheryShake.DefaultPitchHz;
            ShakePitchRatio = shakePitchRatio > 0f ? shakePitchRatio : 1f;
            ShakeFaceDegrees = shakeFaceDegrees;
            TenPushSteps = tenPushSteps;
            RiseHeightMin = riseHeightMin;
            RiseHeightMax = riseHeightMax;
            StaggerTicks = staggerTicks;
            RestTicks = restTicks;

            //  가장 높이 솟는 과녁이 제일 오래 떠 있다 — 묶음 길이는 그 기준으로 잡아야 안전하다.
            float longestLifetime = 2f * ArcheryTargetMotion.RiseSpeedFor(riseHeightMax)
                                  / ArcheryTargetMotion.Gravity;
            //  틱은 정수라 올림한다 — 내림하면 마지막 한 틱이 모자라 과녁이 땅에 닿기 전에 잘린다.
            int lifetimeTicks = Mathf.CeilToInt(longestLifetime / 0.02f);
            BurstTicks = (maxTargets - 1) * staggerTicks + lifetimeTicks;
            Kinds = kinds;

            float largest = 0f;
            var clean = new List<ArcheryTargetKind>();
            var traps = new List<ArcheryTargetKind>();
            var normals = new List<ArcheryTargetKind>();
            var jackpots = new List<ArcheryTargetKind>();
            if (kinds != null)
            {
                for (int i = 0; i < kinds.Count; i++)
                {
                    if (kinds[i].Radius > largest)
                    {
                        largest = kinds[i].Radius;
                    }
                    if (kinds[i].IsTrap)
                    {
                        traps.Add(kinds[i]);
                    }
                    else
                    {
                        clean.Add(kinds[i]);
                        (kinds[i].IsJackpot ? jackpots : normals).Add(kinds[i]);
                    }
                }
            }
            MaxTargetRadius = largest;
            CleanKinds = clean;
            TrapKinds = traps;
            NormalKinds = normals;
            JackpotKinds = jackpots;

            CourseKind = courseKind;
            MatchDurationTicks = matchDurationTicks;
            Range = range ?? ArcheryRangeSettings.None;
            ArrowMinSpeed = arrowMinSpeedMps > 0f ? arrowMinSpeedMps : ArcheryAimSystem.MinSpeed;
            ArrowMaxSpeed = arrowMaxSpeedMps > 0f ? arrowMaxSpeedMps : ArcheryAimSystem.MaxSpeed;
            Catapult = catapult ?? ArcheryCatapultSettings.None;
            AppleMan = appleMan;
        }
    }
}
