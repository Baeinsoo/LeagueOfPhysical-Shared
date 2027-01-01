using System.Collections.Generic;
using GameFramework;
using GameFramework.Physics;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// Flappy Race의 시뮬 코어. 클·서가 같은 구체 클래스를 돌려 결과가 갈리지 않게 한다.
    /// 한 틱: 맨 앞에서 풍차 날개를 이 틱의 각도로 세운다(누적이 아니라 대입 — FlappyWindmillField).
    /// 진자·셔터·승강기·낙석·박자 움직임·달리는 칸도 풍차 다음에 세운다.
    /// ⓪ 출발틱 전이면 아무것도 굴리지 않고 속도만 0으로 둔다.
    /// ① 스턴 시간 감소 → ①' 장애물이 쳐서 들어오면 기절 → ② 부스트 패드를 밟았으면 공짜 대시 →
    /// ③ 속도(중력·플랩·고정 전진, 스턴 중이면 스킵 — 그 바로 앞에서 받은 날갯짓을 센다: 연속 날갯짓·고비 보상) →
    /// ④ 맵에서 밀어내기(스폰 겹침 등) → ⑤ 맵은 막으며 이동(MoveBlockedByMap)
    /// + 부딪히면 스턴 진입(무적 중에도 막힘, 재진입만 안 함).
    ///
    /// <para><b>기절·무적인 새는 치는 장애물(진자·풍차·낙석·열차·굴착기)을 통과한다</b>(10-24 사용자 결정). 그것들에 밀리지도
    /// (④가 그 콜라이더만 빼고 민다), 막히지도(⑤의 sweep이 그 히트를 버린다), 다시 걸리지도(그 속이면 무적이 안
    /// 끝난다), 대시가 끊기지도 않는다. 전엔 기절해 멈춘 새를 장애물이 끌고 다니다가 무적이 끝나는 틱에 아직 겹쳐
    /// 있으면 곧바로 다시 기절시켜, 낙석·진자 구간에서 피할 수 없는 연속 기절이 났다.
    /// 맵(정적 지형)과 <b>문(셔터·승강기)</b>은 지금처럼 막고 민다 — 문까지 통과시키면 닫힌 문에 일부러 박아
    /// 기절한 뒤 그 무적으로 문을 뚫고 지나갈 수 있다.</para>
    ///
    /// <para><b>새끼리는 부딪히지 않는다 — 서로 통과한다.</b> 몸싸움을 두면 남의 새도 클라가
    /// 굴려야 하는데(안 굴리면 부딪힐 상대가 없다), 남의 입력은 오지 않으므로 "안 눌렀다"로
    /// 굴러 상대가 날갯짓할 때마다 크게 어긋났다. 몸싸움을 버리는 대신 남의 새를 <b>지연 스냅샷
    /// 보간</b>으로 그린다 — 클라가 굴리지 않으니 예측 오차가 아예 없다. 부수 효과로 내 새의
    /// 보정도 줄었다(보정의 80%가 옆에 새가 있을 때 났다 — 원인이 몸싸움이었다).
    /// 몸싸움 코드(<c>BodyCollisionSystem</c>·<c>BodyOverlap</c>·<c>VerticalBounce</c>)는
    /// 지우지 않았지만 <b>지금 쓰는 곳이 없다</b>(2026-09-06 확인: Skydive·Panchigi 0회).
    /// 남기는 이유는 되살릴 조건이 실재해서다 — 추격자 설계 §3①이 "새끼리 몸싸움이 돌아오거나
    /// 판이 늘어지는 것이 관측될 때"로 적어 뒀고, 그때 다시 짜는 것보다 남겨 두는 편이 싸다.
    /// 마스터데이터 <c>Restitution</c> 열도 이 코드만 읽는다 — 지운다면 함께 지운다.</para>
    /// </summary>
    public class FlappyWorld : GameFramework.World.WorldBase
    {
        private readonly FlappyMoveSystem _moveSystem;
        private readonly FlappyStunSystem _stunSystem;
        private readonly FlappyDashSystem _dashSystem;
        private readonly FinishSystem _finishSystem;
        private readonly FlappyWindmillField _windmillField;
        private readonly FlappyPendulumField _pendulumField;
        private readonly FlappyShutterField _shutterField;
        private readonly FlappyLiftField _liftField;
        private readonly FlappyRockfallField _rockfallField;
        private readonly FlappyCycleMoverField _cycleField;
        private readonly FlappyPathMoverField _pathField;
        private readonly FlappyBoostPadField _boostPadField;
        private readonly FlappyMoteField _moteField;
        private readonly FlappyFlapComboSystem _flapCombo;
        private readonly ICollisionQuery _collisionQuery;
        private readonly GameFramework.World.IMotionBridge _motionBridge;
        private readonly int _layerMask;

        //  대시 중인 새의 sweep에서 뺄 층. 레이어가 없는 프로젝트(테스트)에선 0이라 아무것도 안 뺀다.
        private readonly int _hologramMask;

        // 매 틱 도는 코드라 목록을 새로 만들지 않고 비워서 다시 쓴다. 굴릴 대상(Simulated)만 담는다
        // — 새끼리 안 부딪히므로 "부딪힐 상대" 목록이 따로 필요 없다.
        private readonly List<GameFramework.World.Entity> _birds = new List<GameFramework.World.Entity>();

        // KinematicMover.Move에게 넘길 실제 쿼리를 감싸, sweep 도중 한 번이라도 히트가 있었는지만
        // 기록한다. 매 틱 재사용해 새 인스턴스를 만들지 않는다.
        // ⚠️ 센다: 수평 + 수직 sweep(+ stepOffset>0이면 턱 오르기 최대 3개 더).
        // 이동 전 지면 훑기는 이 게임이 꺼 뒀다(MoveBlockedByMap에서 groundProbe: 0) — 켜 두면
        // 커널이 "지면을 찾으려고" 쏜 캐스트가 실제 sweep이라 Flappy에선
        // "맵에 부딪혔다"로 읽힌다(아래 MoveBlockedByMap의 SawHit→Enter). 그게 08-27 설계 §9의
        // 열린 항목 O4였고, 훑기를 끄는 것이 그 답이다.
        private readonly HitTrackingQuery _hitTracker = new HitTrackingQuery();

        //  기절·무적인 새의 sweep에서 움직이는 장애물 히트를 버리는 거름망. _hitTracker 안쪽에 끼운다 —
        //  버린 히트는 "맵에 부딪혔다"로도 안 세야 하므로.
        private readonly MoverPassingQuery _moverPassing = new MoverPassingQuery();

        //  몸통 + 기수 머리, 원 두 개로 벽을 찾는다(spec 2026-12-10). 머리 없는 새는 그대로 통과시킨다.
        private readonly FlappyTwoCircleQuery _twoCircle = new FlappyTwoCircleQuery();

        //  새마다 이 틱을 기절·무적으로 시작했나(_birds와 같은 순서). 시간 감소가 맞음 검사보다 먼저라
        //  감소 뒤에 보면 이번 틱에 무적이 0이 된 새를 놓친다. 매 틱 비워서 다시 쓴다.
        private readonly List<bool> _ghostAtStart = new List<bool>();

        // 스턴 타이머의 틱별 사진. 위치·속도는 WorldBase가 담는다.
        private readonly GameFramework.Netcode.SequenceBuffer<Dictionary<string, FlappySavedState>> _gameFrames
            = new GameFramework.Netcode.SequenceBuffer<Dictionary<string, FlappySavedState>>(SaveCapacity);

        public FlappyWorld(
            GameFramework.World.EntityRegistry entityRegistry,
            GameFramework.World.WorldEventBuffer eventBuffer,
            FlappyMoveSystem moveSystem,
            FlappyStunSystem stunSystem,
            FlappyDashSystem dashSystem,
            FinishSystem finishSystem,
            FlappyWindmillField windmillField,
            FlappyBoostPadField boostPadField,
            ICollisionQuery collisionQuery,
            GameFramework.World.IMotionBridge motionBridge,
            int layerMask,
            FlappyPendulumField pendulumField = null,
            FlappyShutterField shutterField = null,
            FlappyLiftField liftField = null,
            FlappyRockfallField rockfallField = null,
            FlappyMoteField moteField = null,
            //  null이면 연속 날갯짓을 안 센다 — 세는 일과 무관한 시험·도구가 그대로 돌게. 실제 판은 클·서 스코프가 늘 넣는다.
            FlappyFlapComboSystem flapCombo = null,
            FlappyCycleMoverField cycleField = null,
            FlappyPathMoverField pathField = null)
            : base(entityRegistry, eventBuffer)
        {
            _moveSystem = moveSystem;
            _stunSystem = stunSystem;
            _dashSystem = dashSystem;
            _finishSystem = finishSystem;
            _windmillField = windmillField;
            _boostPadField = boostPadField;
            _collisionQuery = collisionQuery;
            _motionBridge = motionBridge;
            _layerMask = layerMask;
            _pendulumField = pendulumField;
            _shutterField = shutterField;
            _liftField = liftField;
            _rockfallField = rockfallField;
            _moteField = moteField;
            _flapCombo = flapCombo;
            _cycleField = cycleField;
            _pathField = pathField;

            int hologramLayer = LayerMask.NameToLayer(FlappyHologram.LayerName);
            _hologramMask = hologramLayer >= 0 ? 1 << hologramLayer : 0;
        }

        /// <summary>
        /// 움직이는 장애물을 모두 이 틱의 자세로 세운다. 봇이 앞으로 어디가 막힐지 볼 때도 부른다 —
        /// 월드는 매 틱 맨 앞에서 다시 세우므로 앞 틱 자세가 남아 있어도 판정에 새지 않는다.
        /// </summary>
        public void PoseMovers(long tick, float deltaTime)
        {
            _windmillField.PoseForTick(tick, deltaTime);
            _pendulumField?.PoseForTick(tick, deltaTime);
            _shutterField?.PoseForTick(tick, deltaTime);
            _liftField?.PoseForTick(tick, deltaTime);
            _rockfallField?.PoseForTick(tick, deltaTime);
            _cycleField?.PoseForTick(tick, deltaTime);
            _pathField?.PoseForTick(tick, deltaTime);
        }

        protected override void Mutation(long tick, float deltaTime)
        {
            // 새가 움직이기 전에 날개를 이 틱 자세로 세운다. 움직인 뒤에 세우면 이번 틱의 sweep이
            // 한 틱 낡은 자세를 보고, 화면에 열려 있는 통로에서 죽는다.
            PoseMovers(tick, deltaTime);

            CollectBirds();

            if (HasStarted(tick) == false)
            {
                // 출발선에서 대기 중. 속도를 명시적으로 0으로 두는 이유는 스냅샷과 물리 팔로워가
                // 이 값을 읽기 때문이다 — 스폰 직후엔 어차피 0이지만 적어 두는 쪽이 안전하다.
                for (int i = 0; i < _birds.Count; i++)
                {
                    _birds[i].Get<OneShotReadiness>()?.Record(tick, false, false);
                    _birds[i].Get<GameFramework.World.Velocity>().Linear = System.Numerics.Vector3.Zero;
                    _dashSystem.ResetForStart(_birds[i], deltaTime);
                    var head = _birds[i].Get<FlappyHeadShape>();
                    if (head != null)
                    {
                        head.TiltDegrees = 0f;
                    }
                }
                return;
            }

            _ghostAtStart.Clear();
            for (int i = 0; i < _birds.Count; i++)
            {
                _ghostAtStart.Add(_stunSystem.IsGhost(_birds[i]));
            }

            // 시간 감소가 먼저다. 이번 틱에 풀릴 새는 이번 틱부터 움직인다.
            for (int i = 0; i < _birds.Count; i++)
            {
                _stunSystem.Tick(_birds[i], deltaTime);
                _dashSystem.Tick(_birds[i], deltaTime);   // 남은시간 감소 + 게이지 충전
            }

            //  움직이는 장애물이 새를 쳐서 들어왔으면 기절. 시간 감소 뒤라 이번 틱부터 멈추고,
            //  이동 앞이라 이번 틱 속도를 만들지 않는다.
            if (_windmillField.Count > 0
                || (_pendulumField != null && _pendulumField.Count > 0)
                || (_shutterField != null && _shutterField.Count > 0)
                || (_liftField != null && _liftField.Count > 0)
                || (_rockfallField != null && _rockfallField.Count > 0)
                || (_cycleField != null && _cycleField.Count > 0)
                || (_pathField != null && _pathField.Count > 0))
            {
                for (int i = 0; i < _birds.Count; i++)
                {
                    //  기절·무적인 채로 치는 장애물 속이면 새로 맞은 게 아니다 — 무적을 붙들어 두고 지나가게 한다.
                    //  대시도 안 끊는다(통과하는 중이지 부딪힌 게 아니다).
                    //  틱 처음 상태도 본다: 위 시간 감소로 이번 틱에 무적이 막 0이 된 새는 지금 보면 멀쩡하지만,
                    //  장애물에서 빠져나온 적이 없으니 다시 기절시키면 안 된다. 기절이 이번 틱에 끝난 새는
                    //  Tick이 이미 무적을 채워 뒀다 — 붙들기만 하면 된다.
                    bool ghost = _ghostAtStart[i] || _stunSystem.IsGhost(_birds[i]);
                    if (ghost && Overlapping(_birds[i], FlappyMoverOverlap.StrikingFilter))
                    {
                        _stunSystem.HoldInvuln(_birds[i], deltaTime);
                    }
                    //  그 밖은 예전 그대로다. 기절·무적인 새도 문(셔터·승강기)은 본다 — 문은 통과 대상이 아니라,
                    //  문 속에서 무적이 끝나면 예전처럼 기절한다(무적 중이면 Enter가 무시한다).
                    if (Overlapping(_birds[i], ghost ? FlappyMoverOverlap.GateFilter : FlappyMoverOverlap.MoverFilter))
                    {
                        if (_stunSystem.Enter(_birds[i]))
                        {
                            _dashSystem.LoseOnStun(_birds[i]);
                            _flapCombo?.Break(_birds[i]);   // 새로 기절했다 — 연속 날갯짓이 끊긴다
                        }
                        _dashSystem.Cancel(_birds[i]);
                    }
                }
            }

            for (int i = 0; i < _birds.Count; i++)
            {
                //  이 틱에 날갯짓·대시를 받을 수 있었나 — 서버가 늦게 온 입력을 살릴지 정할 때 본다(spec 2026-12-14).
                //  읽기만 하는 기록이라 저장·복원 대상이 아니다. 받을 수 없는 틱도 꼭 적는다(고리 칸의 낡은 값을 덮는다).
                var readiness = _birds[i].Get<OneShotReadiness>();
                if (readiness != null)
                {
                    readiness.DashGuardTicks = FlappyDashSystem.GuardTicks(deltaTime);
                }
                if (_stunSystem.IsStunned(_birds[i]))
                {
                    readiness?.Record(tick, false, false);
                    // 스턴 중인 새는 전진도 하지 않는다 — 시간 손실이 이 게임의 페널티다.
                    _birds[i].Get<GameFramework.World.Velocity>().Linear = System.Numerics.Vector3.Zero;
                    continue;
                }
                var input = _birds[i].Get<InputBuffer>()?.Current;
                bool finished = _birds[i].Get<FinishState>()?.Finished ?? false;
                //  대시 중 날갯짓은 대시를 끊는다. 이동 앞이라 같은 틱에 바로 평소 속도로 날아오른다.
                //  새 대시 발동보다 앞이라, 끊고 바로 다시 지른 대시가 같은 틱에 몰려 와도 산다.
                bool canCancel = finished == false && _dashSystem.CanCancelByFlap(_birds[i]);
                bool dashAfterFlapReady = canCancel && (_birds[i].Get<FlappyDash>()?.Charge ?? 0f) >= 1f;
                if (canCancel && input != null && input.Jump)
                {
                    _dashSystem.Cancel(_birds[i]);
                }
                //  게이지가 한 칸 안 되면 그 틱의 대시는 실패했을 것이다 — 늦게 와서 그 사이 찬 게이지로 살리면 안 된다.
                bool dashReady = _dashSystem.IsDashing(_birds[i]) == false
                                 && (_birds[i].Get<FlappyDash>()?.Charge ?? 0f) >= 1f;
                //  발동은 시간 감소 뒤, 이동 앞이다. 뒤에 두면 누른 틱의 중력을 한 번 먹고
                //  대시가 시작돼, 완전한 수평 직선이 아니라 살짝 처진 선이 된다.
                if (input != null && input.Dash && _dashSystem.TryActivate(_birds[i])
                    && finished == false && _dashSystem.EndedByLaterFlap(input, tick, deltaTime))
                {
                    _dashSystem.Cancel(_birds[i]);   // 둘 다 늦게 왔다 — 누른 사람 화면에선 이미 끊은 대시다
                }

                //  패드를 밟았으면 공짜로 대시가 붙는다. 발동 뒤에 두는 이유는 같다 — 이동 앞이라야
                //  이번 틱부터 수평 직선이 된다. 스턴 중인 새는 위에서 이미 빠졌으므로 못 받는다.
                var position = _birds[i].Get<GameFramework.World.Transform>()?.Position;
                if (position != null
                    && _boostPadField.TryDuration(position.Value.X, position.Value.Y, out float boost))
                {
                    _dashSystem.Boost(_birds[i], boost);
                }

                bool dashing = _dashSystem.IsDashing(_birds[i]);
                bool flapReady = finished == false && (dashing == false || _dashSystem.CanCancelByFlap(_birds[i]));
                readiness?.Record(tick, flapReady, dashReady, dashAfterFlapReady);
                //  연속 날갯짓(spec 2026-10-27): 이동 커널이 실제로 쓰는 날갯짓만 센다 — 못 끊는 대시 중·결승 뒤엔 커널이 날갯짓을 버린다.
                //  대시 중 난타로 고비를 벌지 못하게 하는 것도 이 조건이다. 이동 앞이라 고비 보상이 이번 틱 게이지에 바로 든다.
                if (input != null && input.Jump && dashing == false && finished == false)
                {
                    _flapCombo?.Flap(_birds[i]);
                }
                float tailWind = 0f, tailWindCap = float.MaxValue;
                if (_pathField != null && _pathField.Count > 0 && position != null)
                {
                    _pathField.TryTailWind(position.Value.X, position.Value.Y + BodyCenterLift(_birds[i]), tick, deltaTime,
                                           out tailWind, out tailWindCap);
                }
                _moveSystem.Tick(_birds[i], deltaTime, dashing, finished, tailWind, tailWindCap);
            }

            //  새의 기울기(spec 2026-12-10 §1.1) — 이번 틱 속도가 정해진 뒤, 밀어내기·이동 앞이다. 머리 판정 원이 이 각도로 돌므로
            //  이번 틱 쓸기가 그림과 같은 자세를 본다. 기절한 새는 속도 0이라 펴지고, 결승 뒤에도 편다.
            for (int i = 0; i < _birds.Count; i++)
            {
                var head = _birds[i].Get<FlappyHeadShape>();
                if (head == null)
                {
                    continue;
                }
                bool finished = _birds[i].Get<FinishState>()?.Finished ?? false;
                float vy = _birds[i].Get<GameFramework.World.Velocity>()?.Linear.Y ?? 0f;
                float target = finished ? 0f : _moveSystem.TiltTarget(vy);
                head.TiltDegrees = FlappyTilt.Step(head.TiltDegrees, target, deltaTime);
            }

            // 벽 안이면 밖으로 밀어낸다 — 스폰 겹침 등. 겹침이
            // 없으면 0을 돌려주므로 매 틱 불러도 공짜고, 그래서 "단단한 몸"이 상시 성립한다.
            // 겹침 판정은 World.Transform(진실원본) 자리로 한다. 엔진 트랜스폼을 보면 물리 스텝
            // 뒤에야 갱신되는 한 틱 전 자리를 보고, 롤백 재생 중엔 물리를 안 돌려 아예 얼어 있다
            // — 그러면 같은 코드가 라이브와 재생에서 다른 답을 낸다.
            //  기절·무적인 새는 치는 장애물(진자·풍차·낙석)만 빼고 민다. 밀어내기 마스크엔 장애물도 들어 있어
            //  (맵과 같은 층) 그대로 밀면 장애물이 새를 끌고 간다 — 멈춰 있어야 할 기절한 새가 낙석에 바닥 속으로
            //  끌려가고 광차에 옆으로 떠밀렸다. 아예 건너뛰지 않는 이유: 맵·문에 파묻힌 새를 빼내는 안전망은
            //  그 새에게도 있어야 한다(z=0 클램프가 벽 속으로 되미는 경우, 문이 닫히며 덮는 경우).
            //  거를 수 없는 브리지면 예전처럼 다 민다 — 파묻힌 채 두는 것보다 안전하다.
            for (int i = 0; i < _birds.Count; i++)
            {
                System.Numerics.Vector3 push = _stunSystem.IsGhost(_birds[i]) && _motionBridge is IFilteredDepenetration filtered
                    ? filtered.DepenetrateExcept(_birds[i], FlappyMoverOverlap.StrikingFilter)
                    : _motionBridge.Depenetrate(_birds[i]);
                ClearVelocityIntoSurface(_birds[i], push);
            }

            for (int i = 0; i < _birds.Count; i++)
            {
                var transform = _birds[i].Get<GameFramework.World.Transform>();
                var before = transform != null ? transform.Position : default;
                MoveBlockedByMap(_birds[i], deltaTime);
                if (transform != null)
                {
                    CollectMotes(_birds[i], before, transform.Position, tick, deltaTime);
                }
            }
        }

        //  위치는 발밑이다 — 몸 가운데까지 올릴 높이(누운 몸은 반지름만큼, 선 몸은 키의 절반만큼. CapsuleEnds와 같은 식).
        private static float BodyCenterLift(GameFramework.World.Entity bird)
        {
            var body = bird.Get<GameFramework.World.CapsuleShape>();
            return body == null ? 0f
                : body.Axis == GameFramework.World.CapsuleAxis.X ? body.Radius : body.Height * 0.5f;
        }

        //  이번 틱에 지나간 구간에서 빛 알갱이를 먹는다. 이동이 다 끝난 자리로 보는 이유는 벽에 막혀
        //  못 간 만큼은 지나간 게 아니기 때문이다. 스턴 중엔 전진이 0이라 저절로 아무것도 안 먹는다.
        private void CollectMotes(GameFramework.World.Entity bird, System.Numerics.Vector3 before, System.Numerics.Vector3 after,
                                  long tick, float deltaTime)
        {
            if (_moteField == null || _dashSystem.MoteCharge == false)
            {
                return;
            }
            var body = bird.Get<GameFramework.World.CapsuleShape>();
            float radius = body?.Radius ?? 0f;
            float lift = BodyCenterLift(bird);
            //  움직이는 무더기(승강기 위)는 이번 틱의 높이로 — 승강기가 이번 틱에 서 있는 그 자리다.
            //  기수 머리로 닿아도 먹는다 — 알갱이 하나에 한 번만 센다(FlappyMoteField).
            var reach = FlappyMoteReach.For(radius, FlappyBodyShape.HeadOf(bird), _dashSystem.MoteReach);
            int count = _moteField.CountCrossed(before.X, before.Y + lift, after.X, after.Y + lift,
                                                reach, tick, deltaTime);
            _dashSystem.AddMotes(bird, count);
        }

        //  이동이 다 끝난 자리에서 본다. Mutation 안에 두면 한 틱 전 자리를 보고 통과를 한 틱
        //  늦게 잡는다. 아키텍처 문서가 Detection을 "상태를 스캔해 파생 사건을 만드는 자리"로
        //  정의해 둔 그 페이즈다.
        protected override void Detection(long tick, float deltaTime)
        {
            for (int i = 0; i < _birds.Count; i++)
            {
                _finishSystem.Tick(_birds[i], tick);
            }
        }

        protected override void SaveGameState(long tick)
        {
            var frame = new Dictionary<string, FlappySavedState>();
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<GameFramework.World.Simulated>())
                {
                    frame[entity.Id] = FlappySavedState.Capture(entity);
                }
            }
            _gameFrames.Record(tick, frame);
        }

        protected override bool LoadGameState(long tick)
        {
            if (!_gameFrames.TryGet(tick, out var frame))
            {
                return false;
            }
            foreach (var pair in frame)
            {
                var entity = EntityRegistry.Get(pair.Key);
                if (entity != null)
                {
                    pair.Value.RestoreTo(entity);
                }
            }
            return true;
        }

        /// <summary>그 틱에 저장해 둔 스턴 상태. 서버 스냅과 비교해 되돌릴지 정할 때 쓴다.</summary>
        public bool TryGetSavedState(long tick, string entityId, out FlappySavedState state)
        {
            if (_gameFrames.TryGet(tick, out var frame) && frame.TryGetValue(entityId, out state))
            {
                return true;
            }
            state = default;
            return false;
        }

        // 굴릴 대상만 모은다(Simulated). 서버는 모든 새에, 클라는 내 새에만 그 표식이 붙는다
        // — 남의 새는 클라가 굴리지 않고 지연 스냅샷 보간으로 그린다.
        // "새인가"는 EntityKind로 가린다 — FlappyStun은 스턴 *타이머*라 정체성 표식이
        // 아니다(Task10 리뷰에서 교정: 우연히 유효했을 뿐 의미상 틀린 기준이었다).
        // CapsuleShape는 아이템도 갖고 있어(ItemCreator) 기준이 될 수 없다.
        // id 순으로 세운다. 레지스트리 순회 순서는 정해져 있지 않은데, 처리 순서가 클·서에서
        // 같아야 두 쪽이 같은 결과에 이른다.
        private void CollectBirds()
        {
            _birds.Clear();
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Get<EntityKind>()?.Kind != EntityType.Character)
                {
                    continue;   // 새가 아니다
                }
                if (entity.Has<GameFramework.World.Simulated>() == false)
                {
                    continue;   // 클라에서 남의 새 — 보간으로 그린다
                }
                _birds.Add(entity);
            }
            _birds.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
        }

        //  새 캡슐이 which가 고른 장애물 콜라이더와 겹쳤나.
        private bool Overlapping(GameFramework.World.Entity bird, System.Func<Collider, bool> which)
        {
            var transform = bird.Get<GameFramework.World.Transform>();
            var body = bird.Get<GameFramework.World.CapsuleShape>();
            if (transform == null || body == null)
            {
                return false;
            }
            //  누운 몸(X축)이면 가로 치수(Length)를 넘긴다 — CapsuleEnds.Of가 두 끝점을 그에 맞게 벌린다.
            float lyingLength = body.Axis == GameFramework.World.CapsuleAxis.X ? body.Length : 0f;
            return FlappyMoverOverlap.Overlaps(transform.Position.ToUnity(), body.Radius, body.Height, _layerMask,
                lyingLength, which, FlappyBodyShape.HeadOf(bird));
        }

        // 맵은 막는다 — KinematicMover가 벽까지만 이동시키고 미끄러뜨린다(collide-and-slide).
        // (이름 참고: 예전엔 "MoveThroughMap"이었다 — 그 이름이 뜻하던 통과가 이 슬라이스의
        // 취지였다. 지금은 반대로 막으므로 이름도 그에 맞춘다.)
        // "부딪혔는가"는 스턴 진입에 따로 필요하다 — KinematicMoveResult엔 그 정보가 없어서
        // (grounded만 있음) _hitTracker로 실제 쿼리를 감싸 sweep 도중 히트가 있었는지 기록한다.
        // 이 히트는 몸 기준 sweep만 센다 — 지면 훑기는 꺼 뒀다(아래 groundProbe: 0).
        // 켜 두면 몸이 이번 틱에 가는 거리보다 멀리 본 것까지 히트로 세서, 맵에 안 닿은 새가
        // 날갯짓 꼭짓점(세로 속도 ≈ 0)에서 스턴에 걸렸다.
        //  파묻힌 데서 밀려 나왔다면, 그 벽 쪽으로 파고들던 속도는 지운다.
        //  안 지우면: 캡슐이 콜라이더 *안*에서 시작한 sweep은 히트를 못 내(시작 겹침은 무시된다)
        //  "닿았으니 속도 0" 경로가 안 돌고, 막혀 있는데 중력만 계속 쌓인다. 그 상태로 밀어내기와
        //  줄다리기가 붙어 새가 제자리에서 갈리고, 그 미세한 차이가 클·서에서 갈려 보정이 계속 난다.
        //  (역사: 이 실측(-14까지 쌓이는 동안 실제로는 0.11밖에 안 내려감)은 수평 sweep이 몸을
        //  들어올려 검사하던 시절 — 즉 오르막에서 파묻힘이 상시 일어나던 시절 — 값이다. 이 브랜치가
        //  그 파묻힘을 없앴으므로 지금은 상시 근거가 아니라 "왜 이 코드가 생겼는지"의 역사다.
        //  지금 이 함수가 실제로 발동하는 경로는 둘뿐이다: ① 스폰 겹침 ② MoveBlockedByMap의
        //  z=0 클램프가 몸을 벽 안으로 되밀 때. (셋째였던 "몸싸움이 새를 지형 안으로 처박을 때"는
        //  새끼리 안 부딪히게 되면서 사라졌다.) 발동할 때 세로 속도를 만드는 게 커널 규칙
        //  D5("경사는 세로 속도를 안 늘린다")와 어긋난다는 점은 열린 항목 O1로 남아 있다.)
        //  민 방향의 반대 성분만 덜어낸다 — 벽을 따라 흐르던 속도는 살려 둬야 미끄러져 빠져나온다.
        private static void ClearVelocityIntoSurface(GameFramework.World.Entity bird, System.Numerics.Vector3 push)
        {
            if (push.LengthSquared() <= 0f)
            {
                return;
            }
            var velocity = bird.Get<GameFramework.World.Velocity>();
            if (velocity == null)
            {
                return;
            }
            System.Numerics.Vector3 outward = System.Numerics.Vector3.Normalize(push);
            float into = System.Numerics.Vector3.Dot(velocity.Linear, outward);
            if (into < 0f)
            {
                velocity.Linear -= outward * into;
            }
        }

        private void MoveBlockedByMap(GameFramework.World.Entity entity, float deltaTime)
        {
            var transform = entity.Get<GameFramework.World.Transform>();
            var velocity = entity.Get<GameFramework.World.Velocity>();
            var body = entity.Get<GameFramework.World.CapsuleShape>();
            if (transform == null || velocity == null || body == null)
            {
                return;
            }

            //  기절·무적이면 치는 장애물을 뚫고 지나간다 — 거름망이 그 히트를 버리고 그 뒤를 본다. 버린 히트는
            //  SawHit에 안 잡히므로 대시도 안 끊긴다. 문·맵 히트는 그대로 막고 센다.
            //  머리 원은 맨 안쪽에서 감싼다 — 그래야 바깥의 통과 거름·히트 기록이 머리 히트에도 똑같이 걸린다.
            var query = _twoCircle.Reset(_collisionQuery, FlappyBodyShape.HeadOf(entity));
            _hitTracker.Reset(_stunSystem.IsGhost(entity) ? _moverPassing.Reset(query, FlappyBodyShape.HeadOf(entity)) : query);
            //  새는 날아다니므로 턱을 오를 이유도, 발밑 땅을 미리 훑을 이유도 없다. 둘 다 0을 준다.
            //  지면 훑기를 끄는 이유가 이 게임에는 하나 더 있다: 그 훑기는 몸이 이번 틱에 실제로
            //  가는 거리보다 멀리(발밑 5cm) 보는데, 아래 SawHit이 그것까지 "부딪혔다"로 세서
            //  맵에 안 닿은 새가 스턴에 걸렸다. 부딪힘 판정은 몸 기준이어야 한다.
            //  대시 중이면 홀로그램을 통과한다 — 새마다 자기 대시 상태로 고르므로 남이 뚫었다고 열리지 않는다.
            int mask = _dashSystem.IsDashing(entity) ? _layerMask & ~_hologramMask : _layerMask;
            //  누운 몸(X축)이면 가로 치수(Length)를 넘긴다 — Overlapping과 같은 식(CapsuleEnds.Of)이다.
            float lyingLength = body.Axis == GameFramework.World.CapsuleAxis.X ? body.Length : 0f;
            var result = KinematicMover.Move(new KinematicMoveInput(
                transform.Position.ToUnity(), velocity.Linear.ToUnity(),
                body.Radius, body.Height, deltaTime, mask,
                stepOffset: 0f, groundProbe: 0f, lyingLength: lyingLength), _hitTracker);

            if (_hitTracker.SawHit)
            {
                if (_hitTracker.FrontBlocked)
                {
                    _stunSystem.HoldInvulnWhileBlocked(entity);
                }
                // 무적 중이면 Enter가 알아서 무시한다 — 여기선 "닿았다"만 알리면 된다.
                if (_stunSystem.Enter(entity))
                {
                    _dashSystem.LoseOnStun(entity);
                    _flapCombo?.Break(entity);   // 새로 기절했다 — 연속 날갯짓이 끊긴다
                }
                // 대시는 무적 여부와 무관하게 끝난다 — 벽에 막힌 순간 수평 직선은 이미 깨졌다.
                _dashSystem.Cancel(entity);
            }

            // z는 0에 붙잡는다. 미끄러짐이 남은 이동을 충돌면에 투영하는데, 그 면의 법선에 z가
            // 섞여 있으면 새가 조금씩 옆으로 새어 x-y 레인을 영영 벗어난다.
            // 이 게임은 레이스 코스가 x-y 평면 한 장이라는 전제 위에 있다 — 스폰 지점도 z=0이다.
            // 언젠가 z가 다른 맵을 만들면 이 줄이 새를 원점 평면으로 끌어당기므로 같이 손봐야 한다.
            var moved = result.position.ToNumerics();
            transform.Position = new System.Numerics.Vector3(moved.X, moved.Y, 0f);
            // 벽/바닥에 막힌 축의 속도도 같이 지워야 한다 — 안 지우면 다음 틱 중력 누적이
            // "막혀서 멈춘 적 없다는 듯" 옛 속도 위에 계속 쌓인다(KinematicMoveSystem과 같은 관례).
            // 속도 z도 여기서 지운다. 위치만 잡고 두면 남은 z가 스냅샷에 실려 나가고, 남의 화면에서
            // 그 속도로 외삽되는 동안 새가 레인 밖으로 벌어져 보인다(다음 스냅샷이 오면 되돌아온다).
            var movedVelocity = result.velocity.ToNumerics();
            velocity.Linear = new System.Numerics.Vector3(movedVelocity.X, movedVelocity.Y, 0f);
            _motionBridge.PushMotion(entity);
        }

        private sealed class HitTrackingQuery : ICollisionQuery
        {
            private ICollisionQuery _inner;
            public bool SawHit { get; private set; }

            //  앞(+x)이 막혔나 — 면이 거의 수직일 때만(기운 정도 약 25도까지). 가파른 천장이라도 타고 미끄러지면 막힌 게 아니다.
            public bool FrontBlocked { get; private set; }
            private const float FrontNormalX = -0.9f;

            public void Reset(ICollisionQuery inner)
            {
                _inner = inner;
                SawHit = false;
                FrontBlocked = false;
            }

            public CollisionHit CapsuleCast(Vector3 point1, Vector3 point2, float radius,
                Vector3 direction, float distance, int layerMask)
            {
                var hit = _inner.CapsuleCast(point1, point2, radius, direction, distance, layerMask);
                if (hit.HasHit)
                {
                    SawHit = true;
                    FrontBlocked |= hit.Normal.x < FrontNormalX;
                }
                return hit;
            }

            //  아래 둘은 그대로 넘기기만 한다. 이 데코레이터가 보려는 건 "이동이 벽에 막혔나"뿐이고,
            //  그건 sweep(CapsuleCast)만 답한다 — 시야 검사나 범위 조회는 이동을 막지 않는다.
            public CollisionHit Raycast(Vector3 origin, Vector3 direction, float distance, int layerMask)
                => _inner.Raycast(origin, direction, distance, layerMask);

            public CollisionHit[] OverlapSphere(Vector3 center, float radius, int layerMask)
                => _inner.OverlapSphere(center, radius, layerMask);
        }

        //  sweep에서 치는 장애물(진자·풍차·낙석) 히트를 버리고, 그 너머의 첫 히트(맵·문)를 돌려준다.
        //  층으로는 못 거른다 — 장애물이 맵과 같은 층이다. 그래서 히트 콜라이더를 보고, 치는 장애물이면 그 지점보다
        //  조금 더 들어간 자리에서 남은 거리만큼 다시 쏜다. 다시 쏜 캡슐은 그 장애물과 시작부터 겹쳐 있어
        //  sweep이 못 본다(PhysX가 시작 겹침을 무시한다) — 그래서 장애물 뒤에 붙은 벽도 본다.
        //  ⚠️ 그 "시작 겹침 무시"는 장애물만이 아니라 그 자리에 겹친 <b>모든</b> 콜라이더에 걸린다. 장애물 면이 맵 면과
        //  같거나(낙석 첫 틱의 바위 아랫면 = 천장선) 1 mm 안에 붙어 있으면, 다시 쏜 캡슐이 맵과도 시작부터 겹쳐
        //  맵을 못 보고 그 속으로 들어간다(리뷰에서 재현). 그래서 다시 쏘기 전에 그 자리를 겹침 검사해, 치는 장애물
        //  말고 다른 게 겹치면 장애물 히트로 막는다 — 그 자리는 이미 맵에 닿은 자리다.
        private sealed class MoverPassingQuery : ICollisionQuery
        {
            //  한 번 쏠 때 넘겨 볼 장애물 수의 상한. 한 틱 이동(수십 cm) 안에 이보다 많이 겹쳐 설 일은 없다.
            //  넘으면 마지막 장애물 히트로 막는다 — 뚫는 쪽보다 막는 쪽이 안전하다.
            private const int MaxSkips = 8;
            //  히트 지점보다 이만큼 더 들어가서 다시 쏜다. 0이면 면에 딱 닿은 자리라 같은 장애물을 또 맞힌다.
            private const float StepIn = 0.001f;

            //  다시 쏠 자리의 겹침 검사 버퍼. 매 sweep 부르는 자리라 배열을 새로 만들지 않는다.
            private readonly Collider[] _overlaps = new Collider[16];

            private ICollisionQuery _inner;
            private FlappyHead _head;

            public ICollisionQuery Reset(ICollisionQuery inner, FlappyHead head)
            {
                _inner = inner;
                _head = head;
                return this;
            }

            public CollisionHit CapsuleCast(Vector3 point1, Vector3 point2, float radius,
                Vector3 direction, float distance, int layerMask)
            {
                float travelled = 0f;
                for (int skips = 0; ; skips++)
                {
                    var hit = _inner.CapsuleCast(point1, point2, radius, direction, distance - travelled, layerMask);
                    if (hit.HasHit == false)
                    {
                        return hit;
                    }
                    var measured = travelled > 0f
                        //  거리는 처음 쏜 자리부터 다시 잰다 — 부르는 쪽(KinematicMover)은 처음 자리 기준으로 읽는다.
                        ? new CollisionHit(true, travelled + hit.Distance, hit.Normal, hit.Point, hit.Collider)
                        : hit;
                    if (FlappyMoverOverlap.IsStrikingMover(hit.Collider) == false || skips >= MaxSkips)
                    {
                        return measured;
                    }
                    float step = hit.Distance + StepIn;
                    if (travelled + step >= distance)
                    {
                        return CollisionHit.None;
                    }
                    Vector3 next1 = point1 + direction * step;
                    Vector3 next2 = point2 + direction * step;
                    if (BlockedAt(next1, next2, radius, layerMask))
                    {
                        return measured;
                    }
                    travelled += step;
                    point1 = next1;
                    point2 = next2;
                }
            }

            //  다시 쏠 자리에 치는 장애물 말고 다른 것(맵·문)이 겹쳐 있나 — 몸통과 머리 둘 다. 다시 쏘는 쓸기는 출발 자리에서
            //  이미 겹친 것을 못 보므로 여기서 걸러야 한다. 새 자신의 콜라이더는 Character 층이라 sweep 마스크에 없다
            //  (FlappyWorld를 만드는 쪽 주석) — 그래서 따로 뺄 필요가 없다.
            private bool BlockedAt(Vector3 point1, Vector3 point2, float radius, int layerMask)
            {
                if (HasBlocker(Physics.OverlapCapsuleNonAlloc(point1, point2, radius, _overlaps, layerMask,
                        QueryTriggerInteraction.Ignore)))
                {
                    return true;
                }
                if (_head.Exists == false)
                {
                    return false;
                }
                Vector3 center = _head.CenterFrom((point1 + point2) * 0.5f);
                return HasBlocker(Physics.OverlapSphereNonAlloc(center, _head.Radius, _overlaps, layerMask,
                    QueryTriggerInteraction.Ignore));
            }

            private bool HasBlocker(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    if (FlappyMoverOverlap.IsStrikingMover(_overlaps[i]) == false)
                    {
                        return true;
                    }
                }
                return false;
            }

            //  아래 둘은 이동을 막지 않으므로 거르지 않고 넘긴다(HitTrackingQuery와 같은 이유).
            public CollisionHit Raycast(Vector3 origin, Vector3 direction, float distance, int layerMask)
                => _inner.Raycast(origin, direction, distance, layerMask);

            public CollisionHit[] OverlapSphere(Vector3 center, float radius, int layerMask)
                => _inner.OverlapSphere(center, radius, layerMask);
        }
    }
}
