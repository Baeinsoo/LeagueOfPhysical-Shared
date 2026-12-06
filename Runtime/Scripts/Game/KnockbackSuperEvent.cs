using UnityEngine;

namespace LOP
{
    /// <summary>필살기(내 주변 밀어내기)를 들었다·터졌다·취소됐다는 사실. 그림용이다 — 누가 밀렸는지는 스냅샷이 말한다.</summary>
    public sealed record KnockbackSuperEvent(
        string userId,
        long startTick,
        long slamTick,
        Vector2 position,
        bool cancelled
    ) : GameFramework.World.WorldEvent;
}
