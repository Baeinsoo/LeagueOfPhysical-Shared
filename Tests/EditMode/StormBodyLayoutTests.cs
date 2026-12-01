using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>태풍에 휩쓸린 물건의 배치표 — 땅덩이 모양과 회오리 집들이 닫혔을 때·열렸을 때 가운데를 어떻게 덮는지.</summary>
    public class StormBodyLayoutTests
    {
        private static List<StormBodySpec> Cast() => StormBodyLayout.ForMap(12);

        private static float Wrap360(float a) => a - Mathf.Floor(a / 360f) * 360f;

        // 틈 둘레 ±margin도 뺀다 — 틈 변이 지그재그로 몇 도 흔들린다.
        private static bool NearGap(in StormIslandShape s, float degrees, float margin)
        {
            foreach (Vector2 g in s.Gaps)
            {
                float local = Wrap360(degrees - g.x + margin);
                if (local <= g.y + margin * 2f) return true;
            }
            return false;
        }

        private static Vector3 Spot(float degrees, float radius)
        {
            float th = degrees * Mathf.Deg2Rad;
            return new Vector3(radius * Mathf.Cos(th), 0f, -radius * Mathf.Sin(th));
        }

        [Test]
        public void 태풍의_눈이_아니면_비어_있다()
        {
            Assert.AreEqual(0, StormBodyLayout.ForMap(11).Count);
            Assert.Greater(Cast().Count, 0, "양성 대조: 12번은 차 있다");
        }

        [Test]
        public void 이름은_겹치지_않고_두_번_지어도_같다()
        {
            List<string> a = Cast().Select(b => b.Name).ToList();
            List<string> b2 = Cast().Select(b => b.Name).ToList();
            CollectionAssert.AreEqual(a, b2);
            Assert.AreEqual(a.Count, a.Distinct().Count());
            foreach (string prefix in new[] { "Island_1440", "Logs_1300_", "Cluster_1160_", "Logs_1020_", "BigHouse_760", "Island_700", "Cluster_600_", "Trees_330_" })
            {
                Assert.IsTrue(a.Any(n => n.StartsWith(prefix)), prefix);
            }
        }

        [Test]
        public void 땅덩이_틈_안은_비고_밖은_찬다()
        {
            StormIslandShape s = Cast().First(b => b.Name == "Island_1440").Island.Value;
            Vector3 inGap = Spot(0f, 30f), outside = Spot(40f, 30f);
            Assert.IsFalse(StormIsland.IsSolid(s, inGap.x, inGap.z), "틈 가운데");
            Assert.IsTrue(StormIsland.IsSolid(s, outside.x, outside.z), "틈에서 떨어진 곳");
        }

        [Test]
        public void 땅덩이_테두리에_계단_구멍이_없다()
        {
            foreach (string name in new[] { "Island_1440", "Island_700" })
            {
                StormIslandShape s = Cast().First(b => b.Name == name).Island.Value;
                for (int deg = 0; deg < 360; deg++)
                {
                    if (NearGap(s, deg, 4f)) continue;
                    float edge = StormIsland.EdgeRadius(s, deg);
                    for (float r = 0.5f; r <= edge - 0.4f; r += 0.4f)
                    {
                        Vector3 p = Spot(deg, r);
                        Assert.IsTrue(StormIsland.IsSolid(s, p.x, p.z), $"{name} {deg}도 r={r}");
                    }
                }
            }
        }

        [Test]
        public void 메시는_틈을_비운다()
        {
            StormIslandShape s = Cast().First(b => b.Name == "Island_700").Island.Value;
            Mesh mesh = StormIsland.BuildMesh(s);
            try
            {
                Vector3[] v = mesh.vertices;
                int[] top = mesh.GetTriangles(0);
                Assert.Greater(top.Length, 0);
                for (int i = 0; i < top.Length; i += 3)
                {
                    Vector3 c = (v[top[i]] + v[top[i + 1]] + v[top[i + 2]]) / 3f;
                    Assert.AreEqual(0f, c.y, 1e-4f, "윗면은 y=0");
                    Assert.IsTrue(StormIsland.IsSolid(s, c.x, c.z), $"삼각형 {i / 3} 무게중심 ({c.x:F1},{c.z:F1})");
                }
                // 양성 대조: 틈 한가운데는 어떤 윗면 삼각형에도 안 든다.
                Vector3 gap = Spot(s.Gaps[0].x + s.Gaps[0].y * 0.5f, 25f);
                for (int i = 0; i < top.Length; i += 3)
                {
                    Assert.IsFalse(InsideXz(gap, v[top[i]], v[top[i + 1]], v[top[i + 2]]), "틈 가운데가 삼각형 안");
                }
            }
            finally { Object.DestroyImmediate(mesh); }
        }

        private static bool InsideXz(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            float d1 = Sign(p, a, b), d2 = Sign(p, b, c), d3 = Sign(p, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        private static float Sign(Vector3 p, Vector3 a, Vector3 b) => (p.x - b.x) * (a.z - b.z) - (a.x - b.x) * (p.z - b.z);

        // 위에서 내려다본 그림자 — 점 (x,z)에서 위아래로 뻗은 직선이 상자를 지나는가.
        private static bool CoveredFromAbove(Matrix4x4 world, StormBodyPart part, float x, float z)
        {
            Matrix4x4 m = world * Matrix4x4.TRS(part.Center, part.Rotation, Vector3.one);
            Matrix4x4 inv = m.inverse;
            Vector3 o = inv.MultiplyPoint3x4(new Vector3(x, 0f, z));
            Vector3 d = inv.MultiplyVector(Vector3.up);
            Vector3 half = part.Size * 0.5f;
            float t0 = float.NegativeInfinity, t1 = float.PositiveInfinity;
            for (int i = 0; i < 3; i++)
            {
                if (Mathf.Abs(d[i]) < 1e-6f)
                {
                    if (Mathf.Abs(o[i]) > half[i]) return false;
                    continue;
                }
                float a = (-half[i] - o[i]) / d[i], b = (half[i] - o[i]) / d[i];
                t0 = Mathf.Max(t0, Mathf.Min(a, b));
                t1 = Mathf.Min(t1, Mathf.Max(a, b));
            }
            return t0 <= t1;
        }

        private static IEnumerable<StormBodyPart> Boxes(StormBodySpec b) => b.Parts.Where(p => p.Shape == StormBodyShape.Box);

        [Test]
        public void 닫힌_회오리_집들은_가운데를_막는다()
        {
            List<StormBodySpec> cluster = Cast().Where(b => b.Name.StartsWith("Cluster_1160_")).ToList();
            Assert.AreEqual(7, cluster.Count);
            double tick = FindTick(cluster, o => o == 0.0);
            for (int x = -7; x <= 7; x++)
            {
                for (int z = -7; z <= 7; z++)
                {
                    if (x * x + z * z >= 64) continue;
                    bool covered = cluster.Any(b => Boxes(b).Any(p => CoveredFromAbove(b.Motion.WorldAt(tick), p, x, z)));
                    Assert.IsTrue(covered, $"({x},{z})가 열려 있다 — 틱 {tick}");
                }
            }
        }

        [Test]
        public void 열린_회오리_집들은_가운데가_빈다()
        {
            foreach (string prefix in new[] { "Cluster_1160_", "Cluster_600_" })
            {
                List<StormBodySpec> cluster = Cast().Where(b => b.Name.StartsWith(prefix)).ToList();
                Assert.AreEqual(7, cluster.Count, prefix);
                double tick = FindTick(cluster, o => o >= 0.95);
                foreach (StormBodySpec b in cluster)
                {
                    Matrix4x4 w = b.Motion.WorldAt(tick);
                    foreach (StormBodyPart p in Boxes(b))
                    {
                        for (int x = -12; x <= 12; x++)
                        {
                            for (int z = -12; z <= 12; z++)
                            {
                                if (x * x + z * z >= 144) continue;
                                Assert.IsFalse(CoveredFromAbove(w, p, x, z), $"{b.Name} {p.Kind}가 ({x},{z})를 덮는다");
                            }
                        }
                    }
                }
            }
        }

        private static double FindTick(List<StormBodySpec> bodies, System.Func<double, bool> ok)
        {
            for (double t = 0; t < 2000; t += 1)
            {
                if (bodies.All(b => ok(b.Motion.Openness(t)))) return t;
            }
            Assert.Fail("그런 틱이 없다");
            return -1;
        }

        private static int Count(string island, StormBodyPartKind kind) => Cast().First(b => b.Name == island).Parts.Count(p => p.Kind == kind);

        [Test]
        public void 헛간과_집이_빠지지_않는다()
        {
            Assert.AreEqual(1, Count("Island_700", StormBodyPartKind.Barn));
            Assert.AreEqual(4, Count("Island_1440", StormBodyPartKind.HouseBody));
            Assert.AreEqual(4, Count("Island_1440", StormBodyPartKind.Crown));
            Assert.AreEqual(3, Count("Island_700", StormBodyPartKind.Hay));
        }

        [Test]
        public void 땅_위_물건의_발자국은_틈이나_가장자리에_걸치지_않는다()
        {
            foreach (string name in new[] { "Island_1440", "Island_700" })
            {
                StormBodySpec spec = Cast().First(b => b.Name == name);
                StormIslandShape s = spec.Island.Value;
                foreach (StormBodyPart p in spec.Parts)
                {
                    if (p.Shape == StormBodyShape.Box && (p.Kind == StormBodyPartKind.HouseBody || p.Kind == StormBodyPartKind.Barn || p.Kind == StormBodyPartKind.Hay))
                    {
                        for (int sx = -1; sx <= 1; sx += 2)
                        {
                            for (int sz = -1; sz <= 1; sz += 2)
                            {
                                Vector3 c = p.Center + p.Rotation * new Vector3(sx * p.Size.x * 0.5f, 0f, sz * p.Size.z * 0.5f);
                                Assert.IsTrue(StormIsland.IsSolid(s, c.x, c.z), $"{name} {p.Kind} 귀퉁이 ({c.x:F1},{c.z:F1})");
                            }
                        }
                    }
                    else if (p.Kind == StormBodyPartKind.Crown)
                    {
                        float rad = p.Size.x;
                        Assert.IsTrue(StormIsland.IsSolid(s, p.Center.x + rad, p.Center.z) && StormIsland.IsSolid(s, p.Center.x - rad, p.Center.z)
                            && StormIsland.IsSolid(s, p.Center.x, p.Center.z + rad) && StormIsland.IsSolid(s, p.Center.x, p.Center.z - rad), $"{name} 나무 ({p.Center.x:F1},{p.Center.z:F1})");
                    }
                }
            }
        }

        [Test]
        public void 통나무와_거목은_흔들려도_공전_바깥쪽을_본다()
        {
            foreach (StormBodySpec b in Cast().Where(c => c.Name.StartsWith("Logs_") || c.Name.StartsWith("Trees_")))
            {
                StormBodyMotion m = b.Motion;
                m.PitchDegrees = 0f; m.RollDegrees = 0f; m.OpenTiltDegrees = 0f; m.RollDegreesPerTick = 0f;
                foreach (double tick in new[] { 0.0, 137.0, 611.0, 2500.0 })
                {
                    Matrix4x4 w = m.WorldAt(tick);
                    Vector3 pos = w.GetPosition();
                    Vector3 axis = w.rotation * Vector3.right;
                    Vector2 radial = new Vector2(pos.x, pos.z).normalized, face = new Vector2(axis.x, axis.z).normalized;
                    Assert.Greater(Vector2.Dot(radial, face), 0.999f, $"{b.Name} 틱 {tick}");
                }
            }
        }

        [Test]
        public void 지붕_판정_상자_셋은_뿔_안에_있고_아랫단은_바닥을_넓게_덮는다()
        {
            List<StormBodyPart> parts = Cast().First(b => b.Name == "Island_1440").Parts;
            int checkedHouses = 0;
            for (int i = 0; i < parts.Count; i++)
            {
                if (parts[i].Kind != StormBodyPartKind.HouseBody) continue;
                StormBodyPart body = parts[i];
                var roofs = parts.Skip(i + 1).Take(3).ToList();
                Assert.IsTrue(roofs.All(p => p.Kind == StormBodyPartKind.Roof) && roofs.Count == 3);
                float w = body.Size.x, d = body.Size.z, bodyH = body.Size.y, roofH = Mathf.Min(w, d) * 0.55f;
                Quaternion inv = Quaternion.Inverse(body.Rotation);
                float eaveY = body.Center.y + bodyH * 0.5f;
                foreach (StormBodyPart r in roofs)
                {
                    for (int c = 0; c < 8; c++)
                    {
                        var corner = new Vector3(((c & 1) * 2 - 1) * r.Size.x * 0.5f, ((c >> 1 & 1) * 2 - 1) * r.Size.y * 0.5f, ((c >> 2 & 1) * 2 - 1) * r.Size.z * 0.5f);
                        Vector3 local = inv * (r.Center + r.Rotation * corner - body.Center);
                        float h = body.Center.y + local.y - eaveY;
                        float shrink = 1f - h / roofH;
                        Assert.GreaterOrEqual(h, -1e-3f);
                        Assert.LessOrEqual(Mathf.Abs(local.x), 0.5303f * w * shrink + 1e-3f, "x가 뿔 밖");
                        Assert.LessOrEqual(Mathf.Abs(local.z), 0.5303f * d * shrink + 1e-3f, "z가 뿔 밖");
                    }
                }
                float lowest = roofs[0].Size.x * roofs[0].Size.z;
                Assert.GreaterOrEqual(lowest / (4f * 0.5303f * 0.5303f * w * d), 0.6f, "아랫단이 바닥을 덮는 비율");
                checkedHouses++;
            }
            Assert.AreEqual(4, checkedHouses);
        }

        [Test]
        public void 땅덩이_가장자리는_원통_벽까지_닿는다()
        {
            foreach (string name in new[] { "Island_1440", "Island_700" })
            {
                StormIslandShape s = Cast().First(b => b.Name == name).Island.Value;
                for (int deg = 0; deg < 360; deg++)
                {
                    Assert.GreaterOrEqual(StormIsland.EdgeRadius(s, deg), 63f, $"{name} {deg}도");
                }
            }
        }

        [Test]
        public void 땅_위_물건은_눈에_보이게_55m_안이다()
        {
            foreach (string name in new[] { "Island_1440", "Island_700" })
            {
                foreach (StormBodyPart p in Cast().First(b => b.Name == name).Parts)
                {
                    if (p.Shape == StormBodyShape.IslandMesh) continue;
                    Assert.LessOrEqual(new Vector2(p.Center.x, p.Center.z).magnitude, 55f, $"{name} {p.Kind}");
                }
            }
        }

        [Test]
        public void 초거대_집은_빙글_돌지_않고_조금만_흔들린다()
        {
            StormBodyMotion m = Cast().First(b => b.Name == "BigHouse_760").Motion;
            Assert.AreEqual(0f, m.YawDegreesPerTick, 1e-6f, "연속 요 회전");
            Assert.LessOrEqual(m.YawSwayDegrees, 3f);
            Assert.LessOrEqual(m.OrbitWobble, 1f);
        }

        [Test]
        public void 지붕_단_비율은_공개_상수다()
        {
            Assert.AreEqual(0.22f, StormBodyLayout.RoofSteps[1], 1e-6f);
            Assert.AreEqual(4, StormBodyLayout.RoofSteps.Length);
            Assert.AreEqual(1f - StormBodyLayout.RoofSteps[1], StormBodyLayout.RoofFirstWidthFraction, 1e-6f);
            Assert.AreEqual(StormBodyLayout.RoofSteps[1], StormBodyLayout.RoofFirstHeightFraction, 1e-6f);
        }
    }
}
