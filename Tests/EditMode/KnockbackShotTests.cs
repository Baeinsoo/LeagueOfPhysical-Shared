using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class KnockbackShotTests
    {
        const float Speed = 17f;
        const float Dt = 0.02f;

        [Test]
        public void 탄은_직선으로_간다()
        {
            var shot = new KnockbackShot("a", 0, Vector2.zero, new Vector2(1, 0));
            var p = shot.PositionAt(10, Speed, Dt);
            Assert.AreEqual(3.4f, p.x, 1e-4f);
            Assert.AreEqual(0f, p.y, 1e-4f);
        }

        [Test]
        public void 방향은_단위_벡터로_정규화된다()
        {
            var shot = new KnockbackShot("a", 0, Vector2.zero, new Vector2(3, 4));
            Assert.AreEqual(1f, shot.Direction.magnitude, 1e-5f);
        }

        [Test]
        public void 사거리를_넘은_다음_틱에_다_쓴_탄()
        {
            var shot = new KnockbackShot("a", 0, Vector2.zero, new Vector2(1, 0));
            //  39틱에 13 m를 넘지만(13.26) 그 틱 선분까지 판정하려고 살려 두고, 40틱에 정리한다.
            Assert.IsFalse(shot.IsSpent(39, Speed, 13f, Dt));
            Assert.IsTrue(shot.IsSpent(40, Speed, 13f, Dt));
        }

        [Test]
        public void 같은_탄은_한_번만()
        {
            var book = new KnockbackShotBook();
            var shot = new KnockbackShot("a", 5, Vector2.zero, Vector2.right);
            Assert.IsTrue(book.Add(shot));
            Assert.IsFalse(book.Add(shot));
            Assert.AreEqual(1, book.Shots.Count);
        }

        [Test]
        public void 목록은_발사_틱_다음_쏜_사람_순으로_정렬된다()
        {
            var book = new KnockbackShotBook();
            book.Add(new KnockbackShot("b", 7, Vector2.zero, Vector2.right));
            book.Add(new KnockbackShot("b", 3, Vector2.zero, Vector2.right));
            book.Add(new KnockbackShot("a", 7, Vector2.zero, Vector2.right));
            Assert.AreEqual(3, book.Shots[0].FireTick);
            Assert.AreEqual("a", book.Shots[1].ShooterId);
            Assert.AreEqual("b", book.Shots[2].ShooterId);
        }

        [Test]
        public void 복원은_저장_때로()
        {
            var book = new KnockbackShotBook();
            book.Add(new KnockbackShot("a", 5, Vector2.zero, Vector2.right));
            var saved = book.Capture();
            Assert.IsTrue(book.Remove("a", 5, 0));
            Assert.AreEqual(0, book.Shots.Count);
            book.Restore(saved);
            Assert.AreEqual(1, book.Shots.Count);
        }

        [Test]
        public void 다_쓴_탄만_정리된다()
        {
            var book = new KnockbackShotBook();
            book.Add(new KnockbackShot("a", 0, Vector2.zero, Vector2.right));
            book.Add(new KnockbackShot("a", 30, Vector2.zero, Vector2.right));
            book.RemoveSpent(40, Speed, 13f, Dt);
            Assert.AreEqual(1, book.Shots.Count);
            Assert.AreEqual(30, book.Shots[0].FireTick);
        }

        [Test]
        public void 빠른_탄이_몸을_건너뛰지_않는다()
        {
            Assert.IsTrue(KnockbackHitTest.SegmentHitsCircle(new Vector2(-1, 0), new Vector2(1, 0),
                new Vector2(0, 0.5f), 0.88f, out float t));
            Assert.Greater(t, 0f);
            Assert.Less(t, 1f);
        }

        [Test]
        public void 비켜_가면_안_맞는다()
        {
            Assert.IsFalse(KnockbackHitTest.SegmentHitsCircle(new Vector2(-1, 0), new Vector2(1, 0),
                new Vector2(0, 0.9f), 0.88f, out _));
        }

        [Test]
        public void 선분_밖의_원은_안_맞는다()
        {
            Assert.IsFalse(KnockbackHitTest.SegmentHitsCircle(new Vector2(-1, 0), new Vector2(1, 0),
                new Vector2(5, 0), 0.88f, out _));
        }

        [Test]
        public void 탄_사건은_와이어를_다녀와도_같다()
        {
            var shot = new KnockbackShotFiredEvent("a", 42, new Vector2(1.5f, -2f), new Vector2(0, 1));
            var back = (KnockbackShotFiredEvent)WorldEventWire.FromWire(WorldEventWire.ToWire(shot));
            Assert.AreEqual(shot, back);

            var hit = new KnockbackHitEvent("a", 42, "v");
            var hitBack = (KnockbackHitEvent)WorldEventWire.FromWire(WorldEventWire.ToWire(hit));
            Assert.AreEqual(hit, hitBack);
        }

        [Test]
        public void 폭탄_표시가_와이어를_왕복한다()
        {
            var bomb = new KnockbackShotFiredEvent("a", 42, new Vector2(1.5f, -2f), new Vector2(0, 1), true);
            var back = (KnockbackShotFiredEvent)WorldEventWire.FromWire(WorldEventWire.ToWire(bomb));
            Assert.IsTrue(back.isBomb);
            Assert.AreEqual(bomb, back);
        }

        static readonly KnockbackConfig BlockConfig = new KnockbackConfig(120f, 6.2f, 14f, 17f, 1.5f, 0f, 5f, 11f,
            30f, 18f, 0.3f, 0.55f, 3, 0.95f, 0.26f, 1.2f, 1, 6f, 0.5f, 0.5f, 0.3f, 0.1f, 0.2f, 0.8f, 5f,
            new System.Collections.Generic.List<MountedArcheryZoneStageConfig>());

        [Test]
        public void 막힌_탄은_장부에서_빠진다()
        {
            var book = new KnockbackShotBook();
            book.Add(new KnockbackShot("through", 0, Vector2.zero, new Vector2(1, 0)));
            book.Add(new KnockbackShot("aside", 0, new Vector2(0, 5f), new Vector2(1, 0)));
            var pillars = Always(new Vector2(3f, 0f));

            //  30 m/s x 0.02 = 틱당 0.6 m - 틱 5의 선분 2.4~3.0 이 기둥 원(반지름 0.9+0.3)에 든다.
            Assert.AreEqual(1, book.RemoveBlocked(5, pillars, 0.9f, BlockConfig, 0.02f));
            Assert.AreEqual(1, book.Shots.Count);
            Assert.AreEqual("aside", book.Shots[0].ShooterId);
        }

        [Test]
        public void 쏘기_전_틱은_기둥이_건드리지_않는다()
        {
            var book = new KnockbackShotBook();
            book.Add(new KnockbackShot("s", 10, new Vector2(3f, 0f), new Vector2(1, 0)));
            var pillars = Always(new Vector2(3f, 0f));
            Assert.AreEqual(0, book.RemoveBlocked(9, pillars, 0.9f, BlockConfig, 0.02f));
            Assert.AreEqual(1, book.RemoveBlocked(10, pillars, 0.9f, BlockConfig, 0.02f));
        }

        static System.Action<long, System.Collections.Generic.List<Vector2>> Always(Vector2 c) => (t, into) =>
        {
            into.Clear();
            into.Add(c);
        };

        [Test]
        public void 늦게_받은_탄도_이미_지난_기둥에_막혔으면_지운다()
        {
            var book = new KnockbackShotBook();
            //  틱당 0.6 m. 틱 0 발사 - 기둥(x=3)은 틱 5 근처에서 지나고, 장부에는 틱 10에야 처음 들어온다.
            book.Add(new KnockbackShot("through", 0, Vector2.zero, new Vector2(1, 0)));
            book.Add(new KnockbackShot("aside", 0, new Vector2(0, 5f), new Vector2(1, 0)));
            Assert.AreEqual(1, book.RemoveBlocked(10, Always(new Vector2(3f, 0f)), 0.9f, BlockConfig, 0.02f));
            Assert.AreEqual(1, book.Shots.Count);
            Assert.AreEqual("aside", book.Shots[0].ShooterId);
        }

        [Test]
        public void 기둥이_나중에_쓰러져도_그때_서_있었으면_막힌_것()
        {
            var book = new KnockbackShotBook();
            book.Add(new KnockbackShot("s", 0, Vector2.zero, new Vector2(1, 0)));
            //  틱 7부터는 기둥이 없다. 탄이 기둥을 지난 틱 4~5에는 서 있었다.
            System.Action<long, System.Collections.Generic.List<Vector2>> fallsAt7 = (t, into) =>
            {
                into.Clear();
                if (t < 7) into.Add(new Vector2(3f, 0f));
            };
            Assert.AreEqual(1, book.RemoveBlocked(12, fallsAt7, 0.9f, BlockConfig, 0.02f));
        }

        [Test]
        public void 지나갈_때_이미_쓰러져_있던_기둥은_안_막는다()
        {
            var book = new KnockbackShotBook();
            book.Add(new KnockbackShot("s", 0, Vector2.zero, new Vector2(1, 0)));
            //  기둥이 틱 3에 이미 쓰러짐 - 탄은 틱 4 이후에 지나가므로 안 막힌다(양성 대조).
            System.Action<long, System.Collections.Generic.List<Vector2>> fallsAt3 = (t, into) =>
            {
                into.Clear();
                if (t < 3) into.Add(new Vector2(3f, 0f));
            };
            Assert.AreEqual(0, book.RemoveBlocked(12, fallsAt3, 0.9f, BlockConfig, 0.02f));
            Assert.AreEqual(1, book.Shots.Count);
        }
    
        [Test]
        public void ShotBook_SameTickDifferentLanes_AllKept()
        {
            var book = new KnockbackShotBook();
            for (int lane = 2; lane >= 0; lane--)
            {
                Assert.IsTrue(book.Add(new KnockbackShot("a", 5, Vector2.zero, Vector2.right, lane: lane)));
            }
            Assert.IsFalse(book.Add(new KnockbackShot("a", 5, Vector2.zero, Vector2.up, lane: 1)), "같은 갈래는 한 번만");
            Assert.AreEqual(3, book.Shots.Count);
            Assert.AreEqual(0, book.Shots[0].Lane, "갈래 순으로 선다");
            Assert.AreEqual(2, book.Shots[2].Lane);
            Assert.IsTrue(book.Remove("a", 5, 1));
            Assert.AreEqual(2, book.Shots.Count);
            Assert.IsFalse(book.Remove("a", 5, 1));
        }

        [Test]
        public void ShotBook_LaneZero_IsLegacyKey()
        {
            var shot = new KnockbackShot("a", 5, Vector2.zero, Vector2.right);
            Assert.AreEqual(("a", 5L, 0), shot.Key);
            var book = new KnockbackShotBook();
            book.Add(shot);
            Assert.IsTrue(book.Remove("a", 5, 0));
        }
}
}
