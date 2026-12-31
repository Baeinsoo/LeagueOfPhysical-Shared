namespace LOP
{
    /// <summary>
    /// 대시의 충전·발동·소진. 클·서가 같은 구체 클래스를 돌려 결과가 갈리지 않는다.
    ///
    /// <para>게이지는 <b>떨어질수록 빨리 찬다</b> — 이 게임에서 빨라지는 유일한 방법이 대시이므로,
    /// 그 결과 "위험하게 낮게 나는 것"이 곧 보상이 된다. 칸을 <see cref="FlappyDash.MaxCharge"/>개까지
    /// 쌓아 두는 것도 같은 이유다: 상한이 한 칸이면 다 찬 순간부터 낮게 날 이유가 없어진다.</para>
    /// </summary>
    public class FlappyDashSystem
    {
        /// <summary>대시를 막 시작한 이만큼(초)은 날갯짓으로 못 끊는다. 날갯짓을 이어 치던 손가락의 다음 탭이 대시를 바로 꺼뜨리지 않게.</summary>
        public const float CancelGuardSeconds = 0.12f;

        private readonly FlappyConfig config;
        private readonly FlappyMapRulesField rules;

        /// <param name="rules">
        /// 맵이 다이브 충전을 켜 뒀나. <c>null</c>은 규칙 없이 만든 테스트·도구용이라 켜진 것처럼 동작한다 —
        /// 실제 판은 DI가 늘 필드를 넣는다. 필드가 있으면 <see cref="FlappyMapRulesField"/> 그대로,
        /// 마커 없음 = 꺼짐이다.
        /// </param>
        public FlappyDashSystem(FlappyConfig config, FlappyMapRulesField rules = null)
        {
            this.config = config;
            this.rules = rules;
        }

        /// <summary>지금 대시 중인가. 이동이 이 값을 보고 수평 직선으로 갈지 정한다.</summary>
        public bool IsDashing(GameFramework.World.Entity entity)
        {
            var dash = entity.Get<FlappyDash>();
            return dash != null && dash.DashRemaining > 0f;
        }

        /// <summary>
        /// 지금 날갯짓하면 대시를 끊을 수 있나(12-27 사용자 결정). 시작한 때를 따로 적지 않고 남은 시간으로 본다 —
        /// 그래서 주고받을 값이 늘지 않는다. 부스트 패드처럼 더 길게 붙은 대시도 남은 시간이 같은 선 아래로 내려오면 끊긴다.
        /// </summary>
        public bool CanCancelByFlap(GameFramework.World.Entity entity)
        {
            float remaining = entity.Get<FlappyDash>()?.DashRemaining ?? 0f;
            return remaining > 0f && remaining <= config.DashDuration - CancelGuardSeconds + FlappyTickDuration.Epsilon;
        }

        /// <summary>날갯짓과 대시가 늦게 와 한 틱에 같이 켜졌을 때, 날갯짓이 그 대시를 끊었을 만큼 나중에 눌렸나.</summary>
        public bool EndedByLaterFlap(InputCommand input, long tick, float deltaTime)
        {
            if (input.Jump == false || input.Dash == false)
            {
                return false;
            }
            long gap = (input.JumpPressedTick ?? tick) - (input.DashPressedTick ?? tick);
            return gap >= GuardTicks(deltaTime);
        }

        /// <summary>대시를 시작하고 몇 틱 뒤의 날갯짓부터 대시를 끊나.</summary>
        public static int GuardTicks(float deltaTime)
            => (int)System.Math.Ceiling((CancelGuardSeconds - FlappyTickDuration.Epsilon) / deltaTime);

        /// <summary>
        /// 한 칸(1.0)이 차 있고 대시 중이 아닐 때만 발동한다. 쓰는 것은 <b>딱 한 칸</b>이라
        /// 남은 칸과 덜 찬 몫은 그대로 남는다 — 그래야 두 칸을 모아 뒀다가 연달아 쓸 수 있다.
        /// (예전엔 게이지를 0으로 밀어서, 1.5칸일 때 쓰면 0.5칸이 증발했다.)
        /// </summary>
        public bool TryActivate(GameFramework.World.Entity entity)
        {
            var dash = entity.Get<FlappyDash>();
            if (dash == null || dash.DashRemaining > 0f || dash.Charge < 1f)
            {
                return false;
            }
            dash.Charge -= 1f;
            dash.DashRemaining = config.DashDuration;
            return true;
        }

        /// <summary>
        /// 부스트 패드를 밟았을 때. <b>게이지를 쓰지 않는 공짜 대시</b>다 — 남은 시간만 채운다.
        ///
        /// <para>새 가속 상태를 만들지 않고 대시를 재사용하는 이유: 그러면 와이어·예측·롤백·
        /// 스택 규칙이 전부 새로 생기는데, 대시를 쓰면 그게 전부 0이고 감각도 같다(수평 직선).</para>
        ///
        /// <para>더 긴 쪽으로만 갱신한다. 패드 위를 지나는 동안 매 틱 다시 밟히므로, 덮어쓰면
        /// 패드를 나가는 순간 항상 <c>duration</c>이 남아 "긴 패드가 더 오래 간다"가 깨진다.</para>
        /// </summary>
        public void Boost(GameFramework.World.Entity entity, float duration)
        {
            var dash = entity.Get<FlappyDash>();
            if (dash == null || duration <= 0f)
            {
                return;
            }
            dash.DashRemaining = System.Math.Max(dash.DashRemaining, duration);
        }

        /// <summary>이 맵이 대시 게이지를 빛 알갱이로 채우나(<see cref="FlappyMapRulesField.MoteCharge"/>).</summary>
        public bool MoteCharge => rules != null && rules.MoteCharge;

        /// <summary>이 맵이 새 다이브 충전을 쓰나(<see cref="FlappyMapRulesField.DiveCharge"/>).</summary>
        public bool DiveCharge => rules != null && rules.DiveCharge;

        //  새 게이지 규칙(알갱이·새 다이브)을 쓰는 맵: 출발 0, 박으면 채우던 칸만 잃는다. 클래식 맵은 예전대로.
        private bool EarnedGauge => MoteCharge || DiveCharge;

        /// <summary>몸 표면에서 이만큼 안의 알갱이를 먹는다(m).</summary>
        public float MoteReach => rules?.MoteReach ?? FlappyMapRulesField.DefaultMoteReach;

        /// <summary>알갱이 <paramref name="count"/>개를 먹었다. 알갱이 맵이 아니면 아무 일도 없다.
        /// 다이브 맵이 알갱이도 켜 두면(마커 조합 실수) 다이브가 이긴다 — 채우는 길이 둘이면 판단이 흐려진다.</summary>
        public void AddMotes(GameFramework.World.Entity entity, int count)
        {
            var dash = entity.Get<FlappyDash>();
            if (dash == null || count <= 0 || MoteCharge == false || DiveCharge)
            {
                return;
            }
            AddCharge(dash, count * rules.MoteValue);
        }

        /// <summary>
        /// 연속 날갯짓 고비 보상(<see cref="FlappyFlapComboSystem"/>). 게이지를 더하고 상한(<see cref="FlappyDash.MaxCharge"/>)에서 멈춘다 —
        /// 실제로 더해진 양을 돌려준다. 버튼이 숨겨진 맵(수동 대시 끔)에선 쓸 수 없는 게이지라 안 더한다. 출발 게이지·다이브·알갱이 규칙과는 따로다.
        /// </summary>
        public float GrantCharge(GameFramework.World.Entity entity, float amount)
        {
            var dash = entity.Get<FlappyDash>();
            if (dash == null || amount <= 0f || (rules != null && rules.ManualDash == false))
            {
                return 0f;
            }
            float before = dash.Charge;
            AddCharge(dash, amount);
            return dash.Charge - before;
        }

        //  게이지를 더하고 상한에서 멈춘다. 1/24처럼 2진수로 안 떨어지는 값을 나눠 더하면 칸 경계 바로 아래(1.9999998)에
        //  멈춘다 — 그러면 찬 칸이 내림으로 사라지고, 한 칸이 덜 보이고, 버튼이 안 나간다. 경계에 아주 가까우면 정확히 그 칸으로
        //  맞춘다. 클·서가 같은 식이라 결과도 같다.
        private static void AddCharge(FlappyDash dash, float amount)
        {
            float charge = System.Math.Min(FlappyDash.MaxCharge, dash.Charge + amount);
            float slot = (float)System.Math.Round(charge);
            dash.Charge = System.Math.Abs(charge - slot) < 1e-4f ? slot : charge;
        }

        /// <summary>
        /// 낙하 한 틱에 차는 양. <paramref name="diveTicks"/>는 문턱을 넘은 채 이어 떨어진 틱 수(이번 틱 포함).
        /// 깊은 낙하 맵은 이어 떨어진 시간만큼 시작 값에서 최고 값까지 곧게 빨라진다 — 조금씩 끊어 떨어지면 거의 안 찬다.
        /// 출발 게이지 계산(<see cref="FlappyStartGauge"/>)도 이 식을 쓴다.
        /// </summary>
        internal static float DiveGain(FlappyConfig config, FlappyMapRulesField rules, float fall, int diveTicks, float deltaTime)
        {
            float min = config.MaxFallSpeed * rules.DiveMinFallRatio;
            float rate = rules.DiveRampSeconds <= 0f
                ? rules.DiveRate
                : rules.DiveStartRate + (rules.DiveFullRate - rules.DiveStartRate) * System.Math.Min(1f, diveTicks * deltaTime / rules.DiveRampSeconds);
            return rate * (0.4f + 0.6f * System.Math.Min(1f, (fall - min) / (config.MaxFallSpeed - min))) * deltaTime;
        }

        /// <summary>이 빠르기의 낙하가 게이지를 채우나.</summary>
        internal static bool DiveCounts(FlappyConfig config, FlappyMapRulesField rules, float fall)
        {
            float min = config.MaxFallSpeed * rules.DiveMinFallRatio;
            return fall >= min && config.MaxFallSpeed > min;
        }

        /// <summary>
        /// 스턴이 실제로 걸렸을 때. 알갱이·다이브 맵이면 <see cref="FlappyMapRulesField.StunLoss"/>(맵 마커 값, 기본 0.3칸)만 잃고 이미 찬 칸은 지킨다
        /// — 채우던 몫이 그보다 적으면 그만큼만. 클래식 맵은 예전처럼 안 잃는다.
        /// <para>10-23 사람 판: 전체 절반을 잃게 했더니 도전적으로 붙을수록 자주 박아 게이지가 한 번도 안 찼다 → 찬 칸 지킴.
        /// 10-24 사람 판: 채우던 칸 전부도 아깝다 → 일정량만.</para>
        /// </summary>
        public void LoseOnStun(GameFramework.World.Entity entity)
        {
            var dash = entity.Get<FlappyDash>();
            if (dash != null && EarnedGauge)
            {
                float slot = (float)System.Math.Floor(dash.Charge);
                dash.Charge = System.Math.Max(slot, dash.Charge - rules.StunLoss);
            }
        }

        /// <summary>
        /// 출발선에서 기다리는 동안. 알갱이·다이브 맵이면 게이지를 0으로 둔다 — 처음부터 차 있으면 첫 무더기의
        /// 맛이 줄어든다. 다만 다이브 맵에서 낮은 자리에 선 새는 높은 자리가 출발하며 거저 얻을 만큼을 미리 받는다(<see cref="FlappyStartGauge"/>). 새를 만들 때가 아니라 여기서 하는 이유: 새를 만드는 순간엔 맵 규칙이 아직 안
        /// 올라왔을 수 있고, 시뮬 안에서 하면 클·서가 같은 틱에 같은 값을 갖는다.
        /// </summary>
        public void ResetForStart(GameFramework.World.Entity entity, float deltaTime)
        {
            var dash = entity.Get<FlappyDash>();
            if (dash != null && EarnedGauge)
            {
                var transform = entity.Get<GameFramework.World.Transform>();
                dash.Charge = DiveCharge && rules.EvenStart && transform != null
                    ? FlappyStartGauge.For(config, rules, transform.Position.Y, deltaTime)
                    : 0f;
                dash.DiveTicks = 0;
            }
        }

        /// <summary>
        /// 대시를 그 자리에서 끝낸다. 쓴 칸은 돌려주지 않는다. 날갯짓으로 끊을 때와 스턴에 들어갈 때 부른다 — 스턴으로 멈춰 있는 동안 타이머만 계속 흐르면
        /// 스턴이 풀렸을 때 남은 대시가 되살아나 "맞고 나서 갑자기 튀어나가는" 그림이 된다.
        /// </summary>
        public void Cancel(GameFramework.World.Entity entity)
        {
            var dash = entity.Get<FlappyDash>();
            if (dash != null)
            {
                dash.DashRemaining = 0f;
            }
        }

        public void Tick(GameFramework.World.Entity entity, float deltaTime)
        {
            var dash = entity.Get<FlappyDash>();
            if (dash == null)
            {
                return;
            }

            if (dash.DashRemaining > 0f)
            {
                dash.DashRemaining -= deltaTime;
                if (dash.DashRemaining <= FlappyTickDuration.Epsilon)
                {
                    dash.DashRemaining = 0f;
                }
            }

            //  맵이 수동 대시를 꺼 두면(FlappyMapRules.ManualDash == false) 다이브로는 한 칸도
            //  못 채운다 — 대시는 부스트 패드(Boost)로만 받는다. 마커가 없는 맵도 같다(필드 기본값이 꺼짐).
            //  rules == null은 규칙 없이 만든 테스트·도구뿐이고, 그때만 예전처럼 채운다.
            //  새 다이브 충전(spec 2026-10-23-flappy-dive-charge): 문턱 = 최고 낙하 × 비율 — 옛 문턱(MasterData 23.2)은
            //  원조 물리의 최고 낙하(11.25)로 넘을 수 없어 광산에선 영영 안 찼다. 대시 중이면 안 찬다(수평 직선이라 어차피 0).
            if (DiveCharge)
            {
                //  버튼이 숨겨진 맵(수동 대시 끔)에선 쓸 수 없는 게이지라 안 채운다. 스턴 중이면 안 채운다 — 박은 다음 틱엔
                //  월드가 속도를 0으로 지우기 전에 이 틱이 지난 속도를 읽어, "채우던 칸만 잃는다"가 한 틱 만에 깨졌다(재리뷰 10-23).
                bool stunned = (entity.Get<FlappyStun>()?.StunRemaining ?? 0f) > 0f;
                float fall = -(entity.Get<GameFramework.World.Velocity>()?.Linear.Y ?? 0f);
                if (rules.ManualDash == false || stunned || dash.DashRemaining > 0f || DiveCounts(config, rules, fall) == false)
                {
                    dash.DiveTicks = 0;   // 날갯짓·대시·기절로 낙하가 끊겼다 — 처음 빠르기부터 다시
                    return;
                }
                dash.DiveTicks++;
                AddCharge(dash, DiveGain(config, rules, fall, dash.DiveTicks, deltaTime));
                return;
            }

            //  알갱이 맵이면 다이브도 쉰다 — 채우는 길이 둘이면 "붙을까 말까"의 무게가 흐려진다.
            if (rules != null && (rules.ManualDash == false || rules.MoteCharge))
            {
                return;
            }

            if (dash.Charge >= FlappyDash.MaxCharge)
            {
                return;
            }

            //  떨어지는 중일 때만 다이브 몫이 붙는다. 최대낙하로 나눠 정규화하는 것이 핵심이다 —
            //  중력·최대낙하를 튜닝해도 "최고 속도로 떨어지면 최대 충전"이라는 감각이 유지된다.
            //
            //  <b>세제곱인 것이 그다음으로 핵심이다.</b> 날갯짓은 튀었다 떨어지는 반복이라
            //  평범하게 날아도 시간의 절반이 낙하다. 속도에 단순 비례하면 그 평범한 비행
            //  (평균 9.3 = 최대의 31%)이 31%를 그대로 받아가서, "과감하게 내려간다"와
            //  "그냥 난다"를 구분하지 못한다 — 게이지가 늘 가득 차 리스크·리워드가 꺼진다.
            //  세제곱이면 31% → 3%로 33배 벌어진다.
            //
            //  지수는 컨피그로 빼지 않는다. 튜닝 손잡이가 아니라 <i>곡선의 모양</i>이고, 바꾸면
            //  "한 칸 = 깊은 다이브 두 번"이라는 경제가 통째로 다시 계산돼야 한다
            //  (<see cref="FlappyDash.MaxCharge"/>를 상수로 둔 것과 같은 이유다).
            //  문턱 아래 낙하는 다이브로 치지 않는다 — 세제곱만으로는 얕은 하강도 조금씩 쌓여,
            //  깊이 내리꽂지 않아도 게이지가 찼다. 문턱을 넘은 뒤에는 원래 곡선 그대로 받는다.
            float fallSpeed = -(entity.Get<GameFramework.World.Velocity>()?.Linear.Y ?? 0f);
            bool deepEnough = fallSpeed >= config.DashChargeMinFall;
            float normalized = deepEnough && fallSpeed > 0f && config.MaxFallSpeed > 0f
                ? System.Math.Min(fallSpeed, config.MaxFallSpeed) / config.MaxFallSpeed
                : 0f;
            float dive = config.DashChargeDive * normalized * normalized * normalized;

            dash.Charge = System.Math.Min(FlappyDash.MaxCharge,
                                          dash.Charge + (config.DashChargeBase + dive) * deltaTime);
        }
    }
}
