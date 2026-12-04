namespace LOP.TriGrab.Brick
{
    /// <summary>씨앗이 같으면 순서가 같은 32비트 난수(mulberry32). System.Random은 기계마다 달라질 수 있어 쓰지 않는다.</summary>
    public struct BrickRng
    {
        uint _state;

        public BrickRng(uint seed) { _state = seed; }

        public uint NextU()
        {
            unchecked
            {
                _state += 0x6D2B79F5u;
                uint t = (_state ^ (_state >> 15)) * (1u | _state);
                t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                return t ^ (t >> 14);
            }
        }

        public double NextDouble() => NextU() / 4294967296.0;

        public int Next(int n) => (int)(NextDouble() * n);
    }
}
