using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class StormBodyRebuilderTests
    {
        private readonly List<GameObject> _roots = new List<GameObject>();

        [TearDown]
        public void Cleanup()
        {
            foreach (var go in _roots)
            {
                if (go != null) Object.DestroyImmediate(go);
            }
            _roots.Clear();
            foreach (var v in Object.FindObjectsByType<StormBodyVolume>(FindObjectsSortMode.None))
            {
                if (v != null) Object.DestroyImmediate(v.gameObject);
            }
            foreach (var r in GameObject.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (r != null && r.name == "StormBodies") Object.DestroyImmediate(r.gameObject);
            }
        }

        private GameObject Old<T>(string name) where T : Component
        {
            var go = new GameObject(name);
            _roots.Add(go);
            go.AddComponent<T>();
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plate.name = "Plate";
            plate.transform.SetParent(go.transform, false);
            return go;
        }

        private ObstacleField OldField(out GameObject[] olds)
        {
            olds = new[] { Old<SpinnerVolume>("Disc_1440"), Old<IrisVolume>("Iris_1160"), Old<SpinnerVolume>("Mill_330") };
            var field = new ObstacleField();
            foreach (var o in olds) field.Add((IPosedObstacle)o.GetComponent<SpinnerVolume>() ?? o.GetComponent<IrisVolume>());
            return field;
        }

        [Test]
        public void 옛_장애물을_빼고_새_물체를_세운다()
        {
            var field = OldField(out var olds);
            bool built = StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId);

            Assert.IsTrue(built);
            foreach (var o in olds)
            {
                Assert.IsFalse(field.All.Any(a => ReferenceEquals(a, o.GetComponent<SpinnerVolume>()) || ReferenceEquals(a, o.GetComponent<IrisVolume>())), o.name);
                foreach (var col in o.GetComponentsInChildren<Collider>()) Assert.IsFalse(col.enabled, o.name);
                foreach (var r in o.GetComponentsInChildren<Renderer>()) Assert.IsFalse(r.enabled, o.name);
            }
            int expected = StormBodyLayout.ForMap(StormHazardLayout.TyphoonEyeMapId).Count;
            Assert.Greater(expected, 0);
            Assert.AreEqual(expected, field.All.OfType<StormBodyVolume>().Count());
            Assert.AreEqual(expected, field.All.Count);
        }

        [Test]
        public void 옛_장애물이_아직_없으면_아무것도_안_한다()
        {
            var field = new ObstacleField();
            Assert.IsFalse(StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(0, field.All.Count);

            var old = Old<SpinnerVolume>("Disc_1440");
            field.Add(old.GetComponent<SpinnerVolume>());
            Assert.IsTrue(StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(StormBodyLayout.ForMap(StormHazardLayout.TyphoonEyeMapId).Count, field.All.Count);
        }

        [Test]
        public void 레이저를_비운다()
        {
            var field = OldField(out _);
            var lasers = new LaserField();
            lasers.Add(new Laser(System.Numerics.Vector3.Zero, 10f, 0.5f, 0f, 0f, 0f, 0, 0, 0));
            StormBodyRebuilder.EnsureBuilt(field, lasers, StormHazardLayout.TyphoonEyeMapId);
            Assert.AreEqual(0, lasers.All.Count);
        }

        [Test]
        public void 두_번_불러도_한_번만_짓는다()
        {
            var field = OldField(out _);
            Assert.IsTrue(StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId));
            int count = field.All.Count;
            Assert.IsFalse(StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(count, field.All.Count);
        }

        [Test]
        public void 같은_맵이면_클서가_같은_이름_순서다()
        {
            var a = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(a, null, StormHazardLayout.TyphoonEyeMapId);
            var namesA = a.All.OfType<StormBodyVolume>().Select(v => v.name).ToList();

            var b = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(b, null, StormHazardLayout.TyphoonEyeMapId);
            var namesB = b.All.OfType<StormBodyVolume>().Select(v => v.name).ToList();

            CollectionAssert.AreEqual(StormBodyLayout.ForMap(StormHazardLayout.TyphoonEyeMapId).Select(s => s.Name).ToList(), namesA);
            CollectionAssert.AreEqual(namesA, namesB);
        }

        [Test]
        public void 이름으로_옛_장애물을_가른다()
        {
            Assert.IsTrue(StormBodyRebuilder.IsReplacedName("Disc_760"));
            Assert.IsTrue(StormBodyRebuilder.IsReplacedName("Mill_330"));
            Assert.IsTrue(StormBodyRebuilder.IsReplacedName("Iris_900"));
            Assert.IsFalse(StormBodyRebuilder.IsReplacedName("Island_1440"));
        }

        [Test]
        public void 뿌리를_지우고_다시_지으면_한_벌만_남는다()
        {
            var first = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(first, null, StormHazardLayout.TyphoonEyeMapId);
            int one = Object.FindObjectsByType<StormBodyVolume>(FindObjectsSortMode.None).Length;
            var root = first.All.OfType<StormBodyVolume>().First().transform.parent.gameObject;
            Assert.AreEqual("StormBodies", root.name);
            Object.DestroyImmediate(root);
            Assert.AreEqual(0, Object.FindObjectsByType<StormBodyVolume>(FindObjectsSortMode.None).Length, "뿌리를 지우면 물체도 사라져야 한다");

            var second = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(second, null, StormHazardLayout.TyphoonEyeMapId);
            Assert.AreEqual(one, Object.FindObjectsByType<StormBodyVolume>(FindObjectsSortMode.None).Length);
        }

        [Test]
        public void 물체는_월드_자세로_서고_뿌리는_원점이다()
        {
            var field = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId);
            var v = field.All.OfType<StormBodyVolume>().First();
            Assert.AreEqual(Vector3.zero, v.transform.parent.position);
            Assert.AreEqual(v.WorldAt(0).GetPosition().x, v.transform.position.x, 1e-3f);
            Assert.AreEqual(v.WorldAt(0).GetPosition().y, v.transform.position.y, 1e-3f);
        }

        [Test]
        public void 땅덩이_메시는_물체를_지우면_같이_지워진다()
        {
            var field = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId);
            var island = field.All.OfType<StormBodyVolume>().First(v => v.Island.HasValue);
            var mesh = island.GetComponentInChildren<MeshCollider>().sharedMesh;
            Assert.IsTrue(mesh != null);
            Object.DestroyImmediate(island.transform.parent.gameObject);
            Assert.IsTrue(mesh == null, "메시가 남았다");
        }

        [Test]
        public void 지은_뒤_늦게_등록된_옛_장애물은_치우기만_하고_다시_짓지_않는다()
        {
            var field = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId);
            int count = field.All.Count;

            var late = Old<SpinnerVolume>("Disc_760");
            field.Add(late.GetComponent<SpinnerVolume>());
            Assert.IsFalse(StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(count, field.All.Count, "중복으로 지었다");
            Assert.AreEqual(count, Object.FindObjectsByType<StormBodyVolume>(FindObjectsSortMode.None).Length);
            foreach (var col in late.GetComponentsInChildren<Collider>()) Assert.IsFalse(col.enabled);
        }

        [Test]
        public void 지은_뒤_늦게_등록된_레이저는_다음_호출에서_비운다()
        {
            var field = OldField(out _);
            var lasers = new LaserField();
            StormBodyRebuilder.EnsureBuilt(field, lasers, StormHazardLayout.TyphoonEyeMapId);
            lasers.Add(new Laser(System.Numerics.Vector3.Zero, 10f, 0.5f, 0f, 0f, 0f, 0, 0, 0));
            StormBodyRebuilder.EnsureBuilt(field, lasers, StormHazardLayout.TyphoonEyeMapId);
            Assert.AreEqual(0, lasers.All.Count);
        }

        [Test]
        public void 뿌리를_지우면_같은_필드에서_물체가_빠진다()
        {
            var field = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId);
            Assert.Greater(field.All.Count, 0);
            var root = field.All.OfType<StormBodyVolume>().First().transform.parent.gameObject;
            Object.DestroyImmediate(root);
            Assert.AreEqual(0, field.All.Count, "파괴된 물체가 필드에 남았다");
        }

        [Test]
        public void 뿌리가_파괴된_뒤_옛_장애물이_다시_들어오면_다시_짓는다()
        {
            var field = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId);
            var root = field.All.OfType<StormBodyVolume>().First().transform.parent.gameObject;
            Object.DestroyImmediate(root);

            var old = Old<SpinnerVolume>("Disc_1440");
            field.Add(old.GetComponent<SpinnerVolume>());
            Assert.IsTrue(StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(StormBodyLayout.ForMap(StormHazardLayout.TyphoonEyeMapId).Count, field.All.Count);
        }

        [Test]
        public void 지은_뒤_매_틱_부르면_필드_목록을_할당하지_않는다()
        {
            var field = OldField(out _);
            StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId);
            StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId);
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) StormBodyRebuilder.EnsureBuilt(field, null, StormHazardLayout.TyphoonEyeMapId);
            long used = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Less(used, 2000, "매 틱 할당한다: " + used);
        }
    }
}
