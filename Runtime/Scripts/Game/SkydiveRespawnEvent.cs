namespace LOP
{
    public enum SkydiveRespawnCause
    {
        Laser = 0,
        Landing = 1,
        Door = 2,
        Retry = 3,
    }

    /// <summary>
    /// 스카이다이브에서 누가 왜 어느 발판으로 되돌려졌나(서버가 정한 그대로). 연출용.
    /// padId가 <see cref="SkydiveSave.None"/>이면 저장 발판으로 되돌아간 게 아니다(저장 없이 출발 지점, 또는 재도전).
    /// </summary>
    public sealed record SkydiveRespawnEvent(string entityId, SkydiveRespawnCause cause, int padId)
        : GameFramework.World.WorldEvent;
}
