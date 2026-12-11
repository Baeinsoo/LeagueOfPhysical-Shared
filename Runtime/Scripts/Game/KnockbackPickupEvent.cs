using UnityEngine;

namespace LOP
{
    public enum KnockbackPickupSource
    {
        Item = 1,
        Crate = 2,
        Capsule = 3,
    }

    /// <summary>
    /// 누가 아이템·상자를 주웠거나 캡슐을 깼다는 사실(서버가 정한 그대로). 연출용 — 클라가 "가장 가까운 몸"으로 짐작하지 않게.
    /// </summary>
    public sealed record KnockbackPickupEvent(
        string actorId,
        KnockbackPickupSource source,
        int itemKind,
        Vector2 position,
        int id,
        bool toGauge = false,  // 장착하지 못해 필살기 게이지로 바뀌었다
        int gaugeGain = 0      // 그때 게이지가 실제로 오른 양(100에서 멈추므로 0일 수 있다)
    ) : GameFramework.World.WorldEvent;
}
