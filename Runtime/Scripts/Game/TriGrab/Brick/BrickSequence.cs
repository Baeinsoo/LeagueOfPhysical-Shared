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
    /// 한 판의 문제. (씨앗, 그 사람이 몇 번째로 받는 문제인가)만으로 정해져 서버와 내 화면이 따로 만들어도 같다.
    /// 층에 붙이면 안 된다 — 네 층이 한꺼번에 깨지면 못 본 층이 생겨, "방금 본 말"을 노리는 함정이 엉뚱한 문제를 노린다.
    /// 층은 겉모습만 정한다: 아래층은 같은 문제를 더 쉽게 칠한다.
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
        const int FirstTrickyFloor = 5;

        static readonly BrickCell Big = new BrickCell { Big = true, Level = 2 };

        readonly uint _seed;
        readonly List<BrickCell> _chain = new List<BrickCell>();
        readonly Dictionary<int, BrickCell> _easy = new Dictionary<int, BrickCell>(), _looks = new Dictionary<int, BrickCell>();
        BrickRng _rng;
        int _calm;

        public int Height { get; }

        public BrickSequence(uint seed, int height)
        {
            _seed = seed;
            Height = height;
            _rng = new BrickRng(seed);
            _calm = FirstTrickyFloor + Gap();
        }

        /// <summary>이 선수가 지금 풀 문제. 꼭대기를 넘었으면 null.</summary>
        public BrickCell At(BrickPlayer p) => At(p.Idx, p.Hits + p.Miss, p.MissHere);

        /// <summary>이 선수가 방금 틀린 문제(기절한 동안 정답을 보여 준다). 이 층에서 틀린 적이 없으면 지금 문제.</summary>
        public BrickCell Missed(BrickPlayer p) => p.MissHere > 0 ? At(p.Idx, p.Hits + p.Miss - 1, p.MissHere - 1) : At(p);

        /// <summary>한 층씩만 깨며 올라온 사람이 이 층에서 풀 문제.</summary>
        public BrickCell At(int idx, int missHere)
        {
            int asked = idx + missHere;
            for (int i = 0; i < idx; i++) if (BrickConfig.IsBigFloor(i)) asked--;
            return At(idx, asked, missHere);
        }

        BrickCell At(int idx, int asked, int missHere)
        {
            if (idx < 0 || idx >= Height || asked < 0) return null;
            if (BrickConfig.IsBigFloor(idx)) return Big;
            // 틀렸거나 큰 장독을 두드린 바로 뒤에는 함정을 내지 않는다.
            bool fresh = missHere > 0 || (idx > 0 && BrickConfig.IsBigFloor(idx - 1));
            bool easy = fresh && NeedsEasy(asked);
            var cell = easy ? Easy(asked) : Chain(asked);
            int level = BrickConfig.LevelAt(idx);
            return level == 2 ? cell : Plain(cell, asked, level, easy);
        }

        int Gap() => CalmLeast + _rng.Next(CalmMost - CalmLeast + 1);

        BrickCell Chain(int asked)
        {
            while (_chain.Count <= asked)
            {
                var prev = _chain.Count > 0 ? _chain[_chain.Count - 1] : null;
                if (_calm <= 0)
                {
                    _chain.Add(MakeTrap(ref _rng, prev));
                    _calm = Gap();
                    continue;
                }
                _calm--;
                BrickCell c;
                // 다음이 함정이면 앞과 같은 문제를 안 낸다 — 틀린 뒤라 바꿔 내야 하면 함정의 앞 문제가 달라진다.
                do c = Make(ref _rng, prev); while (_calm == 0 && prev != null && SameQuestion(c, prev));
                _chain.Add(c);
            }
            return _chain[asked];
        }

        // 틀리거나 큰 장독을 두드린 뒤에 그대로 내면 안 되는 문제(함정이거나 앞과 똑같다).
        bool NeedsEasy(int asked) => asked > 0 && (Chain(asked).Trap || SameQuestion(Chain(asked), Chain(asked - 1)));

        // 그 자리를 대신하는 쉬운 문제. 앞뒤로 무엇이 놓이든 쉬운 문제끼리의 약속을 지킨다.
        BrickCell Easy(int asked)
        {
            if (_easy.TryGetValue(asked, out var c)) return c;
            BrickCell prev = Chain(asked - 1), next = Chain(asked + 1);
            var prevEasy = NeedsEasy(asked - 1) ? Easy(asked - 1) : prev;
            var rng = new BrickRng(unchecked(_seed ^ ((uint)asked * 0x9E3779B1u)));
            do c = Make(ref rng, prev);
            while (SameQuestion(c, prev) || SameQuestion(c, prevEasy) || SameQuestion(c, next) || !IsCalmAfter(c, prevEasy) || !IsCalmAfter(next, c));
            _easy[asked] = c;
            return c;
        }

        static bool IsCalmAfter(BrickCell c, BrickCell prev) =>
            c.Ink != prev.Options[1 - prev.Answer] && !(c.Answer != prev.Answer && c.Options[1 - c.Answer] == prev.Ink);

        static bool SameQuestion(BrickCell a, BrickCell b) =>
            a.Ink == b.Ink && a.Options[0] == b.Options[0] && a.Options[1] == b.Options[1];

        // 아래층의 겉모습: 작은 장독은 제 색으로 칠하고, 맨 아래 두 층은 가운데 글자도 색과 같다. 정답과 보기는 그대로다.
        BrickCell Plain(BrickCell c, int asked, int level, bool easy)
        {
            int key = asked * 4 + level * 2 + (easy ? 1 : 0);
            if (_looks.TryGetValue(key, out var plain)) return plain;
            plain = new BrickCell { Level = level, Ink = c.Ink, Word = level == 0 ? c.Ink : c.Word, Answer = c.Answer };
            for (int i = 0; i < 2; i++) plain.Options[i] = plain.Paints[i] = c.Options[i];
            _looks[key] = plain;
            return plain;
        }

        // 쉬운 문제: 바로 앞 문제가 발목을 잡지 않는다 — 방금 무시한 말이 정답이 되거나, 방금 정답이 같은 자리에 오답으로 남지 않는다.
        static BrickCell Make(ref BrickRng rng, BrickCell prev)
        {
            var c = new BrickCell { Level = 2 };
            bool after = prev != null;
            int ignored = after ? prev.Options[1 - prev.Answer] : -1;
            c.Ink = Other(ref rng, ignored);
            c.Answer = !after ? rng.Next(2) : rng.NextDouble() < CalmSwap ? 1 - prev.Answer : prev.Answer;
            int wrong = Other(ref rng, c.Ink, after && c.Answer != prev.Answer ? prev.Ink : -1);
            double r = rng.NextDouble();
            c.Word = r < SameAsInk ? c.Ink : r < SameAsInk + SameAsNeither ? Other(ref rng, c.Ink, wrong) : wrong;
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
