namespace LOP.Elevator
{
    /// <summary>mulberry32. System.Random·UnityEngine.Random 대신 써서 같은 씨앗이면 어디서나 같은 판이 나온다.</summary>
    public struct ElevatorRng
    {
        uint _state;

        public ElevatorRng(uint seed) { _state = seed; }

        public uint NextU()
        {
            unchecked
            {
                _state += 0x6D2B79F5u;
                uint t = _state;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return t ^ (t >> 14);
            }
        }

        public double NextDouble() => NextU() / 4294967296.0;

        /// <summary>0 이상 n 미만.</summary>
        public int Next(int n) => (int)(NextDouble() * n);
    }
}
