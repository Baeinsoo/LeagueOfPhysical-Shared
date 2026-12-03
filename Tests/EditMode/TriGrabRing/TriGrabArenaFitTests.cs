using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LOP.TriGrab.Tests
{
    public class TriGrabArenaFitTests
    {
        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        GameObject Make(string name)
        {
            var go = new GameObject(name);
            _made.Add(go);
            return go;
        }

        // 맵 루트 이름을 흉내 낸 가짜 루트들.
        List<GameObject> FakeMap()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor";
            _made.Add(floor);
            return new List<GameObject> { floor, Make("ArenaLook"), Make("InnerFence"), Make("OuterWall"), Make("SpawnPoint1") };
        }

        // 점과 상자 콜라이더 사이 거리(안이면 0). 상자는 배율 1, y축으로만 돈다.
        static float Distance(BoxCollider box, Vector3 p)
        {
            var local = box.transform.InverseTransformPoint(p) - box.center;
            var half = box.size / 2f;
            var outside = new Vector3(
                Mathf.Max(0f, Mathf.Abs(local.x) - half.x),
                Mathf.Max(0f, Mathf.Abs(local.y) - half.y),
                Mathf.Max(0f, Mathf.Abs(local.z) - half.z));
            return outside.magnitude;
        }

        static List<BoxCollider> Walls(GameObject root)
        {
            var list = new List<BoxCollider>();
            foreach (var b in root.GetComponentsInChildren<BoxCollider>())
                if (b.name != TriGrabArenaFit.FloorPieceName) list.Add(b);
            return list;
        }

        static Vector3 At(double s, double r, float y)
        {
            var p = TriGrabTrack.Point(s, r);
            return new Vector3(p.X, y, p.Y);
        }

        [Test]
        public void 길_가운데의_몸은_어떤_벽에도_안_닿는다()
        {
            var built = TriGrabArenaFit.Fit(FakeMap());
            _made.Add(built);
            var walls = Walls(built);
            Assert.Greater(walls.Count, 4 + 2 * TriGrabArenaFit.ArcSegments, "곧은 쪽 + 반원 조각");
            for (int i = 0; i < 64; i++)
            {
                var p = At(i * TriGrabTrack.Perimeter / 64, TriGrabTrack.Seat, 0.2f);
                foreach (var w in walls)
                    Assert.Greater(Distance(w, p), TriGrabConfig.BodyRadius, $"{w.name} at s#{i}");
            }
        }

        [Test]
        public void 울타리와_바깥_벽은_길_양쪽을_빈틈없이_막는다()
        {
            var built = TriGrabArenaFit.Fit(FakeMap());
            _made.Add(built);
            var walls = Walls(built);
            for (int i = 0; i < 256; i++)
            {
                double s = (i + 0.37) * TriGrabTrack.Perimeter / 256;
                foreach (var r in new[] { TriGrabTrack.FenceOuter - 0.05, TriGrabTrack.WallInner + 0.05 })
                {
                    var p = At(s, r, 0.2f);
                    bool inside = false;
                    foreach (var w in walls) if (Distance(w, p) <= 1e-4f) { inside = true; break; }
                    Assert.IsTrue(inside, $"s={s:F3} r={r:F2}");
                }
            }
        }

        [Test]
        public void 원형_조각은_끄고_바닥_콜라이더는_남기며_두_번_불러도_하나()
        {
            var roots = FakeMap();
            var built = TriGrabArenaFit.Fit(roots);
            _made.Add(built);
            Assert.IsNotNull(built);
            Assert.AreEqual(TriGrabArenaFit.TrackRootName, built.name);
            foreach (var r in roots)
            {
                if (r.name == "ArenaLook" || r.name == "InnerFence" || r.name == "OuterWall") Assert.IsFalse(r.activeSelf, r.name);
                if (r.name == "SpawnPoint1") Assert.IsTrue(r.activeSelf);
                if (r.name == "Floor")
                {
                    Assert.IsTrue(r.activeSelf);
                    Assert.IsTrue(r.GetComponent<Collider>().enabled, "바닥 콜라이더는 남는다");
                    Assert.IsFalse(r.GetComponent<Renderer>().enabled);
                }
            }
            roots.Add(built);
            Assert.IsNull(TriGrabArenaFit.Fit(roots), "이미 지었으면 다시 짓지 않는다");

            // 바닥 상자가 트랙 바깥 벽까지 덮는다.
            var floor = built.transform.Find(TriGrabArenaFit.FloorPieceName).GetComponent<BoxCollider>();
            for (int i = 0; i < 64; i++)
                Assert.LessOrEqual(Distance(floor, At(i * TriGrabTrack.Perimeter / 64, TriGrabTrack.WallInner, -0.01f)), 1e-4f);
        }
    }
}
