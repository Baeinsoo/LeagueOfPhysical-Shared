namespace LOP
{
    /// <summary>태풍 배치용 결정론 난수 — 클·서가 같은 값을 얻는다.</summary>
    public static class StormJitter
    {
        /// <summary>0~1 결정론 값 — 정수 해시만 써서 플랫폼마다 같은 답.</summary>
        public static float Jitter(int seed, int i)
        {
            unchecked
            {
                uint h = (uint)(seed * 73856093) ^ (uint)(i * 19349663) ^ 0x9E3779B9u;
                h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }
    }
}
