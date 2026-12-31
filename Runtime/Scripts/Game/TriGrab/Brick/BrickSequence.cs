using System.Collections.Generic;

namespace LOP.TriGrab.Brick
{
    /// <summary>한 층의 문제. 글씨의 색(Ink)과 같은 이름이 적힌 쪽(Answer: 0 왼쪽, 1 오른쪽)이 정답이다.</summary>
    public sealed class BrickCell
    {
        public bool Big;
        public int Level;
        public int Ink, Word;
        public int Answer;
        /// <summary>좌우 작은 장독에 적힌 색 이름과, 그 글씨를 칠한 색.</summary>
        public readonly int[] Options = new int[2], Paints = new int[2];
    }

    /// <summary>
    /// 한 판의 문제. (씨앗, 그 사람이 몇 번째로 받는 문제인가)만으로 정해져 서버와 내 화면이 따로 만들어도 같다.
    /// 층에 붙이면 안 된다 — 여러 층이 한꺼번에 깨지면 못 본 층이 생겨, "방금 무시한 글자"가 못 본 문제의 글자가 된다.
    /// 층은 겉모습만 정한다: 아래층은 같은 문제를 더 쉽게 칠한다.
    /// </summary>
    public sealed class BrickSequence
    {
        /// <summary>
        /// 방금 무시한 가운데 글자가 이번 정답이면 느려진다. 자주 내되, 오답으로도 똑같이 내서 "방금 그 글자"를 외워도 반반이게 한다.
        /// </summary>
        const double IgnoredIsOption = 0.80;
        /// <summary>가운데 글자와 색이 같은 쉬운 문제.</summary>
        const double WordIsInk = 0.15;
        /// <summary>보기를 정답의 색으로, 오답의 색으로 칠하는 비율. 나머지는 상관없는 색이라 색만 맞춰서는 못 찾는다.</summary>
        const double PaintAnswer = 0.08, PaintWrong = 0.08;
        /// <summary>새 색(주황·보라·분홍)이 보기·가운데 글자·보기 칠에 끼는 비율.</summary>
        const double RareOption = 0.13, RareWord = 0.10, RarePaint = 0.05;

        static readonly BrickCell Big = new BrickCell { Big = true, Level = 2 };

        readonly List<BrickCell> _chain = new List<BrickCell>();
        readonly Dictionary<int, BrickCell> _looks = new Dictionary<int, BrickCell>();
        BrickRng _rng;

        public int Height { get; }

        public BrickSequence(uint seed, int height)
        {
            Height = height;
            _rng = new BrickRng(seed);
        }

        /// <summary>이 선수가 지금 풀 문제. 꼭대기를 넘었으면 null.</summary>
        public BrickCell At(BrickPlayer p) => Look(p.Idx, p.Hits + p.Miss);

        /// <summary>이 선수가 방금 틀린 문제(기절한 동안 정답을 보여 준다). 이 층에서 틀린 적이 없으면 지금 문제.</summary>
        public BrickCell Missed(BrickPlayer p) => Look(p.Idx, p.Hits + p.Miss - (p.MissHere > 0 ? 1 : 0));

        /// <summary>한 층씩만 깨며 올라온 사람이 이 층에서 풀 문제.</summary>
        public BrickCell At(int idx, int missHere)
        {
            int asked = idx + missHere;
            for (int i = 0; i < idx; i++) if (BrickConfig.IsBigFloor(i)) asked--;
            return Look(idx, asked);
        }

        BrickCell Look(int idx, int asked)
        {
            if (idx < 0 || idx >= Height || asked < 0) return null;
            if (BrickConfig.IsBigFloor(idx)) return Big;
            while (_chain.Count <= asked) _chain.Add(Make(ref _rng, _chain.Count > 0 ? _chain[_chain.Count - 1] : null));
            int level = BrickConfig.LevelAt(idx);
            return level == 2 ? _chain[asked] : Plain(_chain[asked], asked, level);
        }

        // 아래층의 겉모습: 작은 장독은 제 색으로 칠하고, 맨 아래 두 층은 가운데 글자도 색과 같다. 정답과 보기는 그대로다.
        BrickCell Plain(BrickCell c, int asked, int level)
        {
            int key = asked * 2 + level;
            if (_looks.TryGetValue(key, out var plain)) return plain;
            plain = new BrickCell { Level = level, Ink = c.Ink, Word = level == 0 ? c.Ink : c.Word, Answer = c.Answer };
            for (int i = 0; i < 2; i++) plain.Options[i] = plain.Paints[i] = c.Options[i];
            _looks[key] = plain;
            return plain;
        }

        static BrickCell Make(ref BrickRng rng, BrickCell prev)
        {
            BrickCell c;
            do c = Draw(ref rng, prev); while (prev != null && SameQuestion(c, prev));
            return c;
        }

        static bool SameQuestion(BrickCell a, BrickCell b) =>
            a.Ink == b.Ink && a.Options[0] == b.Options[0] && a.Options[1] == b.Options[1];

        static BrickCell Draw(ref BrickRng rng, BrickCell prev)
        {
            int ignored = prev != null && prev.Word != prev.Ink ? prev.Word : -1;
            var c = new BrickCell { Level = 2, Answer = rng.Next(2) };
            // 보기 둘을 먼저 정하고 정답은 나중에 반반으로 뽑는다. 그래야 새 색이나 방금 무시한 글자가 보여도 그게 정답인지는 알 수 없다.
            int a = ignored >= 0 && rng.NextDouble() < IgnoredIsOption ? ignored : Pick(ref rng, 0, ignored, -1);
            int b = Pick(ref rng, a < BrickConfig.ColorCount ? RareOption : 0, a, ignored);
            bool first = rng.Next(2) == 0;
            c.Ink = first ? a : b;
            int wrong = first ? b : a;
            c.Word = rng.NextDouble() < WordIsInk ? c.Ink : Pick(ref rng, RareWord, c.Ink, ignored);
            c.Options[c.Answer] = c.Ink;
            c.Options[1 - c.Answer] = wrong;
            // 양쪽을 똑같은 방법으로 칠한다. 정답 쪽만 다르게 칠하면 칠이 답을 알려 준다.
            for (int i = 0; i < 2; i++)
            {
                double v = rng.NextDouble();
                c.Paints[i] = v < PaintAnswer ? c.Ink : v < PaintAnswer + PaintWrong ? wrong : Pick(ref rng, RarePaint, c.Ink, wrong);
            }
            return c;
        }

        // a·b가 아닌 색 하나. rare만큼은 새 색에서 고른다.
        static int Pick(ref BrickRng rng, double rare, int a, int b)
        {
            if (rare > 0 && rng.NextDouble() < rare)
            {
                int v = BrickConfig.ColorCount + rng.Next(BrickConfig.RareColorCount);
                if (v != a && v != b) return v;
            }
            return Other(ref rng, a, b);
        }

        static int Other(ref BrickRng rng, int a, int b)
        {
            int v;
            do v = rng.Next(BrickConfig.ColorCount); while (v == a || v == b);
            return v;
        }
    }
}
