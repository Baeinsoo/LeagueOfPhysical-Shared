using System.Collections.Generic;
using GameFramework;
using GameFramework.Physics;

namespace LOP
{
    /// <summary>
    /// Skydive의 시뮬 코어. 클·서가 같은 구체 클래스를 돌려 결과가 갈리지 않게 한다.
    /// 한 틱: ① 입력을 자세로 반영(축은 정해진 속도로만 움직인다) → ② 바람에 실린다(자세가
    /// 빠르기를 정한다) → ③ 자세와 바람이 목표 속도를 정한다 → ④ 맵에 막히면 벽까지만 옮긴다
    /// (미끄러짐·접지 판정) → ⑤ 몸끼리 겹치면 밀어내고 속도를 나눈다 → ⑥ 방금 나온 접지로
    /// 스태미나 소모·회복.
    /// </summary>
    public class SkydiveWorld : GameFramework.World.WorldBase
    {
        private readonly SkydiveMoveSystem _moveSystem;
        private readonly StaminaSystem _staminaSystem;
        private readonly WindDriftSystem _windDriftSystem;
        private readonly FinishSystem _finishSystem;
        private readonly WindField _windField;
        private readonly DoorField _doorField;
        private readonly BodyCollisionSystem _bodyCollisionSystem;
        private readonly SkydiveConfig _config;
        private readonly ICollisionQuery _collisionQuery;
        private readonly GameFramework.World.IMotionBridge _motionBridge;
        private readonly int _layerMask;
        private readonly SavePadField _savePads;
        private readonly ObstacleField _obstacles;
        private readonly CatchTargetField _catchTargets;
        private readonly StormHazardField _storm;
        private readonly StormHazardSystem _stormSystem;
        private readonly LaserField _lasers;

        // 매 틱 도는 코드라 목록을 새로 만들지 않고 비워서 다시 쓴다.
        private readonly List<GameFramework.World.Entity> _divers = new List<GameFramework.World.Entity>();
        //  죽음(착지 반죽·레이저·셔터)을 이 월드가 직접 정할 몸인가. 없으면 모든 몸(서버). 클라는 내 몸만 — 남의 죽음은
        //  예측했다 취소되면 티가 나서 서버 확정을 받아 보이고, 그동안 그 자리에 세운다(스펙 §8.5·§8.6·§8.7).
        private readonly System.Predicate<GameFramework.World.Entity> _decidesDown;
        private readonly RetryField _retries;   // 별 맵 다시 떨어지기 — 착지 반죽보다 먼저 본다(서버 End 순서와 같게)
        //  땅에 닿은 채 쓰러진 몸 — 이동·충돌에선 빠지지만 밟던 판에는 실려 간다(CarryOnPlatforms).
        private readonly List<GameFramework.World.Entity> _downedOnGround = new List<GameFramework.World.Entity>();
        private readonly List<(GameFramework.World.Entity body, IMovingPlatform platform, UnityEngine.Transform part)> _downedRides
            = new List<(GameFramework.World.Entity, IMovingPlatform, UnityEngine.Transform)>();

        //  이동이 속도·접지·자리를 덮어쓰기 전에 찍어 두는 값. 착지 판정이 "직전에 안 닿았는데
        //  지금 닿았나"를 물어야 하고, 몸싸움이 "틱 안에서 언제 처음 닿았나"를 되짚으려면 이동 전
        //  자리가 있어야 한다. 매 틱 다시 채우는 계산용 메모라 저장/복원에는 넣지 않는다.
        private readonly Dictionary<string, (float downward, bool grounded, UnityEngine.Vector3 position)> _beforeMove
            = new Dictionary<string, (float, bool, UnityEngine.Vector3)>();

        //  틱이 시작할 때(= 지난 틱이 끝난) 자리. 레이저는 이 자리부터 지금 자리까지 지나온 길로 잰다 — 판에 실려 가거나
        //  밀려난 거리도 지나온 길이다. 매 틱 다시 채우는 계산용 메모라 저장/복원에는 넣지 않는다.
        private readonly Dictionary<string, UnityEngine.Vector3> _tickStart = new Dictionary<string, UnityEngine.Vector3>();
        private int _laserCapped;   // 판정 반복이 상한에 닿아 관대하게 통과시킨 횟수 — 잦으면 레이저가 조용히 약해진다

        //  매 틱 클로저를 새로 만들지 않도록 한 번만 묶어 둔다.
        private readonly BodyCollisionSystem.BeforePositionLookup _beforePositionLookup;

        //  이번 틱에 맵에 닿았나. 사람에 닿았나와 합쳐 최종 접지를 정한다.
        private readonly Dictionary<string, bool> _mapGrounded = new Dictionary<string, bool>();


        // 자세·스태미나의 틱별 사진. 위치·속도는 WorldBase가 담는다.
        private readonly GameFramework.Netcode.SequenceBuffer<Dictionary<string, SkydiveSavedState>> _gameFrames
            = new GameFramework.Netcode.SequenceBuffer<Dictionary<string, SkydiveSavedState>>(SaveCapacity);

        public SkydiveWorld(
            GameFramework.World.EntityRegistry entityRegistry,
            GameFramework.World.WorldEventBuffer eventBuffer,
            SkydiveMoveSystem moveSystem,
            StaminaSystem staminaSystem,
            WindDriftSystem windDriftSystem,
            FinishSystem finishSystem,
            WindField windField,
            DoorField doorField,
            BodyCollisionSystem bodyCollisionSystem,
            SkydiveConfig config,
            ICollisionQuery collisionQuery,
            GameFramework.World.IMotionBridge motionBridge,
            int layerMask,
            SavePadField savePads = null,
            ObstacleField obstacles = null,
            CatchTargetField catchTargets = null,
            StormHazardField storm = null,
            StormHazardSystem stormSystem = null,
            LaserField lasers = null,
            RetryField retries = null,
            System.Predicate<GameFramework.World.Entity> decidesDown = null)
            : base(entityRegistry, eventBuffer)
        {
            _moveSystem = moveSystem;
            _staminaSystem = staminaSystem;
            _windDriftSystem = windDriftSystem;
            _finishSystem = finishSystem;
            _windField = windField;
            _doorField = doorField;
            _bodyCollisionSystem = bodyCollisionSystem;
            _config = config;
            _collisionQuery = collisionQuery;
            _motionBridge = motionBridge;
            _layerMask = layerMask;
            _savePads = savePads;
            _obstacles = obstacles;
            _catchTargets = catchTargets;
            _storm = storm;
            _stormSystem = stormSystem;
            _lasers = lasers;
            _retries = retries;
            _decidesDown = decidesDown;
            _beforePositionLookup = TryGetBeforeMovePosition;
        }

        private bool TryGetBeforeMovePosition(string entityId, out UnityEngine.Vector3 position)
        {
            if (_beforeMove.TryGetValue(entityId, out var before))
            {
                position = before.position;
                return true;
            }
            position = default;
            return false;
        }

        protected override void Mutation(long tick, float deltaTime)
        {
            CollectDivers(tick, deltaTime);

            //  태풍의 눈: 휩쓸린 물체를 세운다. 맵이 들어온 뒤 첫 틱에 한 번 — 어떤 질의보다 먼저.
            if (_storm != null && _storm.IsEmpty == false && StormBodyRebuilder.EnsureBuilt(_obstacles, StormHazardLayout.TyphoonEyeMapId))
            {
                _motionBridge.SyncTransforms();
            }

            //  문·장애물을 이 틱 자세로 세우고 엔진에 반영하는 일이 어떤 질의보다 먼저다(스펙 §5 ①) — 그 안에서 한다.
            //  뒤로 물리면 발밑 여유 레이가 지난 틱 자세를 보고, 클라 뷰가 프레임마다 옮겨 둔 소수 틱 자세가 판정에 샌다.
            //  도는 판 위에 선 사람은 판이 이번 틱에 돈 만큼 같이 옮긴다(사용자 10-09).
            CarryOnPlatforms(tick, deltaTime);

            if (HasStarted(tick) == false)
            {
                // 출발 전. 속도를 명시적으로 0으로 둔다 — 스냅샷과 물리 팔로워가 이 값을 읽는다.
                for (int i = 0; i < _divers.Count; i++)
                {
                    var velocity = _divers[i].Get<GameFramework.World.Velocity>();
                    if (velocity != null)
                    {
                        velocity.Linear = System.Numerics.Vector3.Zero;
                    }
                }
                return;
            }

            for (int i = 0; i < _divers.Count; i++)
            {
                ApplyPostureInput(_divers[i], tick, deltaTime);
                //  별을 잡은 뒤엔 입력과 상관없이 펴진 채 천천히 내려앉는다(엔딩처럼) — 입력 바로 뒤라 이번 틱 이동에 먹는다.
                if ((_divers[i].Get<GameFramework.World.GroundState>()?.IsGrounded ?? false) == false)
                {
                    SkydiveCatch.SettleAfterFinish(_divers[i], _config.StaminaMax);
                }
            }

            // 자세가 정해진 뒤에 실린다 — 자세가 곧 "얼마나 빨리 실리나"이므로, 앞에 두면
            // 한 틱 전 자세로 바람을 받게 된다.
            for (int i = 0; i < _divers.Count; i++)
            {
                _windDriftSystem.Tick(_divers[i], deltaTime, _config, _windField);
            }

            for (int i = 0; i < _divers.Count; i++)
            {
                _moveSystem.Tick(_divers[i], deltaTime, _config, IsControlLocked(_divers[i], tick));
            }

            //  상승 기류에 실려 있으면 속도를 덮는다 — 이동이 정한 속도 뒤, 옮기기 앞.
            if (_storm != null && _stormSystem != null)
            {
                for (int i = 0; i < _divers.Count; i++)
                {
                    _stormSystem.ApplyLift(_divers[i], tick, deltaTime, _storm);
                }
            }

            //  지오메트리에 파묻힌 몸을 밖으로 밀고, 민 방향에 파고들던 속도를 지운다.
            //  sweep은 "시작부터 겹친" 것을 무시하므로 이 단계가 없으면 파묻힌 채로 시작한
            //  틱에서 아무 일도 안 일어난다.
            //  움직이는 물체가 몸 속으로 들어와 밀어낸 것이면 그 물체에 맞은 것이다(MovingImpact) — 밀어내기 전 속도로 잰다.
            for (int i = 0; i < _divers.Count; i++)
            {
                UnityEngine.Vector3 bodyVelocity = WorldVelocityForImpact(_divers[i]);
                System.Numerics.Vector3 push = _motionBridge.Depenetrate(_divers[i]);
                ClearVelocityIntoSurface(_divers[i], push);
                if (push.LengthSquared() > 0f)
                {
                    TryMovingImpact(_divers[i], push.ToUnity(), bodyVelocity, tick, deltaTime);
                }
            }

            //  이동이 속도와 접지를 덮기 전에 찍어 둔다.
            _beforeMove.Clear();
            _mapGrounded.Clear();
            for (int i = 0; i < _divers.Count; i++)
            {
                var diver = _divers[i];
                var velocity = diver.Get<GameFramework.World.Velocity>();
                var groundState = diver.Get<GameFramework.World.GroundState>();
                var transform = diver.Get<GameFramework.World.Transform>();
                _beforeMove[diver.Id] = (
                    velocity != null ? -velocity.Linear.Y : 0f,   // 아래로 갈 때 양수
                    groundState != null && groundState.IsGrounded,
                    transform != null ? transform.Position.ToUnity() : UnityEngine.Vector3.zero);
            }

            // 속도가 전원 다 정해진 뒤에 옮긴다. 몸싸움은 이 뒤에 온다(바로 아래) — 겹침을 만드는
            // 것이 이 이동이라 그 앞에 두면 한 틱 늦게 푼다.
            for (int i = 0; i < _divers.Count; i++)
            {
                MoveBlockedByMap(_divers[i], deltaTime);
            }

            //  이동 뒤에 푼다 — 겹침은 이동이 만든다. 앞에 두면 이동이 새로 만든 겹침이 다음
            //  틱까지 남아, 초속 90m에서 한 틱(1.8m)만큼 몸을 뚫고 지나간 그림이 보인다.
            //  (표준 물리엔진은 속도 교환을 이동 앞에 두지만, 그 순서는 접촉이 여러 틱 지속되는
            //   것을 전제한다 — 우리 속도에서는 밀어내기가 겹침을 지워 충격이 아예 안 생긴다.)
            //  이동 전 자리를 함께 넘긴다 — 빠른 밟기는 틱이 끝난 모습만 보면 이미 깊이 파고든
            //  뒤라 접촉 방향이 옆으로 나온다(BodySweep 참고).
            //  몸싸움은 모두 같은 기준(세계)으로 본다 — 판 위 사람은 지금 판 기준이라, 공중 사람과 그대로 비교하면
            //  같이 움직이던 둘이 판 속도만큼 부딪치는 것으로 계산된다(리뷰 6차). 계산 동안만 세계 기준으로 돌렸다 되돌린다.
            ShiftAttachedVelocity(+1f);
            System.Collections.Generic.HashSet<string> groundedOnBody =
                _bodyCollisionSystem.Resolve(_divers, _beforePositionLookup);
            ShiftAttachedVelocity(-1f);

            for (int i = 0; i < _divers.Count; i++)
            {
                SettleGroundAndImpact(_divers[i], groundedOnBody.Contains(_divers[i].Id));
            }

            //  판 기준으로 계산한 속도를 다시 세계 기준으로 돌린다(KCC의 "판 기준 속도 + 판 속도", 사용자 10-09 선택).
            //  틱 밖에서 속도를 읽는 곳(화면 보정·스냅샷·애니)은 판을 모르므로 늘 세계 기준이어야 한다(리뷰 5차).
            //  지금 판 위면 그 판 속도를, 이번 틱에 내려섰으면 옛 판 속도를 더한다 — 내려서면 판 속도를 이어받아
            //  빠른 모서리가 몸을 따라잡아 판 위로 도로 밀어 올리지 않는다.
            for (int i = 0; i < _divers.Count; i++)
            {
                ToWorldVelocity(_divers[i], tick, deltaTime);
            }

            //  엉덩방아 — 착지 속도를 클·서가 같이 아니까 여기서 건다(반죽·레이저·셔터는 Detection).
            //  맵 바닥에 닿을 때만 — 남의 몸 위는 그 몸도 떨어지는 중일 수 있어 세계 기준 낙하 속도가 부딪힌 세기가 아니다.
            //  세계 기준으로 돌린 뒤에 건다 — "제자리"는 발밑 땅 기준이라, 판 위면 판 속도로 맞춘다.
            for (int i = 0; i < _divers.Count; i++)
            {
                bool onMap = _mapGrounded.TryGetValue(_divers[i].Id, out bool m) && m;
                if (onMap && SkydiveLanding.IsStumble(_divers[i], _config))
                {
                    SkydiveLanding.BeginStumble(_divers[i], tick, deltaTime, _config, Decides(_divers[i]));
                }
            }

            //  몸개그 장애물 — 다 옮긴 자리에서 이번 틱에 닿은 것을 본다. 결과 속도는 다음 틱 이동에 먹는다.
            if (_storm != null && _stormSystem != null && _storm.IsEmpty == false)
            {
                for (int i = 0; i < _divers.Count; i++)
                {
                    var diver = _divers[i];
                    UnityEngine.Vector3 before = _beforeMove.TryGetValue(diver.Id, out var b)
                        ? b.position
                        : GameFramework.World.EntityMotionExtensions.GetPosition(diver);
                    _stormSystem.Detect(diver, tick, deltaTime, _storm, _config, before, Decides(diver));
                }
            }

            // 이동 뒤에 온다 — "발 딛고 있나"를 이동 커널이 방금 계산했기 때문이다.
            // 앞에 두면 한 틱 전 접지로 회복 여부를 정하게 된다.
            for (int i = 0; i < _divers.Count; i++)
            {
                bool grounded = _divers[i].Get<GameFramework.World.GroundState>()?.IsGrounded ?? false;
                _staminaSystem.Tick(_divers[i], deltaTime, _config, grounded);
            }
        }

        //  틱 시작 때(= 지난 틱 끝) 올라타 있던 판과, 그 판이 이번 틱에 발밑을 옮긴 속도. KCC의 attached rigidbody.
        //  매 틱 다시 구한다 — 접지 여부와 자리는 저장 상태에 있고 판 자세는 틱의 식이라, 되감아 다시 돌려도 같은 값이 나온다.
        private readonly System.Collections.Generic.Dictionary<string, (IMovingPlatform platform, UnityEngine.Transform part, UnityEngine.Vector3 velocity)> _attached
            = new System.Collections.Generic.Dictionary<string, (IMovingPlatform, UnityEngine.Transform, UnityEngine.Vector3)>();

        //  "발밑이 어느 판인가"는 사람이 자기 발밑을 몸 굵기로 훑어서 안다(판이 위를 감지하지 않는다 — 클·서가 같은 식).
        //  판을 지난 틱 자세로 세워 밟고 있던 판을 찾고, 이 틱 자세로 세운 뒤 그 판이 움직인 만큼 옮긴다.
        private void CarryOnPlatforms(long tick, float deltaTime)
        {
            _attached.Clear();
            _downedRides.Clear();
            if (((_obstacles?.All.Count ?? 0) > 0 || _doorField.All.Count > 0) && HasStarted(tick))
            {
                bool anyGrounded = _downedOnGround.Count > 0;
                for (int i = 0; i < _divers.Count && anyGrounded == false; i++)
                {
                    anyGrounded = _divers[i].Get<GameFramework.World.GroundState>()?.IsGrounded ?? false;
                }
                if (anyGrounded)
                {
                    PoseDoors(tick - 1);
                    for (int i = 0; i < _divers.Count; i++)
                    {
                        var diver = _divers[i];
                        if ((diver.Get<GameFramework.World.GroundState>()?.IsGrounded ?? false)
                            && TryPlatformUnderFeet(diver, out IMovingPlatform platform, out UnityEngine.Transform part))
                        {
                            _attached[diver.Id] = (platform, part, UnityEngine.Vector3.zero);
                        }
                    }
                    for (int i = 0; i < _downedOnGround.Count; i++)
                    {
                        if (TryPlatformUnderFeet(_downedOnGround[i], out IMovingPlatform platform, out UnityEngine.Transform part))
                        {
                            _downedRides.Add((_downedOnGround[i], platform, part));
                        }
                    }
                }
            }

            PoseDoors(tick);

            for (int i = 0; i < _downedOnGround.Count; i++)
            {
                SettleDowned(_downedOnGround[i], tick, deltaTime);
            }

            for (int i = 0; i < _divers.Count; i++)
            {
                var diver = _divers[i];
                if (_attached.TryGetValue(diver.Id, out var ride) == false)
                {
                    continue;
                }
                var transform = diver.Get<GameFramework.World.Transform>();
                if (transform == null)
                {
                    continue;
                }
                UnityEngine.Matrix4x4 before = ride.platform.PartWorldAt(ride.part, tick - 1);
                UnityEngine.Matrix4x4 after = ride.platform.PartWorldAt(ride.part, tick);
                UnityEngine.Vector3 feet = transform.Position.ToUnity();
                UnityEngine.Vector3 platformVelocity = PlatformVelocity(before, after, feet, deltaTime);
                _attached[diver.Id] = (ride.platform, ride.part, platformVelocity);

                //  이번 틱 이동·걷기는 판 기준으로 계산한다 — 틱 끝에 판 속도를 다시 더한다(ToWorldVelocity).
                //  빼는 값은 *지난 틱 끝에 더했던* 판 속도(틱-2→틱-1)다. 이번 틱 판 속도를 빼면 판이 가속하는 틱(문이 열리기
                //  시작하는 순간)에 그 가속이 몸의 판 기준 속도로 새어, 실린 만큼 도로 걸어 돌아간다. KCC는 판 기준 속도를 따로 들고 있어
                //  판 가속과 무관하다 — 같은 값을 빼야 그와 같아진다.
                UnityEngine.Vector3 previous = PlatformVelocity(ride.platform.PartWorldAt(ride.part, tick - 2), before, feet, deltaTime);
                var velocity = diver.Get<GameFramework.World.Velocity>();
                if (velocity != null)
                {
                    velocity.Linear -= new System.Numerics.Vector3(previous.x, 0f, previous.z);
                }

                //  판이 옮겨 줄 자리와 몸 방향을 구하고, 자리는 벽에 막히는지 쓸어 보며 간다(KCC·언리얼처럼 — 순간이동하면 벽을 뚫는다).
                if (platformVelocity.sqrMagnitude > 0f)
                {
                    PlatformCarry.Apply(transform, before, after);
                    transform.Position = feet.ToNumerics();
                    var swept = KinematicMover.Move(new KinematicMoveInput(
                        feet, platformVelocity, _config.BodyRadius, _config.BodyHeight, deltaTime,
                        _layerMask, stepOffset: 0f), _collisionQuery);
                    transform.Position = swept.position.ToNumerics();
                }
            }
        }

        private const float DownedClimb = 1f;          //  발밑 땅이 한 틱에 이만큼까지 올라와도 따라 올라선다
        private const float DownedSkin = 0.02f;
        private const float DownedFallGravity = 25f;
        private const float DownedMaxFallSpeed = 40f;
        private const float DownedMinGroundNormalY = 0.6f;   //  이보다 가파른 면(약 53도)에는 얹히지 않는다

        /// <summary>
        /// 땅에 닿은 채 쓰러진 몸이 발밑 땅을 따라간다. 판이 발밑 점을 옮긴 만큼 옮기고(돈 만큼 몸도 돌린다),
        /// 그 자리에서 땅 윗면에 다시 얹는다. 땅이 빠져나갔으면 떨어진다.
        /// 판 자세에 붙여 두기만 하지 않는 이유: 굴러 넘어가는 거목 위에서 몸이 축을 따라 돌아 판 밑에 매달리거나 허공에 남는다(리뷰).
        /// </summary>
        private void SettleDowned(GameFramework.World.Entity body, long tick, float deltaTime)
        {
            var transform = body.Get<GameFramework.World.Transform>();
            var velocity = body.Get<GameFramework.World.Velocity>();
            if (transform == null || velocity == null || deltaTime <= 0f)
            {
                return;
            }
            UnityEngine.Vector3 feet = transform.Position.ToUnity();
            UnityEngine.Vector3 carried = feet;
            for (int i = 0; i < _downedRides.Count; i++)
            {
                var ride = _downedRides[i];
                if (ReferenceEquals(ride.body, body) == false)
                {
                    continue;
                }
                UnityEngine.Matrix4x4 before = ride.platform.PartWorldAt(ride.part, tick - 1);
                UnityEngine.Matrix4x4 after = ride.platform.PartWorldAt(ride.part, tick);
                if (after.Equals(before) == false)
                {
                    //  발 밑 그 점이 판과 함께 간 자리로(돈 만큼 몸도 돌린다). 기울기는 따르지 않고 아래에서 윗면에 다시 얹는다.
                    PlatformCarry.Apply(transform, before, after);
                    carried = transform.Position.ToUnity();
                }
                break;
            }

            float fallSpeed = UnityEngine.Mathf.Min(UnityEngine.Mathf.Max(0f, -velocity.Linear.Y) + DownedFallGravity * deltaTime, DownedMaxFallSpeed);
            float drop = fallSpeed * deltaTime;
            float radius = _config.BodyRadius;
            UnityEngine.Vector3 ball = carried + UnityEngine.Vector3.up * (DownedClimb + radius);
            var hit = _collisionQuery.CapsuleCast(ball, ball, radius, UnityEngine.Vector3.down, DownedClimb + DownedSkin + drop, _layerMask);
            float verticalSpeed;
            if (hit.HasHit && hit.Normal.y >= DownedMinGroundNormalY)
            {
                carried.y += DownedClimb + DownedSkin - hit.Distance;
                verticalSpeed = 0f;
            }
            else
            {
                //  발밑이 비었거나 너무 가파르면(뒤집히는 거목 옆면) 떨어지며 그 면 바깥쪽으로 미끄러진다.
                if (hit.HasHit)
                {
                    var away = new UnityEngine.Vector3(hit.Normal.x, 0f, hit.Normal.z);
                    if (away.sqrMagnitude > 1e-6f)
                    {
                        carried += away.normalized * drop;
                    }
                }
                carried.y -= drop;
                verticalSpeed = -fallSpeed;
            }
            transform.Position = carried.ToNumerics();
            //  뒤집히는 판이 옆에서 휘둘러 들어오면 몸이 판 속에 들어간다 — 산 몸처럼 밖으로 민다.
            carried += _motionBridge.Depenetrate(body).ToUnity();
            //  스냅샷·화면 보정이 읽는 속도 — 판에 실려 가는 몸을 멈춘 몸으로 보지 않게.
            velocity.Linear = new System.Numerics.Vector3((carried.x - feet.x) / deltaTime, verticalSpeed, (carried.z - feet.z) / deltaTime);
        }

        private void ShiftAttachedVelocity(float sign)
        {
            for (int i = 0; i < _divers.Count; i++)
            {
                var diver = _divers[i];
                if (_attached.TryGetValue(diver.Id, out var ride) == false)
                {
                    continue;
                }
                var velocity = diver.Get<GameFramework.World.Velocity>();
                if (velocity != null)
                {
                    velocity.Linear += new System.Numerics.Vector3(ride.velocity.x, 0f, ride.velocity.z) * sign;
                }
            }
        }

        /// <summary>
        /// 틱 시작에 판 기준으로 바꿨던 사람만 세계 기준으로 되돌린다. 같은 판에 그대로 서 있으면 지금 자리의 판 속도를,
        /// 내려섰거나 다른 판으로 옮겨 탔으면 옛 판 속도를 더한다(KCC: 판이 바뀌어도 세계 기준 속도는 이어진다).
        /// 틱 시작에 공중이던 사람은 이미 세계 기준이라 그대로 둔다 — 내려앉아도 세계 속도는 이어지고, 다음 틱부터 판 기준으로 계산된다.
        /// </summary>
        private void ToWorldVelocity(GameFramework.World.Entity diver, long tick, float deltaTime)
        {
            //  지금 발밑 땅의 속도 — 판 위면 그 자리 판 속도, 아니면 0. 달리기 애니 등 "땅에 대해" 묻는 곳이 쓴다(리뷰 6차).
            UnityEngine.Vector3 under = UnityEngine.Vector3.zero;
            UnityEngine.Transform underPart = null;
            if ((diver.Get<GameFramework.World.GroundState>()?.IsGrounded ?? false)
                && TryPlatformUnderFeet(diver, out IMovingPlatform underPlatform, out underPart))
            {
                UnityEngine.Vector3 feet = GameFramework.World.EntityMotionExtensions.GetPosition(diver);
                under = PlatformVelocity(underPlatform.PartWorldAt(underPart, tick - 1), underPlatform.PartWorldAt(underPart, tick), feet, deltaTime);
            }
            var movementBase = diver.Get<MovementBase>();
            if (movementBase == null)
            {
                movementBase = new MovementBase();
                diver.Add(movementBase);
            }
            movementBase.Velocity = new System.Numerics.Vector3(under.x, 0f, under.z);

            if (_attached.TryGetValue(diver.Id, out var ride) == false)
            {
                return;
            }
            UnityEngine.Vector3 platformVelocity = ReferenceEquals(underPart, ride.part) ? under : ride.velocity;
            var velocity = diver.Get<GameFramework.World.Velocity>();
            if (velocity != null)
            {
                velocity.Linear += new System.Numerics.Vector3(platformVelocity.x, 0f, platformVelocity.z);
            }
        }

        /// <summary>판이 지난 틱 → 이번 틱에 그 점을 옮긴 속도(초당 m). 실어 나르기와 속도 보정이 같은 식을 쓴다.</summary>
        private static UnityEngine.Vector3 PlatformVelocity(UnityEngine.Matrix4x4 before, UnityEngine.Matrix4x4 after,
                                                            UnityEngine.Vector3 point, float deltaTime)
        {
            if (deltaTime <= 0f || after.Equals(before))
            {
                return UnityEngine.Vector3.zero;
            }
            UnityEngine.Vector3 moved = after.MultiplyPoint3x4(before.inverse.MultiplyPoint3x4(point));
            return (moved - point) / deltaTime;
        }

        /// <summary>
        /// 발밑의 움직이는 판(<see cref="IMovingPlatform"/>)을 몸 굵기로 찾는다. 가운데 레이 한 줄이면 모서리에 걸쳐 섰을 때 못 찾는다(10-09).
        /// 이 판에 등록된(= 시뮬이 매 틱 세우는) 판만 — 등록이 빠진 판은 안 움직이는데 식으로는 속도가 나와 매 틱 속도가 샌다(리뷰 4차).
        /// 장애물의 <see cref="IMovingPlatform.Rideable"/>이 꺼져 있으면 판이 아닌 땅처럼 본다(문·조리개 기본 — 열리면 떨어지는 관문, 사용자 10-10).
        /// </summary>
        private bool TryPlatformUnderFeet(GameFramework.World.Entity diver, out IMovingPlatform platform, out UnityEngine.Transform part)
        {
            platform = null;
            part = null;
            UnityEngine.Vector3 feet = GameFramework.World.EntityMotionExtensions.GetPosition(diver);
            UnityEngine.Vector3 ball = feet + UnityEngine.Vector3.up * (_config.BodyRadius + 0.3f);
            var hit = _collisionQuery.CapsuleCast(ball, ball, _config.BodyRadius, UnityEngine.Vector3.down, 0.6f, _layerMask);
            if (hit.HasHit == false || hit.Collider == null)
            {
                return false;
            }
            var found = hit.Collider.GetComponentInParent<IMovingPlatform>();
            if (found == null || found.Rideable == false || IsRegistered(found) == false)
            {
                return false;
            }
            if (found.TryGetPart(hit.Collider, feet, out part) == false)
            {
                return false;
            }
            platform = found;
            return true;
        }

        private bool IsRegistered(IMovingPlatform platform)
        {
            if (_obstacles != null)
            {
                for (int i = 0; i < _obstacles.All.Count; i++)
                {
                    if (ReferenceEquals(_obstacles.All[i], platform))
                    {
                        return true;
                    }
                }
            }
            //  문은 ObstacleField가 아니라 DoorField에 들어온다.
            for (int i = 0; i < _doorField.All.Count; i++)
            {
                if (ReferenceEquals(_doorField.All[i], platform))
                {
                    return true;
                }
            }
            return false;
        }

        private void PoseDoors(long tick)
        {
            System.Collections.Generic.IReadOnlyList<DoorVolume> doors = _doorField.All;
            int obstacleCount = _obstacles?.All.Count ?? 0;
            if (doors.Count == 0 && obstacleCount == 0)
            {
                return;
            }
            for (int i = 0; i < doors.Count; i++)
            {
                doors[i].Pose(tick);
            }
            //  도는 원판·조리개도 문과 같은 자리에서 이 틱 자세로 세운다(되감기 재생도 같은 경로).
            for (int i = 0; i < obstacleCount; i++)
            {
                _obstacles.All[i].Pose(tick);
            }
            //  트랜스폼을 방금 바꿨다. 겹침 질의가 옛 자리를 보지 않도록 여기서 한 번 맞춘다.
            _motionBridge.SyncTransforms();
        }

        //  파묻힌 몸을 밖으로 민 방향으로, 그 방향에 파고들던 속도만 덜어낸다. 표면을 따라
        //  흐르던 속도는 살려 둬야 미끄러져 빠져나온다(FlappyWorld와 같은 함수·같은 이유).
        //
        //  <b>왜 필요한가</b>: 이게 없으면 "막혔다"는 판정을 이동 sweep에만 맡기게 되는데,
        //  sweep은 <b>이미 겹친 채로 시작하면 히트를 못 낸다</b>. 그러면 파묻힌 몸이 막혔다는
        //  사실을 아무도 모른 채 중력만 계속 쌓여 밀어내기와 줄다리기를 한다. 그 이진 판정은
        //  경계에서 아슬아슬해 클·서가 다르게 답할 수도 있다 — 실측으로 접촉 중 최대 어긋남이
        //  6.3cm에서 1cm로 줄었다(2026-09-06).
        //  판 위 사람의 속도는 이 시점에 판 기준이다 — 다른 물체와 견주려면 세계 기준으로 돌린다.
        private UnityEngine.Vector3 WorldVelocityForImpact(GameFramework.World.Entity diver)
        {
            var velocity = diver.Get<GameFramework.World.Velocity>();
            UnityEngine.Vector3 v = velocity != null ? velocity.Linear.ToUnity() : UnityEngine.Vector3.zero;
            if (_attached.TryGetValue(diver.Id, out var ride))
            {
                v += new UnityEngine.Vector3(ride.velocity.x, 0f, ride.velocity.z);
            }
            return v;
        }

        /// <summary>
        /// 몸을 밀어낸 것이 움직이는 물체면, 그 물체가 다가온 세기·무게로 튕겨 내고 세면 잠깐 기절시킨다(<see cref="MovingImpact"/>).
        /// 서 있는 판 자신은 빼고, 이미 맞은 직후면 건너뛴다.
        /// </summary>
        private void TryMovingImpact(GameFramework.World.Entity diver, UnityEngine.Vector3 push, UnityEngine.Vector3 bodyVelocity, long tick, float deltaTime)
        {
            var state = diver.Get<StormState>();
            var velocity = diver.Get<GameFramework.World.Velocity>();
            if (state == null || velocity == null || deltaTime <= 0f)
            {
                return;
            }
            //  무엇이 밀었나: 민 쪽으로 조금 물러난 자리에서 반대로 쓸어 본다(이미 닿은 자리에서 쓸면 시작 겹침이라 안 잡힌다).
            UnityEngine.Vector3 normal = push.normalized;
            UnityEngine.Vector3 feet = GameFramework.World.EntityMotionExtensions.GetPosition(diver) + normal * 0.1f;
            float radius = _config.BodyRadius;
            UnityEngine.Vector3 bottom = feet + UnityEngine.Vector3.up * radius;
            UnityEngine.Vector3 top = feet + UnityEngine.Vector3.up * UnityEngine.Mathf.Max(radius, _config.BodyHeight - radius);
            var hit = _collisionQuery.CapsuleCast(bottom, top, radius, -normal, 0.2f, _layerMask);
            if (hit.HasHit == false || hit.Collider == null)
            {
                return;
            }
            var platform = hit.Collider.GetComponentInParent<IMovingPlatform>();
            if (platform == null || platform.ImpactMass <= 0f || IsRegistered(platform) == false)
            {
                return;
            }
            if (_attached.TryGetValue(diver.Id, out var ride) && ReferenceEquals(ride.platform, platform))
            {
                return;
            }
            if (platform.TryGetPart(hit.Collider, hit.Point, out UnityEngine.Transform part) == false)
            {
                return;
            }
            //  닿아 있는 동안은 다시 맞지 않는다 — 끼어 밀리는 동안 쿨다운이 풀릴 때마다 맞아 기절이 끝없이 이어졌다(리뷰).
            bool ready = tick >= state.ImpactReadyTick;
            state.ImpactReadyTick = System.Math.Max(state.ImpactReadyTick, tick + 2);
            if (ready == false)
            {
                return;
            }

            UnityEngine.Vector3 objectVelocity = PlatformVelocity(platform.PartWorldAt(part, tick - 1), platform.PartWorldAt(part, tick), hit.Point, deltaTime);
            float impact = MovingImpact.Strength(objectVelocity, bodyVelocity, normal, platform.ImpactMass);
            //  옆으로만 친다, 옆으로 닿은 만큼만 — 위아래로 튕기면 되돌아 떨어질 때 착지 벌(엉덩방아·반죽)이 겹친다(Codex·리뷰).
            //  거의 수직으로 닿은 것은 세기가 0에 가까워 무시되므로, 작은 수평 성분이 엉뚱한 방향을 고르지 않는다.
            var sideways = new UnityEngine.Vector3(normal.x, 0f, normal.z);
            impact *= sideways.magnitude;
            float knockback = MovingImpact.Knockback(impact);
            if (knockback <= 0f)
            {
                return;
            }
            velocity.Linear += (sideways.normalized * knockback).ToNumerics();
            state.ImpactReadyTick = tick + StormHazardSystem.Ticks(MovingImpact.CooldownSeconds, deltaTime);
            bool decides = Decides(diver);
            var posture = diver.Get<Posture>();
            if (posture != null && decides)
            {
                posture.Gliding = false;   //  남의 몸은 서버 스냅이 접는다(리뷰 I-2)
            }
            float stun = MovingImpact.StunSeconds(impact);
            if (stun > 0f)
            {
                StormHazardSystem.Stun(state, StormHazardKind.MovingImpact, tick, tick + StormHazardSystem.Ticks(stun, deltaTime), decides);
            }
            else if (decides)
            {
                //  기절 없이 밀리기만 해도 "쾅!"은 띄운다(예전 그대로). 남의 몸은 서버 값이 띄운다.
                state.LastHitKind = StormHazardKind.MovingImpact;
                state.LastHitTick = tick;
            }
        }

        private static void ClearVelocityIntoSurface(GameFramework.World.Entity diver,
                                                     System.Numerics.Vector3 push)
        {
            if (push.LengthSquared() <= 0f)
            {
                return;
            }
            var velocity = diver.Get<GameFramework.World.Velocity>();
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

        // 맵은 막는다 — KinematicMover가 벽까지만 옮기고 미끄러뜨린다(collide-and-slide).
        // 캡슐 규격은 CapsuleShape가 아니라 config에서 읽는다: 이 게임은 몸 크기도 튜닝값이라
        // 진실원본이 마스터데이터 한 곳이고, 크리에이터가 붙이는 CapsuleShape도 같은 값의 사본이다.
        private void MoveBlockedByMap(GameFramework.World.Entity entity, float deltaTime)
        {
            var transform = entity.Get<GameFramework.World.Transform>();
            var velocity = entity.Get<GameFramework.World.Velocity>();
            if (transform == null || velocity == null)
            {
                return;
            }

            //  떨어지는 몸은 턱을 오를 일이 없다. 0을 주면 막혔을 때의 추가 sweep 3발도 안 쏜다.
            var result = KinematicMover.Move(new KinematicMoveInput(
                transform.Position.ToUnity(), velocity.Linear.ToUnity(),
                _config.BodyRadius, _config.BodyHeight, deltaTime,
                _layerMask, stepOffset: 0f), _collisionQuery);

            transform.Position = result.position.ToNumerics();
            // 막힌 축의 속도도 같이 지운다 — 안 지우면 다음 틱 수렴이 "막힌 적 없다는 듯"
            // 옛 속도 위에 계속 쌓인다(KinematicMoveSystem과 같은 관례).
            velocity.Linear = result.velocity.ToNumerics();

            _mapGrounded[entity.Id] = result.grounded;
        }

        //  닿는 대상이 맵과 사람 둘이라 판단을 이동 밖으로 뺐다. 접지의 유일한 writer다.
        private void SettleGroundAndImpact(GameFramework.World.Entity diver, bool groundedOnBody)
        {
            bool grounded = (_mapGrounded.TryGetValue(diver.Id, out bool onMap) && onMap) || groundedOnBody;

            var groundState = diver.Get<GameFramework.World.GroundState>();
            if (groundState != null)
            {
                groundState.IsGrounded = grounded;
            }

            var impact = diver.Get<LandingImpact>();
            if (impact == null || _beforeMove.TryGetValue(diver.Id, out var before) == false)
            {
                return;
            }
            //  "닿은 순간"만 남긴다. 서 있는 동안 값이 남아 있으면 다음 틱에 또 죽는다.
            impact.DownwardSpeed = (before.grounded == false && grounded && before.downward > 0f)
                ? before.downward
                : 0f;
        }

        // 입력이 자세를 바로 덮어쓰지 않는다 — 정해진 속도로만 움직인다. 그래야 자세가
        // 튀지 않고, 남을 예측하는 쪽의 오차도 완만해진다.
        private static bool IsControlLocked(GameFramework.World.Entity entity, long tick)
            => entity.Get<StormState>()?.ControlLocked(tick) ?? false;

        private void ApplyPostureInput(GameFramework.World.Entity entity, long tick, float deltaTime)
        {
            var posture = entity.Get<Posture>();
            var command = entity.Get<InputBuffer>()?.Current;
            if (posture == null)
            {
                return;
            }

            bool grounded = entity.Get<GameFramework.World.GroundState>()?.IsGrounded ?? false;

            // 이동 상태를 먼저 밀어 놓는다. 발밑 여유는 "낙하 → 활공" 전이에만 쓰이고,
            // 한 번 활공에 들어가면 착지 전까지 유지된다 — 그래야 지면이 가까워져도
            // 패러세일이 강제로 접히지 않는다.
            var motion = entity.Get<MotionState>();
            if (motion != null)
            {
                motion.Value = SkydiveMotion.Advance(motion.Value, grounded,
                    HasClearanceBelow(entity), command != null && command.Posing);
            }

            // 자세 슬라이더는 활공 상태에서만 먹는다. 걷기·낙하에서는 아무리 밀어도 대자로 되돌아가고,
            // 착지하면 패러세일이 저절로 접히는 것도 이 줄이 한다.
            if (motion == null || motion.Value != SkydiveMotionState.Skydiving)
            {
                posture.Axis = 0f;
                posture.Gliding = false;
                return;
            }

            if (command == null)
            {
                return;
            }

            //  기절·떠오르는 중엔 조작이 안 먹는다 — 대자로 풀리고 패러세일이 접힌다. 서버 기절을 기다리는 남의 몸은 자세를 그대로 둔다.
            if (entity.Get<StormState>()?.PostureLocked(tick) ?? false)
            {
                float unwind = _config.PostureRate * deltaTime;
                posture.Axis = posture.Axis > unwind ? posture.Axis - unwind : 0f;
                posture.Gliding = false;
                return;
            }

            float target = command.Posture < 0f ? 0f : (command.Posture > 1f ? 1f : command.Posture);
            float step = _config.PostureRate * deltaTime;
            float diff = target - posture.Axis;
            if (diff > step) { posture.Axis += step; }
            else if (diff < -step) { posture.Axis -= step; }
            else { posture.Axis = target; }

            if (command.Glide)
            {
                if (posture.Gliding == false)
                {
                    _staminaSystem.TryStartGlide(entity, _config);
                }
            }
            else
            {
                posture.Gliding = false;
            }
        }

        /// <summary>
        /// 발밑이 <see cref="SkydiveConfig.PoseClearance"/>만큼 비어 있나. 젤다처럼 <b>공중에
        /// 충분히 나와야</b> 자세를 잡을 수 있고, 뛰어오른 것도 그때 끝난다 — 서서 패러세일을
        /// 펴거나 지면 코앞에서 다이브에 들어갈 수는 없다.
        ///
        /// <para>매 틱 레이를 쏴서 다시 잰다. 상태를 안 들고 위치에서 다시 구하므로 되감아
        /// 재생해도 같은 답이 나온다.</para>
        /// </summary>
        private bool HasClearanceBelow(GameFramework.World.Entity entity)
        {
            var transform = entity.Get<GameFramework.World.Transform>();
            if (transform == null)
            {
                return false;
            }

            // 발밑에서 아래로 쏴, 여유 안에 뭔가 있으면 아직 공중이 아니다.
            var hit = _collisionQuery.Raycast(
                transform.Position.ToUnity(), UnityEngine.Vector3.down, _config.PoseClearance, _layerMask);
            return hit.HasHit == false;
        }

        // id 순으로 세운다. 레지스트리 순회 순서는 정해져 있지 않은데, 처리 순서가 클·서에서
        // 같아야 두 쪽이 같은 결과에 이른다.
        private void CollectDivers(long tick, float deltaTime)
        {
            _divers.Clear();
            _downedOnGround.Clear();
            _tickStart.Clear();
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Get<EntityKind>()?.Kind != EntityType.Character)
                {
                    continue;
                }
                if (entity.Has<GameFramework.World.Simulated>() == false)
                {
                    continue;   // 클라에서 남은 보간으로 그린다
                }
                var hold = entity.Get<SkydiveLandingHold>();
                if (hold != null && (entity.Has<SkydiveDowned>() || hold.Active(tick) == false))
                {
                    entity.Remove<SkydiveLandingHold>();
                    hold = null;
                }
                //  서버 반죽을 기다리며 멈춘 몸은 쓰러진 몸과 같은 길로 다룬다 — 서버에선 그 몸이 이미 쓰러져 있다.
                if (entity.Has<SkydiveDowned>() || hold != null)
                {
                    //  서버가 알려 준 레이저 쓰러짐에도 같은 보호가 붙어야 클·서가 갈리지 않는다.
                    SkydiveHazardDown.GuardAfterLaser(entity, deltaTime);
                    //  쓰러진 몸은 이동·충돌·결승에서 빠진다. 땅에 닿아 있었으면 발밑 땅을 따라가기만 한다(SettleDowned).
                    //  문에 눌린 몸은 빼 둔다 — 그 장면은 문 윗면 기준으로 그려 둔 것이라 몸이 움직이면 어긋난다.
                    if ((entity.Get<GameFramework.World.GroundState>()?.IsGrounded ?? false)
                        && (hold != null || entity.Get<SkydiveDowned>().Cause != SkydiveRespawnCause.Door))
                    {
                        _downedOnGround.Add(entity);
                    }
                    continue;
                }
                _divers.Add(entity);
                var startTransform = entity.Get<GameFramework.World.Transform>();
                if (startTransform != null)
                {
                    _tickStart[entity.Id] = startTransform.Position.ToUnity();
                }
            }
            _divers.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            _downedOnGround.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
        }

        //  이동이 다 끝난 자리에서 본다. Mutation 안에 두면 한 틱 전 자리를 보고 통과를 한 틱
        //  늦게 잡는다. 아키텍처 문서가 Detection을 "상태를 스캔해 파생 사건을 만드는 자리"로
        //  정의해 둔 그 페이즈다.
        protected override void Detection(long tick, float deltaTime)
        {
            for (int i = 0; i < _divers.Count; i++)
            {
                GameFramework.World.Entity diver = _divers[i];

                //  세이브 발판 — 이동·접지가 끝난 자리에서 본다(완주와 같은 이유).
                SkydiveSaveSystem.Tick(diver, _savePads);

                //  별 붙잡기 결승 — 공중에서 닿으면 그 틱이 결승(접지를 묻지 않는다).
                if (SkydiveCatch.TryCatch(diver, _catchTargets, tick, _config.BodyRadius, _config.BodyHeight))
                {
                    continue;
                }

                //  착지 반죽 — 내 몸 착지 속도 하나로 정해져 클·서가 같은 답을 낸다. 서버를 기다리지 않고 내 화면이 바로 쓰러진다(스펙 §8).
                //  남의 몸은 입력을 늦게 알아 예측이 틀릴 수 있으니 클라는 걸지 않는다(_decidesDown).
                bool decides = Decides(diver);
                if (decides && SkydiveLanding.TryBeginDown(diver, _retries, tick, deltaTime, _config))
                {
                    continue;
                }
                //  정하지 않는 몸은 반죽 대신 그 자리에 세워 서버 답을 기다린다(예고 연출, 스펙 §8.6).
                if (decides == false && SkydiveLanding.TryBeginHold(diver, _retries, tick, deltaTime, _config))
                {
                    continue;
                }

                //  결승이 레이저·셔터보다 먼저다 — 예전 서버도 결승을 Detection에서 적고 End의 빔·셔터가 결승한 몸을 건너뛰었다.
                TryFinish(diver, tick);

                //  레이저·셔터도 같은 자리에서 정한다(스펙 §8.7) — 빔과 셔터는 틱의 식이고 몸은 내 예측이라 클·서가 같은 답을 낸다.
                //  같은 틱에 겹치면 착지가 먼저, 그 다음 레이저, 셔터 순이다(예전 서버 End 순서).
                TryHazardDown(diver, decides, tick, deltaTime);
            }
        }

        /// <summary>
        /// 이 월드가 이 몸의 눈에 띄는 사건(반죽·셔터·레이저 쓰러짐, 엉덩방아·기절)을 정하나. 서버는 모든 몸, 클라는 내 몸만 —
        /// 남의 입력은 왕복 시간만큼 늦게 와 예측이 틀리기 쉽고, 틀린 사건은 되돌릴 때 티가 난다(스펙 §8.5·§8.8).
        /// </summary>
        private bool Decides(GameFramework.World.Entity diver) => _decidesDown == null || _decidesDown(diver);

        private void TryFinish(GameFramework.World.Entity diver, long tick)
        {
            //  별이 있는 맵은 별만 결승이다(사용자 10-07) — 놓치고 내려서면 결승이 아니라 다시 떨어지기.
            if (_catchTargets != null && _catchTargets.All.Count > 0)
            {
                return;
            }

            //  완주는 "선을 넘는 것"이 아니라 "선 아래에서 살아서 접지"다(스펙 §2.0).
            //  선을 먼저 넘고 한두 틱 뒤에 부딪히는 순간이 있어, 순서만으로는 완주한 뒤에
            //  죽는 것을 못 막는다.
            bool grounded = diver.Get<GameFramework.World.GroundState>()?.IsGrounded ?? false;
            if (grounded == false || SkydiveLanding.IsLethal(diver, _config))
            {
                return;
            }

            _finishSystem.Tick(diver, tick);
        }

        private bool TryHazardDown(GameFramework.World.Entity diver, bool decides, long tick, float deltaTime)
        {
            //  결승한 몸은 이미 이긴 사람이다 — 같은 틱에 빔·셔터에 닿아도 되돌리지 않는다.
            if (diver.Get<FinishState>()?.Finished ?? false)
            {
                return false;
            }
            if (_tickStart.TryGetValue(diver.Id, out UnityEngine.Vector3 from) == false)
            {
                return false;   // 자리가 없는 몸(위치 컴포넌트 없음)
            }
            SkydiveRespawnCause cause;
            //  남의 몸은 레이저를 예측하지 않는다 — 빔은 얇고 남의 입력은 늦게 와서 자주 틀리고, 틀리면 공중에 멈췄다가 수십 m 튄다.
            //  셔터는 판이 두껍고 천천히 닫혀 잘 안 틀리니 남의 몸도 세워 둔다.
            int capped = 0;
            if (decides && SkydiveHazardDown.HitByLaser(diver, _lasers?.All, from, tick, _config, out capped))
            {
                cause = SkydiveRespawnCause.Laser;
            }
            else if (SkydiveHazardDown.CrushedByDoor(diver, _doorField.All, tick, _config))
            {
                cause = SkydiveRespawnCause.Door;
            }
            else
            {
                if (capped > 0)
                {
                    _laserCapped += capped;
                    if (_laserCapped % 100 == 1)
                    {
                        UnityEngine.Debug.LogWarning($"[Laser] 판정 반복 상한 도달 누적 {_laserCapped}회 — 잦으면 LaserSweep.MaxIterations를 올려야 한다");
                    }
                }
                return false;
            }

            if (decides)
            {
                SkydiveDown.Begin(diver, cause, tick, deltaTime, _config);
                SkydiveHazardDown.GuardAfterLaser(diver, deltaTime);
            }
            else
            {
                //  남의 몸 죽음은 서버 확정을 받는다 — 그동안 그 자리에 세워 둔다(착지와 같은 예고, 스펙 §8.6).
                SkydiveLanding.BeginHold(diver, tick, deltaTime);
            }
            return true;
        }

        protected override void SaveGameState(long tick)
        {
            var frame = new Dictionary<string, SkydiveSavedState>();
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<GameFramework.World.Simulated>())
                {
                    frame[entity.Id] = SkydiveSavedState.Capture(entity);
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

        /// <summary>
        /// 그 틱에 내가 예측했던 자세·스태미나. 서버 스냅과 <b>같은 시점끼리</b> 비교하려면 필요하다 —
        /// 지금 살아 있는 값과 비교하면 클라가 앞서 달리는 구간 내내 시점이 어긋나 보인다.
        /// </summary>
        public bool TryGetSavedPosture(long tick, string entityId, out SkydiveSavedState state)
        {
            if (_gameFrames.TryGet(tick, out var frame) && frame.TryGetValue(entityId, out state))
            {
                return true;
            }
            state = default;
            return false;
        }
    }
}
