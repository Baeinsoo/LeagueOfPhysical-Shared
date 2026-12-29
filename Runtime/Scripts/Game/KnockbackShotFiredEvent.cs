using UnityEngine;

namespace LOP
{
    /// <summary>넉백 탄이 떠났다는 사실. 서버가 확정해 내려보내는 이산 사건이다(남의 발사를 입력 재생으로 되살리지 않는다).</summary>
    public sealed record KnockbackShotFiredEvent(
        string shooterId,
        long fireTick,
        Vector2 origin,
        Vector2 direction,
        bool isBomb = false,
        float range = 0f,  // 0이면 설정 사거리
        int lane = 0,      // 0 가운데, 1·2 산탄 양옆
        long pressedTick = 0,  // 늦게 와서 fireTick에 쏜 탄이면 원래 누른 틱. 0 = 제때 쐈다
        int glove = 0      // 왕주먹 단계(보통 탄만)
    ) : GameFramework.World.WorldEvent;
}
