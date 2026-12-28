using System;

namespace LOP.TriGrab.Brick
{
    /// <summary>봇 한 마리의 두뇌. 언제 칠지·어느 쪽을 칠지만 정한다. 상태는 난수 하나뿐이라 봇마다 하나씩 만든다.</summary>
    public sealed class BrickBotBrain
    {
        const double ReadSeconds = 0.95;
        static readonly double[] LevelPace = { 0.62, 0.85, 1.0 };
        const double BigHitSeconds = 0.17;
        const double FirstDelay = 0.4;
        const double WrongEasy = 0.05, WrongHard = 0.10;

        BrickRng _rng;

        public BrickBotBrain(uint seed) { _rng = new BrickRng(seed); }

        /// <summary>다음에 칠 틱. 기절·잠금 중이면 풀린 뒤부터 읽기 시작한다.</summary>
        public long NextStrikeTick(BrickSequence sequence, BrickPlayer p, long now, bool first)
        {
            var cell = sequence.At(p.Idx, p.MissHere);
            double sec = cell == null || !cell.Big
                ? ReadSeconds * (0.75 + _rng.NextDouble() * 0.55) * LevelPace[cell?.Level ?? 2]
                : BigHitSeconds * (0.8 + _rng.NextDouble() * 0.4);
            if (first) sec += FirstDelay;
            long from = Math.Max(now, Math.Max(p.StunUntilTick, p.LockUntilTick));
            return from + Math.Max(1, (long)Math.Round(sec / BrickConfig.TickSeconds));
        }

        public int ChooseDir(BrickSequence sequence, BrickPlayer p)
        {
            var cell = sequence.At(p.Idx, p.MissHere);
            if (cell == null || cell.Big) return _rng.Next(2);
            return _rng.NextDouble() < (cell.Level == 2 ? WrongHard : WrongEasy) ? 1 - cell.Answer : cell.Answer;
        }
    }
}
