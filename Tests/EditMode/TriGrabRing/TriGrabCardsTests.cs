using System;
using NUnit.Framework;

namespace LOP.TriGrab.Tests
{
    public class TriGrabCardsTests
    {
        static TriGrabFace Face(int pic = 0, TriGrabWordType wt = TriGrabWordType.Color, int word = 0, int ink = 0, int fill = 1)
            => new TriGrabFace { Pic = pic, WordType = wt, Word = word, Ink = ink, Fill = fill };

        [Test]
        public void IsOk_Ink()
        {
            var r = new TriGrabRule(TriGrabRuleType.Ink, 2, TriGrabWordType.Color, 0, 0);
            Assert.IsTrue(TriGrabCards.IsOk(Face(ink: 2), r));
            var f = Face(word: 2, ink: 0);
            Assert.IsFalse(TriGrabCards.IsOk(f, r));
            Assert.IsTrue(TriGrabCards.IsTrap(f, r));
        }

        [Test]
        public void IsOk_Word_Animal()
        {
            var r = new TriGrabRule(TriGrabRuleType.Word, 1, TriGrabWordType.Animal, 0, 0);
            Assert.IsTrue(TriGrabCards.IsOk(Face(wt: TriGrabWordType.Animal, word: 1), r));
            var f = Face(pic: 1, wt: TriGrabWordType.Color);
            Assert.IsFalse(TriGrabCards.IsOk(f, r));
            Assert.IsTrue(TriGrabCards.IsTrap(f, r));
            Assert.IsFalse(TriGrabCards.IsOk(Face(wt: TriGrabWordType.Color, word: 1), r), "색 글자는 동물 주문의 정답이 아니다");
        }

        [Test]
        public void IsOk_Pic()
        {
            var r = new TriGrabRule(TriGrabRuleType.Pic, 3, TriGrabWordType.Animal, 0, 0);
            Assert.IsTrue(TriGrabCards.IsOk(Face(pic: 3), r));
            var f = Face(pic: 0, wt: TriGrabWordType.Animal, word: 3);
            Assert.IsFalse(TriGrabCards.IsOk(f, r));
            Assert.IsTrue(TriGrabCards.IsTrap(f, r));
        }

        [Test]
        public void IsOk_Match()
        {
            var r = new TriGrabRule(TriGrabRuleType.Match, 0, TriGrabWordType.Color, 0, 0);
            Assert.IsTrue(TriGrabCards.IsOk(Face(pic: 2, wt: TriGrabWordType.Animal, word: 2), r));
            Assert.IsFalse(TriGrabCards.IsOk(Face(pic: 5, wt: TriGrabWordType.Animal, word: 2), r), "잡동사니 그림은 같지 않다");
            Assert.IsFalse(TriGrabCards.IsOk(Face(pic: 2, wt: TriGrabWordType.Color, word: 2), r), "색 글자는 같지 않다");
        }

        [Test]
        public void Valid_RejectsFillEqualsInk()
        {
            var r = new TriGrabRule(TriGrabRuleType.Ink, 0, TriGrabWordType.Color, 1, 1);
            Assert.IsFalse(TriGrabCards.Valid(Face(ink: 2, fill: 2, word: 3), r));
            Assert.IsTrue(TriGrabCards.Valid(Face(ink: 2, fill: 1, word: 3), r), "양성 대조");
        }

        [Test]
        public void Valid_RejectsColorWordInOwnInk_UnlessMatch()
        {
            var f = Face(wt: TriGrabWordType.Color, word: 2, ink: 2, fill: 1);
            var ink = new TriGrabRule(TriGrabRuleType.Ink, 0, TriGrabWordType.Color, 1, 1);
            var match = new TriGrabRule(TriGrabRuleType.Match, 0, TriGrabWordType.Color, 1, 1);
            Assert.IsFalse(TriGrabCards.Valid(f, ink));
            Assert.IsTrue(TriGrabCards.Valid(f, match));
        }

        [Test]
        public void PickRule_NeverRepeatsKind()
        {
            var rng = new Random(7);
            TriGrabRule? prev = null;
            var seen = new bool[4];
            for (int i = 0; i < 1000; i++)
            {
                var r = TriGrabCards.PickRule(rng, prev);
                if (prev.HasValue) Assert.AreNotEqual(prev.Value.Type, r.Type);
                Assert.AreNotEqual(r.Value, r.Lure);
                Assert.AreNotEqual(r.Value, r.LurePic);
                Assert.That(r.Value, Is.InRange(0, 3));
                if (r.Type == TriGrabRuleType.Pic) Assert.AreEqual(TriGrabWordType.Animal, r.WordType);
                if (r.Type == TriGrabRuleType.Ink || r.Type == TriGrabRuleType.Match) Assert.AreEqual(TriGrabWordType.Color, r.WordType);
                seen[(int)r.Type] = true;
                prev = r;
            }
            CollectionAssert.AreEqual(new[] { true, true, true, true }, seen);
        }

        [Test]
        public void Sample_JunkRate()
        {
            var rng = new Random(11);
            var rule = new TriGrabRule(TriGrabRuleType.Ink, 1, TriGrabWordType.Color, 0, 0);
            int junk = 0;
            for (int i = 0; i < 2000; i++)
            {
                var f = TriGrabCards.Sample(rule, rng, _ => true);
                Assert.IsTrue(f.HasValue);
                if (f.Value.Pic >= TriGrabCards.Animals) junk++;
            }
            Assert.That(junk / 2000.0, Is.InRange(0.2, 0.36));
        }

        [Test]
        public void Sample_Deterministic()
        {
            var rule = new TriGrabRule(TriGrabRuleType.Word, 2, TriGrabWordType.Animal, 1, 1);
            var a = new Random(5); var b = new Random(5);
            for (int i = 0; i < 100; i++)
            {
                var x = TriGrabCards.Sample(rule, a, f => !TriGrabCards.IsOk(f, rule)).Value;
                var y = TriGrabCards.Sample(rule, b, f => !TriGrabCards.IsOk(f, rule)).Value;
                Assert.AreEqual((x.Pic, x.WordType, x.Word, x.Ink, x.Fill), (y.Pic, y.WordType, y.Word, y.Ink, y.Fill));
            }
        }

        [Test]
        public void Sample_RespectsWant_AllRuleKinds()
        {
            var rng = new Random(3);
            foreach (TriGrabRuleType t in Enum.GetValues(typeof(TriGrabRuleType)))
            {
                var rule = new TriGrabRule(t, 1, t == TriGrabRuleType.Pic ? TriGrabWordType.Animal : TriGrabWordType.Color, 0, 0);
                for (int i = 0; i < 50; i++)
                {
                    var ok = TriGrabCards.Sample(rule, rng, f => TriGrabCards.IsOk(f, rule));
                    Assert.IsTrue(ok.HasValue, t.ToString());
                    Assert.IsTrue(TriGrabCards.IsOk(ok.Value, rule));
                    Assert.IsTrue(TriGrabCards.Valid(ok.Value, rule));
                }
            }
        }
    }
}
