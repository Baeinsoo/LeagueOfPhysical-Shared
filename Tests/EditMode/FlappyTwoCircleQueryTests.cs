using GameFramework.Physics;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    /// <summary>
    /// <see cref="FlappyTwoCircleQuery"/> — 몸통으로 한 번, 머리 구로 한 번 쓸어 더 가까운 히트를 돌려준다.
    /// 머리가 없으면 감싸기 전과 똑같아야 한다.
    /// </summary>
    public class FlappyTwoCircleQueryTests
    {
        private static readonly FlappyHead Head = new FlappyHead(0.31f, 0.70f, 0.07f);

        //  위로 쓸 때만 맞는 천장(y). 쓸린 구 꼭대기에서 천장까지가 히트 거리다.
        private sealed class CeilingAt : ICollisionQuery
        {
            private readonly float y;
            public CeilingAt(float y) { this.y = y; }

            public CollisionHit CapsuleCast(Vector3 p1, Vector3 p2, float radius, Vector3 direction, float distance, int layerMask)
            {
                if (direction.y <= 0f)
                {
                    return CollisionHit.None;
                }
                float gap = y - (Mathf.Max(p1.y, p2.y) + radius);
                return gap >= 0f && gap <= distance
                    ? new CollisionHit(true, gap, Vector3.down, Vector3.zero, null)
                    : CollisionHit.None;
            }

            public CollisionHit Raycast(Vector3 origin, Vector3 direction, float distance, int layerMask) => CollisionHit.None;
            public CollisionHit[] OverlapSphere(Vector3 center, float radius, int layerMask) => new CollisionHit[0];
        }

        //  아래로 쓸 때만 맞는 바닥(y).
        private sealed class FloorAt : ICollisionQuery
        {
            private readonly float y;
            public FloorAt(float y) { this.y = y; }

            public CollisionHit CapsuleCast(Vector3 p1, Vector3 p2, float radius, Vector3 direction, float distance, int layerMask)
            {
                if (direction.y >= 0f)
                {
                    return CollisionHit.None;
                }
                float gap = Mathf.Min(p1.y, p2.y) - radius - y;
                return gap >= 0f && gap <= distance
                    ? new CollisionHit(true, gap, Vector3.up, Vector3.zero, null)
                    : CollisionHit.None;
            }

            public CollisionHit Raycast(Vector3 origin, Vector3 direction, float distance, int layerMask) => CollisionHit.None;
            public CollisionHit[] OverlapSphere(Vector3 center, float radius, int layerMask) => new CollisionHit[0];
        }

        //  앞(+x) 0.5 m에 선 판자. 쓸린 구의 세로 범위가 판자의 [yLow, yHigh]와 겹칠 때만 맞는다.
        private sealed class PlankAhead : ICollisionQuery
        {
            private readonly float yLow;
            private readonly float yHigh;
            public PlankAhead(float yLow, float yHigh) { this.yLow = yLow; this.yHigh = yHigh; }

            public CollisionHit CapsuleCast(Vector3 p1, Vector3 p2, float radius, Vector3 direction, float distance, int layerMask)
            {
                float bottom = Mathf.Min(p1.y, p2.y) - radius;
                float top = Mathf.Max(p1.y, p2.y) + radius;
                if (direction.x <= 0f || top < yLow || bottom > yHigh)
                {
                    return CollisionHit.None;
                }
                float gap = 0.5f - (p1.x + radius);
                return gap >= 0f && gap <= distance
                    ? new CollisionHit(true, gap, Vector3.left, Vector3.zero, null)
                    : CollisionHit.None;
            }

            public CollisionHit Raycast(Vector3 origin, Vector3 direction, float distance, int layerMask) => CollisionHit.None;
            public CollisionHit[] OverlapSphere(Vector3 center, float radius, int layerMask) => new CollisionHit[0];
        }

        private sealed class Recorder : ICollisionQuery
        {
            public static readonly CollisionHit RayHit = new CollisionHit(true, 1.5f, Vector3.up, Vector3.one, null);
            public static readonly CollisionHit[] Overlaps = new CollisionHit[2];

            public CollisionHit CapsuleCast(Vector3 p1, Vector3 p2, float radius, Vector3 direction, float distance, int layerMask)
                => CollisionHit.None;
            public CollisionHit Raycast(Vector3 origin, Vector3 direction, float distance, int layerMask) => RayHit;
            public CollisionHit[] OverlapSphere(Vector3 center, float radius, int layerMask) => Overlaps;
        }

        //  몸통 중심 y=0, 반지름 0.45의 공(선 캡슐 높이 = 지름이라 두 끝점이 같다).
        private static CollisionHit Sweep(ICollisionQuery query, Vector3 dir, float dist)
            => query.CapsuleCast(Vector3.zero, Vector3.zero, 0.45f, dir, dist, ~0);

        [Test]
        public void 머리_높이의_천장은_머리에서_막힌다()
        {
            //  몸통 꼭대기 0.45 → 천장까지 0.75, 머리 꼭대기 0.70+0.31 = 1.01 → 0.19.
            var query = new FlappyTwoCircleQuery().Reset(new CeilingAt(1.2f), Head);

            CollisionHit hit = Sweep(query, Vector3.up, 1f);

            Assert.That(hit.HasHit, Is.True);
            Assert.That(hit.Distance, Is.EqualTo(0.19f).Within(1e-4f));
        }

        [Test]
        public void 머리가_없으면_감싸기_전과_같다()
        {
            var inner = new CeilingAt(1.2f);
            var query = new FlappyTwoCircleQuery().Reset(inner, FlappyHead.None);

            CollisionHit wrapped = Sweep(query, Vector3.up, 1f);
            CollisionHit raw = Sweep(inner, Vector3.up, 1f);

            Assert.That(wrapped.HasHit, Is.EqualTo(raw.HasHit));
            Assert.That(wrapped.Distance, Is.EqualTo(raw.Distance));
            Assert.That(wrapped.Normal, Is.EqualTo(raw.Normal));
            Assert.That(raw.Distance, Is.EqualTo(0.75f).Within(1e-4f));   // 실제로 몸통 히트가 났다
        }

        [Test]
        public void 몸통이_더_가까우면_몸통_히트()
        {
            var query = new FlappyTwoCircleQuery().Reset(new FloorAt(-0.6f), Head);

            CollisionHit hit = Sweep(query, Vector3.down, 1f);

            Assert.That(hit.HasHit, Is.True);
            Assert.That(hit.Distance, Is.EqualTo(0.15f).Within(1e-4f));
        }

        [Test]
        public void 머리_옆_빈자리의_판자는_안_닿는다()
        {
            //  머리 꼭대기 1.01 < 판자 아래 1.05.
            var query = new FlappyTwoCircleQuery().Reset(new PlankAhead(1.05f, 1.2f), Head);

            Assert.That(Sweep(query, Vector3.right, 0.4f).HasHit, Is.False);
        }

        [Test]
        public void 머리_높이의_판자는_머리에서_막힌다()
        {
            //  몸통(꼭대기 0.45)은 판자 [0.9, 1.2]에 안 닿는다 — 머리(0.39~1.01)만 닿는다. 머리 중심 x = −0.07.
            var query = new FlappyTwoCircleQuery().Reset(new PlankAhead(0.9f, 1.2f), Head);

            CollisionHit hit = Sweep(query, Vector3.right, 0.4f);

            Assert.That(hit.HasHit, Is.True);
            Assert.That(hit.Distance, Is.EqualTo(0.5f - (-0.07f + 0.31f)).Within(1e-4f));
        }

        [Test]
        public void 광선과_겹침은_그대로_넘긴다()
        {
            var query = new FlappyTwoCircleQuery().Reset(new Recorder(), Head);

            Assert.That(query.Raycast(Vector3.zero, Vector3.up, 2f, ~0).Distance, Is.EqualTo(1.5f));
            Assert.That(query.OverlapSphere(Vector3.zero, 1f, ~0), Is.SameAs(Recorder.Overlaps));
        }
    }
}
