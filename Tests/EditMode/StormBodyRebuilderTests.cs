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

        private ObstacleField AnchorField()
        {
            var go = new GameObject("StormBodyAnchor");
            _roots.Add(go);
            var field = new ObstacleField();
            field.Add(go.AddComponent<StormBodyAnchor>());
            return field;
        }

        [Test]
        public void 표시가_아직_없으면_아무것도_안_한다()
        {
            var field = new ObstacleField();
            Assert.IsFalse(StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(0, field.All.Count);

            var go = new GameObject("StormBodyAnchor");
            _roots.Add(go);
            field.Add(go.AddComponent<StormBodyAnchor>());
            Assert.IsTrue(StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(StormBodyLayout.ForMap(StormHazardLayout.TyphoonEyeMapId).Count, field.All.Count);
        }

        [Test]
        public void 맵_표시만_있어도_새_물체를_세우고_표시는_목록에서_뺀다()
        {
            var field = new ObstacleField();
            var anchor = new GameObject("StormBodyAnchor");
            _roots.Add(anchor);
            field.Add(anchor.AddComponent<StormBodyAnchor>());

            Assert.IsTrue(StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId));
            int expected = StormBodyLayout.ForMap(StormHazardLayout.TyphoonEyeMapId).Count;
            Assert.AreEqual(expected, field.All.OfType<StormBodyVolume>().Count());
            Assert.AreEqual(expected, field.All.Count, "표시는 장애물이 아니다 — 목록에서 빠져야 한다");
        }

        [Test]
        public void 맵_씬의_표시는_씬_주입으로_장애물_목록에_들어간다()
        {
            //  씬 주입은 이 표시가 붙은 것만 찾는다(GameFramework DI). 빠지면 컴파일·시험은 통과하는데 섬이 하나도 안 선다.
            Assert.IsTrue(System.Attribute.IsDefined(typeof(StormBodyAnchor), typeof(GameFramework.SceneInjectMonoBehaviourAttribute)));

            var go = new GameObject("StormBodyAnchor");
            _roots.Add(go);
            var field = new ObstacleField();
            go.AddComponent<StormBodyAnchor>().Construct(field);
            Assert.AreEqual(1, field.All.Count);
        }

        [Test]
        public void 두_번_불러도_한_번만_짓는다()
        {
            var field = AnchorField();
            Assert.IsTrue(StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId));
            int count = field.All.Count;
            Assert.IsFalse(StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(count, field.All.Count);
        }

        [Test]
        public void 같은_맵이면_클서가_같은_이름_순서다()
        {
            var a = AnchorField();
            StormBodyRebuilder.EnsureBuilt(a, StormHazardLayout.TyphoonEyeMapId);
            var namesA = a.All.OfType<StormBodyVolume>().Select(v => v.name).ToList();

            var b = AnchorField();
            StormBodyRebuilder.EnsureBuilt(b, StormHazardLayout.TyphoonEyeMapId);
            var namesB = b.All.OfType<StormBodyVolume>().Select(v => v.name).ToList();

            CollectionAssert.AreEqual(StormBodyLayout.ForMap(StormHazardLayout.TyphoonEyeMapId).Select(s => s.Name).ToList(), namesA);
            CollectionAssert.AreEqual(namesA, namesB);
        }

        [Test]
        public void 뿌리를_지우고_다시_지으면_한_벌만_남는다()
        {
            var first = AnchorField();
            StormBodyRebuilder.EnsureBuilt(first, StormHazardLayout.TyphoonEyeMapId);
            int one = Object.FindObjectsByType<StormBodyVolume>(FindObjectsSortMode.None).Length;
            var root = first.All.OfType<StormBodyVolume>().First().transform.parent.gameObject;
            Assert.AreEqual("StormBodies", root.name);
            Object.DestroyImmediate(root);
            Assert.AreEqual(0, Object.FindObjectsByType<StormBodyVolume>(FindObjectsSortMode.None).Length, "뿌리를 지우면 물체도 사라져야 한다");

            var second = AnchorField();
            StormBodyRebuilder.EnsureBuilt(second, StormHazardLayout.TyphoonEyeMapId);
            Assert.AreEqual(one, Object.FindObjectsByType<StormBodyVolume>(FindObjectsSortMode.None).Length);
        }

        [Test]
        public void 물체는_월드_자세로_서고_뿌리는_원점이다()
        {
            var field = AnchorField();
            StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId);
            var v = field.All.OfType<StormBodyVolume>().First();
            Assert.AreEqual(Vector3.zero, v.transform.parent.position);
            Assert.AreEqual(v.WorldAt(0).GetPosition().x, v.transform.position.x, 1e-3f);
            Assert.AreEqual(v.WorldAt(0).GetPosition().y, v.transform.position.y, 1e-3f);
        }

        [Test]
        public void 땅덩이_메시는_물체를_지우면_같이_지워진다()
        {
            var field = AnchorField();
            StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId);
            var island = field.All.OfType<StormBodyVolume>().First(v => v.Island.HasValue);
            var mesh = island.GetComponentInChildren<MeshCollider>().sharedMesh;
            Assert.IsTrue(mesh != null);
            Object.DestroyImmediate(island.transform.parent.gameObject);
            Assert.IsTrue(mesh == null, "메시가 남았다");
        }

        [Test]
        public void 지은_뒤_늦게_등록된_표시는_빼기만_하고_다시_짓지_않는다()
        {
            var field = AnchorField();
            StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId);
            int count = field.All.Count;

            var late = new GameObject("StormBodyAnchor");
            _roots.Add(late);
            field.Add(late.AddComponent<StormBodyAnchor>());
            Assert.IsFalse(StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(count, field.All.Count, "중복으로 지었거나 표시가 남았다");
            Assert.AreEqual(count, Object.FindObjectsByType<StormBodyVolume>(FindObjectsSortMode.None).Length);
        }

        [Test]
        public void 뿌리를_지우면_같은_필드에서_물체가_빠진다()
        {
            var field = AnchorField();
            StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId);
            Assert.Greater(field.All.Count, 0);
            var root = field.All.OfType<StormBodyVolume>().First().transform.parent.gameObject;
            Object.DestroyImmediate(root);
            Assert.AreEqual(0, field.All.Count, "파괴된 물체가 필드에 남았다");
        }

        [Test]
        public void 뿌리가_파괴된_뒤_표시가_다시_들어오면_다시_짓는다()
        {
            var field = AnchorField();
            StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId);
            var root = field.All.OfType<StormBodyVolume>().First().transform.parent.gameObject;
            Object.DestroyImmediate(root);

            var again = new GameObject("StormBodyAnchor");
            _roots.Add(again);
            field.Add(again.AddComponent<StormBodyAnchor>());
            Assert.IsTrue(StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId));
            Assert.AreEqual(StormBodyLayout.ForMap(StormHazardLayout.TyphoonEyeMapId).Count, field.All.Count);
        }

        [Test]
        public void 지은_뒤_매_틱_부르면_필드_목록을_할당하지_않는다()
        {
            var field = AnchorField();
            StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId);
            StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId);
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) StormBodyRebuilder.EnsureBuilt(field, StormHazardLayout.TyphoonEyeMapId);
            long used = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Less(used, 2000, "매 틱 할당한다: " + used);
        }
    }
}
