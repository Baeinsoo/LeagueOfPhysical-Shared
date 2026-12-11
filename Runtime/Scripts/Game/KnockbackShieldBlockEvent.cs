using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 방패가 밀림 하나를 막았다는 사실. blocker가 막은 몸, (shooter, fireTick, lane)이 막은 탄 — 필살기를 막았으면 super가 true이고 lane은 0.
    /// direction은 막지 않았으면 밀렸을 방향(연출이 방패 깨지는 쪽을 고를 때 쓴다).
    /// </summary>
    public sealed record KnockbackShieldBlockEvent(
        string blockerId,
        string shooterId,
        long fireTick,
        int lane,
        Vector2 direction,
        bool super = false
    ) : GameFramework.World.WorldEvent;
}
