using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using static LOP.Tests.ArcheryCatapultFixture;

namespace LOP.Tests
{
    public class ArcheryAppleManTests
    {
        private static List<ArcheryTarget> Fill(ulong seed, int volley, int players, bool withAppleMan = true)
        {
            var list = new List<ArcheryTarget>();
            ArcheryCatapultGenerator.Fill(list, seed, volley, Config(withAppleMan: withAppleMan), players, LaneOrigin, Forward, StartTick, Dt);
            return list;
        }

        private static ArcheryTarget Slot(List<ArcheryTarget> list, int slot) => list.Find(t => t.SlotIndex == slot && t.KindId >= 23);

        [Test]
        public void 라운드마다_세_번째_무리에만_나온다()
        {
            for (int v = 0; v < Settings().VolleyCount; v++)
            {
                bool has = Fill(7, v, 4).Exists(t => t.KindId == 23);
                Assert.AreEqual(v == 2 || v == 8 || v == 14, has, $"무리 {v}");
                Assert.IsFalse(has && ArcheryCatapultSchedule.IsGolden(Settings(), v), "황금 타임과 겹친다");
            }
        }

        [TestCase(1, 1, 2)]
        [TestCase(5, 1, 3)]
        [TestCase(6, 2, 2)]
        [TestCase(8, 2, 2)]
        public void 인원에_따라_한_명이나_두_명이고_다른_대박과_금지물은_없다(int players, int men, int normals)
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                var list = Fill(seed, 8, players);
                Assert.AreEqual(men, list.FindAll(t => t.KindId == 23).Count);
                Assert.AreEqual(men, list.FindAll(t => t.KindId == 24).Count);
                Assert.AreEqual(normals, list.FindAll(t => t.KindId < 18).Count);
                Assert.AreEqual(men * 2 + normals, list.Count, "대박이나 금지물이 섞였다");
            }
        }

        [Test]
        public void 다른_무리는_사과맨이_있든_없든_같다()
        {
            for (int v = 0; v < Settings().VolleyCount; v++)
            {
                if (ArcheryAppleMan.AppearsAt(Settings(), v)) { continue; }
                var with = Fill(99, v, 8);
                var without = Fill(99, v, 8, withAppleMan: false);
                Assert.AreEqual(without.Count, with.Count);
                for (int i = 0; i < with.Count; i++)
                {
                    Assert.AreEqual(without[i].Origin, with[i].Origin);
                    Assert.AreEqual(without[i].KindId, with[i].KindId);
                }
            }
        }

        [Test]
        public void 사과는_늘_같은_높이에서_몸을_따라가고_둘은_안_겹친다()
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                var list = Fill(seed, 14, 8);
                for (int man = 0; man < 2; man++)
                {
                    var apple = Slot(list, ArcheryAppleMan.AppleSlot(man));
                    var body = Slot(list, ArcheryAppleMan.BodySlot(man));
                    Assert.AreEqual(ArcheryAppleMan.BodySlot(man), apple.LinkedSlot);
                    for (long t = apple.SpawnTick; t <= apple.SpawnTick + 150; t += 10)
                    {
                        var a = ArcheryTargetMotion.PositionAt(apple, t, Dt);
                        var b = ArcheryTargetMotion.PositionAt(body, t, Dt);
                        Assert.AreEqual(3.17f, a.y, 1e-4f);
                        Assert.AreEqual(a.x, b.x, 1e-4f);
                        Assert.AreEqual(ArcheryAppleMan.GapM, Vector3.Distance(a, b) - apple.Radius - body.Radius, 1e-4f);
                    }
                }
            }
        }

        [Test]
        public void 바깥에서_가운데로_걷되_가운데를_안_넘고_둘은_거울이다()
        {
            for (ulong seed = 1; seed <= 60; seed++)
            {
                for (int round = 0; round < 3; round++)
                {
                    var list = Fill(seed, round * 6 + 2, 8);
                    var one = Slot(list, 6);
                    var two = Slot(list, 8);
                    float from = one.Origin.x, to = ArcheryTargetMotion.PositionAt(one, one.SpawnTick + 150, Dt).x;
                    Assert.AreEqual(-from, two.Origin.x, 1e-4f);
                    Assert.AreEqual(Mathf.Sign(from), Mathf.Sign(to));
                    Assert.That(Mathf.Abs(to), Is.InRange(1f - 1e-3f, 4f + 1e-3f));
                    Assert.AreEqual(ArcheryAppleMan.SpeedAt(round) * 3f, Mathf.Abs(from - to), 1e-3f);
                    Assert.That(one.Origin.z, Is.InRange(30f, 36f));
                }
            }
        }

        [Test]
        public void 몸은_벌점과_사격_금지를_주고_맞아도_남으며_사과는_먹힌다()
        {
            var list = Fill(3, 2, 2);
            var apple = Slot(list, 6);
            var body = Slot(list, 7);
            Assert.IsTrue(ArcheryHitRules.ConsumedOnHit(apple));
            Assert.IsFalse(ArcheryHitRules.ConsumedOnHit(body));
            Assert.AreEqual(5, ArcheryHitRules.Resolve(apple, 0.5f).Delta);
            var hit = ArcheryHitRules.Resolve(body, 0.5f);
            Assert.AreEqual(-4, hit.Delta);
            Assert.AreEqual(100, hit.StunTicks);
        }

        [Test]
        public void 황금_타임은_마지막_라운드의_끝_세_무리다()
        {
            for (int v = -1; v <= Settings().VolleyCount; v++)
            {
                Assert.AreEqual(v >= 15 && v <= 17, ArcheryCatapultSchedule.IsGolden(Settings(), v), $"무리 {v}");
            }
        }

        [Test]
        public void 황금_타임에는_일반_과녁만_두_배다()
        {
            int normals = 0, jackpots = 0, traps = 0;
            for (ulong seed = 1; seed <= 60; seed++)
            {
                foreach (var t in Fill(seed, 15, 4))
                {
                    int delta = ArcheryHitRules.Resolve(t, 0.5f).Delta;
                    if (t.IsTrap) { Assert.AreEqual(-4, delta); traps++; }
                    else if (t.IsJackpot) { Assert.AreEqual(5, delta); jackpots++; }
                    else { Assert.AreEqual(t.Points * 2, delta); normals++; }
                }
                foreach (var t in Fill(seed, 13, 4))
                {
                    if (t.IsTrap == false) { Assert.AreEqual(t.Points, ArcheryHitRules.Resolve(t, 0.5f).Delta); }
                }
            }
            Assert.Greater(normals * jackpots * traps, 0, "셋 가운데 못 잰 것이 있다");
        }
    }
}
