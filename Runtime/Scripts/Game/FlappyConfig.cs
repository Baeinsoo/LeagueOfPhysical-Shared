namespace LOP
{
    /// <summary>
    /// Flappy Race 튜닝값. MasterData <c>TbFlappyConfig</c>에서 사이드 provider가 채워 시뮬에 주입한다.
    /// Shared는 MasterData 패키지를 참조하지 않으므로 순수 struct로 건네받는다(<see cref="CombatConfig"/>와 같은 짝).
    /// </summary>
    public readonly struct FlappyConfig
    {
        /// <summary>고정 전진 속도(+X). 플레이어가 바꿀 수 없다 — 이 게임의 전진은 조작 대상이 아니다.</summary>
        public readonly float ForwardSpeed;

        /// <summary>플랩 순간의 세로 속도. 지금까지의 세로 속도를 덮어쓴다.</summary>
        public readonly float FlapImpulse;

        /// <summary>중력 가속도(아래로 당기는 크기라 양수).</summary>
        public readonly float Gravity;

        /// <summary>낙하 속도 상한(양수). 이보다 빠르게 떨어지지 않는다.</summary>
        public readonly float MaxFallSpeed;

        /// <summary>새 몸 캡슐의 반지름. 맵 충돌과 새끼리 몸싸움이 같은 값을 쓴다.</summary>
        public readonly float BodyRadius;

        /// <summary>새 몸 캡슐의 전체 높이(발밑부터 정수리까지). 누운 캡슐이면 지름과 같다.</summary>
        public readonly float BodyHeight;

        /// <summary>
        /// 누운 캡슐의 축 방향 전체 길이. <c>BodyRadius*2</c>보다 커야 실제로 눕는다 — 그보다
        /// 작거나 0이면(기본값) 지금까지대로 선 캡슐(<see cref="BodyHeight"/>)로 본다. 새 몸을
        /// 세우는 쪽은 이 값을 직접 보지 않고 <see cref="FlappyBodyShape.For"/>를 거친다.
        /// </summary>
        public readonly float BodyLength;

        /// <summary>몸싸움 반발계수 — 0이면 부딪힌 자리에 얹히고, 1이면 온전히 튕겨 나간다.</summary>
        public readonly float Restitution;

        /// <summary>맵에 부딪혔을 때 그 자리에 멈춰 있는 시간(초). 이 시간 손실이 페널티다.</summary>
        public readonly float StunTime;

        /// <summary>스턴이 풀린 뒤 다시 걸리지 않는 시간(초). 같은 벽에 연달아 걸리는 것을 막는다.</summary>
        public readonly float InvulnTime;

        /// <summary>대시를 누른 순간의 전진 배수. 대시가 끝날 때까지 곧게 1배로 줄어든다
        /// (<see cref="FlappyDashCurve"/>). 이 게임에서 전진 속도가 바뀌는 유일한 경우다.</summary>
        public readonly float DashMult;

        /// <summary>대시가 지속되는 시간(초).</summary>
        public readonly float DashDuration;

        /// <summary>가만히 있어도 차는 초당 충전량.</summary>
        public readonly float DashChargeBase;

        /// <summary>
        /// 최고 속도로 떨어질 때 <see cref="DashChargeBase"/>에 더해지는 초당 충전량.
        /// 낙하 속도에 비례하므로 천천히 떨어지면 그만큼만 붙는다.
        /// </summary>
        public readonly float DashChargeDive;

        /// <summary>
        /// 다이브 충전이 붙기 시작하는 낙하 속도(m/s). 이보다 느리게 떨어지면 다이브 몫이 0이다.
        /// 0이면 문턱 없음. "점프 세 번 높이쯤은 떨어져야 찬다"는 감각을 속도로 옮긴 값이다.
        /// </summary>
        public readonly float DashChargeMinFall;

        /// <summary>추격자(뒤에서 오는 벽)가 출발 전에 서 있는 x. 출발선 한참 뒤다.</summary>
        public readonly float ChaserStartX;

        /// <summary>추격자의 시작 속도. 새보다 한참 느려서 초반엔 실수 여유가 넉넉하다.</summary>
        public readonly float ChaserInitialSpeed;

        /// <summary>추격자가 빨라지는 정도(m/s²). 갈수록 실수 여유가 줄어든다.</summary>
        public readonly float ChaserAcceleration;

        /// <summary>
        /// 추격자의 속도 상한. <b><see cref="ForwardSpeed"/>보다 반드시 낮아야 한다</b> —
        /// 이것이 "한 번도 안 박은 사람은 절대 안 잡힌다"의 보증이다.
        /// </summary>
        public readonly float ChaserMaxSpeed;

        /// <summary>결승선을 넘은 뒤의 감속(m/s²). 이 값이 골인 뒤 몇 미터를 더 가는지를 정한다.</summary>
        public readonly float FinishBrake;

        /// <summary>상승기류 안에서 위로 미는 가속(m/s²).</summary>
        public readonly float AirflowUpAccel;

        /// <summary>상승기류가 밀어 올리는 세로 속도의 상한(m/s). 로켓처럼 솟지 않게.</summary>
        public readonly float AirflowRiseCap;

        /// <summary>낙하 샤프트 안의 중력 배수. 최고 낙하 속도는 그대로라 게이지 정규화는 안 흔들린다.</summary>
        public readonly float ShaftGravityMult;

        /// <summary>기수 머리 판정 원 반지름(m). 0이면 머리 없음(몸통 하나 — 예전 그대로).</summary>
        public readonly float HeadRadius;

        /// <summary>몸통 중심에서 머리 중심까지 위로(m).</summary>
        public readonly float HeadUp;

        /// <summary>몸통 중심에서 머리 중심까지 뒤로(m).</summary>
        public readonly float HeadBack;

        public FlappyConfig(float forwardSpeed, float flapImpulse, float gravity, float maxFallSpeed,
                            float bodyRadius, float bodyHeight, float restitution,
                            float stunTime, float invulnTime,
                            float dashMult, float dashDuration,
                            float dashChargeBase, float dashChargeDive,
                            //  추격자 값만 기본값을 준다. 추격자와 무관한 테스트가 자리채움 넷을
                            //  적지 않아도 되게 하려는 것이다. 실제 provider는 항상 명시하므로,
                            //  빠뜨리면 벽이 x=0에 멈춰 서서 출발하자마자 전원을 잡는다 —
                            //  조용히 틀리지 않고 즉시 드러난다.
                            float chaserStartX = 0f, float chaserInitialSpeed = 0f,
                            float chaserAcceleration = 0f, float chaserMaxSpeed = 0f,
                            //  추격자 값과 같은 이유로 기본값을 준다 — 골인 감속과 무관한 테스트가
                            //  자리채움을 안 적게. 실제 provider는 항상 명시한다.
                            float finishBrake = 0f,
                            //  같은 이유로 기본값(문턱 없음)을 준다. 실제 provider는 항상 명시한다.
                            float dashChargeMinFall = 0f,
                            //  같은 이유로 기본값 — 실제 provider는 항상 명시한다.
                            float airflowUpAccel = 0f, float airflowRiseCap = 0f, float shaftGravityMult = 1f,
                            //  0이면 선 캡슐(BodyHeight) — 이 열이 없던 기존 테스트가 전부 그대로 통과하게.
                            float bodyLength = 0f,
                            //  0이면 머리 없음 — 이 열이 없던 기존 테스트가 그대로 통과하게.
                            float headRadius = 0f, float headUp = 0f, float headBack = 0f)
        {
            ForwardSpeed = forwardSpeed;
            FlapImpulse = flapImpulse;
            Gravity = gravity;
            MaxFallSpeed = maxFallSpeed;
            BodyRadius = bodyRadius;
            BodyHeight = bodyHeight;
            Restitution = restitution;
            StunTime = stunTime;
            InvulnTime = invulnTime;
            DashMult = dashMult;
            DashDuration = dashDuration;
            DashChargeBase = dashChargeBase;
            DashChargeDive = dashChargeDive;
            ChaserStartX = chaserStartX;
            ChaserInitialSpeed = chaserInitialSpeed;
            ChaserAcceleration = chaserAcceleration;
            ChaserMaxSpeed = chaserMaxSpeed;
            FinishBrake = finishBrake;
            DashChargeMinFall = dashChargeMinFall;
            AirflowUpAccel = airflowUpAccel;
            AirflowRiseCap = airflowRiseCap;
            ShaftGravityMult = shaftGravityMult;
            BodyLength = bodyLength;
            HeadRadius = headRadius;
            HeadUp = headUp;
            HeadBack = headBack;
        }
    }
}
