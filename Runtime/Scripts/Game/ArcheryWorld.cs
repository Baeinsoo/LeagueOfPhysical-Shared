using GameFramework;
using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// Archery의 시뮬 코어. 매 틱 조준을 갱신하고, 떠난 화살을 목록에 담아 수명이 다하면 지운다.
    /// <b>화살은 엔티티가 아니다</b> — 발사 정보만 있으면 위치가 계산되므로 레지스트리에 넣지 않는다.
    /// </summary>
    public class ArcheryWorld : GameFramework.World.WorldBase
    {
        private readonly ArcheryAimSystem aimSystem;
        private readonly ArcheryCourse course;
        private readonly float tickInterval;
        private readonly MovementSystem movementSystem;
        private readonly KinematicMoveSystem kinematicMoveSystem;
        private readonly GameFramework.World.IMotionBridge motionBridge;
        private readonly ArcheryShotBook shotBook = new ArcheryShotBook();

        // 되감기용 보관. 틱마다 그 시점의 조준 상태와 화살 목록을 통째로 둔다.
        // 링버퍼(SaveCapacity)로 둔다 — 베이스도 최근 SaveCapacity틱보다 오래된 프레임은
        // LoadState에서 아예 못 찾아 여기까지 오지 않으므로, 그보다 오래된 항목은 영원히 안 쓰이는
        // 죽은 무게가 된다.
        private readonly GameFramework.Netcode.SequenceBuffer<SavedState> saved
            = new GameFramework.Netcode.SequenceBuffer<SavedState>(SaveCapacity);

        private readonly struct SavedState
        {
            public readonly List<ArcheryShot> Shots;
            public readonly Dictionary<string, ArcheryAim> Aims;
            public readonly Dictionary<string, (int Remaining, int RefilledWave)> Quivers;

            public SavedState(List<ArcheryShot> shots, Dictionary<string, ArcheryAim> aims,
                              Dictionary<string, (int Remaining, int RefilledWave)> quivers)
            {
                Shots = shots;
                Aims = aims;
                Quivers = quivers;
            }
        }

        public IReadOnlyList<ArcheryShot> Shots => shotBook.Shots;

        /// <summary>
        /// 서버가 확정한 남의 발사를 받아들인다. 내 발사는 예측으로 이미 목록에 있으므로
        /// 부르는 쪽이 걸러서 넣는다(같은 발이 두 번 그려지지 않게).
        /// </summary>
        public void IngestRemoteShot(in ArcheryShot shot)
        {
            shotBook.Add(shot);
        }

        /// <summary>
        /// 그 사람이 (<paramref name="afterTick"/>, <paramref name="upToTick"/>] 구간에 쏜 화살을 지운다.
        /// 클라가 예측으로 쏜 화살 중 서버에는 없는 것(사격 금지 중이었다)을 화면에서 치우는 데 쓴다.
        /// </summary>
        public void CancelShots(string shooterId, long afterTick, long upToTick)
        {
            shotBook.Cancel(shooterId, afterTick, upToTick);
        }

        public ArcheryWorld(GameFramework.World.EntityRegistry entityRegistry,
                            GameFramework.World.WorldEventBuffer eventBuffer,
                            ArcheryAimSystem aimSystem,
                            ArcheryCourse course,
                            float tickInterval,
                            MovementSystem movementSystem,
                            KinematicMoveSystem kinematicMoveSystem,
                            GameFramework.World.IMotionBridge motionBridge)
            : base(entityRegistry, eventBuffer)
        {
            this.aimSystem = aimSystem;
            this.course = course;
            this.tickInterval = tickInterval;
            this.movementSystem = movementSystem;
            this.kinematicMoveSystem = kinematicMoveSystem;
            this.motionBridge = motionBridge;
        }

        protected override void Mutation(long tick, float deltaTime)
        {
            //  자리마다 화살을 다시 채운다. 쏘기 **전에** 해야 그 자리의 첫 발이 바로 나간다.
            int wave = course.IndexAt(tick, GameplayStartTick);

            Seat(tick);
            Walk(deltaTime, tick);

            float shakeScale = course.ShakeScaleAt(wave);
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<GameFramework.World.Simulated>() == false)
                {
                    continue;
                }

                Refill(entity, wave);

                bool mayDraw = true, letGo = false;
                if (course.IsShootOff)
                {
                    CatchUpLateInputs(entity, tick, wave, shakeScale);
                    long last = wave >= 0 && wave < course.StepCount
                        ? course.LastShotTick(wave, GameplayStartTick) : long.MinValue;
                    //  나간 사람을 안 기다리고 일찍 닫힌 라운드에는 돌아와도 못 쏜다 — 이미 셈이 끝나 쏴도 점수가 안 된다.
                    bool closed = wave >= 0 && wave < course.ClosedTicks.Count && tick > course.ClosedTicks[wave];
                    bool waiting = closed == false && IsWaitingForLastInput(entity, tick, last);
                    if (waiting) { HoldOn(entity.Get<InputBuffer>()); }
                    mayDraw = closed == false && (tick <= last || waiting) && entity.Get<ArcheryQuiver>()?.Remaining != 0;
                    letGo = tick == last && waiting == false;
                    if (tick > last && waiting == false && closed == false) { LetGoAt(last, entity, tick, wave, shakeScale); }
                }

                var shot = aimSystem.Tick(entity, tick, tickInterval, mayDraw, letGo, shakeScale);
                if (shot.HasValue)
                {
                    Launch(shot.Value, wave);
                }
            }

            shotBook.RemoveExpired(tick, tickInterval);
        }

        //  쏠 시간이 끝났는데 그 틱까지의 입력이 아직 안 왔나. 그대로 쏘면 짐작한 조준으로 나가고, 조금 뒤 닿을 진짜 뗌은
        //  버려져 쏜 사람 화면과 다른 화살이 된다. 그래서 늦은 입력을 받아 주는 만큼만 기다린다. 클라는 기다릴 일이 없다.
        private static bool IsWaitingForLastInput(GameFramework.World.Entity entity, long tick, long last)
        {
            var aim = entity.Get<ArcheryAim>();
            var buffer = entity.Get<InputBuffer>();
            return aim != null && aim.Drawing && tick >= last && last != long.MinValue && tick < last + ArcheryAimSystem.LateInputTicks
                && aim.CaughtUpTick < last
                && buffer.LastReceived != null && buffer.Current != buffer.LastReceived && buffer.LastReceived.Drawing;
        }

        //  서버의 짐작은 8틱이면 바닥나 "손을 뗐다, 정면을 본다"가 된다. 기다리는 동안에는 마지막으로 받은 입력을 계속 쥔다.
        private static void HoldOn(InputBuffer buffer)
        {
            if (buffer.Current?.Drawing != true) { buffer.Current = Held(buffer.LastReceived); }
        }

        private static InputCommand Held(InputCommand last) => new InputCommand
        {
            Drawing = last.Drawing, DrawRatio = last.DrawRatio, AimYaw = last.AimYaw, AimPitch = last.AimPitch, ViewTick = last.ViewTick,
        };

        //  기다리던 것이 끝났다. 아직 당긴 채면 시간이 끝난 틱에 손을 뗀 것으로 쏜다.
        private void LetGoAt(long last, GameFramework.World.Entity entity, long tick, int wave, float shakeScale)
        {
            var aim = entity.Get<ArcheryAim>();
            if (aim == null || aim.Drawing == false || last == long.MinValue)
            {
                return;
            }
            var shot = aimSystem.CatchUp(entity, last, Released(aim.Yaw, aim.Pitch), tick, tickInterval, shakeScale);
            if (shot.HasValue)
            {
                Launch(shot.Value, wave);
            }
        }

        private static InputCommand Released(float yaw, float pitch) => new InputCommand { Release = true, AimYaw = yaw, AimPitch = pitch };

        //  늦은 입력은 서버만 안다(클라 버퍼에선 늘 비어 있다). 누른 순서대로 반영한다 — 당김 시작이나 취소가
        //  늦은 것도 알아야 뒤이어 온 뗌이 쏜 사람 화면과 같은 화살이 된다.
        private void CatchUpLateInputs(GameFramework.World.Entity entity, long tick, int wave, float shakeScale)
        {
            var buffer = entity.Get<InputBuffer>();
            var aim = entity.Get<ArcheryAim>();
            if (buffer == null || aim == null || buffer.LateCommands.Count == 0 || wave < 0 || wave >= course.StepCount)
            {
                return;
            }
            long last = course.LastShotTick(wave, GameplayStartTick);
            foreach (var late in buffer.LateCommands)
            {
                if (late.Key <= aim.CaughtUpTick || late.Key < course.RoundStartTick(wave, GameplayStartTick) || late.Key > last)
                {
                    continue;
                }
                //  끝나는 틱까지 당기고 있었으면 쏜 사람 화면에서는 그 틱에 저절로 나갔다.
                var command = late.Key == last && late.Value.Drawing ? Released(late.Value.AimYaw, late.Value.AimPitch) : late.Value;
                var shot = aimSystem.CatchUp(entity, late.Key, command, tick, tickInterval, shakeScale);
                if (shot.HasValue)
                {
                    Launch(shot.Value, wave);
                }
            }

            //  이번 틱 입력이 아직 없어서 짐작으로 메운 것이면, 방금 닿은 더 새 입력으로 다시 메운다.
            //  안 그러면 입력이 계속 늦는 동안 "안 당김"으로 메워져 당김이 풀린다.
            var newest = buffer.LateCommands[buffer.LateCommands.Count - 1];
            if (newest.Key <= aim.CaughtUpTick)
            {
                return;
            }
            aim.CaughtUpTick = newest.Key;
            bool guessed = buffer.PredictedTicks > 0 || buffer.LastReceived == null;
            if (guessed && tick - newest.Key <= ArcheryAimSystem.LateInputTicks)
            {
                buffer.LastReceived = newest.Value;
                buffer.PredictedTicks = 0;
                buffer.Current = Held(newest.Value);
            }
        }

        private void Launch(in ArcheryShot shot, int wave)
        {
            var fired = course.ZeroedToTarget(shot, wave, SeatOf(shot.ShooterId)).WithWind(course.WindAt(shot.FireTick, GameplayStartTick));
            shotBook.Add(fired);

            // 남은 이 사건으로만 내 발사를 안다 — 입력 메아리는 늦게 와서 안 읽힌다.
            // 바람은 싣지 않는다 — 받는 쪽이 발사 틱으로 다시 계산한다.
            EventBuffer.Append(new ArcheryShotFiredEvent(
                fired.ShooterId, fired.FireTick, fired.Origin, fired.Velocity));
        }

        private int SeatOf(string id) => EntityRegistry.Get(id)?.Get<ArcheryStance>()?.Seat ?? -1;

        private readonly List<GameFramework.World.Entity> seated = new List<GameFramework.World.Entity>();

        /// <summary>
        /// 한 발 승부·투석기: 사수를 제 자리에 세운다(<see cref="ArcheryShootOffSeats"/>). 틱에서 바로
        /// 계산하므로 클·서가 따로 돌려도 같은 자리가 나오고, 되감아 다시 돌려도 같다. 조준(화살이 떠나는
        /// 자리)보다 먼저 해야 쏜 자리가 실제로 서 있던 자리가 된다. 명단은 사대를 가진 몸의 id 순서다.
        /// 회전은 건드리지 않는다 — 몸의 방향은 조준이 정한다.
        /// </summary>
        private void Seat(long tick)
        {
            if (course.UsesSharedLane == false)
            {
                return;
            }
            var lane = course.SharedLane;
            if (lane == null)
            {
                return;   // 맵 씬이 아직 안 떴다
            }

            seated.Clear();
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<ArcheryStance>())
                {
                    seated.Add(entity);
                }
            }
            //  명단의 몸이 다 모이기 전엔 안 앉힌다 — 클·서가 다른 명단으로 계산하면 서로 다른 자리가
            //  나오고, 되감아 다시 돌려도 같은 틀린 자리가 나와 영영 안 맞는다. 궁수 몸은 판 중간에
            //  지워지지 않으므로(접속이 끊겨도 남는다) 한번 모이면 끝까지 같은 명단이다.
            if (seated.Count != course.RosterCount)
            {
                return;
            }
            seated.Sort((x, y) => string.CompareOrdinal(x.Id, y.Id));

            Vector3 right = ArcheryTargetMotion.ShooterRightAxis(-lane.Value.Forward);
            for (int i = 0; i < seated.Count; i++)
            {
                var entity = seated[i];
                entity.Get<ArcheryStance>().Seat = i;
                var transform = entity.Get<GameFramework.World.Transform>();
                if (entity.Has<GameFramework.World.Simulated>() == false || transform == null)
                {
                    continue;
                }
                int slot = course.SeatSlotAt(i, seated.Count, tick, GameplayStartTick);
                Vector3 at = course.ShootOffSeatAt(slot)
                    ?? lane.Value.ShooterPosition + right * ArcheryShootOffSeats.LateralOffset(slot, seated.Count);
                transform.Position = at.ToNumerics();
            }
        }

        /// <summary>
        /// 사수를 <b>자기 사대 안에서</b> 걷게 한다. 조준(그리고 화살이 떠나는 자리)보다 먼저
        /// 해야 쏜 자리가 실제로 서 있던 자리가 된다.
        ///
        /// <para><b>속도가 0이면 통째로 건너뛴다</b> — 이동을 안 켠 맵(원형)에서 중력만 돌아
        /// 사수가 바닥으로 떨어지는 일이 없게. 즉 이 슬라이스 이전 동작이 기본값이다.</para>
        ///
        /// <para>속도 계산과 실제 이동을 <b>두 번에 나눠</b> 도는 것은 공용 월드와 같은 모양이다 —
        /// 모두의 속도가 정해진 뒤에 움직여야 서로를 밀어내는 판정이 순서를 안 탄다.</para>
        /// </summary>
        private void Walk(float deltaTime, long tick)
        {
            if (course.MoveSpeed <= 0f)
            {
                return;
            }

            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<GameFramework.World.Simulated>() == false)
                {
                    continue;
                }

                //  공용 이동 시스템은 걷는 쪽으로 몸을 돌린다(보통은 맞다). 활쏘기에서 몸은
                //  **겨누는 쪽**을 봐야 하므로 되돌려 둔다 — 회전의 주인은 ArcheryAimSystem
                //  하나다(두 곳이 쓰면 마지막에 쓴 쪽이 이기는, 순서에 기대는 코드가 된다).
                var transform = entity.Get<GameFramework.World.Transform>();
                var facing = transform == null
                    ? default(System.Numerics.Quaternion)
                    : transform.Rotation;

                movementSystem.Tick(entity, tick, deltaTime);

                if (transform != null)
                {
                    transform.Rotation = facing;
                }
            }

            motionBridge.SyncTransforms();
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<GameFramework.World.Simulated>() == false)
                {
                    continue;
                }

                motionBridge.Depenetrate(entity);
                motionBridge.Separate(entity);
                kinematicMoveSystem.Tick(entity, deltaTime);
                motionBridge.PushMotion(entity);
                ClampToStance(entity);
            }
        }

        /// <summary>
        /// 사대 밖으로 나갔으면 되돌려 놓는다. <b>사대를 모르는 몸은 건드리지 않는다</b> —
        /// 기준이 없는데 원점으로 끌면 맵 한복판으로 순간이동한다.
        /// </summary>
        private void ClampToStance(GameFramework.World.Entity entity)
        {
            var stance = entity.Get<ArcheryStance>();
            var transform = entity.Get<GameFramework.World.Transform>();
            if (stance == null || transform == null)
            {
                return;
            }

            transform.Position = ArcheryShootingBox.Clamp(
                transform.Position.ToUnity(), stance.Origin, stance.Facing,
                course.ShootingBoxHalfWidth, course.ShootingBoxHalfDepth).ToNumerics();
        }

        /// <summary>
        /// 자리가 바뀌었으면 그 자리 몫으로 화살을 다시 채운다. <b>남은 것은 안 넘어간다</b> —
        /// 넘기면 쉬운 자리에서 아껴 어려운 자리에 몰아 쓰는 대신, 거꾸로 <b>쉬운 자리에 다 붓는
        /// 것</b>이 최적이 된다(같은 화살로 얻는 기대 점수가 거리마다 두 배 넘게 차이난다).
        ///
        /// <para>되감기에 안전하다 — <see cref="ArcheryQuiver.RefilledWave"/>도 같이 저장·복원되므로
        /// 재생할 때 같은 틱에서 같은 판단이 나온다.</para>
        /// </summary>
        private void Refill(GameFramework.World.Entity entity, int wave)
        {
            if (wave < 0 || course.ArrowsPerStand <= 0)
            {
                return;   // 아직 출발 전이거나 무제한 맵(원형)
            }

            var quiver = entity.Get<ArcheryQuiver>();
            if (quiver == null || quiver.RefilledWave == wave)
            {
                return;
            }

            bool isOut = course.IsShootOff
                && course.Steps.IsOut(course.RosterCount, entity.Get<ArcheryScore>()?.Lost ?? 0);
            quiver.Remaining = isOut ? 0 : course.ArrowsPerStand;
            quiver.RefilledWave = wave;
        }

        protected override void SaveGameState(long tick)
        {
            var quivers = new Dictionary<string, (int Remaining, int RefilledWave)>();
            foreach (var entity in EntityRegistry.All)
            {
                if (entity.Has<GameFramework.World.Simulated>() == false)
                {
                    continue;
                }

                var quiver = entity.Get<ArcheryQuiver>();
                if (quiver != null)
                {
                    quivers[entity.Id] = (quiver.Remaining, quiver.RefilledWave);
                }
            }
            saved.Record(tick, new SavedState(shotBook.Capture(), ArcheryAimSnapshot.Capture(EntityRegistry), quivers));
        }

        // 베이스가 bool을 요구한다 — 그 틱 기록이 없으면 false다.
        protected override bool LoadGameState(long tick)
        {
            if (saved.TryGet(tick, out var state) == false)
            {
                return false;
            }

            shotBook.Restore(state.Shots);
            ArcheryAimSnapshot.Restore(EntityRegistry, state.Aims);

            foreach (var pair in state.Quivers)
            {
                var quiver = EntityRegistry.Get(pair.Key)?.Get<ArcheryQuiver>();
                if (quiver != null)
                {
                    quiver.Remaining = pair.Value.Remaining;
                    quiver.RefilledWave = pair.Value.RefilledWave;
                }
            }

            return true;
        }
    }
}
