namespace LOP
{
    /// <summary>
    /// 되감기용 Skydive 고유 상태의 한 틱 사진 — 자세·스태미나·이동 상태·실린 바람. 위치·회전·속도는
    /// <see cref="GameFramework.World.WorldBase"/>가 이미 담으므로 여기엔 그 밖의 것만 담는다.
    /// </summary>
    public readonly struct SkydiveSavedState
    {
        public readonly float Axis;
        public readonly bool Gliding;
        public readonly float Stamina;
        public readonly bool Exhausted;
        public readonly SkydiveMotionState Motion;
        public readonly System.Numerics.Vector3 Drift;

        // 바람이 수렴해 가는 기준값. Value만 담으면, 볼륨 밖(목표 0)인 틱으로 되감았을 때
        // 살아 있는 Anchor가 그 틱 것과 달라 바람이 빠지는 속도가 어긋난다.
        public readonly System.Numerics.Vector3 DriftAnchor;

        public readonly long FinishedTick;
        public readonly float FinishDepth;

        //  WorldBase는 위치·회전·속도는 담지만 접지 여부는 담지 않는다. 그런데 접지를 확정하는 단계(SettleGroundAndImpact)가
        //  "직전 틱엔 안 서 있었나"를 판정하려면 이 값을 봐야 하므로, 안 담으면 되감은 뒤 첫 틱이
        //  되감기 전 라이브의 흔적(stale 값)을 보고 착지 판정을 그르친다.
        public readonly bool IsGrounded;

        //  저장한 세이브 발판. 안 담으면 되감은 뒤 저장이 사라지거나(되감기 전 저장) 남는다(되감기 뒤 저장).
        public readonly int SavePadId;
        //  몸개그 장애물(기절·떠오름) — 안 담으면 되감은 뒤 기절이 풀리거나 남는다.
        public readonly StormSavedState? Storm;
        //  쓰러짐 — 안 담으면 되감은 뒤 쓰러짐이 남거나 사라진다.
        public readonly DownedSavedState? Downed;
        //  서버 반죽을 기다리는 멈춤 — 안 담으면 되감은 뒤 공중에서 멈추거나 멈춤이 사라진다. 0 = 없음.
        public readonly long HoldEndTick;
        public readonly long HoldStartTick;
        //  레이저 부활 뒤 보호 — 안 담으면 되감은 뒤 보호가 남거나 사라져 빔 판정이 서버와 갈린다. 0 = 없음.
        public readonly long LaserGraceEndTick;

        private SkydiveSavedState(float axis, bool gliding, float stamina,
                                  bool exhausted, SkydiveMotionState motion,
                                  System.Numerics.Vector3 drift, System.Numerics.Vector3 driftAnchor,
                                  long finishedTick, float finishDepth, bool isGrounded, int savePadId,
                                  StormSavedState? storm, DownedSavedState? downed, long holdStartTick, long holdEndTick,
                                  long laserGraceEndTick)
        {
            Axis = axis;
            Gliding = gliding;
            Stamina = stamina;
            Exhausted = exhausted;
            Motion = motion;
            Drift = drift;
            DriftAnchor = driftAnchor;
            FinishedTick = finishedTick;
            FinishDepth = finishDepth;
            IsGrounded = isGrounded;
            SavePadId = savePadId;
            Storm = storm;
            Downed = downed;
            HoldStartTick = holdStartTick;
            HoldEndTick = holdEndTick;
            LaserGraceEndTick = laserGraceEndTick;
        }

        public static SkydiveSavedState Capture(GameFramework.World.Entity entity)
        {
            var posture = entity.Get<Posture>();
            var stamina = entity.Get<Stamina>();
            var wind = entity.Get<WindDrift>();
            return new SkydiveSavedState(
                posture == null ? 0f : posture.Axis,
                posture != null && posture.Gliding,
                stamina == null ? 0f : stamina.Current,
                stamina != null && stamina.Exhausted,
                entity.Get<MotionState>()?.Value ?? SkydiveMotionState.Walking,
                wind?.Value ?? System.Numerics.Vector3.Zero,
                wind?.Anchor ?? System.Numerics.Vector3.Zero,
                entity.Get<FinishState>()?.FinishedTick ?? FinishState.NotFinished,
                entity.Get<FinishState>()?.Depth ?? 0f,
                entity.Get<GameFramework.World.GroundState>()?.IsGrounded ?? false,
                entity.Get<SkydiveSave>()?.PadId ?? SkydiveSave.None,
                StormSavedState.Capture(entity),
                DownedSavedState.Capture(entity),
                entity.Get<SkydiveLandingHold>()?.StartTick ?? 0L,
                entity.Get<SkydiveLandingHold>()?.EndTick ?? 0L,
                entity.Get<SkydiveLaserGrace>()?.EndTick ?? 0L);
        }

        public void RestoreTo(GameFramework.World.Entity entity)
        {
            var posture = entity.Get<Posture>();
            if (posture != null)
            {
                posture.Axis = Axis;
                posture.Gliding = Gliding;
            }

            var stamina = entity.Get<Stamina>();
            if (stamina != null)
            {
                stamina.Current = Stamina;
                stamina.Exhausted = Exhausted;
            }

            // 이동 상태도 되돌린다 — 안 되돌리면 재생 중 조작 잠금과 슬라이더 허용이 라이브와
            // 달라져 같은 입력이 다른 궤적을 만든다.
            var motion = entity.Get<MotionState>();
            if (motion != null)
            {
                motion.Value = Motion;
            }

            // 바람도 되돌린다 — 안 되돌리면 재생 중 실린 바람이 라이브와 달라져 같은 입력이
            // 다른 궤적을 만든다. Anchor를 빠뜨리면 볼륨 밖으로 되감았을 때 빠지는 속도가 어긋난다.
            var wind = entity.Get<WindDrift>();
            if (wind != null)
            {
                wind.Value = Drift;
                wind.Anchor = DriftAnchor;
            }

            //  통과 기록도 되돌린다 — 클라가 통과를 예측하므로, 안 되돌리면 재생 뒤에도
            //  "이미 통과함"이 남는다.
            var finish = entity.Get<FinishState>();
            if (finish != null)
            {
                finish.FinishedTick = FinishedTick;
                finish.Depth = FinishDepth;
            }

            //  접지 여부도 되돌린다 — 안 되돌리면 재생 첫 틱의 착지 판정(wasGrounded)이
            //  되감기 전 라이브가 남긴 값을 보게 된다.
            var groundState = entity.Get<GameFramework.World.GroundState>();
            if (groundState != null)
            {
                groundState.IsGrounded = IsGrounded;
            }

            var save = entity.Get<SkydiveSave>();
            if (save != null)
            {
                save.PadId = SavePadId;
            }
            Storm?.RestoreTo(entity);
            DownedSavedState.Restore(Downed, entity);
            if (HoldEndTick == 0L)
            {
                entity.Remove<SkydiveLandingHold>();
            }
            else
            {
                var hold = entity.Get<SkydiveLandingHold>();
                if (hold == null)
                {
                    hold = new SkydiveLandingHold();
                    entity.Add(hold);
                }
                hold.StartTick = HoldStartTick;
                hold.EndTick = HoldEndTick;
            }
            if (LaserGraceEndTick == 0L)
            {
                entity.Remove<SkydiveLaserGrace>();
            }
            else
            {
                var grace = entity.Get<SkydiveLaserGrace>();
                if (grace == null)
                {
                    grace = new SkydiveLaserGrace();
                    entity.Add(grace);
                }
                grace.EndTick = LaserGraceEndTick;
            }
        }
    }
}
