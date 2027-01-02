using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// <b>과녁이 언제 어디 서는지를 정하는 한 곳.</b> 맵이 값으로 고른 방식(<see cref="ArcheryCourseKind"/>)에
    /// 따라 갈리지만, 부르는 쪽(서버 판정·클라 뷰·화살 꽂기)은 그 갈림을 모른다 — 셋이 각자 분기하면
    /// 한 곳만 안 고쳐져도 클·서가 다른 과녁을 본다.
    ///
    /// <para>클·서가 <b>같은 구체 클래스</b>를 돌린다(인터페이스 seam 금지). 같은 씨앗·같은 씬·같은
    /// 명단이면 같은 과녁이 나오므로 과녁은 통신하지 않는다.</para>
    /// </summary>
    public sealed class ArcheryCourse
    {
        //  순서 뽑기용 씨앗을 웨이브 스트림과 섞이지 않게 가른다. 웨이브는 Combine(seed, waveIndex)를
        //  쓰므로 작은 정수 영역을 피해 문자열 해시를 쓴다.
        private static readonly ulong CourseSalt = GameFramework.Rng.Hashing.Fnv1a64("archery-course");

        private readonly ArcheryConfig config;

        //  레이아웃은 **맵 씬이 다 뜬 뒤에** 읽어야 한다. 이 객체는 씬 로드보다 먼저 만들어지므로
        //  (서버는 스코프가 세워질 때 판정 시스템을 즉시 resolve한다) 값을 미리 받으면 빈 레이아웃이
        //  영영 굳는다 — 과녁이 하나도 안 뜨는데 에러도 안 난다. 그래서 "읽는 방법"만 받아 둔다.
        private readonly System.Func<ArcheryRangeLayout> layoutSource;
        private ArcheryRangeLayout layout;

        private readonly IMatchSeed matchSeed;
        private readonly IReadOnlyList<string> owners;
        private readonly float tickInterval;

        //  판 시작에 한 번 뽑은 순서(거리 자리 번호)와, 각 단계가 시작하는 상대 틱.
        //  씨앗이 늦게 도착하므로(서버가 보내 준다) 처음 쓸 때 만든다.
        private int[] order;
        private long[] stepStartTicks;
        private ulong orderSeed;

        //  한 발 승부: 이미 끝난 라운드가 실제로 끝난 틱. 모두 쏘면 시간이 남아도 바로 끝내므로 서버가 정해 알려 준다.
        private readonly List<long> closedTicks = new List<long>();
        //  그 라운드 뒤에 쉬는 틱. 떨어진 사람이 있으면 더 오래 보여 주므로 라운드마다 다르고, 이것도 서버가 정한다.
        private readonly List<int> closedGaps = new List<int>();
        private int rosterCount;

        public ArcheryCourse(ArcheryConfig config, IMatchSeed matchSeed, IReadOnlyList<string> owners,
                             float tickInterval, System.Func<ArcheryRangeLayout> layoutSource = null)
        {
            this.config = config;
            //  기본은 "열려 있는 씬에서 읽기". 시험만 다른 방법을 넣는다.
            this.layoutSource = layoutSource ?? ArcheryRangeLayout.FromOpenScenes;
            this.matchSeed = matchSeed;
            this.owners = owners ?? new string[0];
            rosterCount = this.owners.Count;
            this.tickInterval = tickInterval;
        }

        /// <summary>레인이 있는 코스인가(사거리, 한 발 승부). 웨이브(원형)만 아니다.</summary>
        public bool IsLaned => config.CourseKind == ArcheryCourseKind.Range
                            || IsShootOff;

        /// <summary>절벽 양궁인가. 이 아래에서 "한 발 승부"라고 적은 것은 세 발 세트 맵에도 그대로 해당한다.</summary>
        public bool IsShootOff => config.CourseKind.IsShootOff();

        /// <summary>저마다 자기 과녁에 여러 발을 쏘고 합계로 겨루는 절벽 양궁인가.</summary>
        public bool IsSetLanes => config.CourseKind == ArcheryCourseKind.SetLanes;

        /// <summary>투석기 사냥인가.</summary>
        public bool IsCatapult => config.CourseKind == ArcheryCourseKind.Catapult;

        /// <summary>모두가 레인 0 사대에 나란히 서는 코스인가(한 발 승부·투석기). 자리·카메라·치비가 이 값을 본다.</summary>
        public bool UsesSharedLane => IsShootOff || IsCatapult;

        /// <summary>단계 수. 레인형은 자리 줄 수, 투석기는 무리 수, 웨이브는 끝이 없으므로 0.</summary>
        public int StepCount => IsLaned ? config.Range.Stands.Count : (IsCatapult ? config.Catapult.VolleyCount : 0);

        /// <summary>
        /// <b>자리 하나마다</b> 주어지는 화살 수. <b>0이면 무제한</b>(웨이브 맵).
        ///
        /// <para>자리가 바뀌면 다시 채워진다(<see cref="ArcheryQuiver.RefilledWave"/>) — 전체를
        /// 한 주머니로 두면 제일 쉬운 자리에 다 붓는 것이 최적이 되어 거리 여섯이 무의미해진다.</para>
        ///
        /// <para>데이터가 0이면 <b>최소 1</b>로 본다 — 0은 "한 발도 못 쏜다"가 아니라
        /// <b>무제한</b>으로 뒤집히기 때문이다. 한 칸 실수가 판을 통째로 망가뜨리지 않게 막는다.</para>
        /// </summary>
        //  투석기는 화살통이 없다(spec §2.5) — StepCount가 0이 아니어도 무제한이어야 한다.
        public int ArrowsPerStand => IsCatapult || StepCount == 0 ? 0 : (config.CourseKind == ArcheryCourseKind.ShootOff ? 1 : Mathf.Max(1, config.Range.ArrowsPerStand));

        /// <summary>
        /// 사수가 좌우로 움직일 수 있는 거리(m). <b>사거리 맵에서만</b> 0이 아니다.
        /// </summary>
        //  사대 상자·걷기는 사거리 맵 것이다. "레인형이 아니면 0"으로 적어 투석기가 저절로 빠지게 한다.
        public float ShootingBoxHalfWidth => IsLaned == false || IsShootOff ? 0f : config.Range.BoxHalfWidthM;

        /// <summary>사수가 앞뒤로 움직일 수 있는 거리(m). <b>사거리 맵에서만</b> 0이 아니다.</summary>
        public float ShootingBoxHalfDepth => IsLaned == false || IsShootOff ? 0f : config.Range.BoxHalfDepthM;

        /// <summary>
        /// 사수의 걷는 속도(m/s). <b>0이면 이동이 아예 안 돈다</b> — 웨이브 맵(원형)이 여기다.
        /// </summary>
        public float MoveSpeed => IsLaned == false || IsShootOff ? 0f : config.Range.MoveSpeedMps;

        /// <summary>
        /// 이 판의 길이(틱). 사거리는 <b>노출과 간격의 합</b>이라 순서와 무관하다 — 그래서 씨앗이
        /// 없어도 답할 수 있다. 웨이브 맵은 데이터가 적어 둔 값을 그대로 쓴다.
        /// </summary>
        public long MatchDurationTicks
        {
            get
            {
                if (IsCatapult) { return config.Catapult.MatchTicks; }
                //  한 발 승부에서는 상한이다 — 모두 일찍 쏘면 이보다 먼저 끝난다.
                if (IsLaned == false)
                {
                    return config.MatchDurationTicks;
                }

                long total = 0;
                int gap = IsShootOff ? LongestGapTicks : config.Range.StepGapTicks;
                for (int i = 0; i < config.Range.Stands.Count; i++)
                {
                    total += config.Range.Stands[i].ExposureTicks + gap;
                }
                return total;
            }
        }

        /// <summary>
        /// 이 틱에 서 있는 단계(웨이브 맵에서는 웨이브 번호). 출발 전이면 −1,
        /// 사거리에서 순서가 끝난 뒤면 <see cref="StepCount"/> 이상이다.
        /// <para>맵 씬이 아직 안 떠 레인을 못 찾은 틱도 −1이다 — 실제로 서 있는 단계가 없으니
        /// 같은 답이고, 씬이 뜨면 그 다음 틱부터 정상 번호가 나온다.</para>
        /// <para>투석기는 무리 번호다 — "준비"가 아니라 발사 틱에서 넘어가야 지난 무리가 수명을 다 채운다
        /// (<see cref="ArcheryCatapultSchedule.LiveVolleyAt"/>).</para>
        /// </summary>
        public int IndexAt(long tick, long gameplayStartTick)
        {
            if (IsCatapult) { return ArcheryCatapultSchedule.LiveVolleyAt(config.Catapult, tick, gameplayStartTick); }
            if (IsLaned == false)
            {
                return ArcheryWaveGenerator.WaveIndexAt(tick, gameplayStartTick, config);
            }

            if (gameplayStartTick == long.MaxValue || tick < gameplayStartTick)
            {
                return -1;
            }

            if (IsShootOff)
            {
                if (tick >= RoundCloseTick(StepCount - 1, gameplayStartTick) + GapAfter(StepCount - 1))
                {
                    return StepCount;
                }
                if (!TryEnsureBuilt())
                {
                    return -1;   // 맵 씬이 아직 안 떴다
                }
                int round = StepCount - 1;
                while (round > 0 && tick < RoundStartTick(round, gameplayStartTick))
                {
                    round--;
                }
                return round;
            }

            long elapsed = tick - gameplayStartTick;
            if (elapsed >= MatchDurationTicks)
            {
                //  끝난 판을 묻는 것뿐인데 씬을 뒤질 이유가 없다 — 길이는 노출·간격의 합이라
                //  순서를 안 뽑아도 답할 수 있다. 그래서 아래 TryEnsureBuilt보다 먼저 답한다.
                return StepCount;   // 순서가 끝났다 — 부르는 쪽은 이 값을 "더 없다"로 읽는다
            }

            if (!TryEnsureBuilt())
            {
                return -1;   // 맵 씬이 아직 안 떴다 — 아직 아무 단계도 서 있지 않다
            }

            EnsureOrder();
            for (int i = stepStartTicks.Length - 1; i >= 0; i--)
            {
                if (elapsed >= stepStartTicks[i])
                {
                    return i;
                }
            }
            return 0;
        }

        /// <summary>그 단계의 과녁을 채운다(먼저 비운다).</summary>
        public void Fill(List<ArcheryTarget> into, int index, long gameplayStartTick)
        {
            if (IsCatapult)
            {
                into.Clear();
                if (TryEnsureBuilt() == false)
                {
                    return;   // 맵 씬이 아직 안 떴다
                }
                var lane = layout.Lanes[0];
                //  명단 수가 일반 표적 수를 정한다 — 클·서가 같은 매치 시작 명단으로 이 코스를 만든다(ArcheryLifetimeScope).
                ArcheryCatapultGenerator.Fill(into, matchSeed.Value, index, config, owners.Count,
                                              lane.ShooterPosition, lane.Forward, gameplayStartTick, tickInterval);
                return;
            }
            if (IsLaned == false)
            {
                ArcheryWaveGenerator.Fill(into, matchSeed.Value, index, config, gameplayStartTick);
                return;
            }

            into.Clear();
            if (index < 0 || index >= StepCount)
            {
                return;   // 출발 전이거나 순서가 끝났다
            }

            if (!TryEnsureBuilt())
            {
                return;   // 맵 씬이 아직 안 떴다 — 이번 틱은 과녁이 없다(다음 틱에 다시 본다)
            }

            EnsureOrder();
            var stand = StandOf(index);
            var kind = config.Range.Kind;
            long spawnTick = IsShootOff ? RoundStartTick(index, gameplayStartTick)
                                        : gameplayStartTick + stepStartTicks[index];
            //  한 발 승부는 결과를 보는 동안에도 화살이 꽂힌 과녁이 서 있다. 그때 못 쏘게 하는 것은 월드가 한다.
            float lifetime = (stand.ExposureTicks + (IsShootOff ? LongestGapTicks : 0)) * tickInterval;

            //  이 자리에 정해진 크기가 있으면 그걸 쓴다. 거리마다 과녁을 다르게 하는 것은 실제
            //  양궁 규격과 같다 — 가까우면 작은 과녁. 한 크기로 두면 가까운 자리는 거저 10점,
            //  먼 자리는 흔들림이 링을 통째로 잡아먹어 양쪽 다 실력을 못 가린다.
            //  점수 띠(ArcheryRing)는 **비율**이라 반지름만 바꿔도 알아서 따라온다.
            float faceRadius = FaceRadiusAt(index);

            if (IsShootOff)
            {
                //  저마다 과녁이 있으면 슬롯 번호 = 자리 번호다(ArcheryStance.Seat). 모두 같은 때 같은 쪽으로 움직인다.
                int faces = IsSetLanes ? rosterCount : 1;
                for (int seat = 0; seat < faces; seat++)
                {
                    Vector3 at = ShootOffCenter(index, seat, out Vector3 toTarget);
                    into.Add(new ArcheryTarget(index, seat, at, 0f, spawnTick,
                                               faceRadius, kind.Points, kind.IsTrap, kind.Shape, kind.Bands,
                                               -toTarget, lifetime, string.Empty,
                                               stand.LateralSpan, stand.LateralPeriod, isShared: true,
                                               bobAmplitude: stand.VerticalSpan * 0.5f,
                                               bobHz: stand.VerticalPeriod > 0f ? 1f / stand.VerticalPeriod : 0f));
                }
                return;
            }

            //  사수마다 자기 레인에 하나씩. 슬롯 번호가 곧 사수 번호라, 먹힌 과녁을 알리는
            //  비트마스크(ArcheryStateToC)를 그대로 쓸 수 있다.
            int count = Mathf.Min(owners.Count, layout.Lanes.Count);
            for (int slot = 0; slot < count; slot++)
            {
                var lane = layout.Lanes[slot];
                Vector3 center = lane.Stands[stand.StandIndex];

                into.Add(new ArcheryTarget(index, slot, center, 0f, spawnTick,
                                           faceRadius, kind.Points, kind.IsTrap,
                                           kind.Shape, kind.Bands,
                                           -lane.Forward,        // 사수 쪽을 바라본다
                                           lifetime, owners[slot],
                                           stand.LateralSpan, stand.LateralPeriod));
            }
        }

        /// <summary>한 발 승부: 과녁 아래 끝이 땅에서 이만큼은 떠 있는다(m). 씬의 자리는 작은 과녁 높이라 큰 과녁은 땅에 묻힌다.</summary>
        public const float FaceClearanceMeters = 0.6f;

        /// <summary>한 발 승부: <paramref name="seat"/>번 자리 사람의 과녁이 서는 가운데. 맵 씬이 아직이거나 없는 라운드·자리면 null.</summary>
        public Vector3? ShootOffCenterAt(int index, int seat)
            => HasShootOffTarget(index, seat) ? ShootOffCenter(index, seat, out _) : (Vector3?)null;

        /// <summary>한 발 승부: 그 자리에서 제 과녁을 보는 쪽(수평). 과녁을 모르면 사대의 앞쪽.</summary>
        public Vector3 ShootOffForwardAt(int index, int seat)
        {
            if (HasShootOffTarget(index, seat))
            {
                ShootOffCenter(index, seat, out Vector3 toTarget);
                return toTarget;
            }
            return SharedLane?.Forward ?? Vector3.forward;
        }

        private bool HasShootOffTarget(int index, int seat)
            => IsShootOff && index >= 0 && index < StepCount
            && (IsSetLanes == false || (seat >= 0 && seat < rosterCount)) && TryEnsureBuilt();

        /// <summary>
        /// 절벽 양궁에서 이 자리 사람이 이 과녁을 맞힐 수 있나. 저마다 과녁이 있으면 제 것만이다.
        /// 서버 판정과 클라의 꽂힘이 함께 묻는다 — 따로 적으면 화면에는 꽂혔는데 점수가 없는 일이 생긴다.
        /// </summary>
        public bool MayHit(in ArcheryTarget target, int seat) => IsSetLanes == false || target.SlotIndex == seat;

        /// <summary>한 발 승부: 그 자리 사람이 서는 곳. 맵 씬이 아직이면 null.</summary>
        public Vector3? ShootOffSeatAt(int seat)
            => IsShootOff && TryEnsureBuilt() ? ShootOffSeat(seat) : (Vector3?)null;

        private Vector3 ShootOffSeat(int seat)
        {
            var lane = layout.Lanes[0];
            float side = ArcheryShootOffSeats.LateralOffset(seat, rosterCount);
            return lane.ShooterPosition + ArcheryTargetMotion.ShooterRightAxis(-lane.Forward) * side
                 + lane.Forward * ArcheryShootOffSeats.ForwardOffset(side);
        }

        private Vector3 ShootOffCenter(int index, int seat, out Vector3 toTarget)
        {
            var lane = layout.Lanes[0];
            var stand = StandOf(index);
            Vector3 center = lane.Stands[stand.StandIndex];
            toTarget = lane.Forward;
            if (IsSetLanes)
            {
                //  과녁 간격이 사람 간격보다 넓어 가장자리 사람은 비스듬히 본다. 거리는 모두 같게 하고 과녁은 그 사람을 보게 세운다.
                Vector3 from = ShootOffSeat(seat);
                Vector3 straight = center - lane.ShooterPosition;
                float away = new Vector2(straight.x, straight.z).magnitude;
                float side = ArcheryShootOffSeats.LaneOffset(seat, rosterCount) - ArcheryShootOffSeats.LateralOffset(seat, rosterCount);
                toTarget = (ArcheryTargetMotion.ShooterRightAxis(-lane.Forward) * side
                          + lane.Forward * Mathf.Sqrt(away * away - side * side)) / away;
                center = new Vector3(from.x, center.y, from.z) + toTarget * away;
            }
            center.y = Mathf.Max(center.y, lane.ShooterPosition.y + FaceRadiusAt(index) + FaceClearanceMeters + stand.VerticalSpan * 0.5f);
            return center;
        }

        /// <summary>
        /// 한 발 승부: 화살이 날며 떨어지는 만큼 미리 위로 쏜다 — 과녁 면에서 조준점이 가리킨 곳에 그대로 맞는다.
        /// 거리마다 낙차를 외워야 하면 "가운데에 놓고 쏜다"가 통하지 않는다.
        /// </summary>
        public ArcheryShot ZeroedToTarget(in ArcheryShot shot, int index, int seat)
        {
            var center = ShootOffCenterAt(index, seat);
            if (center.HasValue == false)
            {
                return shot;
            }
            Vector3 forward = ShootOffForwardAt(index, seat);
            float speed = Vector3.Dot(shot.Velocity, forward);
            float distance = Vector3.Dot(center.Value - shot.Origin, forward);
            if (distance <= 0f || speed <= shot.Velocity.magnitude * 0.5f)
            {
                return shot;   // 옆이나 뒤로 쐈다. 옆일수록 과녁 면까지 오래 걸려 보정이 끝없이 커진다
            }
            Vector3 velocity = shot.Velocity + Vector3.up * (0.5f * ArcheryTrajectory.Gravity * distance / speed);
            return new ArcheryShot(shot.ShooterId, shot.FireTick, shot.Origin, velocity, shot.Wind);
        }

        /// <summary>투석기 사냥: 그 무리가 속한 라운드(0부터). 다른 코스는 0.</summary>
        public int RoundOfStep(int step)
            => IsCatapult && config.Catapult.VolleysPerRound > 0 ? Mathf.Max(step, 0) / config.Catapult.VolleysPerRound : 0;

        /// <summary>투석기 사냥: 과녁의 가장 먼 끝(m, 사대에서 앞으로). 화살이 여기를 지나면 더 맞을 것이 없다.</summary>
        public float FarthestTargetM
        {
            get
            {
                if (farthestTargetM < 0f)
                {
                    farthestTargetM = 0f;
                    foreach (var kind in config.Kinds)
                    {
                        farthestTargetM = Mathf.Max(farthestTargetM, kind.DistanceMaxM + kind.Radius);
                    }
                }
                return farthestTargetM;
            }
        }

        private float farthestTargetM = -1f;

        public int MultiplierAt(int index)
        {
            if (IsShootOff == false || index < 0 || index >= StepCount)
            {
                return 1;
            }
            return Mathf.Max(1, StandOf(index).PointsMultiplier);
        }

        /// <summary>한 발 승부: 그 라운드 과녁이 서는 틱. 앞 라운드가 일찍 끝났으면 그만큼 당겨진다.</summary>
        public long RoundStartTick(int index, long gameplayStartTick)
        {
            //  순서는 씨앗만으로 나오므로 맵 씬이 없어도 계산된다.
            int from = System.Math.Min(index, closedTicks.Count);
            long cursor = from == 0 ? gameplayStartTick : closedTicks[from - 1] + GapAfter(from - 1);
            for (int i = from; i < index; i++)
            {
                cursor += StandOf(i).ExposureTicks + config.Range.StepGapTicks;
            }
            return cursor;
        }

        public long RoundCloseTick(int index, long gameplayStartTick)
            => index < closedTicks.Count
                ? closedTicks[index]
                : RoundStartTick(index, gameplayStartTick) + StandOf(index).ExposureTicks;

        /// <summary>
        /// 한 발 승부: 이 라운드에 마지막으로 쏠 수 있는 틱. 가장 약하게 쏜 화살도 시간이 끝나기 전에 닿는다.
        /// 라운드가 일찍 끝나도 이 값은 안 바뀐다 — 바뀌면 되감아 다시 돌릴 때 이미 쏜 화살이 "늦게 쏜 것"이 된다.
        /// </summary>
        public long LastShotTick(int index, long gameplayStartTick)
            => RoundStartTick(index, gameplayStartTick) + StandOf(index).ExposureTicks
             - SlowestFlightTicks(index) - LastShotMarginTicks;

        private const int LastShotMarginTicks = 5;

        /// <summary>한 발 승부: 가장 약하게 쏜 화살이 이 라운드 과녁에 닿기까지 걸리는 틱.</summary>
        public int SlowestFlightTicks(int index)
        {
            float ticks = StandOf(index).DistanceM / config.ArrowMinSpeed / tickInterval;
            return Mathf.CeilToInt(ticks - 0.01f);   // 딱 떨어지는 값이 소수 오차로 한 틱 늘지 않게
        }

        /// <summary>이 맵의 칸 규칙(데이터).</summary>
        public ArcherySteps Steps => config.Steps;

        /// <summary>끝까지 당긴 화살의 속도(m/s).</summary>
        public float ArrowMaxSpeed => config.ArrowMaxSpeed;

        /// <summary>끝난 라운드들이 실제로 끝난 틱(앞에서부터). 서버가 클라에 보내는 값이다.</summary>
        public IReadOnlyList<long> ClosedTicks => closedTicks;

        public IReadOnlyList<int> ClosedGaps => closedGaps;

        /// <summary>한 발 승부: 그 라운드가 닫히고 다음 과녁이 설 때까지의 틱. 아직 안 닫혔으면 데이터 값으로 어림한다.</summary>
        public int GapAfter(int index)
            => index >= 0 && index < closedGaps.Count ? closedGaps[index] : config.Range.StepGapTicks;

        private int LongestGapTicks
            => System.Math.Max(config.Range.StepGapTicks, ArcheryResultShow.LongestGapTicks(
                tickInterval, config.Steps.MostLossAt(StepCount - 1), config.Steps.TenPush, IsSetLanes));

        /// <summary>서버: 다음 라운드를 이 틱에 끝내고, 그 뒤 <paramref name="gapTicks"/>만큼 결과를 보여 준다.</summary>
        public void CloseNextRound(long tick, int gapTicks)
        {
            closedTicks.Add(tick);
            closedGaps.Add(gapTicks);
        }

        /// <summary>클라: 서버가 알려 준 대로 맞춘다. 더 짧은(늦게 도착한 옛) 목록은 버린다.</summary>
        public void ApplyClosedTicks(IReadOnlyList<long> ticks, IReadOnlyList<int> gaps)
        {
            if (ticks.Count < closedTicks.Count)
            {
                return;
            }
            closedTicks.Clear();
            closedTicks.AddRange(ticks);
            closedGaps.Clear();
            closedGaps.AddRange(gaps);
        }

        public float StandDistanceAt(int index)
        {
            if (IsLaned == false || index < 0 || index >= StepCount || TryEnsureBuilt() == false)
            {
                return 0f;
            }
            return StandOf(index).DistanceM;
        }

        /// <summary>그 라운드의 손떨림 폭에 곱하는 값. 과녁이 작아 보이는 만큼 줄어든다(<see cref="ArcheryConfig.ShakeFaceDegrees"/>).</summary>
        public float ShakeScaleAt(int index)
        {
            float distance = config.ShakeFaceDegrees > 0f ? StandDistanceAt(index) : 0f;
            float radius = FaceRadiusAt(index);
            return distance <= 0f || radius <= 0f ? 1f
                : Mathf.Atan2(radius, distance) * Mathf.Rad2Deg / config.ShakeFaceDegrees;
        }

        /// <summary>그 라운드(자리) 과녁의 반지름(m). 자리에 정한 크기가 없으면 과녁 종류의 값. 레인형이 아니거나 범위 밖이면 0.</summary>
        public float FaceRadiusAt(int index)
        {
            if (IsLaned == false || index < 0 || index >= StepCount || TryEnsureBuilt() == false)
            {
                return 0f;
            }
            var stand = StandOf(index);
            return stand.FaceRadiusM > 0f ? stand.FaceRadiusM : config.Range.Kind.Radius;
        }

        /// <summary>레인형 과녁의 점수 띠(안쪽부터). 레인형이 아니면 빈 목록.</summary>
        public IReadOnlyList<ArcheryRingBand> FaceBands
            => IsLaned && config.Range.Kind.Bands != null
                ? config.Range.Kind.Bands
                : System.Array.Empty<ArcheryRingBand>();

        /// <summary>한 발 승부: 그 라운드 과녁의 데이터 자리 번호·움직임. 라운드 순서가 섞여 있어 데이터 줄을 바로 읽으면 틀린다.</summary>
        public ArcheryRangeStand RoundStandAt(int index) => StandOf(index);

        public int ExposureTicksAt(int index)
            => IsShootOff && index >= 0 && index < StepCount ? StandOf(index).ExposureTicks : 0;

        /// <summary>
        /// 판에 선 사람 수(판 시작 때 정해진다). 시험용 봇이 끼면 매치 명단보다 많다 — 그때는 서버가 <see cref="SetRosterCount"/>로 정하고 클라에 알린다.
        /// </summary>
        public int RosterCount => rosterCount;

        public void SetRosterCount(int count) => rosterCount = count;

        /// <summary>한 라운드의 화살이 모두 10점일 때의 합계.</summary>
        public int PerfectSum => ArrowsPerStand * ArcherySteps.TopPoints;

        /// <summary>결과 화면이 닫히고 다음 라운드를 쏠 수 있을 때까지의 틱(0.9초, 세트는 0.4초). 그사이 카메라가 내 눈으로 돌아온다.</summary>
        public int ResultLeadTicks => LeadTicksOf(IsSetLanes);

        public static int LeadTicksOf(bool set) => set ? 20 : 45;

        /// <summary>라운드 <paramref name="index"/>의 결과 화면이 닫히는 틱. 모든 클라가 같은 틱에 닫는다.</summary>
        public long ResultEndTick(int index, long gameplayStartTick)
            => RoundCloseTick(index, gameplayStartTick) + GapAfter(index) - ResultLeadTicks;

        /// <summary>
        /// 지금 겨눌 준비를 하는 라운드. 라운드 i의 결과 화면이 닫히면 i+1이다.
        /// 판이 끝나면 마지막 라운드에 그대로 둔다.
        /// </summary>
        public int SeatRoundAt(long tick, long gameplayStartTick)
        {
            //  시작 틱을 모르면(long.MaxValue) 더하는 순간 넘친다 — IndexAt과 같이 막는다.
            if (IsShootOff == false || StepCount == 0
                || gameplayStartTick == long.MaxValue || tick < gameplayStartTick)
            {
                return 0;
            }
            int round = 0;
            while (round < StepCount - 1 && tick >= ResultEndTick(round, gameplayStartTick))
            {
                round++;
            }
            return round;
        }

        /// <summary>
        /// 명단 순번 <paramref name="rosterIndex"/>인 사람이 이 틱에 설 자리(왼쪽부터 0).
        /// 한 발 승부는 판 내내 제자리이고, 투석기는 라운드마다 씨앗으로 섞는다(첫 라운드는 입장 순서).
        /// </summary>
        public int SeatSlotAt(int rosterIndex, int count, long tick, long gameplayStartTick)
        {
            if (IsCatapult)
            {
                ArcheryCatapultSchedule.PhaseAt(config.Catapult, tick, gameplayStartTick, out int round);
                return ArcheryCatapultSeats.SlotOf(rosterIndex, Mathf.Max(round, 0), count, matchSeed.Value);
            }
            return rosterIndex;
        }

        public ArcheryRangeLayout.Lane? SharedLane
            => UsesSharedLane && TryEnsureBuilt() ? layout.Lanes[0] : (ArcheryRangeLayout.Lane?)null;

        /// <summary>
        /// 그 틱에 쏜 화살을 미는 바람. 한 발 승부가 아니거나, 라운드 밖이거나, 맵 씬이 아직
        /// 안 떴으면 0이다 — 쏘는 틱엔 과녁이 서 있어야 하므로 씬이 떠 있는 게 정상이다.
        /// </summary>
        public Vector3 WindAt(long tick, long gameplayStartTick)
        {
            if (IsShootOff == false)
            {
                return Vector3.zero;
            }
            int index = IndexAt(tick, gameplayStartTick);
            if (index < 0 || index >= StepCount || TryEnsureBuilt() == false)
            {
                return Vector3.zero;
            }
            float wind = StandOf(index).WindMps2;
            if (wind == 0f)
            {
                return Vector3.zero;
            }
            return ArcheryTargetMotion.ShooterRightAxis(-layout.Lanes[0].Forward) * wind;
        }

        /// <summary>
        /// 쓸 준비가 됐나. 안 됐으면 <c>false</c>를 주고, 부르는 쪽은 이번 틱을 조용히 건너뛴다.
        ///
        /// <para><b>빈 레이아웃은 절대 캐시하지 않는다.</b> 판이 시작한 뒤라고 해서 맵 씬이 떠
        /// 있다는 보장이 없다 — 중간에 들어온 클라, 또는 <c>gameplayStartTick</c> 직후에야 끝나는
        /// additive 로드가 바로 그 자리다. 한 번이라도 빈 것을 굳혀 두면 그 인스턴스는 영영
        /// 과녁을 못 만드는데 예외도 로그도 없다 — 서버엔 과녁이 서고 그 클라에만 안 선다.
        /// 그래서 비었으면 굳히지 않고 다음 틱에 다시 본다.</para>
        /// </summary>
        private bool TryEnsureBuilt()
        {
            if (layout == null || layout.IsEmpty)
            {
                layout = layoutSource();
                if (layout == null || layout.IsEmpty)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>그 단계에 서는 과녁의 데이터 줄.</summary>
        private ArcheryRangeStand StandOf(int index)
        {
            EnsureOrder();
            return config.Range.Stands[order[index]];
        }

        //  순서는 씨앗만으로 정해진다(씬과 무관). 클라는 씨앗이 늦게 오므로, 씨앗이 바뀌면 다시 뽑는다.
        private void EnsureOrder()
        {
            if (order != null && orderSeed == matchSeed.Value)
            {
                return;
            }
            orderSeed = matchSeed.Value;

            int count = config.Range.Stands.Count;
            var draw = new int[count];
            for (int i = 0; i < count; i++)
            {
                draw[i] = i;
            }

            //  피셔–예이츠. 뒤에서부터 한 칸씩 자리를 바꾼다.
            var rng = new GameFramework.Rng.DeterministicRandom(
                GameFramework.Rng.Hashing.Combine(orderSeed, CourseSalt));
            var places = new List<int>();
            for (int i = count - 1; i > 0; i--)
            {
                places.Clear();
                if (IsShootOff == false)
                {
                    int j = rng.Range(0, i + 1);
                    (draw[i], draw[j]) = (draw[j], draw[i]);
                    continue;
                }
                //  한 발 승부는 같은 묶음끼리만 바꾼다 — 갈수록 어려워지는 흐름은 남기고 외우지는 못하게.
                int group = config.Range.Stands[i].ShuffleGroup;
                if (group == 0) { continue; }
                for (int k = 0; k <= i; k++)
                {
                    if (config.Range.Stands[k].ShuffleGroup == group) { places.Add(k); }
                }
                int other = places[rng.Range(0, places.Count)];
                (draw[i], draw[other]) = (draw[other], draw[i]);
            }

            var starts = new long[count];
            long cursor = 0;
            for (int i = 0; i < count; i++)
            {
                starts[i] = cursor;
                cursor += config.Range.Stands[draw[i]].ExposureTicks + config.Range.StepGapTicks;
            }

            stepStartTicks = starts;
            order = draw;
        }
    }
}
