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
    /// 층마다의 문제. (씨앗, 몇 번째 층, 그 층에서 틀린 횟수)만으로 정해져 서버와 내 화면이 따로 만들어도 같다.
    /// </summary>
    public sealed class BrickSequence
    {
        const double SameAsInk = 0.25, SameAsNeither = 0.55;
        /// <summary>방금 무시한 말이 이번엔 정답 / 방금 정답이던 말이 같은 자리에 오답으로 남음.</summary>
        const double IgnoredBecomesAnswer = 0.7, AnswerStaysAsWrong = 0.3;

        readonly uint _seed;
        readonly BrickCell[] _cells;
        readonly Dictionary<long, BrickCell> _retries = new Dictionary<long, BrickCell>();

        public int Height => _cells.Length;

        public BrickSequence(uint seed, int height)
        {
            _seed = seed;
            _cells = new BrickCell[height];
            var rng = new BrickRng(seed);
            for (int i = 0; i < height; i++)
                _cells[i] = BrickConfig.IsBigFloor(i)
                    ? new BrickCell { Big = true, Level = 2 }
                    : Make(ref rng, BrickConfig.LevelAt(i), i > 0 ? _cells[i - 1] : null);
        }

        /// <summary>이 층의 문제. 틀릴 때마다 새 문제가 된다. 꼭대기를 넘으면 null.</summary>
        public BrickCell At(int idx, int missHere)
        {
            if (idx < 0 || idx >= _cells.Length) return null;
            var cell = _cells[idx];
            if (cell.Big) return cell;
            for (int m = 1; m <= missHere; m++) cell = Retry(idx, m, cell);
            return cell;
        }

        BrickCell Retry(int idx, int miss, BrickCell missed)
        {
            long key = ((long)idx << 32) | (uint)miss;
            if (_retries.TryGetValue(key, out var cell)) return cell;
            var rng = new BrickRng(unchecked(_seed ^ ((uint)idx * 0x9E3779B1u) ^ ((uint)miss * 0x85EBCA77u)));
            do cell = Make(ref rng, missed.Level, missed); while (LooksSame(cell, missed));
            _retries[key] = cell;
            return cell;
        }

        static bool LooksSame(BrickCell a, BrickCell b) =>
            a.Ink == b.Ink && a.Word == b.Word && a.Options[0] == b.Options[0] && a.Options[1] == b.Options[1]
            && a.Paints[0] == b.Paints[0] && a.Paints[1] == b.Paints[1];

        static BrickCell Make(ref BrickRng rng, int level, BrickCell prev)
        {
            var c = new BrickCell { Level = level, Ink = rng.Next(BrickConfig.ColorCount), Answer = rng.Next(2) };
            bool canTrap = level == 2 && prev != null && !prev.Big;
            int wrong;
            if (canTrap && rng.NextDouble() < AnswerStaysAsWrong)
            {
                wrong = c.Word = prev.Ink;
                c.Ink = Other(ref rng, prev.Ink);
                c.Answer = 1 - prev.Answer;
            }
            else
            {
                if (canTrap)
                {
                    if (rng.NextDouble() < IgnoredBecomesAnswer) c.Ink = prev.Options[1 - prev.Answer];
                    // 위 함정은 늘 반대쪽이 정답이라, 여기서 그만큼 덜 바꿔 "늘 반대쪽"이 통하지 않게 한다
                    double swap = (0.5 - AnswerStaysAsWrong) / (1 - AnswerStaysAsWrong);
                    c.Answer = rng.NextDouble() < swap ? 1 - prev.Answer : prev.Answer;
                }
                wrong = Other(ref rng, c.Ink);
                // 글자가 정답과 같을 때·어느 보기에도 없을 때·오답과 같을 때를 섞어, 글자만 봐서는 못 맞힌다
                double r = rng.NextDouble() * (canTrap ? 1 - AnswerStaysAsWrong : 1);
                c.Word = level == 0 || r < SameAsInk ? c.Ink : r < SameAsNeither ? Other(ref rng, c.Ink, wrong) : wrong;
            }
            c.Options[c.Answer] = c.Ink;
            c.Options[1 - c.Answer] = wrong;
            Paint(ref rng, c, wrong);
            return c;
        }

        static void Paint(ref BrickRng rng, BrickCell c, int wrong)
        {
            for (int i = 0; i < 2; i++) c.Paints[i] = c.Level < 2 ? c.Options[i] : Other(ref rng, c.Options[i], c.Ink);
            if (c.Level < 2) return;
            // 보기 글씨를 문제와 같은 색으로 칠해, 색끼리만 맞추면 걸리게 한다.
            // 글자까지 오답과 같으면 오답이 문제와 똑같이 생긴다 — 가장 헷갈리는 문제라 이때 더 자주 칠한다.
            bool lookalike = c.Word == wrong;
            double onWrong = lookalike ? 0.72 : 0.40, onAnswer = lookalike ? 0.20 : 0.45;
            double r = rng.NextDouble();
            if (r < onWrong)
            {
                c.Paints[1 - c.Answer] = c.Ink;
                if (lookalike || rng.NextDouble() < 0.5) c.Paints[c.Answer] = wrong;
            }
            else if (r < onWrong + onAnswer) c.Paints[c.Answer] = c.Ink;
        }

        static int Other(ref BrickRng rng, int a, int b = -1)
        {
            int v;
            do v = rng.Next(BrickConfig.ColorCount); while (v == a || v == b);
            return v;
        }
    }
}
