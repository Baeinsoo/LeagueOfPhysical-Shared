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

        /// <summary>서버 반죽 확정을 기다리며 몸을 세워 두는 최대 시간 — 폰의 튀는 왕복 시간(0.4초대)과 스냅 유실까지 덮는 안전망.
        /// 서버가 "안 쓰러짐"이라고 답하면 그때 바로 풀린다(<see cref="SkydiveLandingHold.ReleaseIfServerDenied"/>).</summary>
        public const float HoldSeconds = 1.5f;

        /// <summary>
        /// 반죽을 정하지 않는 몸(클라의 남의 몸)이 치명 속도로 닿으면 그 자리에 세운다 — 반죽과 같은 조건.
        /// 서버 답이 <see cref="HoldSeconds"/> 안에 안 오면 풀린다.
        /// </summary>
        public static bool TryBeginHold(GameFramework.World.Entity diver, RetryField retries,
                                        long tick, float deltaTime, in SkydiveConfig config)
        {
            if (SkydiveDown.IsDowned(diver) || diver.Has<SkydiveLandingHold>() || (diver.Get<FinishState>()?.Finished ?? false))
            {
                return false;
            }
            if (IsLethal(diver, config) == false || SkydiveRetry.ShouldRetry(diver, retries, out _))
            {
                return false;
            }
            BeginHold(diver, tick, deltaTime);
            return true;
        }

        /// <summary>그 자리에 세워 서버 답을 기다린다. 착지·레이저·셔터가 같이 쓴다 — 조건은 부르는 쪽이 본다.</summary>
        public static void BeginHold(GameFramework.World.Entity diver, long tick, float deltaTime)
        {
            if (diver.Has<SkydiveLandingHold>())
            {
                return;
            }
            diver.Add(new SkydiveLandingHold { StartTick = tick, EndTick = FlappyTickDuration.EndTick(HoldSeconds, tick, deltaTime) });
            GameFramework.World.EntityMotionExtensions.SetVelocity(diver, UnityEngine.Vector3.zero);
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
        /// 미끄러지지 않게 수평 속도를 지운다. 정하지 않는 몸(클라의 남의 몸)은 보이는 기절 없이 제자리에 묶어 서버를 기다린다.
        /// </summary>
        public static void BeginStumble(GameFramework.World.Entity diver, long tick, float deltaTime, in SkydiveConfig config, bool decides = true)
        {
            var storm = diver.Get<StormState>();
            //  이미 기절 중이면 덮지 않는다 — 종류를 덮으면 소 쉬는 시간이 지워지고, 긴 기절 내내 납작 연출이 늘어진다.
            if (storm == null || storm.ControlLocked(tick))
            {
                return;
            }
            StormHazardSystem.Stun(storm, StormHazardKind.HardLanding, tick, FlappyTickDuration.EndTick(config.StumbleSeconds, tick, deltaTime), decides);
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
