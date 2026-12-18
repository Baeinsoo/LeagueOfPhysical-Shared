using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>한 물체의 처방 — 이름, 틱으로 나오는 움직임, 조각들(판정=그림), 땅덩이면 그 모양.</summary>
    public class StormBodySpec
    {
        public string Name;
        public StormBodyMotion Motion;
        public List<StormBodyPart> Parts = new List<StormBodyPart>();
        public StormIslandShape? Island;
        /// <summary>몸을 칠 때의 무게(kg) — <see cref="MovingImpact"/>.</summary>
        public float Mass = 400f;
    }

    /// <summary>
    /// 태풍의 눈(맵 12)에서 휩쓸려 도는 큰 물체들의 배치표. 값은 웹 시안 v4(초·라디안)에서 가져와 틱 단위로 바꿨다.
    /// 높이는 이름의 숫자가 시작값이고, 몸개그 띠·쿠션·갈매기·소용돌이·벽 선반(900·480)에서 25m 떼려고 옮긴 것은 아래 표에 적었다.
    ///   Island_1440 → 1440 (그대로) · Logs_1300 → 1305 · Cluster_1160 → 1167 · Logs_1020 → 1040
    ///   BigHouse_760 → 760 · Island_700 → 670 · Cluster_600 → 600 · Trees_330 → 330
    /// 이 표 안에서는 모두 25m를 못 지킨다(물체 자신의 높이 폭이 크다) — 가장 많이 떼어 둔 값이다.
    /// </summary>
    public static class StormBodyLayout
    {
        /// <summary>시뮬 틱 간격(LOPRoom 서버 50Hz).</summary>
        public const float TickSeconds = 0.02f;

        // 사인 sin(k·T)의 한 바퀴를 틱 수로.
        private static int Period(float k) => Mathf.Max(1, Mathf.RoundToInt(2f * Mathf.PI / (k * TickSeconds)));

        // 초당 라디안 → 틱당 도.
        private static float Rate(float radPerSecond) => radPerSecond * Mathf.Rad2Deg * TickSeconds;

        private const float Deg = Mathf.Rad2Deg;

        private const int Grass = 0x7cc265, Bark = 0x7a5232, Leaf = 0x4f9e4a, Dirt = 0x8a6242;
        private const int WallA = 0xf2e6cf, WallB = 0xe7cfa8, Trim = 0x6b4b36, BarnRed = 0xb8402f, BarnRoof = 0x6b3a2a, HayColor = 0xe2c25a;
        private static readonly int[] RoofColors = { 0xd2553f, 0x3f7fd2, 0x4fa35a, 0xe08a2e, 0x8b8f99, 0x9b59b6 };

        private sealed class Rnd
        {
            private readonly int seed;
            private int n;
            public Rnd(int seed) { this.seed = seed * 31 + 1000; }
            public float Next() => StormJitter.Jitter(seed, n++);
        }

        public static List<StormBodySpec> ForMap(int mapId)
        {
            var list = new List<StormBodySpec>();
            if (mapId != StormHazardLayout.TyphoonEyeMapId) return list;

            list.Add(Island("Island_1440", 1440f, 3, spin: 1f, yawRadians: 0f, gaps: new[] { new Vector2(-17.2f, 34.4f), new Vector2(172.9f, 13.8f) }, Village));
            AddLogs(list, "Logs_1300_", 1305f, 5, 24, 1.0f);
            AddCluster(list, "Cluster_1160_", 1167f, 8, 7f);
            AddLogs(list, "Logs_1020_", 1040f, 23, 28, 1.25f);
            list.Add(BigHouse("BigHouse_760", 760f, 67));
            list.Add(Island("Island_700", 670f, 9, spin: 1.4f, yawRadians: 0.5f, gaps: new[] { new Vector2(194.8f, 28.6f), new Vector2(34.4f, 10.3f), new Vector2(286.5f, 9.2f) }, Farm));
            AddCluster(list, "Cluster_600_", 600f, 59, 6f);
            AddTrees(list, "Trees_330_", 330f, 53);
            return list;
        }

        // ---------- 땅 위에 얹힌 것 ----------

        private struct Spot
        {
            public char Kind;
            public float ThetaRadians, Radius, W, D, H, Scale;
        }

        private static Spot House(float th, float r, float w, float d, float h) => new Spot { Kind = 'h', ThetaRadians = th, Radius = r, W = w, D = d, H = h };
        private static Spot Barn(float th, float r, float w, float d, float h) => new Spot { Kind = 'b', ThetaRadians = th, Radius = r, W = w, D = d, H = h };
        private static Spot Hay(float th, float r) => new Spot { Kind = 'y', ThetaRadians = th, Radius = r };
        private static Spot Tree(float th, float r, float s) => new Spot { Kind = 't', ThetaRadians = th, Radius = r, Scale = s };

        private static readonly Spot[] Village =
        {
            House(1.6f, 22f, 9f, 8f, 6f), House(2.4f, 38f, 10f, 9f, 7f), House(4.6f, 18f, 8f, 8f, 6f), House(5.6f, 38f, 9f, 10f, 6f),
            Tree(2.0f, 12f, 1.3f), Tree(4.0f, 44f, 1.5f), Tree(5.1f, 26f, 1.6f), Tree(1.2f, 44f, 1.2f),
        };

        private static readonly Spot[] Farm =
        {
            Barn(0.9f, 26f, 16f, 12f, 9f), Hay(1.6f, 40f), Hay(2.2f, 14f), Hay(5.2f, 30f),
            Tree(2.7f, 30f, 1.5f), Tree(5.9f, 44f, 1.4f), House(4.4f, 40f, 8f, 8f, 6f),
        };

        private static StormBodyPart Box(StormBodyPartKind kind, Vector3 center, Vector3 size, Quaternion rot, int color) =>
            new StormBodyPart(kind, StormBodyShape.Box, center, size, rot, color);

        // 집: 몸통 상자 + 사각뿔 지붕. origin = 집 바닥 한가운데. 지붕 그림의 높이는 min(w,d)*0.55, 바닥 반폭은 RoofHalf*w·RoofHalf*d.
        private const float RoofHalf = 0.5303f;

        /// <summary>지붕 판정 상자 셋의 단 경계(뿔 높이 대비). 그림이 같은 값을 읽는다.</summary>
        public static readonly float[] RoofSteps = { 0f, 0.22f, 0.5f, 0.75f };

        /// <summary>첫 단 상자의 높이 비율(뿔 높이 대비).</summary>
        public static float RoofFirstHeightFraction => RoofSteps[1];

        /// <summary>첫 단 상자의 폭 비율(뿔 바닥 폭 대비).</summary>
        public static float RoofFirstWidthFraction => 1f - RoofSteps[1];

        private static void AddHouse(List<StormBodyPart> parts, Vector3 origin, float yawDegrees, float w, float d, float bodyH,
            StormBodyPartKind bodyKind, int wallColor, int roofColor, bool chimney)
        {
            Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
            Vector3 L(float x, float y, float z) => origin + rot * new Vector3(x, y, z);

            parts.Add(Box(bodyKind, L(0f, bodyH * 0.5f, 0f), new Vector3(w, bodyH, d), rot, wallColor));
            // 지붕 판정은 뿔 안에 들어가는 상자 셋을 쌓은 것 — 각 상자의 윗 모서리가 뿔 표면에 닿아 그림보다 크지 않다.
            float roofH = Mathf.Min(w, d) * 0.55f;
            float[] steps = RoofSteps;
            for (int k = 0; k < 3; k++)
            {
                float shrink = 1f - steps[k + 1];
                float h = (steps[k + 1] - steps[k]) * roofH;
                parts.Add(Box(StormBodyPartKind.Roof, L(0f, bodyH + (steps[k] * roofH) + h * 0.5f, 0f),
                    new Vector3(2f * RoofHalf * w * shrink, h, 2f * RoofHalf * d * shrink), rot, roofColor));
            }
            if (chimney)
            {
                parts.Add(new StormBodyPart(StormBodyPartKind.Chimney, StormBodyShape.None, L(w * 0.25f, bodyH + 2.5f, -d * 0.15f), new Vector3(2f, 4f, 2f), rot, 0x8c5a45));
            }
        }

        // ---------- 땅덩이 ----------

        private static StormBodySpec Island(string name, float y, int seed, float spin, float yawRadians, Vector2[] gaps, Spot[] spots)
        {
            var r = new Rnd(seed);
            var shape = new StormIslandShape { Radius = 70f, Depth = 5f, Gaps = gaps, Seed = seed };
            float ph = r.Next() * 6f;
            var spec = new StormBodySpec
            {
                Mass = 20000f,   // 섬 — 몸을 칠 때의 무게(kg, MovingImpact)
                Name = name,
                Island = shape,
                Motion = new StormBodyMotion
                {
                    OrbitRadius = 0f, OpenRadius = 0f, StartDegrees = ph * Deg,
                    OrbitWobble = 2.5f, OrbitWobblePeriod = Period(0.21f),
                    Y = y, Bob = 2.2f, BobPeriod = Period(0.5f),
                    YawStartDegrees = yawRadians * Deg, YawDegreesPerTick = Rate(0.07f * spin),
                    YawSwayDegrees = 0.25f * Deg, YawSwayPeriod = Period(0.19f * spin),
                    PitchDegrees = 5f, PitchPeriod = Period(0.31f), RollDegrees = 4f, RollPeriod = Period(0.27f),
                    Phase = ph,
                },
            };
            spec.Parts.Add(new StormBodyPart(StormBodyPartKind.IslandSlab, StormBodyShape.IslandMesh, Vector3.zero, Vector3.zero, Quaternion.identity, Grass));

            foreach (Spot sp in spots)
            {
                float yaw = r.Next() * 6f * Deg;
                float roofPick = r.Next(), wallPick = r.Next();
                if (!TryPlace(shape, sp, yaw, out Vector3 at)) continue;

                Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
                switch (sp.Kind)
                {
                    case 'h':
                        AddHouse(spec.Parts, at, yaw, sp.W, sp.D, sp.H, StormBodyPartKind.HouseBody, wallPick < 0.5f ? WallB : WallA, RoofColors[(int)(roofPick * RoofColors.Length)], false);
                        break;
                    case 'b':
                        AddHouse(spec.Parts, at, yaw, sp.W, sp.D, sp.H, StormBodyPartKind.Barn, BarnRed, BarnRoof, false);
                        break;
                    case 'y':
                        spec.Parts.Add(Box(StormBodyPartKind.Hay, at + Vector3.up * 2.2f, new Vector3(3f, 3.1f, 3.1f), rot, HayColor));
                        break;
                    default:
                        AddTree(spec.Parts, at, sp.Scale);
                        break;
                }
            }
            return spec;
        }

        // 발자국 네 귀퉁이(나무는 동서남북 네 점)에 반 미터 여유를 더해 전부 땅 위에 있어야 한다.
        // 틈이나 가장자리에 걸치면 원래 각도에서 좌우로 0.5°씩 넓혀 가며 가장 가까운 자리로 옮긴다(최대 ±70°).
        private static bool TryPlace(in StormIslandShape shape, Spot sp, float yawDegrees, out Vector3 at)
        {
            at = default;
            float baseDeg = sp.ThetaRadians * Deg;
            for (int step = 0; step <= 140; step++)
            {
                float shift = ((step + 1) / 2) * 0.5f * (step % 2 == 1 ? 1f : -1f);
                float th = (baseDeg + shift) * Mathf.Deg2Rad;
                var center = new Vector3(sp.Radius * Mathf.Cos(th), 0f, -sp.Radius * Mathf.Sin(th));
                if (FootprintSolid(shape, sp, yawDegrees, center))
                {
                    at = center;
                    return true;
                }
            }
            return false;
        }

        private static bool FootprintSolid(in StormIslandShape shape, Spot sp, float yawDegrees, Vector3 center)
        {
            const float margin = 0.5f;
            if (sp.Kind == 't')
            {
                float rad = 2.4f * sp.Scale + margin;
                return StormIsland.IsSolid(shape, center.x + rad, center.z) && StormIsland.IsSolid(shape, center.x - rad, center.z)
                    && StormIsland.IsSolid(shape, center.x, center.z + rad) && StormIsland.IsSolid(shape, center.x, center.z - rad);
            }
            float hw = sp.Kind == 'y' ? 1.55f : sp.W * 0.5f, hd = sp.Kind == 'y' ? 1.55f : sp.D * 0.5f;
            if (sp.Kind == 'y') hw = 1.5f;
            Quaternion rot = Quaternion.Euler(0f, yawDegrees, 0f);
            for (int sx = -1; sx <= 1; sx += 2)
            {
                for (int sz = -1; sz <= 1; sz += 2)
                {
                    Vector3 c = center + rot * new Vector3(sx * (hw + margin), 0f, sz * (hd + margin));
                    if (!StormIsland.IsSolid(shape, c.x, c.z)) return false;
                }
            }
            return true;
        }

        private static void AddTree(List<StormBodyPart> parts, Vector3 at, float s)
        {
            parts.Add(new StormBodyPart(StormBodyPartKind.Trunk, StormBodyShape.Capsule, at + Vector3.up * (2f * s), new Vector3(0.6f * s, 4f * s, 0f), Quaternion.identity, Bark));
            parts.Add(new StormBodyPart(StormBodyPartKind.Crown, StormBodyShape.Sphere, at + Vector3.up * (5.2f * s), new Vector3(2.4f * s, 0f, 0f), Quaternion.identity, Leaf));
        }

        // ---------- 초거대 집 ----------

        private static StormBodySpec BigHouse(string name, float y, int seed)
        {
            var r = new Rnd(seed);
            float ph = r.Next() * 6f;
            var spec = new StormBodySpec
            {
                Mass = 8000f,   // 큰 집 — 몸을 칠 때의 무게(kg, MovingImpact)
                Name = name,
                Motion = new StormBodyMotion
                {
                    OrbitRadius = 0f, OpenRadius = 0f, StartDegrees = ph * Deg, OrbitWobble = 1f, OrbitWobblePeriod = Period(0.19f),
                    Y = y, Bob = 2.5f, BobPeriod = Period(0.45f),
                    YawStartDegrees = ph * Deg, YawDegreesPerTick = 0f, YawSwayDegrees = 3f, YawSwayPeriod = Period(0.2f),
                    PitchDegrees = 0.08f * Deg, PitchPeriod = Period(0.29f), RollDegrees = 0.07f * Deg, RollPeriod = Period(0.33f),
                    Phase = ph,
                },
            };

            const float S = 66f, T = 2.6f, H = 8f;
            float[] lines = { -S, -S / 3f, S / 3f, S };
            foreach (float z in lines)
            {
                spec.Parts.Add(Box(StormBodyPartKind.Wall, new Vector3(0f, H / 2f + 0.3f, z), new Vector3(S * 2f + T, H + 0.6f, T), Quaternion.identity, WallA));
            }
            foreach (float x in lines)
            {
                spec.Parts.Add(Box(StormBodyPartKind.Wall, new Vector3(x, H / 2f + 0.3f, 0f), new Vector3(T, H + 0.6f, S * 2f + T), Quaternion.identity, WallA));
            }

            float cell = 2f * S / 3f;
            float Cx(int i) => -S + cell * (i + 0.5f);
            void Roof(int i, int j, int color) =>
                spec.Parts.Add(Box(StormBodyPartKind.RoofPiece, new Vector3(Cx(i), H + 1.5f, Cx(j)), new Vector3(cell, 2.4f, cell), Quaternion.identity, color));
            Roof(0, 0, 0xd2553f); Roof(2, 1, 0x3f7fd2); Roof(1, 0, 0x4fa35a); Roof(0, 2, 0xe08a2e);

            spec.Parts.Add(Box(StormBodyPartKind.Floor, new Vector3(Cx(1), 0.5f, Cx(2)), new Vector3(cell, 1f, cell), Quaternion.identity, Trim));
            //  소파 판정은 앉는 자리 덩이만 — 등받이·팔걸이는 그림이 더 크다.
            spec.Parts.Add(Box(StormBodyPartKind.Sofa, new Vector3(Cx(1), 1.8f, Cx(2) - 6f), new Vector3(9f, 1.6f, 3.5f), Quaternion.identity, 0x4c7bd1));
            return spec;
        }

        // ---------- 통나무 떼 ----------

        private static void AddLogs(List<StormBodySpec> list, string prefix, float y, int seed, int count, float speed)
        {
            var r = new Rnd(seed);
            for (int i = 0; i < count; i++)
            {
                float radius = 8f + i * (46f / count) + r.Next() * 2f;
                float len = 12f + r.Next() * 9f;
                float rad = 1.3f + r.Next() * 0.5f;
                float th0 = r.Next() * 6.28f * Deg;
                float w = speed * (0.95f / Mathf.Sqrt(radius / 10f)) * (0.9f + r.Next() * 0.2f) * (r.Next() < 0.25f ? -1f : 1f);
                float dy = (r.Next() - 0.5f) * 16f;
                float ph = r.Next() * 6f;
                float sp = 0.6f + r.Next() * 0.9f;

                // 통나무 축이 바깥쪽을 향한다. 요(YawStart·PerTick·Sway)가 공전각의 부호만 뒤집은 값이고 흔들림 위상도 맞춰(YawSwayPhase) 늘 같은 방향을 본다.
                var spec = new StormBodySpec
                {
                    Name = $"{prefix}{i:00}",
                    Motion = new StormBodyMotion
                    {
                        OrbitRadius = radius, OpenRadius = radius, StartDegrees = th0, DegreesPerTick = Rate(w),
                        SwayDegrees = 0.25f * Deg, SwayPeriod = Period(0.4f),
                        OrbitWobble = 2.5f, OrbitWobblePeriod = Period(0.33f),
                        Y = y + dy * 1.6f, Bob = 2.5f, BobPeriod = Period(0.6f),
                        YawStartDegrees = -th0, YawDegreesPerTick = -Rate(w), YawSwayDegrees = -0.25f * Deg, YawSwayPeriod = Period(0.4f), YawSwayPhase = -2f,
                        PitchDegrees = 0.5f * Deg, PitchPeriod = Period(sp), RollDegrees = 0.55f * Deg, RollPeriod = Period(0.8f * sp),
                        Phase = ph,
                    },
                };
                spec.Parts.Add(new StormBodyPart(StormBodyPartKind.Log, StormBodyShape.Capsule, Vector3.zero, new Vector3(rad, len, 0f), Quaternion.Euler(0f, 0f, 90f), Bark));
                list.Add(spec);
            }
        }

        // ---------- 재주넘는 거목 ----------

        private static void AddTrees(List<StormBodySpec> list, string prefix, float y, int seed)
        {
            var r = new Rnd(seed);
            float[] rings = { 10f, 22f, 33f, 44f, 52f };
            float[] lens = { 30f, 30f, 28f, 26f, 24f };
            for (int i = 0; i < rings.Length; i++)
            {
                float th0 = (i * 2.3f + r.Next()) * Deg;
                float w = (i % 2 == 1 ? -1f : 1f) * 0.42f / Mathf.Sqrt(rings[i] / 14f);
                float ph = r.Next() * 6f;
                float tumble = 0.75f + r.Next() * 0.4f;
                float len = lens[i];
                var spec = new StormBodySpec
                {
                    Mass = 2000f,   // 재주넘는 거목 — 몸을 칠 때의 무게(kg, MovingImpact)
                    Name = $"{prefix}{i:00}",
                    Motion = new StormBodyMotion
                    {
                        OrbitRadius = rings[i], OpenRadius = rings[i], StartDegrees = th0, DegreesPerTick = Rate(w),
                        SwayDegrees = 0.3f * Deg, SwayPeriod = Period(0.27f),
                        Y = y, Bob = 3f, BobPeriod = Period(0.4f),
                        YawStartDegrees = -th0, YawDegreesPerTick = -Rate(w), YawSwayDegrees = -0.3f * Deg, YawSwayPeriod = Period(0.27f), YawSwayPhase = -2f,
                        PitchDegrees = 0.25f * Deg, PitchPeriod = Period(0.5f),
                        RollDegrees = 0.4f * Deg, RollPeriod = Period(0.7f), RollDegreesPerTick = Rate(tumble),
                        Phase = ph,
                    },
                };
                spec.Parts.Add(new StormBodyPart(StormBodyPartKind.Trunk, StormBodyShape.Capsule, Vector3.zero, new Vector3(1.8f, len, 0f), Quaternion.identity, Bark));
                spec.Parts.Add(new StormBodyPart(StormBodyPartKind.Crown, StormBodyShape.Sphere, new Vector3(0f, len / 2f + 4f, 0f), new Vector3(5f, 0f, 0f), Quaternion.identity, Leaf));
                spec.Parts.Add(new StormBodyPart(StormBodyPartKind.RootBall, StormBodyShape.Sphere, new Vector3(0f, -len / 2f - 2.2f, 0f), new Vector3(3.6f, 0f, 0f), Quaternion.identity, Dirt));
                list.Add(spec);
            }
        }

        // ---------- 회오리에 감긴 집들 ----------

        private struct Cast
        {
            public char Kind;
            public float W, D, H, Ring, Angle;
        }

        private static readonly Cast[] ClusterCast =
        {
            new Cast { Kind = 'h', W = 20, D = 16, H = 12, Ring = 0, Angle = 0f },
            new Cast { Kind = 'h', W = 17, D = 15, H = 10, Ring = 21, Angle = 0.2f },
            new Cast { Kind = 'b', W = 22, D = 15, H = 13, Ring = 22, Angle = 1.25f },
            new Cast { Kind = 'h', W = 16, D = 16, H = 11, Ring = 20, Angle = 2.3f },
            new Cast { Kind = 'o', W = 24, D = 8, H = 7, Ring = 23, Angle = 3.3f },
            new Cast { Kind = 'h', W = 18, D = 14, H = 10, Ring = 21, Angle = 4.25f },
            new Cast { Kind = 'h', W = 15, D = 15, H = 12, Ring = 20, Angle = 5.3f },
        };

        private static void AddCluster(List<StormBodySpec> list, string prefix, float y, int seed, float periodSeconds)
        {
            var r = new Rnd(seed);
            int breath = Mathf.RoundToInt(periodSeconds / TickSeconds);
            for (int i = 0; i < ClusterCast.Length; i++)
            {
                Cast c = ClusterCast[i];
                float a0 = c.Angle + (r.Next() - 0.5f) * 0.2f;
                float lag = i == 0 ? 0.08f : r.Next() * 0.1f;
                float dy = (r.Next() - 0.5f) * 10f;
                float ph = r.Next() * 6f;
                float outA = c.Ring == 0f ? r.Next() * 6.28f : 0f;
                float spin = (r.Next() - 0.5f) * 0.25f;
                float tiltA = 0.12f + r.Next() * 0.12f;
                bool wallB = r.Next() < 0.5f;
                bool center = c.Ring == 0f;
                // 바깥 고리는 반지름이 커질수록 천천히 도는데, 숨 쉬는 반지름의 가운데(+10m) 값으로 고정한다.
                float angular = center ? 1f : 22f / (c.Ring + 10f);

                var spec = new StormBodySpec
                {
                    Mass = 3000f,   // 떠도는 무리 — 몸을 칠 때의 무게(kg, MovingImpact)
                    Name = $"{prefix}{i:00}",
                    Motion = new StormBodyMotion
                    {
                        OrbitRadius = center ? 0f : c.Ring, OpenRadius = center ? 30f : c.Ring + 20f,
                        StartDegrees = (center ? outA : a0) * Deg, DegreesPerTick = Rate(0.18f * angular),
                        SwayDegrees = 0.15f * Deg * angular, SwayPeriod = Period(0.2f),
                        Y = y + dy, Bob = 2f, BobPeriod = Period(0.7f), OpenLift = 5f * Mathf.Sin(ph),
                        YawStartDegrees = ph * Deg, YawDegreesPerTick = Rate(spin),
                        PitchDegrees = tiltA * Deg, PitchPeriod = Period(0.6f),
                        RollDegrees = tiltA * Deg, RollPeriod = Period(0.47f),
                        OpenTiltDegrees = 0.18f * Mathf.Sin(ph) * Deg,
                        BreathPeriod = breath, BreathLag = Mathf.RoundToInt(lag * breath),
                        Phase = ph,
                    },
                };

                if (c.Kind == 'o')
                {
                    // 배: 모델 가운데가 물체 원점. 높이 8m(선체 4 + 선실 위까지).
                    const int hull = 0x4f7396;
                    spec.Parts.Add(Box(StormBodyPartKind.BoatHull, new Vector3(0f, -2f, 0f), new Vector3(c.W, 4f, c.D), Quaternion.identity, hull));
                    spec.Parts.Add(Box(StormBodyPartKind.BoatCabin, new Vector3(-4f, 2.2f, 0f), new Vector3(7f, 3.5f, c.D * 0.7f), Quaternion.identity, WallA));
                }
                else
                {
                    float bodyH = c.H * 0.6f;
                    float total = bodyH + Mathf.Min(c.W, c.D) * 0.55f;
                    bool barn = c.Kind == 'b';
                    AddHouse(spec.Parts, new Vector3(0f, -total / 2f, 0f), 0f, c.W, c.D, bodyH,
                        barn ? StormBodyPartKind.Barn : StormBodyPartKind.HouseBody,
                        barn ? BarnRed : (wallB ? WallB : WallA),
                        barn ? BarnRoof : RoofColors[i % RoofColors.Length], true);
                }
                list.Add(spec);
            }
        }
    }
}
