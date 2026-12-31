namespace LOP
{
    /// <summary>
    /// 맵이 추격자·수동 대시·알갱이 충전을 켜는지. 씬 마커(<see cref="FlappyMapRules"/>)가 맵 로드 때
    /// 스스로 값을 넣고, 사라질 때 거둔다(<see cref="FlappyBoostPadField"/>와 같은 통로).
    ///
    /// <para><b>기본은 전부 꺼짐이다.</b> 마커가 없는 맵(지금의 라이브 맵 포함)에서는 추격자가
    /// 아무도 잡지 않고 대시는 부스트 패드로만 받는다 — 룰이 꺼져 있다고 보지, 터지지 않는다.</para>
    /// </summary>
    public class FlappyMapRulesField
    {
        /// <summary>알갱이 하나가 채우는 게이지(칸). 24알 = 1칸 — 웹 시제품은 32였고, 10-23 사람 판("게이지가 한 번도 안 찼다")으로 올렸다.</summary>
        public const float DefaultMoteValue = 1f / 24f;

        /// <summary>몸 표면에서 이만큼 안의 알갱이를 먹는다(m). 웹 시제품에서 정한 값.</summary>
        public const float DefaultMoteReach = 0.5f;

        /// <summary>다이브 충전 문턱 = 최고 낙하 × 이 비율. 원조 물리(11.25)면 8.44 — 날갯짓 뒤 약 0.5초 참으면 넘는다.</summary>
        public const float DefaultDiveMinFallRatio = 0.75f;

        /// <summary>최고 낙하로 떨어질 때 초당 차는 칸. 문턱에선 이것의 40%(사용자 결정 10-28 — 고비 보상이 생겨 게이지가 너무 잘 찬다, 0.55에서 내렸다).</summary>
        public const float DefaultDiveRate = 0.4f;

        /// <summary>박아서 스턴이 걸리면 잃는 게이지(칸). 찬 칸은 지킨다 — 채우던 몫이 이보다 적으면 그만큼만.
        /// 10-24 사람 판: 채우던 칸 전부는 아깝다 → "전부가 아닌 일정량".</summary>
        public const float DefaultStunLoss = 0.3f;

        public bool Chaser { get; private set; }

        public bool ManualDash { get; private set; }

        /// <summary>
        /// 대시 게이지를 다이브 대신 빛 알갱이(<see cref="FlappyMoteField"/>)로 채우나.
        /// 켜지면 다이브 충전은 쉬고, 출발 게이지는 0, 박으면 채우던 칸만 잃는다(찬 칸은 지킨다).
        /// </summary>
        public bool MoteCharge { get; private set; }

        public float MoteValue { get; private set; } = DefaultMoteValue;

        public float MoteReach { get; private set; } = DefaultMoteReach;

        /// <summary>
        /// 날갯짓을 참고 빠르게 떨어지는 동안 대시 게이지가 차나(새 다이브 충전, spec 2026-10-23-flappy-dive-charge).
        /// 켜지면 옛 다이브 식(MasterData DashChargeDive·MinFall)은 쉬고, 출발 게이지 0, 박으면 채우던 칸만 잃는다.
        /// </summary>
        public bool DiveCharge { get; private set; }

        public float DiveMinFallRatio { get; private set; } = DefaultDiveMinFallRatio;

        public float DiveRate { get; private set; } = DefaultDiveRate;

        /// <summary>막 떨어지기 시작했을 때 초당 차는 칸. <see cref="DiveRampSeconds"/>가 0이면 안 쓴다.</summary>
        public float DiveStartRate { get; private set; }

        /// <summary>깊은 낙하: 날갯짓 없이 이만큼(초) 이어 떨어지는 동안 충전이 <see cref="DiveStartRate"/>에서 <see cref="DiveFullRate"/>까지
        /// 점점 빨라진다. 0이면 처음부터 <see cref="DiveRate"/>(예전 방식).</summary>
        public float DiveRampSeconds { get; private set; }

        /// <summary>깊은 낙하의 가장 빠른 충전(초당 칸). <see cref="DiveRate"/>에 겹쳐 쓰지 않는 까닭: 이 칸을 모르는 옛 앱·옛 서버가
        /// 새 맵을 읽으면 예전 빠르기로 돌아야 한다 — 겹쳐 쓰면 떨어지자마자 최고 빠르기로 찬다.</summary>
        public float DiveFullRate { get; private set; }

        public float StunLoss { get; private set; } = DefaultStunLoss;

        /// <summary>연속 날갯짓 고비와 보상(spec 2026-10-27-flappy-combo-dash-reward). 마커가 없는 맵·<see cref="Clear"/> 뒤는 기본이다
        /// (그런 맵은 대개 수동 대시도 꺼져 있어 실제로는 안 준다 — <see cref="FlappyDashSystem.GrantCharge"/>).</summary>
        public FlappyFlapComboRules FlapCombo { get; private set; } = FlappyFlapComboRules.Default;

        public void Set(bool chaser, bool manualDash, bool moteCharge = false,
                        float moteValue = DefaultMoteValue, float moteReach = DefaultMoteReach,
                        bool diveCharge = false, float diveMinFallRatio = DefaultDiveMinFallRatio, float diveRate = DefaultDiveRate,
                        float stunLoss = DefaultStunLoss, FlappyFlapComboRules flapCombo = null,
                        float diveStartRate = 0f, float diveRampSeconds = 0f, float diveFullRate = 0f)
        {
            Chaser = chaser;
            ManualDash = manualDash;
            MoteCharge = moteCharge;
            MoteValue = moteValue;
            MoteReach = moteReach;
            DiveCharge = diveCharge;
            DiveMinFallRatio = diveMinFallRatio;
            DiveRate = diveRate;
            DiveStartRate = diveStartRate;
            DiveRampSeconds = diveRampSeconds;
            DiveFullRate = diveFullRate;
            StunLoss = stunLoss;
            FlapCombo = flapCombo ?? FlappyFlapComboRules.Default;
        }

        /// <summary>출발 높이 차이를 게이지로 메우나(<see cref="FlappyStartGauge"/>).</summary>
        public bool EvenStart { get; private set; }

        /// <summary>출발 자리 가운데 가장 높은 발밑 높이(m).</summary>
        public float StartTopY { get; private set; }

        /// <summary>첫 문의 아래 끝 높이(m).</summary>
        public float FirstGateLow { get; private set; }

        /// <summary>출발 높이 차이를 메우게 켠다. <see cref="Clear"/>가 끈다.</summary>
        public void SetEvenStart(float topY, float firstGateLow)
        {
            EvenStart = true;
            StartTopY = topY;
            FirstGateLow = firstGateLow;
        }

        /// <summary>맵을 다시 로드하면 옛 마커가 사라진다 — 그때 거둬 기본값(전부 꺼짐)으로 되돌린다.</summary>
        public void Clear()
        {
            Set(false, false);
            EvenStart = false;
            StartTopY = FirstGateLow = 0f;
        }
    }
}
