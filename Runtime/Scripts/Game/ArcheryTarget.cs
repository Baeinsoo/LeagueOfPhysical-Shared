using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 지금 솟아오르는 과녁 하나. <b>엔티티가 아니다</b> — 화살과 같은 취급으로, 씨앗과 웨이브 번호,
    /// 판이 시작한 틱(<c>gameplayStartTick</c>)만 있으면 양쪽이 각자 계산해 낸다.
    /// <see cref="WaveIndex"/>+<see cref="SlotIndex"/>가 이름 노릇을 해서 "어느 과녁이 먹혔다"를
    /// 그 두 숫자로 가리킬 수 있다.
    /// </summary>
    public readonly struct ArcheryTarget
    {
        public readonly int WaveIndex;
        public readonly int SlotIndex;

        /// <summary>
        /// 솟기 시작하는 자리(가운데 무대 언저리) — 동시에 <b>좌우 흔들림의 중심</b>이다.
        /// <see cref="LateralSpan"/>이 0이면(웨이브 과녁 기본값) 이 값 그대로 고정이다.
        /// </summary>
        public readonly Vector3 Origin;

        /// <summary>솟기 시작하는 속도(m/s). 높이와 수명에서 역산한다 — <see cref="ArcheryTargetMotion.RiseSpeedFor"/>.</summary>
        public readonly float RiseSpeed;

        /// <summary>솟기 시작하는 절대 틱. 묶음 안에서 슬롯마다 다르다(연달아 솟는다).</summary>
        public readonly long SpawnTick;

        public readonly float Radius;
        public readonly int Points;

        /// <summary>맞히면 안 되는 과녁인가.</summary>
        public readonly bool IsTrap;

        /// <summary>공인가 판인가. 판정하는 법이 여기서 갈린다.</summary>
        public readonly ArcheryTargetShape Shape;

        /// <summary>
        /// 중심에서 바깥으로 가는 띠 목록. 비어 있으면 <see cref="Points"/>짜리 띠 하나로 친다.
        /// </summary>
        public readonly IReadOnlyList<ArcheryRingBand> Bands;

        /// <summary>
        /// 판이 바라보는 쪽(단위 벡터). 공은 이 값을 안 쓴다.
        /// 이쪽에서 오는 화살만 맞는다 — 뒤에서 온 것은 통과한다.
        /// </summary>
        public readonly Vector3 Facing;

        /// <summary>
        /// 솟았다 떨어지기까지의 시간, 또는 서 있다 사라지기까지의 시간(초).
        /// <b>파생값이 아니라 값이다</b> — 사거리 과녁은 솟지 않으므로(속도 0) 속도에서 수명을
        /// 유도하면 서자마자 사라진다. 웨이브 과녁은 <see cref="ArcheryTargetMotion.LifetimeFor"/>가
        /// 예전과 같은 값을 채운다.
        /// </summary>
        public readonly float LifetimeSeconds;

        /// <summary>
        /// 이 과녁의 주인(userId). <b>빈 문자열이면 주인이 없다</b> — 먼저 맞힌 사람이 먹는다(원형 맵).
        /// 주인이 있으면 주인이 맞혔을 때만 점수가 나고 그때만 사라진다.
        /// </summary>
        public readonly string OwnerUserId;

        /// <summary>
        /// 좌우로 흔드는 폭(m, 중심에서 끝까지가 아니라 끝에서 끝까지). <b>0이면 안 움직인다</b> —
        /// 웨이브(원형 맵) 과녁의 기본값이다. 사거리 과녁만 이 값을 쓴다.
        /// </summary>
        public readonly float LateralSpan;

        /// <summary>왕복 한 번(끝→반대 끝→제자리)이 걸리는 시간(초). <see cref="LateralSpan"/>이 0이면 안 쓰인다.</summary>
        public readonly float LateralPeriod;

        /// <summary>
        /// 모두가 같이 쏘는 과녁인가(한 발 승부). 누구나 맞히고, 맞아도 안 사라진다.
        /// </summary>
        public readonly bool IsShared;

        /// <summary>
        /// 옆으로 나는 속도(m/s, 세계 좌표). <b>0이면 옆으로 안 간다</b> — 웨이브·사거리·한 발 승부 과녁의 기본값이다.
        /// 투석기 표적만 쓴다. 좌우로 흔드는 <see cref="LateralSpan"/>과는 다른 움직임이다(한쪽으로 쭉 간다).
        /// </summary>
        public readonly Vector3 Drift;

        /// <summary>
        /// 수명 동안 위로 그리는 호의 높이(m). 수명 가운데에서 이만큼 솟고 끝에서 제 높이로 돌아온다.
        /// 0이면 호가 없다. 투석기 표적만 쓴다.
        /// </summary>
        public readonly float ArcHeight;

        /// <summary>맞히면 이 틱 수만큼 활을 못 든다(쏘면 안 되는 것). 0이면 사격 금지가 없다.</summary>
        public readonly int StunTicks;

        /// <summary>마스터데이터 종류 id(<c>TbArcheryTarget.id</c>). 화면이 생김새를 고르는 데만 쓴다. 0 = 모름.</summary>
        public readonly int KindId;

        /// <summary>대박인가. 화면이 큰 팝업과 느린 연출을 고르는 데만 쓴다(점수는 <see cref="Points"/>).</summary>
        public readonly bool IsJackpot;

        /// <summary>위아래 출렁 폭(m, 한쪽). 0이면 안 출렁인다 — <see cref="ArcheryTargetMotion.PositionAt"/>.</summary>
        public readonly float BobAmplitude;

        /// <summary>출렁 횟수(초당).</summary>
        public readonly float BobHz;

        /// <summary>빙글 도는 빠르기(초당 바퀴). 0보다 크면 판정 반지름이 회전각을 따른다 — <see cref="ArcheryTargetMotion.RadiusAt"/>.</summary>
        public readonly float SpinHz;

        /// <summary>위로 계속 솟는 속도(m/s). 중력 없는 곧은 솟음이다(<see cref="RiseSpeed"/>는 중력 포물선이라 다르다).</summary>
        public readonly float Climb;

        /// <summary>출렁·회전의 시작 위상(0~1, 한 바퀴 기준). 표적마다 뽑아서 같은 무리라도 박자가 다르다.</summary>
        public readonly float MotionPhase;

        /// <summary>
        /// 그네(피냐타)의 가로 변위 벡터(세계 좌표, 크기 = A, 방향 = 건너가는 쪽). 0이면 그네가 없다.
        /// 수명 동안 출발점에서 2·<see cref="Swing"/>만큼 건너간다 — <see cref="ArcheryTargetMotion.PositionAt"/>.
        /// </summary>
        public readonly Vector3 Swing;

        /// <summary>그네가 가운데를 지날 때 낮아지는 깊이(m). 0이면 안 낮아진다.</summary>
        public readonly float SwingDip;

        /// <summary>맞혔을 때 얻는 점수에 곱하는 수(황금 타임 = 2). 1 이하면 그대로다. 벌점에는 안 곱한다.</summary>
        public readonly int PointsMultiplier;

        /// <summary>맞아도 안 사라지는가(사과맨의 몸). 한 사람의 실수로 남의 기회가 없어지지 않게 한다.</summary>
        public readonly bool StaysOnHit;

        /// <summary>이 과녁이 먹히면 함께 사라지는 자리 번호(사과 → 그 사과맨의 몸). 없으면 −1.</summary>
        public readonly int LinkedSlot;

        public ArcheryTarget(int waveIndex, int slotIndex, Vector3 origin, float riseSpeed, long spawnTick,
                             float radius, int points, bool isTrap,
                             ArcheryTargetShape shape, IReadOnlyList<ArcheryRingBand> bands, Vector3 facing,
                             float lifetimeSeconds, string ownerUserId,
                             float lateralSpan, float lateralPeriod, bool isShared = false,
                             Vector3 drift = default, float arcHeight = 0f, int stunTicks = 0, int kindId = 0,
                             bool isJackpot = false, float bobAmplitude = 0f, float bobHz = 0f, float spinHz = 0f,
                             float climbMps = 0f, float motionPhase = 0f,
                             Vector3 swing = default, float swingDip = 0f,
                             int pointsMultiplier = 1, bool staysOnHit = false, int linkedSlot = -1)
        {
            WaveIndex = waveIndex;
            SlotIndex = slotIndex;
            Origin = origin;
            RiseSpeed = riseSpeed;
            SpawnTick = spawnTick;
            Radius = radius;
            Points = points;
            IsTrap = isTrap;
            Shape = shape;
            Bands = bands;
            Facing = facing;
            LifetimeSeconds = lifetimeSeconds;
            OwnerUserId = ownerUserId ?? string.Empty;
            LateralSpan = lateralSpan;
            LateralPeriod = lateralPeriod;
            IsShared = isShared;
            Drift = drift;
            ArcHeight = arcHeight;
            StunTicks = stunTicks;
            KindId = kindId;
            IsJackpot = isJackpot;
            BobAmplitude = bobAmplitude;
            BobHz = bobHz;
            SpinHz = spinHz;
            Climb = climbMps;
            MotionPhase = motionPhase;
            Swing = swing;
            SwingDip = swingDip;
            PointsMultiplier = pointsMultiplier;
            StaysOnHit = staysOnHit;
            LinkedSlot = linkedSlot;
        }
    }
}
