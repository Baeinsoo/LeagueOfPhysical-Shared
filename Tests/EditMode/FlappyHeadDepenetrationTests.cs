using System.Collections.Generic;
using GameFramework.World;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>
    /// 머리 콜라이더(spec 2026-12-10 §2.1): 팩토리가 머리 자리에 구를 달고, 밀어내기가 머리로도 한 번 더 민다.
    /// 자기 몸통·머리끼리는 밀지 않아야 한다 — 그러면 새가 매 틱 튄다.
    /// </summary>
    public class FlappyHeadDepenetrationTests
    {
        private const float X0 = -900f;
        private const int MapMask = 1 << 0;

        private readonly List<GameObject> spawned = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in spawned)
            {
                if (go != null) { Object.DestroyImmediate(go); }
            }
            spawned.Clear();
        }

        private void Box(float x, float y, float w, float h)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            spawned.Add(box);
            box.transform.position = new Vector3(x, y, 0f);
            box.transform.localScale = new Vector3(w, h, 1f);
            Physics.SyncTransforms();
        }

        private UnityPhysicsBody Bird(bool withHead, out GameObject root)
        {
            var entity = FlappyWorldFixture.Bird("bird-1", withHead: withHead);
            entity.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(X0, 0f, 0f);
            entity.Add(new PhysicsConfig(BodyKind.Kinematic, freezeRotation: true, isTrigger: false));
            root = new GameObject("bird");
            spawned.Add(root);
            var body = PhysicsBodyFactory.Create(root, entity);
            Physics.SyncTransforms();
            return body;
        }

        private static readonly System.Numerics.Vector3 Feet = new System.Numerics.Vector3(X0, 0f, 0f);

        [Test]
        public void 팩토리가_머리_자리에_구를_단다()
        {
            Bird(withHead: true, out var root);

            var spheres = root.GetComponents<SphereCollider>();
            Assert.AreEqual(1, spheres.Length);
            Assert.AreEqual(0.31f, spheres[0].radius, 1e-4f);
            Assert.AreEqual(-0.07f, spheres[0].center.x, 1e-4f);
            Assert.AreEqual(1.15f, spheres[0].center.y, 1e-4f);
        }

        [Test]
        public void 머리가_없으면_구도_없다()
        {
            Bird(withHead: false, out var root);

            Assert.AreEqual(0, root.GetComponents<SphereCollider>().Length);
        }

        [Test]
        public void 머리가_파묻히면_빼낸다()
        {
            //  머리 중심 (X0−0.07, 1.15) 오른쪽 위를 덮는 상자 — 몸통(꼭대기 0.9)과는 안 겹친다.
            Box(X0 + 0.2f, 1.3f, 0.4f, 0.3f);
            var body = Bird(withHead: true, out _);

            System.Numerics.Vector3 push = body.ComputePushOut(Feet, System.Numerics.Quaternion.Identity, MapMask);
            Assert.Greater(push.Length(), 0.01f, "머리가 파묻혔는데 안 밀었다");

            System.Numerics.Vector3 again = body.ComputePushOut(Feet + push, System.Numerics.Quaternion.Identity, MapMask);
            Assert.Less(again.Length(), 0.01f, "한 번 민 뒤에도 파묻혀 있다");
        }

        [Test]
        public void 키보다_좁은_틈에서도_두_번째_밀기는_멈춘다()
        {
            //  바닥 윗면 0, 천장 아랫면 1.3 — 판정 꼭대기 1.46보다 낮아 몸통·머리가 동시에 빠질 자리가 없다.
            //  몸통은 위로, 머리는 아래로 밀린다. 다음 틱에 반대로 밀면 새가 제자리에서 떨린다.
            Box(X0, -0.5f, 6f, 1f);
            Box(X0, 1.8f, 6f, 1f);
            var body = Bird(withHead: true, out _);
            var start = Feet + new System.Numerics.Vector3(0f, -0.05f, 0f);

            System.Numerics.Vector3 first = body.ComputePushOut(start, System.Numerics.Quaternion.Identity, MapMask);
            System.Numerics.Vector3 second = body.ComputePushOut(start + first, System.Numerics.Quaternion.Identity, MapMask);

            Assert.Less(second.Length(), 0.01f, $"두 번째 밀기 {second} — 매 틱 다시 민다");
        }

        [Test]
        public void 몸이_돌아_있어도_머리는_쓸기와_같은_자리다()
        {
            //  쓸기·겹침(FlappyHead.CenterFrom)은 머리를 월드 −x 쪽 0.07에 둔다. 밀어내기가 몸 회전을 따르면 180° 돈 몸에서
            //  머리가 +x 쪽으로 가 서로 다른 자리를 본다. 이 상자는 월드 기준 머리 뒤쪽(x −0.45~−0.25)에만 겹친다.
            Box(X0 - 0.35f, 1.15f, 0.2f, 0.2f);
            var body = Bird(withHead: true, out _);
            var turned = System.Numerics.Quaternion.CreateFromAxisAngle(System.Numerics.Vector3.UnitY, Mathf.PI);

            System.Numerics.Vector3 push = body.ComputePushOut(Feet, turned, MapMask);

            Assert.Greater(push.Length(), 0.01f, "돈 몸에서 머리 자리가 쓸기와 달라 파묻힌 머리를 못 봤다");
        }

        [Test]
        public void 빈_곳에서는_밀지_않는다()
        {
            //  자기 몸통·머리 콜라이더가 마스크 안에 있어도(모든 층) 서로를 밀면 안 된다.
            var body = Bird(withHead: true, out _);

            Assert.AreEqual(System.Numerics.Vector3.Zero,
                body.ComputePushOut(Feet, System.Numerics.Quaternion.Identity, ~0));
            Assert.AreEqual(System.Numerics.Vector3.Zero,
                body.ComputePushOutExcept(Feet, System.Numerics.Quaternion.Identity, ~0, c => false));
        }

        [Test]
        public void 거름은_머리에도_걸린다()
        {
            Box(X0 + 0.2f, 1.3f, 0.4f, 0.3f);
            var body = Bird(withHead: true, out _);

            System.Numerics.Vector3 kept = body.ComputePushOutExcept(Feet, System.Numerics.Quaternion.Identity, MapMask, c => false);
            System.Numerics.Vector3 skipped = body.ComputePushOutExcept(Feet, System.Numerics.Quaternion.Identity, MapMask, c => true);

            Assert.Greater(kept.Length(), 0.01f, "거를 것이 없으면 머리를 빼내야 한다");
            Assert.AreEqual(System.Numerics.Vector3.Zero, skipped);
        }
    }
}
