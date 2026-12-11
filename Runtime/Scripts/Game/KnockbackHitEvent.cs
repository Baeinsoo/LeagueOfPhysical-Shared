using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 탄이 사람을 맞혔다는 사실. 어느 탄인지는 (쏜 사람, 발사 틱, 갈래)로 가리킨다 — 폭탄 하나가 여럿을 날리면 같은 탄으로 여러 번 온다.
    /// direction은 맞은 몸을 민 방향(직접 맞음 = 탄 방향, 폭탄 = 터진 곳 → 몸).
    /// </summary>
    public sealed record KnockbackHitEvent(
        string shooterId,
        long fireTick,
        string victimId,
        Vector2 direction = default,
        int lane = 0
    ) : GameFramework.World.WorldEvent;
}
