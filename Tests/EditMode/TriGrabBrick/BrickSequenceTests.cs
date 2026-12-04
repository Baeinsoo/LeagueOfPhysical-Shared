using System.Linq;
using LOP.TriGrab.Brick;
using NUnit.Framework;

namespace LOP.Tests.TriGrabBrick
{
    public class BrickSequenceTests
    {
        [Test]
        public void Build_SameSeed_SameCells()
        {
            var a = BrickSequence.Build(123, 40);
            var b = BrickSequence.Build(123, 40);
            for (int i = 0; i < 40; i++)
            {
                Assert.AreEqual(a.Cells[i].Answer, b.Cells[i].Answer);
                Assert.AreEqual(a.Cells[i].Word, b.Cells[i].Word);
                Assert.AreEqual(a.Cells[i].Layout, b.Cells[i].Layout);
            }
            Assert.AreEqual(a.Layouts.Count, b.Layouts.Count);
        }

        [Test]
        public void Build_DifferentSeed_Differs()
        {
            var a = BrickSequence.Build(1, 40);
            var b = BrickSequence.Build(2, 40);
            Assert.IsTrue(Enumerable.Range(0, 40).Any(i => a.Cells[i].Answer != b.Cells[i].Answer || a.Cells[i].Word != b.Cells[i].Word));
        }

        [Test]
        public void Build_HeightCells() => Assert.AreEqual(40, BrickSequence.Build(7, 40).Cells.Count);

        [Test]
        public void Layout_IsPermutationOf0to3()
        {
            foreach (var l in BrickSequence.Build(9, 40).Layouts)
                CollectionAssert.AreEquivalent(new[] { 0, 1, 2, 3 }, l);
        }

        [Test]
        public void Layout_ChangesAtSegmentAndMiddle()
        {
            for (uint seed = 1; seed < 30; seed++)
            {
                var s = BrickSequence.Build(seed, 40);
                Assert.Greater(s.Layouts.Count, 4);
                for (int i = 1; i < s.Layouts.Count; i++)
                    CollectionAssert.AreNotEqual(s.Layouts[i - 1], s.Layouts[i]);
                // 구간 길이는 6~8, 가운데에서 한 번 더 바뀐다
                int run = 0;
                for (int i = 1; i < 40; i++)
                {
                    run++;
                    if (s.Cells[i].Layout != s.Cells[i - 1].Layout) { Assert.LessOrEqual(run, 8); run = 0; }
                }
            }
        }

        [Test]
        public void Answer_InkIsLayoutColor()
        {
            var s = BrickSequence.Build(5, 40);
            foreach (var c in s.Cells) Assert.AreEqual(s.Layouts[c.Layout][c.Answer], c.Ink);
        }

        [Test]
        public void Congruent_WordEqualsInk_ElseDiffers()
        {
            foreach (var c in BrickSequence.Build(11, 40).Cells)
            {
                if (c.Congruent) Assert.AreEqual(c.Ink, c.Word); else Assert.AreNotEqual(c.Ink, c.Word);
            }
        }

        [Test]
        public void CongruentRatio_Near40Percent()
        {
            int n = 0, c = 0;
            for (uint seed = 1; seed <= 200; seed++)
                foreach (var cell in BrickSequence.Build(seed, 40).Cells) { n++; if (cell.Congruent) c++; }
            double r = (double)c / n;
            Assert.That(r, Is.InRange(0.35, 0.45));
        }
    }
}
