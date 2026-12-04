namespace LOP
{
    /// <summary>
    /// 엘리베이터 판의 시뮬. 걷기는 LOPWorld 그대로이고, 문 콜라이더만 틱 맨 앞에서 그 틱 자세로 세운다.
    /// 그래야 예측·되감기 재생과 서버가 같은 틱에 같은 문에 부딪힌다. 판 시작 전·끝 뒤에는 문이 닫혀 있다.
    /// </summary>
    public sealed class ElevatorWorld : LOPWorld
    {
        readonly LOP.Elevator.ElevatorDoors _doors;
        readonly GameFramework.World.IMotionBridge _bridge;

        public ElevatorWorld(
            GameFramework.World.EntityRegistry entityRegistry,
            GameFramework.World.WorldEventBuffer eventBuffer,
            MovementSystem movementSystem,
            AbilitySystem abilitySystem,
            StatusEffectSystem statusEffectSystem,
            AbilityEffectExecutor abilityEffectExecutor,
            KinematicMoveSystem kinematicMoveSystem,
            GameFramework.World.IMotionBridge motionBridge,
            AbilityActivator abilityActivator,
            LOP.Elevator.ElevatorDoors doors)
            : base(entityRegistry, eventBuffer, movementSystem, abilitySystem, statusEffectSystem,
                abilityEffectExecutor, kinematicMoveSystem, motionBridge, abilityActivator)
        {
            _doors = doors;
            _bridge = motionBridge;
        }

        /// <summary>
        /// 판 엔진의 시작 틱이 이 월드의 GameplayStartTick과 같은지 본다. 다르면 문이 엔진의 닫힘 처리와 어긋난다.
        /// 서버가 시작 직후 한 번 부른다. 맞으면 true.
        /// </summary>
        public bool CheckStart(LOP.Elevator.ElevatorMatch match)
        {
            bool ok = match.State.StartTick == GameplayStartTick;
            if (!ok)
                UnityEngine.Debug.LogError($"[Elevator] 시작 틱 불일치 — 엔진 {match.State.StartTick}, 월드 {GameplayStartTick}");
            return ok;
        }

        protected override void Mutation(long tick, float deltaTime)
        {
            _doors.Pose(tick, GameplayStartTick);
            _bridge.SyncTransforms();
            base.Mutation(tick, deltaTime);
        }
    }
}
