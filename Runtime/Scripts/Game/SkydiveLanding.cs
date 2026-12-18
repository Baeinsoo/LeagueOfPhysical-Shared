namespace LOP
{
    /// <summary>
    /// 착지가 치명적인지. <b>공유 구체 코드</b>라 클·서가 같은 답을 낸다 — 죽음을 되돌리는 것은
    /// 서버만 하지만, "치명인가"는 완주를 줄지 정할 때 클라도 물어야 한다.
    /// </summary>
    public static class SkydiveLanding
    {
        public static bool IsLethal(float downwardSpeed, in SkydiveConfig config)
        {
            return downwardSpeed > config.LandingLethalSpeed;
        }

        public static bool IsLethal(GameFramework.World.Entity diver, in SkydiveConfig config)
        {
            var impact = diver?.Get<LandingImpact>();
            //  착지한 틱이 아니면 0이라 자연히 거짓이다 — "착지했나"를 따로 묻지 않는다.
            return impact != null && IsLethal(impact.DownwardSpeed, config);
        }

        /// <summary>
        /// 치명 착지면 그 틱에 반죽(쓰러짐)을 건다. 공유 월드가 이동 뒤(Detection)에 불러 클·서가 같은 틱에 같은 답을 낸다.
        /// 결승한 몸은 빼고, 다시 떨어지기(별 맵에서 구름 아래로 빠짐)에 걸리는 몸은 서버가 순간이동으로 처리하므로 쓰러뜨리지 않는다.
        /// </summary>
        public static bool TryBeginDown(GameFramework.World.Entity diver, RetryField retries,
                                        long tick, float deltaTime, in SkydiveConfig config)
        {
            if (SkydiveDown.IsDowned(diver) || (diver.Get<FinishState>()?.Finished ?? false))
            {
                return false;
            }
            if (IsLethal(diver, config) == false || SkydiveRetry.ShouldRetry(diver, retries, out _))
            {
                return false;
            }
            SkydiveDown.Begin(diver, SkydiveRespawnCause.Landing, tick, deltaTime, config);
            return true;
        }

        /// <summary>엉덩방아 칸인지 — 문턱은 넘었지만 치명은 아니다.</summary>
        public static bool IsStumble(float downwardSpeed, in SkydiveConfig config)
        {
            return downwardSpeed > config.LandingStumbleSpeed && IsLethal(downwardSpeed, config) == false;
        }

        public static bool IsStumble(GameFramework.World.Entity diver, in SkydiveConfig config)
        {
            var impact = diver?.Get<LandingImpact>();
            return impact != null && IsStumble(impact.DownwardSpeed, config);
        }

        /// <summary>
        /// 엉덩방아를 건다 — 몸개그 기절(<see cref="StormState"/>)에 얹어 조작 잠금·되감기·스냅샷 전달을 그대로 쓴다.
        /// 미끄러지지 않게 수평 속도를 지운다.
        /// </summary>
        public static void BeginStumble(GameFramework.World.Entity diver, long tick, float deltaTime, in SkydiveConfig config)
        {
            var storm = diver.Get<StormState>();
            //  이미 기절 중이면 덮지 않는다 — 종류를 덮으면 소 쉬는 시간이 지워지고, 긴 기절 내내 납작 연출이 늘어진다.
            if (storm == null || storm.ControlLocked(tick))
            {
                return;
            }
            storm.StunEndTick = FlappyTickDuration.EndTick(config.StumbleSeconds, tick, deltaTime);
            storm.LastHitKind = StormHazardKind.HardLanding;
            storm.LastHitTick = tick;
            var velocity = diver.Get<GameFramework.World.Velocity>();
            if (velocity != null)
            {
                //  발밑 땅 기준으로 멈춘다 — 도는 판 위면 판과 같이 간다(판 밖이면 땅 속도 0).
                var ground = diver.Get<MovementBase>()?.Velocity ?? System.Numerics.Vector3.Zero;
                velocity.Linear = new System.Numerics.Vector3(ground.X, velocity.Linear.Y, ground.Z);
            }
        }
    }
}
