namespace LOP
{
    /// <summary>길을 되풀이해 달리는 것의 x. 틱만 보고 답한다 — 누적하지 않는다(<see cref="FlappyLiftCurve"/>와 같은 이유).</summary>
    public static class FlappyPathCurve
    {
        /// <param name="startX">되풀이 구간의 왼쪽 끝.</param>
        /// <param name="loopLength">구간 길이(m). 끝에 닿으면 반대쪽 끝에서 다시 나온다.</param>
        /// <param name="offset">0틱일 때 왼쪽 끝에서 떨어진 거리(m).</param>
        /// <param name="speed">m/s. 음수면 왼쪽으로 달린다.</param>
        public static float XAt(float startX, float loopLength, float offset, float speed, long tick, float tickSeconds)
        {
            if (loopLength <= 0f)
            {
                return startX;
            }
            double d = offset + (double)speed * (tick * FlappyCycleCurve.ExactSeconds(tickSeconds));
            d -= System.Math.Floor(d / loopLength) * loopLength;
            return (float)(startX + (d >= loopLength ? 0.0 : d));
        }
    }
}
