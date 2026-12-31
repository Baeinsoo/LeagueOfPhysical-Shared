namespace LOP
{
    /// <summary>엔티티에서 봇이 볼 자기 몸 상태를 읽는다.</summary>
    public static class FlappyBotBodyOf
    {
        public static FlappyBotBody Read(GameFramework.World.Entity bird, FlappyConfig config)
        {
            var position = bird.Get<GameFramework.World.Transform>().Position;
            var stun = bird.Get<FlappyStun>();
            var dash = bird.Get<FlappyDash>();
            return new FlappyBotBody
            {
                X = position.X,
                Y = position.Y + config.BodyRadius,   // 위치는 발밑이다
                Vy = bird.Get<GameFramework.World.Velocity>().Linear.Y,
                Tilt = bird.Get<FlappyHeadShape>()?.TiltDegrees ?? 0f,
                Charge = dash?.Charge ?? 0f,
                DashRemaining = dash?.DashRemaining ?? 0f,
                Stunned = stun != null && stun.StunRemaining > 0f,
                InvulnRemaining = stun?.InvulnRemaining ?? 0f,
            };
        }
    }
}
