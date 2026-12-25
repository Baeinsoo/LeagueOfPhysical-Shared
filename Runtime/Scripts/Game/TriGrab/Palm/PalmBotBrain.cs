using System;
using LOP.TriGrab.Brick;

namespace LOP.TriGrab.Palm
{
    /// <summary>봇 한 마리의 두뇌(시안 "보통"). 언제·어느 쪽으로 쓸지만 정한다. 봇마다 하나씩 만든다.</summary>
    public sealed class PalmBotBrain
    {
        const double BaseDelay = 0.95 * 1.12;
        const double WrongTrap = 0.165;
        const double WrongPlain = 0.044;

        BrickRng _rng;

        public PalmBotBrain(uint seed) { _rng = new BrickRng(seed); }

        /// <summary>다음 쓸기를 할 틱. 멈춰 있으면 풀린 때부터 새 문제를 읽는 시간을 센다.</summary>
        public long NextSwipeTick(PalmPlayer p, long now)
        {
            double sec = BaseDelay * (0.7 + _rng.NextDouble() * 0.6);
            return Math.Max(now, p.StunUntilTick) + Math.Max(1, (long)Math.Round(sec / PalmConfig.TickSeconds));
        }

        public int ChooseDir(PalmQuestion q)
        {
            if (_rng.NextDouble() < (q.Conflict ? WrongTrap : WrongPlain)) return (q.Answer + 1 + _rng.Next(2)) % 3;
            return q.Answer;
        }
    }
}
