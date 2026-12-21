using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 태풍의 눈 맵의 "몸개그 장애물" 넷 — 닿아도 절대 죽지 않고, 튕기거나 기절하거나 떠오른다(웹 시제품 11-24, 사용자 선택).
    /// <para>모두 <b>틱만 넣으면 자리가 나오는 식</b>이라 클·서·되감기가 같은 답을 낸다(레이저·문과 같은 성질). 콜라이더를 쓰지 않는다.</para>
    /// </summary>
    public enum StormHazardKind
    {
        None = 0,
        CloudCushion = 1,   // 벽에서 피어난 뭉게구름 — 위에서 밟으면 뽀잉
        StormCloud = 2,     // 떠다니는 먹구름 덩이 — 박으면 지지직 감전 기절
        GullFlock = 3,      // 돌풍에 휩쓸린 갈매기 떼 — 휩쓸려 옆으로 날아가고 머리에 한 마리가 앉는다
        Updraft = 4,        // 상승 기류 소용돌이 — 빙글빙글 떠올랐다가 휙 뱉어낸다
        Cow = 5,            // 데굴데굴 날아오는 소 — 닿으면 옆으로 튕겨 나가고 잠깐 기절
        HardLanding = 6,    // 장애물이 아니라 착지 — 반죽까진 아닌 세기로 닿으면 엉덩방아(SkydiveLanding.BeginStumble). 기절 장치를 같이 쓴다
        MovingImpact = 7,   // 움직이는 물체(통나무·섬·집…)에 세게 맞음 — 옆으로 튕겨 나가고 세면 잠깐 기절(MovingImpact)
    }

    /// <summary>벽에 붙은 뭉게구름 쿠션. 윗면은 <see cref="Top"/> 높이의 원판(반지름 <see cref="Radius"/>).</summary>
    public readonly struct CloudCushion
    {
        public readonly Vector3 Top;
        public readonly float Radius;
        public CloudCushion(Vector3 top, float radius) { Top = top; Radius = radius; }
    }

    /// <summary>원통 가운데를 축으로 도는 먹구름 덩이. 자리는 <see cref="PositionAt"/>.</summary>
    public readonly struct StormCloud
    {
        public readonly float Y, Orbit, StartDegrees, DegreesPerTick, Bob, Radius;
        public readonly int BobPeriod;
        /// <summary>도는 반지름이 <see cref="Orbit"/> 둘레에서 이만큼 들락날락한다(0이면 정원). 주기는 <see cref="WobblePeriod"/>틱.</summary>
        public readonly float OrbitWobble;
        public readonly int WobblePeriod;
        public StormCloud(float y, float orbit, float startDegrees, float degreesPerTick, float bob, int bobPeriod, float radius,
            float orbitWobble = 0f, int wobblePeriod = 0)
        {
            Y = y; Orbit = orbit; StartDegrees = startDegrees; DegreesPerTick = degreesPerTick; Bob = bob; BobPeriod = bobPeriod; Radius = radius;
            OrbitWobble = orbitWobble; WobblePeriod = wobblePeriod;
        }

        public Vector3 PositionAt(double tick)
        {
            double a = (StartDegrees + DegreesPerTick * tick) * System.Math.PI / 180.0;
            double bob = BobPeriod > 0 ? System.Math.Sin(tick * 2.0 * System.Math.PI / BobPeriod + StartDegrees) * Bob : 0.0;
            double orbit = WobblePeriod > 0 ? Orbit + OrbitWobble * System.Math.Sin(tick * 2.0 * System.Math.PI / WobblePeriod + StartDegrees * System.Math.PI / 180.0) : Orbit;
            if (WobblePeriod > 0) orbit = System.Math.Min(52.0, System.Math.Max(8.0, orbit));   // 축을 넘나들거나 벽(60m) 너머 보이지 않는 곳에서 맞지 않게
            return new Vector3((float)(System.Math.Cos(a) * orbit), (float)(Y + bob), (float)(System.Math.Sin(a) * orbit));
        }
    }

    /// <summary>원통을 가로지르는 갈매기 떼(V자 또는 넓은 판). 선두가 <see cref="LaneLength"/> 길이 길을 주기적으로 지나간다.</summary>
    public readonly struct GullFlock
    {
        public readonly float Y, HeadingDegrees, Offset, SpeedPerTick, LaneLength;
        public readonly int Count, Phase;
        /// <summary>0이면 V자, 아니면 한 줄에 이만큼씩 엇갈려 늘어선 넓은 판.</summary>
        public readonly int Columns;
        public GullFlock(float y, float headingDegrees, float offset, float speedPerTick, float laneLength, int count, int phase, int columns = 0)
        { Y = y; HeadingDegrees = headingDegrees; Offset = offset; SpeedPerTick = speedPerTick; LaneLength = laneLength; Count = count; Phase = phase; Columns = columns; }

        /// <summary>새 한 마리의 판정 반지름(몸 반지름은 따로 더한다).</summary>
        public const float BirdRadius = 1.8f;

        public Vector3 Heading
        {
            get { float a = HeadingDegrees * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); }
        }

        /// <summary>i번째 새의 자리. 0이 선두, 나머지는 V자로 뒤에 선다.</summary>
        public Vector3 BirdAt(int index, double tick)
        {
            Vector3 dir = Heading;
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            double travel = ((tick + Phase) * SpeedPerTick) % LaneLength;
            float lead = (float)travel - LaneLength * 0.5f;
            if (Columns > 0)
            {
                int line = index / Columns, col = index % Columns;
                float across = (col - (Columns - 1) * 0.5f) * 3.4f + (line % 2 == 1 ? 1.7f : 0f);
                return dir * (lead - line * 3.4f) + side * (Offset + across) + Vector3.up * Y;
            }
            int row = (index + 1) / 2;
            float sign = index == 0 ? 0f : (index % 2 == 1 ? 1f : -1f);
            return dir * (lead - row * 2.6f) + side * (Offset + sign * row * 2.4f) + Vector3.up * Y;
        }
    }

    /// <summary>갈매기 선두처럼 직선 길을 되풀이해 지나가는 소 한 마리. 판정은 반지름 <see cref="Radius"/>의 공.</summary>
    public readonly struct CowRun
    {
        public readonly float Y, HeadingDegrees, Offset, SpeedPerTick, LaneLength;
        public readonly int Phase;
        public const float Radius = 2.4f;
        public CowRun(float y, float headingDegrees, float offset, float speedPerTick, float laneLength, int phase)
        { Y = y; HeadingDegrees = headingDegrees; Offset = offset; SpeedPerTick = speedPerTick; LaneLength = laneLength; Phase = phase; }

        public Vector3 PositionAt(double tick)
        {
            float a = HeadingDegrees * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            double travel = ((tick + Phase) * SpeedPerTick) % LaneLength;
            float lead = (float)travel - LaneLength * 0.5f;
            return dir * lead + side * Offset + Vector3.up * Y;
        }
    }

    /// <summary>바닥 원(<see cref="Base"/>, 반지름 <see cref="Radius"/>)에서 <see cref="Height"/>만큼 솟은 상승 기류 기둥.</summary>
    public readonly struct Updraft
    {
        public readonly Vector3 Base;
        public readonly float Radius, Height;
        public Updraft(Vector3 @base, float radius, float height) { Base = @base; Radius = radius; Height = height; }
    }

    /// <summary>한 맵의 몸개그 장애물 배치. 비어 있으면 아무 일도 안 한다.</summary>
    public class StormHazardField
    {
        public readonly List<CloudCushion> Cushions = new List<CloudCushion>();
        public readonly List<StormCloud> Clouds = new List<StormCloud>();
        public readonly List<GullFlock> Flocks = new List<GullFlock>();
        public readonly List<Updraft> Updrafts = new List<Updraft>();
        public readonly List<CowRun> Cows = new List<CowRun>();
        public bool IsEmpty => Cushions.Count == 0 && Clouds.Count == 0 && Flocks.Count == 0 && Updrafts.Count == 0 && Cows.Count == 0;
    }

    /// <summary>
    /// 맵별 배치표. 시제품이라 맵 씬 마커가 아니라 코드에 둔다 — 서버가 맵을 다시 받지 않아도 로컬에서 바로 돈다.
    /// 높이는 태풍의 눈(TbMap 12, 원통 반지름 60·출발 1600·출구 300)의 휩쓸린 물체(StormBodyLayout) 사이 빈칸이다.
    /// </summary>
    public static class StormHazardLayout
    {
        public const int TyphoonEyeMapId = 12;
        private const float WallRadius = 60f;

        public static StormHazardField ForMap(int mapId)
        {
            var field = new StormHazardField();
            if (mapId != TyphoonEyeMapId)
            {
                return field;
            }

            //  밀도(사용자 11-24 "거의 충돌날 일이 없다"): 100m 떨어질 때마다 피할 것이 하나쯤 나오게.
            //  먹구름은 띠마다 9~14덩이를 흩뿌려 제각각 흔들리며 돈다(안쪽 것이 더 빨리). 높이는 큰 몸 장애물(1440·1305·1167·1040·760·670·600·330)과 25m 이상 떨어뜨렸다.
            float[] bands = { 1530f, 1390f, 1205f, 1085f, 840f, 715f, 520f, 430f };
            for (int b = 0; b < bands.Length; b++)
            {
                ScatterBand(field, bands[b], b);
            }

            //  소 떼 — 큰 몸 장애물 사이 빈 높이(1262·545)에서 ±14m로 흩어져 원통을 가로지른다.
            CowHerd(field, 1262f, 13, 12);
            CowHerd(field, 545f, 29, 14);

            //  뭉게구름 쿠션 — 원통 가운데쯤. 1125·568 둘은 한가운데(곧장 떨어지는 길에 놓아 뽀잉).
            void Cushion(float y, float r, float deg, float size) => field.Cushions.Add(new CloudCushion(OnCircle(r, deg, y), size));
            Cushion(1490f, 30f, 40f, 11f); Cushion(1345f, 35f, 200f, 11f); Cushion(1125f, 0f, 0f, 10f); Cushion(1060f, 25f, 120f, 11f);
            Cushion(885f, 30f, 300f, 11f); Cushion(800f, 38f, 60f, 11f); Cushion(625f, 28f, 230f, 11f); Cushion(568f, 0f, 0f, 10f);
            Cushion(465f, 33f, 150f, 11f);

            //  갈매기 떼 — 3줄 x 10마리 넓은 판으로 원통을 가로지른다(초속 20~25m).
            float lane = WallRadius * 2f + 40f;
            field.Flocks.Add(new GullFlock(1465f, 30f, 0f, 0.4f, lane, 30, 0, columns: 10));
            field.Flocks.Add(new GullFlock(1335f, 200f, 12f, 0.45f, lane, 30, 90, columns: 10));
            field.Flocks.Add(new GullFlock(1185f, 120f, -10f, 0.4f, lane, 30, 40, columns: 10));
            field.Flocks.Add(new GullFlock(975f, 300f, 5f, 0.5f, lane, 30, 150, columns: 10));
            field.Flocks.Add(new GullFlock(870f, 70f, -15f, 0.45f, lane, 30, 220, columns: 10));
            field.Flocks.Add(new GullFlock(500f, 250f, 8f, 0.5f, lane, 30, 310, columns: 10));

            //  상승 기류 소용돌이 — 바람 기둥(Up_960, 0° 반지름 35)과 다른 자리.
            void Lift(float r, float deg, float baseY, float height) => field.Updrafts.Add(new Updraft(OnCircle(r, deg, baseY), 11f, height));
            Lift(35f, 220f, 1470f, 35f); Lift(30f, 300f, 1110f, 40f); Lift(35f, 150f, 940f, 40f);
            Lift(25f, 240f, 780f, 40f); Lift(30f, 20f, 700f, 35f); Lift(30f, 330f, 470f, 30f);
            return field;
        }

        /// <summary>먹구름 띠 — 고정 씨앗으로 반지름 10~54에 9~14덩이를 흩뿌린다. 띠마다 도는 방향이 번갈아 바뀐다.</summary>
        private static void ScatterBand(StormHazardField field, float y, int band)
        {
            int count = Mathf.Min(14, 9 + band % 3 * 2 + (band >= 4 ? 2 : 0));   // 식은 15까지 나오지만 스펙 상한은 14
            float direction = band % 2 == 0 ? 1f : -1f;
            for (int i = 0; i < count; i++)
            {
                float orbit = 10f + StormJitter.Jitter(band * 101, i * 6) * 44f;
                float start = StormJitter.Jitter(band * 101, i * 6 + 1) * 360f;
                float size = 5f + StormJitter.Jitter(band * 101, i * 6 + 2) * 3.2f;
                float speed = (0.22f + StormJitter.Jitter(band * 101, i * 6 + 3) * 0.18f) * (30f / Mathf.Max(orbit, 15f));
                float bob = 2f + StormJitter.Jitter(band * 101, i * 6 + 4) * 1.5f;
                field.Clouds.Add(new StormCloud(y, orbit, start, direction * speed, bob, 360 + band * 20, size, 9f, 400 + band * 37));
            }
        }

        /// <summary>소 한 떼 — 방향·옆자리·속도(초속 17~27m)는 고정 씨앗, 높이는 ±14m에 고르게 흩는다. 길 150m.</summary>
        private static void CowHerd(StormHazardField field, float centerY, int seed, int count)
        {
            const float lane = 150f;
            for (int i = 0; i < count; i++)
            {
                float heading = StormJitter.Jitter(seed, i * 4) * 360f;
                float offset = (StormJitter.Jitter(seed, i * 4 + 1) - 0.5f) * 70f;
                float perTick = (17f + StormJitter.Jitter(seed, i * 4 + 2) * 10f) * StormBodyLayout.TickSeconds;
                int phase = Mathf.RoundToInt(StormJitter.Jitter(seed, i * 4 + 3) * lane / perTick);
                float dy = -14f + i * 28f / count;
                field.Cows.Add(new CowRun(centerY + dy, heading, offset, perTick, lane, phase));
            }
        }

        private static Vector3 OnCircle(float radius, float degrees, float y)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius);
        }
    }

    /// <summary>
    /// 몸개그 장애물이 몸에 남긴 상태. 기간은 모두 "끝나는 틱"이다(ADR-0015).
    /// <see cref="LastHitTick"/>·<see cref="LastHitKind"/>는 화면이 "방금 무엇에 닿았나"를 읽는 자리다.
    /// </summary>
    public class StormState : GameFramework.World.Component
    {
        public long StunEndTick;
        public long LiftEndTick;
        public float EjectX, EjectZ;
        public long CushionReadyTick, CloudReadyTick, GullReadyTick, UpdraftReadyTick;
        /// <summary>움직이는 물체에 다시 맞을 수 있는 틱(<see cref="MovingImpact"/>). 닿아 있는 동안 계속 밀린다.</summary>
        public long ImpactReadyTick;
        public long GullOnHeadEndTick;
        public StormHazardKind LastHitKind;
        public long LastHitTick = -1;

        /// <summary>
        /// 서버 기절을 기다리는 동안의 조작 잠금 — 이 클라가 기절을 정하지 않는 몸(남의 몸)에만 걸린다.
        /// 기절 장면(지지직·별·납작·머리 위 새)은 서버 값(<see cref="StunEndTick"/>)이 와야 보이고, 그 사이 몸만 서버처럼 묶어 둔다
        /// (풀어 두면 마지막 입력대로 걷다가 되감겨 "걷다가 털썩"이 된다). 와이어에 싣지 않는다 — 서버엔 없는 값이다.
        /// </summary>
        public long PendingStunStartTick, PendingStunEndTick;

        /// <summary>소에게 다시 맞을 수 있는 틱. 와이어엔 없다 — 서버 몸은 맞은 종류로도 쉬는 시간을 세고, 남의 몸은 이것으로만 센다.</summary>
        public long CowReadyTick;

        /// <summary>서버 맞음이 클라 예측보다 이만큼 늦을 수 있다 — 그 사이 스냅의 "기절 없음"은 아직 답이 아니다(<see cref="SkydiveLandingHold.ServerLateTicks"/>와 같은 값).</summary>
        public const long ServerLateTicks = SkydiveLandingHold.ServerLateTicks;

        /// <summary>그 틱의 서버 스냅이 기다림을 부정하나 — 기다리는 중인데, 충분히 지났고, 서버는 기절이 아니다.</summary>
        public bool PendingDenied(long snapTick, long serverStunEndTick)
            => PendingDenied(PendingStunStartTick, PendingStunEndTick, snapTick, serverStunEndTick);

        /// <inheritdoc cref="PendingDenied(long, long)"/>
        public static bool PendingDenied(long pendingStartTick, long pendingEndTick, long snapTick, long serverStunEndTick)
            => snapTick < pendingEndTick && snapTick >= pendingStartTick + ServerLateTicks && serverStunEndTick <= snapTick;

        /// <summary>
        /// 서버 스냅으로 기다림을 끝낸다. 서버 기절이 오면 그쪽이 잠금을 맡고, 충분히 지났는데 안 오면 예측이 틀린 것이라 푼다.
        /// 끝냈으면 참.
        /// </summary>
        public bool ResolvePending(long snapTick, long serverStunEndTick)
        {
            if (PendingStunEndTick <= 0)
            {
                return false;
            }
            //  기다림보다 옛 스냅의 기절은 지난 사건이다 — 이번 기다림을 넘겨받지 않는다(재생을 생략하는 되감기, 리뷰 M-3).
            bool serverTookOver = serverStunEndTick > snapTick && snapTick >= PendingStunStartTick;
            if (serverTookOver || PendingDenied(snapTick, serverStunEndTick))
            {
                PendingStunStartTick = 0;
                PendingStunEndTick = 0;
                return true;
            }
            return false;
        }

        public bool ControlLocked(long tick) => tick < StunEndTick || tick < LiftEndTick || tick < PendingStunEndTick;

        /// <summary>
        /// 보이는 기절·떠오름 중인지 — 자세(대자로 풀림·패러세일 접힘)는 이것만 따른다. 서버를 기다리는 남의 몸은 이동만 묶고
        /// 자세는 그대로 둔다: 예측으로 접었다가 서버 답에 다시 펴지면 지지직 대신 패러세일이 틀린 예측을 드러낸다(리뷰 I-2).
        /// </summary>
        public bool PostureLocked(long tick) => tick < StunEndTick || tick < LiftEndTick;
    }

    /// <summary>되감기용 사진.</summary>
    public readonly struct StormSavedState
    {
        public readonly long StunEndTick, LiftEndTick, CushionReadyTick, CloudReadyTick, GullReadyTick, UpdraftReadyTick, GullOnHeadEndTick, LastHitTick, ImpactReadyTick;
        public readonly long PendingStunStartTick, PendingStunEndTick, CowReadyTick;
        public readonly float EjectX, EjectZ;
        public readonly StormHazardKind LastHitKind;

        private StormSavedState(StormState s)
        {
            StunEndTick = s.StunEndTick; LiftEndTick = s.LiftEndTick; CushionReadyTick = s.CushionReadyTick; CloudReadyTick = s.CloudReadyTick;
            GullReadyTick = s.GullReadyTick; UpdraftReadyTick = s.UpdraftReadyTick; GullOnHeadEndTick = s.GullOnHeadEndTick; LastHitTick = s.LastHitTick; ImpactReadyTick = s.ImpactReadyTick;
            EjectX = s.EjectX; EjectZ = s.EjectZ; LastHitKind = s.LastHitKind;
            PendingStunStartTick = s.PendingStunStartTick; PendingStunEndTick = s.PendingStunEndTick; CowReadyTick = s.CowReadyTick;
        }

        public static StormSavedState? Capture(GameFramework.World.Entity entity)
        {
            var s = entity.Get<StormState>();
            return s == null ? (StormSavedState?)null : new StormSavedState(s);
        }

        public void RestoreTo(GameFramework.World.Entity entity)
        {
            var s = entity.Get<StormState>();
            if (s == null)
            {
                return;
            }
            s.StunEndTick = StunEndTick; s.LiftEndTick = LiftEndTick; s.CushionReadyTick = CushionReadyTick; s.CloudReadyTick = CloudReadyTick;
            s.GullReadyTick = GullReadyTick; s.UpdraftReadyTick = UpdraftReadyTick; s.GullOnHeadEndTick = GullOnHeadEndTick; s.LastHitTick = LastHitTick; s.ImpactReadyTick = ImpactReadyTick;
            s.EjectX = EjectX; s.EjectZ = EjectZ; s.LastHitKind = LastHitKind;
            s.PendingStunStartTick = PendingStunStartTick; s.PendingStunEndTick = PendingStunEndTick; s.CowReadyTick = CowReadyTick;
        }
    }

    /// <summary>
    /// 몸개그 장애물 판정과 효과. 무상태 — 상태는 <see cref="StormState"/>에 있다.
    /// <list type="bullet">
    /// <item><see cref="ApplyLift"/>: 이동 속도가 정해진 뒤, 옮기기 전에 — 떠오르는 동안 속도를 덮고, 끝나는 틱에 휙 뱉는다.</item>
    /// <item><see cref="Detect"/>: 옮긴 뒤에 — 이번 틱에 닿은 것을 찾아 속도·기절을 정한다(다음 틱 이동에 먹는다).</item>
    /// </list>
    /// </summary>
    public class StormHazardSystem
    {
        /// <summary>이 반지름 밖의 새는 벽 너머라 안 보이고 안 맞는다(뷰도 같은 값으로 숨긴다).</summary>
        public const float WallHide = 60f;
        public const float StunSeconds = 1.4f;
        public const float GullStunSeconds = 0.7f;
        public const float GullOnHeadSeconds = 5f;
        public const float LiftSeconds = 2.2f;
        public const float LiftSpeed = 9f;
        public const float EjectSpeed = 20f;
        public const float CowStunSeconds = 0.5f, CowPushSpeed = 22f, CowCooldownSeconds = 1.2f;

        public static int Ticks(float seconds, float deltaTime) => deltaTime > 0f ? Mathf.Max(1, Mathf.RoundToInt(seconds / deltaTime)) : 1;

        public void ApplyLift(GameFramework.World.Entity diver, long tick, float deltaTime, StormHazardField field)
        {
            var state = diver.Get<StormState>();
            var velocity = diver.Get<GameFramework.World.Velocity>();
            if (state == null || velocity == null || field == null)
            {
                return;
            }
            if (tick < state.LiftEndTick)
            {
                //  기둥 가운데를 빙글빙글 돌며 떠오른다 — 가운데 쪽으로 살짝 끌고 옆으로 돌린다.
                Vector3 feet = GameFramework.World.EntityMotionExtensions.GetPosition(diver);
                Vector3 center = NearestUpdraftCenter(field, feet);
                Vector3 toCenter = new Vector3(center.x - feet.x, 0f, center.z - feet.z);
                Vector3 swirl = new Vector3(-toCenter.z, 0f, toCenter.x).normalized * 7f;
                Vector3 pull = toCenter * 1.5f;
                velocity.Linear = new System.Numerics.Vector3(swirl.x + pull.x, LiftSpeed, swirl.z + pull.z);
            }
            else if (tick == state.LiftEndTick)
            {
                velocity.Linear = new System.Numerics.Vector3(state.EjectX * EjectSpeed, 6f, state.EjectZ * EjectSpeed);
            }
        }

        public void Detect(GameFramework.World.Entity diver, long tick, float deltaTime, StormHazardField field, in SkydiveConfig config, Vector3 before, bool decides = true)
        {
            var state = diver.Get<StormState>();
            var velocity = diver.Get<GameFramework.World.Velocity>();
            if (state == null || velocity == null || field == null || field.IsEmpty)
            {
                return;
            }
            var finish = diver.Get<FinishState>();
            if (finish != null && finish.FinishedTick != FinishState.NotFinished)
            {
                return;
            }
            Vector3 feet = GameFramework.World.EntityMotionExtensions.GetPosition(diver);
            Vector3 body = feet + Vector3.up * (config.BodyHeight * 0.5f);
            float bodyRadius = config.BodyRadius;

            //  뭉게구름 쿠션: 발이 윗면을 위에서 아래로 지나면 튕긴다. 세게 떨어질수록 더 높이.
            if (tick >= state.CushionReadyTick)
            {
                for (int i = 0; i < field.Cushions.Count; i++)
                {
                    CloudCushion c = field.Cushions[i];
                    if (before.y >= c.Top.y && feet.y < c.Top.y + 0.2f && Horizontal(feet, c.Top) < c.Radius + bodyRadius)
                    {
                        float downward = -velocity.Linear.Y;
                        float up = downward > 35f ? 32f : 22f;
                        Vector3 inward = new Vector3(-c.Top.x, 0f, -c.Top.z).normalized * 10f;
                        SetPosition(diver, new Vector3(feet.x, c.Top.y + 0.05f, feet.z));
                        velocity.Linear = new System.Numerics.Vector3(velocity.Linear.X + inward.x, up, velocity.Linear.Z + inward.z);
                        Unglide(diver);
                        state.CushionReadyTick = tick + Ticks(0.25f, deltaTime);
                        Hit(state, StormHazardKind.CloudCushion, tick);
                        return;
                    }
                }
            }

            //  먹구름 덩이: 몸이 구름 덩이에 닿으면 바깥으로 튕겨 나가며 기절.
            if (tick >= state.CloudReadyTick)
            {
                for (int i = 0; i < field.Clouds.Count; i++)
                {
                    StormCloud c = field.Clouds[i];
                    Vector3 p = c.PositionAt(tick);
                    Vector3 d = body - p;
                    if (d.sqrMagnitude < (c.Radius + bodyRadius) * (c.Radius + bodyRadius))
                    {
                        Vector3 n = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up;
                        velocity.Linear = new System.Numerics.Vector3(n.x * 14f, Mathf.Max(4f, n.y * 10f), n.z * 14f);
                        state.CloudReadyTick = tick + Ticks(1.2f, deltaTime);
                        Unglide(diver, decides);
                        Stun(state, StormHazardKind.StormCloud, tick, tick + Ticks(StunSeconds, deltaTime), decides);
                        return;
                    }
                }
            }

            //  갈매기 떼: 한 마리라도 닿으면 떼가 가는 쪽으로 휩쓸리고 짧게 기절, 머리에 한 마리가 앉는다.
            if (tick >= state.GullReadyTick)
            {
                for (int f = 0; f < field.Flocks.Count; f++)
                {
                    GullFlock flock = field.Flocks[f];
                    if (Mathf.Abs(body.y - flock.Y) > 4f)
                    {
                        continue;
                    }
                    for (int b = 0; b < flock.Count; b++)
                    {
                        Vector3 bird = flock.BirdAt(b, tick);
                        //  벽 밖(원통 반지름 60 너머)의 새는 그려지지 않으니 맞지도 않는다.
                        if (bird.x * bird.x + bird.z * bird.z > WallHide * WallHide)
                        {
                            continue;
                        }
                        if ((bird - body).sqrMagnitude < (GullFlock.BirdRadius + bodyRadius) * (GullFlock.BirdRadius + bodyRadius))
                        {
                            Vector3 dir = flock.Heading;
                            velocity.Linear = new System.Numerics.Vector3(dir.x * 24f, Mathf.Max(velocity.Linear.Y, -8f), dir.z * 24f);
                            if (decides)
                            {
                                state.GullOnHeadEndTick = tick + Ticks(GullOnHeadSeconds, deltaTime);
                            }
                            state.GullReadyTick = tick + Ticks(1.5f, deltaTime);
                            Unglide(diver, decides);
                            Stun(state, StormHazardKind.GullFlock, tick, tick + Ticks(GullStunSeconds, deltaTime), decides);
                            return;
                        }
                    }
                }
            }

            //  소: 닿으면 소에서 몸 쪽 수평으로 튕겨 나가고 잠깐 기절. 쉬는 시간은 마지막으로 닿은 때에서 센다(새 상태 칸 없이).
            if (tick >= state.CowReadyTick
                && !(state.LastHitKind == StormHazardKind.Cow && tick < state.LastHitTick + Ticks(CowCooldownSeconds, deltaTime)))
            {
                float reach = CowRun.Radius + bodyRadius;
                for (int i = 0; i < field.Cows.Count; i++)
                {
                    Vector3 cow = field.Cows[i].PositionAt(tick);
                    if (cow.x * cow.x + cow.z * cow.z > WallHide * WallHide)
                    {
                        continue;
                    }
                    if ((cow - body).sqrMagnitude < reach * reach)
                    {
                        Vector3 n = new Vector3(body.x - cow.x, 0f, body.z - cow.z);
                        n = n.sqrMagnitude > 1e-6f ? n.normalized : new Vector3(1f, 0f, 0f);
                        velocity.Linear = new System.Numerics.Vector3(n.x * CowPushSpeed, Mathf.Max(velocity.Linear.Y, -8f), n.z * CowPushSpeed);
                        state.CowReadyTick = tick + Ticks(CowCooldownSeconds, deltaTime);
                        Unglide(diver, decides);
                        Stun(state, StormHazardKind.Cow, tick, tick + Ticks(CowStunSeconds, deltaTime), decides);
                        return;
                    }
                }
            }

            //  상승 기류: 기둥 안에 들어오면 정해진 시간 떠올랐다가, 들어온 쪽 반대로 휙 뱉는다.
            if (tick >= state.UpdraftReadyTick && tick >= state.LiftEndTick)
            {
                for (int i = 0; i < field.Updrafts.Count; i++)
                {
                    Updraft u = field.Updrafts[i];
                    if (body.y >= u.Base.y && body.y <= u.Base.y + u.Height && Horizontal(body, u.Base) < u.Radius)
                    {
                        Vector3 outward = new Vector3(body.x - u.Base.x, 0f, body.z - u.Base.z);
                        if (outward.sqrMagnitude < 1e-4f)
                        {
                            outward = new Vector3(-u.Base.x, 0f, -u.Base.z);
                        }
                        outward = outward.normalized;
                        state.LiftEndTick = tick + Ticks(LiftSeconds, deltaTime);
                        state.EjectX = outward.x;
                        state.EjectZ = outward.z;
                        state.UpdraftReadyTick = state.LiftEndTick + Ticks(3f, deltaTime);
                        Unglide(diver);
                        Hit(state, StormHazardKind.Updraft, tick);
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// 기절을 건다. 정하는 몸(서버의 모든 몸, 클라의 내 몸)은 기절 끝 틱·맞은 종류를 적어 바로 보이고,
        /// 정하지 않는 몸(클라의 남의 몸)은 조작만 잠그고 서버 값을 기다린다(스펙 §8.8). 더 긴 기절을 줄이지 않는다.
        /// </summary>
        public static void Stun(StormState state, StormHazardKind kind, long tick, long endTick, bool decides)
        {
            if (decides)
            {
                state.StunEndTick = System.Math.Max(state.StunEndTick, endTick);
                Hit(state, kind, tick);
                return;
            }
            if (tick >= state.PendingStunEndTick)
            {
                state.PendingStunStartTick = tick;
            }
            state.PendingStunEndTick = System.Math.Max(state.PendingStunEndTick, endTick);
        }

        private static void Hit(StormState state, StormHazardKind kind, long tick)
        {
            state.LastHitKind = kind;
            state.LastHitTick = tick;
        }

        /// <summary>기절과 함께 패러세일을 접는다 — 남의 몸(정하지 않는 몸)은 서버 스냅이 접는다(리뷰 I-2).</summary>
        private static void Unglide(GameFramework.World.Entity diver, bool decides)
        {
            if (decides)
            {
                Unglide(diver);
            }
        }

        private static void Unglide(GameFramework.World.Entity diver)
        {
            var posture = diver.Get<Posture>();
            if (posture != null)
            {
                posture.Gliding = false;
            }
        }

        private static void SetPosition(GameFramework.World.Entity diver, Vector3 position)
        {
            var transform = diver.Get<GameFramework.World.Transform>();
            if (transform != null)
            {
                transform.Position = new System.Numerics.Vector3(position.x, position.y, position.z);
            }
        }

        private static float Horizontal(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static Vector3 NearestUpdraftCenter(StormHazardField field, Vector3 at)
        {
            Vector3 best = at;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < field.Updrafts.Count; i++)
            {
                Vector3 c = field.Updrafts[i].Base;
                float d = Horizontal(c, at) + Mathf.Abs(at.y - c.y) * 0.1f;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = c;
                }
            }
            return best;
        }
    }
}
