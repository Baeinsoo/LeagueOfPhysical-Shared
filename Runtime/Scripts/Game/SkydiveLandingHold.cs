namespace LOP
{
    /// <summary>
    /// 남의 몸이 치명 속도로 닿았을 때 서버의 반죽 확정을 기다리는 동안 그 자리에 세워 두는 표시(클라만 건다).
    /// 반죽 결과는 서버가 정하고, 그 사이 일어나 걷는 모습만 막는다 — 업계의 "예고 연출"(스펙 §8.6).
    /// 움직임은 쓰러진 몸과 같은 길(발밑 땅만 따라감)이라 서버가 그 몸을 다루는 것과 같다.
    /// </summary>
    public class SkydiveLandingHold : GameFramework.World.Component
    {
        /// <summary>이 틱부터 풀린다 — 서버 답이 끝내 안 오면(예측이 틀림) 다시 움직인다.</summary>
        public long EndTick;

        public bool Active(long tick) => tick < EndTick;
    }
}
