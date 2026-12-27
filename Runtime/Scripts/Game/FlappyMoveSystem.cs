using GameFramework;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 새 한 마리의 이번 틱 속도를 정한다. 전진은 상수로 고정이고, 세로만 중력과 플랩이 바꾼다.
    /// 클·서가 같은 구체 클래스를 돌려 예측이 권위와 갈리지 않는다.
    /// </summary>
    public class FlappyMoveSystem
    {
        private readonly FlappyConfig config;
        private readonly FlappyAirflowField airflow;

        /// <summary>기류가 없는 판·테스트용.</summary>
        public FlappyMoveSystem(FlappyConfig config) : this(config, new FlappyAirflowField())
        {
        }

        [VContainer.Inject]
        public FlappyMoveSystem(FlappyConfig config, FlappyAirflowField airflow)
        {
            this.config = config;
            this.airflow = airflow;
        }

        /// <summary>세로 속도로 정한 새의 목표 기울기(도). 기울기는 이동이 정한 속도를 따른다 — 날갯짓 세기·최대 낙하가 이 설정에 있다.</summary>
        public float TiltTarget(float verticalSpeed) => FlappyTilt.Target(verticalSpeed, config.FlapImpulse, config.MaxFallSpeed);

        /// <param name="dashing">
        /// 이번 틱이 대시인가. 월드가 이미 아는 사실이라 넘겨받는다 — 여기서 대시 시스템을 알게
        /// 하면 시스템끼리 고리가 생긴다(스턴을 월드가 판정해 이동을 건너뛰는 것과 같은 모양).
        /// </param>
        /// <param name="finished">
        /// 결승선을 넘었나. 월드가 이미 아는 사실이라 <paramref name="dashing"/>과 같은 방식으로
        /// 넘겨받는다.
        /// </param>
        /// <param name="tailWind">열차 꼬리 바람의 세기 0~1. 0이면 바람이 없다.</param>
        /// <param name="tailWindCap">바람 속에서 넘지 말아야 할 전진 속도(앞 칸을 들이받지 않게).</param>
        public void Tick(GameFramework.World.Entity entity, float deltaTime, bool dashing, bool finished,
            float tailWind = 0f, float tailWindCap = float.MaxValue)
        {
            var worldVelocity = entity.Get<GameFramework.World.Velocity>();
            if (worldVelocity == null)
            {
                return;   // 이동 없는 엔티티
            }

            Vector3 velocity = worldVelocity.Linear.ToUnity();

            if (finished)
            {
                //  골인한 새는 조작이 끊기고 스스로 멈춘다. 중력도 날갯짓도 없는 수평 직선이라
                //  대시와 같은 모양이고, 다른 것은 전진이 지속이 아니라 감속이라는 것뿐이다.
                //  조작을 끊는 이유는 골인 뒤 행동이 등수에 영향을 주지 않게 하려는 것이다.
                velocity.y = 0f;
                velocity.x -= config.FinishBrake * deltaTime;
                if (velocity.x < 0f)
                {
                    velocity.x = 0f;   // 음수로 가면 결승선 쪽으로 되돌아온다
                }
                velocity.z = 0f;
                worldVelocity.Linear = velocity.ToNumerics();
                return;
            }

            if (dashing)
            {
                // 대시는 완전한 수평 직선이다 — 중력도 날갯짓도 그 동안엔 없다(날갯짓으로 끊는 것은 월드가 이 앞에서 한다). 그래야 "앞이 뚫린
                // 것을 보고 지르는" 도구가 되고, 세로가 섞이면 그냥 빠른 점프가 된다.
                velocity.y = 0f;
            }
            else
            {
                var input = entity.Get<InputBuffer>()?.Current;
                bool flap = input != null && input.Jump;
                //  기류는 이번 틱 움직이기 전 자리로 고른다 — 검사기 탐색·재생도 같은 자리를 본다.
                var position = entity.Get<GameFramework.World.Transform>()?.Position ?? System.Numerics.Vector3.Zero;
                FlappyAirflowKind air = airflow.Sample(position.X, position.Y);
                velocity.y = FlappyVerticalKernel.Next(velocity.y, flap, air,
                    config.FlapImpulse, config.Gravity, config.MaxFallSpeed, deltaTime,
                    config.AirflowUpAccel, config.AirflowRiseCap, config.ShaftGravityMult);
            }

            // 전진은 플레이어가 바꿀 수 없는 상수이고, 대시만 그것을 배수로 늘린다 — 이 게임에서
            // 전진 속도가 조작의 결과가 되는 자리는 이것과 아래 꼬리 바람(자리 잡기)뿐이다. 배수는 대시 시작에 가장 크고 끝으로 갈수록
            // 1배로 줄어든다(<see cref="FlappyDashCurve"/>). 남은 시간을 모르면 시작 배수로 본다.
            // z를 0으로 붙잡아 코스 밖으로 새지 않게 한다.
            float dashRemaining = entity.Get<FlappyDash>()?.DashRemaining ?? config.DashDuration;
            velocity.x = dashing
                ? config.ForwardSpeed * FlappyDashCurve.Multiplier(dashRemaining, config.DashDuration, config.DashMult)
                : config.ForwardSpeed;
            if (tailWind > 0f)
            {
                //  대시와 겹치면 더하지 않고 빠른 쪽을 쓴다. 바람이 기본 전진보다 느리게 만들지는 않는다.
                float carried = config.ForwardSpeed + (FlappyTailWind.Speed - config.ForwardSpeed) * tailWind;
                velocity.x = Mathf.Max(config.ForwardSpeed, Mathf.Min(Mathf.Max(velocity.x, carried), tailWindCap));
            }
            velocity.z = 0f;

            worldVelocity.Linear = velocity.ToNumerics();
        }
    }
}
