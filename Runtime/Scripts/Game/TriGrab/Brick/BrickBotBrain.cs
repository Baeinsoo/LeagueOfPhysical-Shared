using System;

namespace LOP.TriGrab.Brick
{
    /// <summary>
    /// 봇 한 마리의 두뇌(시안 기준 "보통"). 언제 쓸지·어느 쪽으로 쓸지만 정한다.
    /// 상태는 난수 하나뿐이라 봇마다 하나씩 만든다.
    /// </summary>
    public sealed class BrickBotBrain
    {
        const double BaseDelay = 0.58;
        const double JunkFactor = 0.55;
        const double LayoutChangeDelay = 0.5;
        const double FirstDelay = 0.2;
        const double WrongBase = 0.09;
        const double TrapMul = 2.2;
        const double CongruentMul = 0.3;

        BrickRng _rng;

        public BrickBotBrain(uint seed) { _rng = new BrickRng(seed); }

        /// <summary>다음 쓸기를 할 틱.</summary>
        public long NextSwipeTick(BrickPlayer p, long now, bool first)
        {
            var cur = p.Current;
            double sec = BaseDelay * (0.75 + _rng.NextDouble() * 0.55);
            if (cur != null && cur.Junk) sec *= JunkFactor;

            // 앞 벽돌과 판 배치가 달라졌으면 새 배치를 읽는 시간이 더 든다
            if (cur != null && !cur.Junk && p.Idx > 0)
            {
                var prev = p.Queue[p.Idx - 1];
                if (!prev.Junk && prev.Layout != cur.Layout)
                    sec += LayoutChangeDelay * (0.7 + _rng.NextDouble() * 0.6);
            }
            if (first) sec += FirstDelay;
            long tick = now + Math.Max(1, (long)Math.Round(sec / BrickConfig.TickSeconds));
            // 기절 중에는 쓸기가 무시되니 풀린 뒤로 미룬다
            return Math.Max(tick, p.StunUntilTick);
        }

        /// <summary>쓸 방향. 함정(글자와 색이 다른 벽돌)에서 더 자주 틀린다. 방해 벽돌은 아무 쪽이나.</summary>
        public int ChooseDir(BrickPlayer p)
        {
            var cur = p.Current;
            if (cur == null || cur.Junk) return _rng.Next(4);
            double wrong = WrongBase * (cur.Congruent ? CongruentMul : TrapMul);
            if (_rng.NextDouble() < wrong) return (cur.Answer + 1 + _rng.Next(3)) % 4;
            return cur.Answer;
        }
    }
}
