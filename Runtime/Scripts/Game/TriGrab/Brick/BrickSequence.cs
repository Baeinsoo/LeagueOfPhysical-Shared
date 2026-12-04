using System.Collections.Generic;

namespace LOP.TriGrab.Brick
{
    public sealed class BrickCell
    {
        public bool Junk;
        public int Answer;
        public int Layout;
        public bool Congruent;
        public int Ink;
        public int Word;
        public int Emoji;
        public int Hp;

        public BrickCell Clone() => (BrickCell)MemberwiseClone();
    }

    /// <summary>씨앗 하나에서 나오는 판 배치 목록과 벽돌 순서. 모두가 같은 순서를 받는다.</summary>
    public sealed class BrickSequence
    {
        readonly List<int[]> _layouts = new List<int[]>();
        readonly List<BrickCell> _cells = new List<BrickCell>();

        public IReadOnlyList<int[]> Layouts => _layouts;
        public IReadOnlyList<BrickCell> Cells => _cells;

        public static BrickSequence Build(uint seed, int height)
        {
            var rng = new BrickRng(seed);
            var s = new BrickSequence();
            while (s._cells.Count < height)
            {
                int len = BrickConfig.SegmentMin + rng.Next(BrickConfig.SegmentExtra);
                int cut = len / 2;
                s._layouts.Add(NewLayoutDifferentFrom(ref rng, s._layouts.Count > 0 ? s._layouts[s._layouts.Count - 1] : null));
                for (int i = 0; i < len && s._cells.Count < height; i++)
                {
                    if (i == cut)
                    {
                        var prev = s._layouts[s._layouts.Count - 1];
                        s._layouts.Add(NewLayoutDifferentFrom(ref rng, prev));
                    }
                    s._cells.Add(MakeCell(ref rng, s._layouts[s._layouts.Count - 1], s._layouts.Count - 1));
                }
            }
            return s;
        }

        static BrickCell MakeCell(ref BrickRng rng, int[] layout, int layoutIndex)
        {
            int answer = rng.Next(4);
            int ink = layout[answer];
            bool congruent = rng.NextDouble() < BrickConfig.CongruentRatio;
            int word = ink;
            if (!congruent)
                do word = rng.Next(4); while (word == ink);
            return new BrickCell { Answer = answer, Layout = layoutIndex, Congruent = congruent, Ink = ink, Word = word };
        }

        // 판 배치가 바뀌었는데 같은 배치면 바뀐 줄 모르니, 앞과 같으면 다시 섞는다
        static int[] NewLayoutDifferentFrom(ref BrickRng rng, int[] prev)
        {
            int[] q;
            do q = Shuffled(ref rng); while (prev != null && Same(q, prev));
            return q;
        }

        static int[] Shuffled(ref BrickRng rng)
        {
            var q = new[] { 0, 1, 2, 3 };
            for (int i = 3; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (q[i], q[j]) = (q[j], q[i]);
            }
            return q;
        }

        static bool Same(int[] a, int[] b)
        {
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }
    }
}
