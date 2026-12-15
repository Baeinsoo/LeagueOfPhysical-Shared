namespace LOP
{
    /// <summary>
    /// 죽어서 쓰러져 있는 동안 붙는 표식. 붙어 있으면 월드가 이 몸을 통째로 건너뛴다(이동·충돌·저장·결승 없음).
    /// 떼는 것은 서버뿐이다 — <see cref="EndTick"/>이 지나도 스스로 풀리지 않는다.
    /// </summary>
    public class SkydiveDowned : GameFramework.World.Component
    {
        public long StartTick;
        public long EndTick;
        public SkydiveRespawnCause Cause;
        public float DeathY;
    }

    public static class SkydiveDown
    {
        public static void Begin(GameFramework.World.Entity diver, SkydiveRespawnCause cause,
                                 long tick, float deltaTime, in SkydiveConfig config)
        {
            if (diver.Has<SkydiveDowned>())
            {
                return;
            }

            var transform = diver.Get<GameFramework.World.Transform>();
            diver.Add(new SkydiveDowned
            {
                StartTick = tick,
                EndTick = FlappyTickDuration.EndTick(config.DownedSeconds, tick, deltaTime),
                Cause = cause,
                DeathY = transform?.Position.Y ?? 0f,
            });
            GameFramework.World.EntityMotionExtensions.SetVelocity(diver, UnityEngine.Vector3.zero);
        }

        public static bool IsDowned(GameFramework.World.Entity e) => e.Has<SkydiveDowned>();
    }

    public readonly struct DownedSavedState
    {
        public readonly long StartTick;
        public readonly long EndTick;
        public readonly SkydiveRespawnCause Cause;
        public readonly float DeathY;

        private DownedSavedState(long startTick, long endTick, SkydiveRespawnCause cause, float deathY)
        {
            StartTick = startTick;
            EndTick = endTick;
            Cause = cause;
            DeathY = deathY;
        }

        public static DownedSavedState? Capture(GameFramework.World.Entity entity)
        {
            var d = entity.Get<SkydiveDowned>();
            return d == null ? (DownedSavedState?)null : new DownedSavedState(d.StartTick, d.EndTick, d.Cause, d.DeathY);
        }

        public static void Restore(DownedSavedState? saved, GameFramework.World.Entity entity)
        {
            if (saved == null)
            {
                entity.Remove<SkydiveDowned>();
                return;
            }

            var s = saved.Value;
            var d = entity.Get<SkydiveDowned>();
            if (d == null)
            {
                d = new SkydiveDowned();
                entity.Add(d);
            }
            d.StartTick = s.StartTick;
            d.EndTick = s.EndTick;
            d.Cause = s.Cause;
            d.DeathY = s.DeathY;
        }
    }
}
