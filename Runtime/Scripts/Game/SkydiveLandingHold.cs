namespace LOP
{
    /// <summary>
    /// 남의 몸이 치명 속도로 닿았을 때 서버의 반죽 확정을 기다리는 동안 그 자리에 세워 두는 표시(클라만 건다).
    /// 반죽 결과는 서버가 정하고, 그 사이 일어나 걷는 모습만 막는다 — 업계의 "예고 연출"(스펙 §8.6).
    /// 움직임은 쓰러진 몸과 같은 길(발밑 땅만 따라감)이라 서버가 그 몸을 다루는 것과 같다.
    /// </summary>
    public class SkydiveLandingHold : GameFramework.World.Component
    {
        /// <summary>멈춘(닿은) 틱.</summary>
        public long StartTick;

        /// <summary>서버 착지가 클라 예측보다 이만큼 늦을 수 있다 — 그 사이 스냅의 "안 쓰러짐"은 아직 답이 아니다.</summary>
        public const long ServerLateTicks = 10;

        /// <summary>
        /// 서버 스냅이 "멈춘 뒤 충분히 지났는데 안 쓰러졌다"고 하면 예측이 틀린 것이다 — 멈춤을 바로 푼다.
        /// 끝 틱까지 버티면 스냅마다 되감기가 걸린다. 쓰러졌다면 쓰러짐이 넘겨받으므로 여기선 손대지 않는다.
        /// </summary>
        public static bool ReleaseIfServerDenied(GameFramework.World.Entity entity, long snapTick, bool serverDowned)
        {
            var hold = entity.Get<SkydiveLandingHold>();
            if (hold == null || serverDowned || snapTick < hold.StartTick + ServerLateTicks)
            {
                return false;
            }
            entity.Remove<SkydiveLandingHold>();
            return true;
        }

        /// <summary>이 틱부터 풀린다 — 서버 답이 끝내 안 오면(예측이 틀림) 다시 움직인다.</summary>
        public long EndTick;

        public bool Active(long tick) => tick < EndTick;
    }
}
