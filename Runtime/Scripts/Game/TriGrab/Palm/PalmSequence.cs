using LOP.TriGrab.Brick;

namespace LOP.TriGrab.Palm
{
    /// <summary>제자 한 명이 내는 문제. 정답은 글자가 칠해진 색(Ink)의 이름이 적힌 손바닥이다.</summary>
    public readonly struct PalmQuestion : System.IEquatable<PalmQuestion>
    {
        public readonly int Word, Ink, Answer;
        /// <summary>왼쪽·오른쪽 손바닥에 적힌 색 이름과 그 글씨를 칠한 색.</summary>
        public readonly int LeftWord, RightWord, LeftInk, RightInk;

        public PalmQuestion(int word, int ink, int answer, int leftWord, int leftInk, int rightWord, int rightInk)
        {
            Word = word; Ink = ink; Answer = answer;
            LeftWord = leftWord; LeftInk = leftInk; RightWord = rightWord; RightInk = rightInk;
        }

        public bool Conflict => Word != Ink;

        public bool Equals(PalmQuestion o) => Word == o.Word && Ink == o.Ink && Answer == o.Answer
            && LeftWord == o.LeftWord && RightWord == o.RightWord && LeftInk == o.LeftInk && RightInk == o.RightInk;
        public override bool Equals(object obj) => obj is PalmQuestion q && Equals(q);
        public override int GetHashCode() => Word | Ink << 2 | Answer << 4 | LeftWord << 6 | RightWord << 8 | LeftInk << 10 | RightInk << 12;
    }

    /// <summary>
    /// 판 씨앗 하나에서 나오는 문제들. 문제는 (몇 번째 제자, 그 제자에게서 틀린 횟수)만으로 정해진다 —
    /// 사람마다 틀린 횟수가 달라도 서버와 화면이 같은 문제를 본다.
    /// </summary>
    public sealed class PalmSequence
    {
        readonly uint _seed;
        readonly PalmQuestion[] _first;

        public int Count => _first.Length;

        public PalmSequence(uint seed, int height)
        {
            _seed = seed;
            _first = new PalmQuestion[height];
            var rng = new BrickRng(seed);
            int run = 0, last = -1;
            for (int i = 0; i < height; i++)
            {
                int dir;
                do dir = PickDir(ref rng, PalmConfig.LevelOf(i)); while (dir == last && run >= PalmConfig.MaxSameDir);
                run = dir == last ? run + 1 : 1;
                last = dir;
                _first[i] = Make(ref rng, dir, PalmConfig.LevelOf(i));
            }
        }

        public PalmQuestion Question(int idx, int tries)
        {
            if (tries <= 0) return _first[idx];
            //  틀린 횟수만큼 처음부터 다시 굴린다. 바로 앞 문제와 똑같으면 바뀐 줄 모르니 한 번 더 뽑는다.
            var rng = new BrickRng(unchecked(_seed ^ ((uint)(idx + 1) * 0x9E3779B9u)));
            var q = _first[idx];
            var level = PalmConfig.LevelOf(idx);
            for (int t = 0; t < tries; t++)
            {
                PalmQuestion next;
                do next = Make(ref rng, PickDir(ref rng, level), level); while (next.Equals(q));
                q = next;
            }
            return q;
        }

        static int PickDir(ref BrickRng rng, in PalmLevel level) =>
            rng.NextDouble() < level.None ? PalmDir.Up : rng.Next(2);

        static PalmQuestion Make(ref BrickRng rng, int answer, in PalmLevel level)
        {
            int ink = rng.Next(4);
            int word = rng.NextDouble() < level.Conflict ? Other(ref rng, ink, ink) : ink;
            //  글자를 읽은 사람이 걸리게, 자주 쓰인 글자를 오답 보기로 넣는다.
            int wrong = word != ink && rng.NextDouble() < level.Decoy ? word : Other(ref rng, ink, word);
            double paint = rng.NextDouble();
            int wrongInk = paint < level.WrongPainted ? ink : Other(ref rng, ink, wrong);

            int second, secondInk;
            if (answer == PalmDir.Up)
            {
                second = Other(ref rng, ink, wrong);
                secondInk = Other(ref rng, ink, second);
            }
            else
            {
                second = ink;
                bool painted = paint >= level.WrongPainted
                    && paint < level.WrongPainted + PalmConfig.RightPaintedRatio;
                secondInk = painted ? ink : Other(ref rng, ink, ink);
            }
            bool secondLeft = answer == PalmDir.Up ? rng.Next(2) == 0 : answer == PalmDir.Left;
            return secondLeft
                ? new PalmQuestion(word, ink, answer, second, secondInk, wrong, wrongInk)
                : new PalmQuestion(word, ink, answer, wrong, wrongInk, second, secondInk);
        }

        /// <summary>a도 b도 아닌 색.</summary>
        static int Other(ref BrickRng rng, int a, int b)
        {
            int c;
            do c = rng.Next(4); while (c == a || c == b);
            return c;
        }
    }
}
