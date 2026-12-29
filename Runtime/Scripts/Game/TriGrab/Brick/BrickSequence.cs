using System.Collections.Generic;

namespace LOP.TriGrab.Brick
{
    /// <summary>한 층의 문제. 글씨의 색(Ink)과 같은 이름이 적힌 쪽(Answer: 0 왼쪽, 1 오른쪽)이 정답이다.</summary>
    public sealed class BrickCell
    {
        public bool Big;
        public int Level;
        /// <summary>쉬운 문제 몇 개 뒤에 하나씩 끼는 센 함정.</summary>
        public bool Trap;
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
        /// <summary>함정 사이에 놓이는 쉬운 문제 수. 손이 저절로 달리기 시작할 때 한 번 걸리게 하고, 간격은 외울 수 없게 흔든다.</summary>
        const int CalmLeast = 2, CalmMost = 4;
        /// <summary>쉬운 문제: 가운데 글자가 정답과 같음 / 어느 보기에도 없음 / 나머지는 오답과 같음.</summary>
        const double SameAsInk = 0.40, SameAsNeither = 0.35;
        /// <summary>함정이 늘 반대쪽이 정답이라, 쉬운 문제에서 그만큼 덜 바꿔 "늘 반대쪽"이 통하지 않게 한다.</summary>
        const double CalmSwap = 0.33;
        /// <summary>함정이 바로 앞 문제의 두 말을 그대로 다시 쓰는 비율. 나머지는 오답만 다른 말이다.</summary>
        const double SameTwoWords = 0.65;

        readonly uint _seed;
        readonly BrickCell[] _cells;
        readonly Dictionary<long, BrickCell> _retries = new Dictionary<long, BrickCell>();

        public int Height => _cells.Length;

        public BrickSequence(uint seed, int height)
        {
            _seed = seed;
            _cells = new BrickCell[height];
            var rng = new BrickRng(seed);
            int calm = CalmLeast;
            for (int i = 0; i < height; i++)
            {
                if (BrickConfig.IsBigFloor(i))
                {
                    _cells[i] = new BrickCell { Big = true, Level = 2 };
                    continue;
                }
                int level = BrickConfig.LevelAt(i);
                var prev = i > 0 && !_cells[i - 1].Big ? _cells[i - 1] : null;
                if (level == 2 && prev != null && calm <= 0)
                {
                    _cells[i] = MakeTrap(ref rng, prev);
                    calm = CalmLeast + rng.Next(CalmMost - CalmLeast + 1);
                    continue;
                }
                _cells[i] = Make(ref rng, level, prev);
                if (level == 2) calm--;
            }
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

        // 쉬운 문제: 바로 앞 문제가 발목을 잡지 않는다 — 방금 무시한 말이 정답이 되거나, 방금 정답이 같은 자리에 오답으로 남지 않는다.
        static BrickCell Make(ref BrickRng rng, int level, BrickCell prev)
        {
            var c = new BrickCell { Level = level };
            bool after = level == 2 && prev != null;
            int ignored = after ? prev.Options[1 - prev.Answer] : -1;
            c.Ink = Other(ref rng, ignored);
            c.Answer = !after ? rng.Next(2) : rng.NextDouble() < CalmSwap ? 1 - prev.Answer : prev.Answer;
            int wrong = Other(ref rng, c.Ink, after && c.Answer != prev.Answer ? prev.Ink : -1);
            double r = rng.NextDouble();
            c.Word = level == 0 || r < SameAsInk ? c.Ink : r < SameAsInk + SameAsNeither ? Other(ref rng, c.Ink, wrong) : wrong;
            c.Options[c.Answer] = c.Ink;
            c.Options[1 - c.Answer] = wrong;
            Paint(ref rng, c);
            return c;
        }

        // 함정: 방금 무시한 말이 정답이고, 가운데와 똑같이 생긴 오답이 방금 친 자리에 있다.
        static BrickCell MakeTrap(ref BrickRng rng, BrickCell prev)
        {
            var c = new BrickCell { Level = 2, Trap = true, Ink = prev.Options[1 - prev.Answer], Answer = 1 - prev.Answer };
            int wrong = rng.NextDouble() < SameTwoWords ? prev.Ink : Other(ref rng, c.Ink, prev.Ink);
            c.Word = wrong;
            c.Options[c.Answer] = c.Ink;
            c.Options[1 - c.Answer] = wrong;
            c.Paints[c.Answer] = wrong;
            c.Paints[1 - c.Answer] = c.Ink;
            return c;
        }

        // 칠은 "정답이냐 오답이냐"가 아니라 "가운데 글자와 같은 말이 적힌 쪽이냐"로만 고른다.
        // 정답을 보고 칠하면 칠 모양이 힌트가 되어, 가운데의 색을 안 읽고도 맞힐 수 있다.
        static void Paint(ref BrickRng rng, BrickCell c)
        {
            int a = c.Options[0], b = c.Options[1];
            if (c.Level < 2)
            {
                c.Paints[0] = a;
                c.Paints[1] = b;
                return;
            }
            double r = rng.NextDouble();
            if (c.Word != a && c.Word != b)
            {
                // 둘 다 제 색 / 서로 바꾼 색 / 둘 다 상관없는 색
                for (int i = 0; i < 2; i++)
                    c.Paints[i] = r < 0.45 ? c.Options[i] : r < 0.75 ? c.Options[1 - i] : Other(ref rng, a, b);
                return;
            }
            // 같은 말이 적힌 쪽도 가끔 반대쪽 색으로 칠한다. 함정에만 그러면 칠 모양이 함정이라고 알려 준다.
            int same = c.Word == a ? 0 : 1, other = 1 - same;
            c.Paints[same] = r < 0.42 ? c.Options[other] : r < 0.80 ? c.Options[same] : Other(ref rng, a, b);
            c.Paints[other] = r < 0.36 ? c.Options[same] : r < 0.80 ? c.Options[other] : Other(ref rng, a, b);
        }

        static int Other(ref BrickRng rng, int a, int b = -1)
        {
            int v;
            do v = rng.Next(BrickConfig.ColorCount); while (v == a || v == b);
            return v;
        }
    }
}
