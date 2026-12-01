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
                Object.DestroyImmediate(v.gameObject);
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
    }
}
