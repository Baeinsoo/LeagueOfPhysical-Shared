using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>넉백 생존전의 숫자 모음. 마스터데이터 한 행을 그대로 옮긴다.</summary>
    public sealed class KnockbackConfig
    {
        public float MatchDurationSeconds { get; }
        public float MoveSpeed { get; }
        public float MoveGain { get; }
        public float ArenaRadius { get; }
        public float TileSize { get; }
        public float HoleRadius { get; }
        public float FallDepth { get; }
        public float SpawnRadius { get; }
        public float ShotSpeed { get; }
        public float ShotRange { get; }
        public float ShotRadius { get; }
        public float HitRadius { get; }
        public int AmmoMax { get; }
        public float ReloadSeconds { get; }
        public float FireCooldownSeconds { get; }
        public float Recoil { get; }
        public int DamagePerHit { get; }
        public float KnockbackBase { get; }
        public float KnockbackScale { get; }
        public float KnockbackCarry { get; }
        public float StunBase { get; }
        public float StunScale { get; }
        public float StunGain { get; }
        public float BodyRestitution { get; }
        public float ZoneFirstRevealSeconds { get; }
        public IReadOnlyList<MountedArcheryZoneStageConfig> ZoneStages { get; }
        public KnockbackPillarLayout Pillars { get; }
        /// <summary>0 낭떠러지(원 밖 칸이 무너짐), 1 위험 지대(원 밖 칸은 남고 위험해짐).</summary>
        public int EdgeMode { get; }
        public float HazardDamagePerSecond { get; }
        public float HazardSpeedScale { get; }
        /// <summary>첫 상자가 떨어지기까지(경기 시작 기준), 그 뒤 간격, 떨어지기 전 예고 시간(초).</summary>
        public float CrateFirstSeconds { get; }
        public float CrateIntervalSeconds { get; }
        public float CrateWarnSeconds { get; }
        public float CratePickupRadius { get; }
        /// <summary>충격파 폭탄이 터질 때 밀리는 반경(m).</summary>
        public float BlastRadius { get; }
        /// <summary>true면 사거리 끝에 떨어진 탄이 바닥 칸에 금을 낸다(금 가는 바닥 맵).</summary>
        public const float MinCrackCollapseSeconds = 0.5f;

        public bool CrackEnabled { get; }
        /// <summary>금이 몇 번 가면 무너지기 시작하나.</summary>
        public int CrackHitsToCollapse { get; }
        /// <summary>마지막 금이 간 뒤 칸이 무너지기까지(깜박이는 예고 시간).</summary>
        public float CrackCollapseSeconds { get; }

        /// <summary>true면 캡슐·아이템·필살기가 나오는 맵. 떨어지는 상자는 안 나온다.</summary>
        public bool ItemsEnabled { get; }
        /// <summary>원 단계 끝 반지름에 곱하는 값(넓은 원판 맵).</summary>
        public float ZoneRadiusScale { get; }
        public int CapsuleStartCount { get; }
        /// <summary>첫 캡슐이 바닥에 닿는 시각(판 시작 기준).</summary>
        public float CapsuleStartSeconds { get; }
        /// <summary>착지 자리를 미리 보여 주는 시간.</summary>
        public float CapsuleDropWarnSeconds { get; }
        public float CapsuleWaveFirstSeconds { get; }
        public float CapsuleWaveIntervalSeconds { get; }
        public float CapsuleWaveLastSeconds { get; }
        public int CapsuleWaveCount { get; }
        public float CapsuleRadius { get; }
        /// <summary>깨진 캡슐이 꽝일 확률(0~1).</summary>
        public float CapsuleEmptyChance { get; }
        public int ItemWeightSpeed { get; }
        public int ItemWeightRange { get; }
        public int ItemWeightAmmo { get; }
        public int ItemWeightBomb { get; }
        public int ItemWeightSpread { get; }
        public int ItemWeightShield { get; }
        /// <summary>산탄 양옆 갈래가 겨눈 방향에서 벌어지는 각(도).</summary>
        public float SpreadAngleDegrees { get; }
        /// <summary>장착할 수 없는 아이템(최대 스탯·찬 스킬 칸)을 주우면 오르는 필살기 게이지.</summary>
        public int ItemOverflowGauge { get; }
        public float ItemPickupRadius { get; }
        public float ItemLifeSeconds { get; }
        /// <summary>속도 한 단계에 걷기 목표 속도가 오르는 비율(0.06 = +6%).</summary>
        public float SpeedPerLevel { get; }
        /// <summary>사거리 한 단계에 오르는 탄 사거리(m).</summary>
        public float RangePerLevel { get; }
        public int SuperGainHit { get; }
        public int SuperGainBomb { get; }
        public int SuperGainHurt { get; }
        public float SuperRadius { get; }
        public float SuperWindupSeconds { get; }
        public float SuperSpeedScale { get; }
        /// <summary>안 깬 캡슐이 착지 뒤 사라지기까지. 0이면 안 사라진다.</summary>
        public float CapsuleLifeSeconds { get; }
        public int ItemWeightGlove { get; }
        public int ItemWeightRapid { get; }
        /// <summary>왕주먹 한 단계에 장갑(판정과 그림)이 커지는 비율과 미는 힘이 세지는 비율.</summary>
        public float GloveRadiusPerLevel { get; }
        public float GloveForcePerLevel { get; }
        /// <summary>속사가 이어지는 시간과 그동안의 충전 시간.</summary>
        public float RapidSeconds { get; }
        public float RapidReloadSeconds { get; }
        /// <summary>위험도(%)가 이 값에 닿으면 그 자리에서 탈락. 0이면 이 규칙이 없다.</summary>
        public int DangerLimit { get; }
        /// <summary>위험 지대 방식에서 마지막 원이 끝난 뒤 바깥부터 전부 무너지기까지의 시간.</summary>
        public float SuddenDeathSeconds { get; }

        //  시뮬 틱 간격. 초를 틱으로 바꿀 때 클·서가 같은 값을 쓴다.
        public const float TickInterval = 0.02f;

        public KnockbackConfig(float matchDurationSeconds, float moveSpeed, float moveGain, float arenaRadius,
                               float tileSize, float holeRadius, float fallDepth, float spawnRadius,
                               float shotSpeed,
                               float shotRange,
                               float shotRadius,
                               float hitRadius,
                               int ammoMax,
                               float reloadSeconds,
                               float fireCooldownSeconds,
                               float recoil,
                               int damagePerHit,
                               float knockbackBase,
                               float knockbackScale,
                               float knockbackCarry,
                               float stunBase,
                               float stunScale,
                               float stunGain,
                               float bodyRestitution,
                               float zoneFirstRevealSeconds,
                               IReadOnlyList<MountedArcheryZoneStageConfig> zoneStages,
                               KnockbackPillarLayout pillars = null,
                               int edgeMode = 0,
                               float hazardDamagePerSecond = 0f,
                               float hazardSpeedScale = 1f,
                               float crateFirstSeconds = 20f,
                               float crateIntervalSeconds = 20f,
                               float crateWarnSeconds = 1.5f,
                               float cratePickupRadius = 0.9f,
                               float blastRadius = 2.5f,
                               int crackEnabled = 0,
                               int crackHitsToCollapse = 2,
                               float crackCollapseSeconds = 1f,
                               int itemsEnabled = 0,
                               float zoneRadiusScale = 1f,
                               int capsuleStartCount = 8,
                               float capsuleWaveFirstSeconds = 15f,
                               float capsuleWaveIntervalSeconds = 10f,
                               float capsuleWaveLastSeconds = 65f,
                               int capsuleWaveCount = 3,
                               float capsuleRadius = 0.55f,
                               float capsuleEmptyChance = 0.2f,
                               int itemWeightSpeed = 35,
                               int itemWeightRange = 35,
                               int itemWeightAmmo = 12,
                               int itemWeightBomb = 12,
                               float itemPickupRadius = 0.95f,
                               float itemLifeSeconds = 12f,
                               float speedPerLevel = 0.06f,
                               float rangePerLevel = 1f,
                               int superGainHit = 34,
                               int superGainBomb = 15,
                               int superGainHurt = 10,
                               float superRadius = 3.2f,
                               float superWindupSeconds = 0.3f,
                               float superSpeedScale = 1.25f,
                               int itemWeightSpread = 12,
                               int itemWeightShield = 12,
                               float spreadAngleDegrees = 15f,
                               int itemOverflowGauge = 15,
                               float capsuleStartSeconds = 5f,
                               float capsuleDropWarnSeconds = 1.5f,
                               float capsuleLifeSeconds = 0f,
                               int itemWeightGlove = 0,
                               int itemWeightRapid = 0,
                               float gloveRadiusPerLevel = 0.3f,
                               float gloveForcePerLevel = 0.05f,
                               float rapidSeconds = 5f,
                               float rapidReloadSeconds = 0.7f,
                               int dangerLimit = 0,
                               float suddenDeathSeconds = 15f)
        {
            DangerLimit = Mathf.Max(0, dangerLimit);
            SuddenDeathSeconds = PositiveOrDefault(suddenDeathSeconds, 15f, "sudden_death_seconds");
            CapsuleLifeSeconds = Mathf.Max(0f, capsuleLifeSeconds);
            ItemWeightGlove = itemWeightGlove;
            ItemWeightRapid = itemWeightRapid;
            GloveRadiusPerLevel = Mathf.Max(0f, gloveRadiusPerLevel);
            GloveForcePerLevel = Mathf.Max(0f, gloveForcePerLevel);
            RapidSeconds = PositiveOrDefault(rapidSeconds, 5f, "rapid_seconds");
            RapidReloadSeconds = PositiveOrDefault(rapidReloadSeconds, 0.7f, "rapid_reload_seconds");
            if (itemsEnabled != 0 && itemsEnabled != 1)
            {
                Debug.LogError($"TbKnockbackConfig items_enabled는 0 또는 1이어야 한다: {itemsEnabled} - 0(끔)으로 처리한다");
                itemsEnabled = 0;
            }
            ItemsEnabled = itemsEnabled == 1;
            ZoneRadiusScale = PositiveOrDefault(zoneRadiusScale, 1f, "zone_radius_scale");
            CapsuleStartCount = capsuleStartCount;
            CapsuleStartSeconds = capsuleStartSeconds;
            CapsuleDropWarnSeconds = Mathf.Max(0f, capsuleDropWarnSeconds);
            CapsuleWaveFirstSeconds = capsuleWaveFirstSeconds;
            CapsuleWaveIntervalSeconds = PositiveOrDefault(capsuleWaveIntervalSeconds, 10f, "capsule_wave_interval_seconds");
            CapsuleWaveLastSeconds = capsuleWaveLastSeconds;
            CapsuleWaveCount = capsuleWaveCount;
            CapsuleRadius = PositiveOrDefault(capsuleRadius, 0.55f, "capsule_radius");
            CapsuleEmptyChance = Mathf.Clamp01(capsuleEmptyChance);
            ItemWeightSpeed = itemWeightSpeed;
            ItemWeightRange = itemWeightRange;
            ItemWeightAmmo = itemWeightAmmo;
            ItemWeightBomb = itemWeightBomb;
            ItemPickupRadius = PositiveOrDefault(itemPickupRadius, 0.95f, "item_pickup_radius");
            ItemLifeSeconds = PositiveOrDefault(itemLifeSeconds, 12f, "item_life_seconds");
            SpeedPerLevel = speedPerLevel;
            RangePerLevel = rangePerLevel;
            SuperGainHit = superGainHit;
            SuperGainBomb = superGainBomb;
            SuperGainHurt = superGainHurt;
            SuperRadius = PositiveOrDefault(superRadius, 3.2f, "super_radius");
            SuperWindupSeconds = superWindupSeconds;
            SuperSpeedScale = PositiveOrDefault(superSpeedScale, 1.25f, "super_speed_scale");
            ItemWeightSpread = itemWeightSpread;
            ItemWeightShield = itemWeightShield;
            SpreadAngleDegrees = PositiveOrDefault(spreadAngleDegrees, 15f, "spread_angle_degrees");
            ItemOverflowGauge = itemOverflowGauge;
            if (crackEnabled != 0 && crackEnabled != 1)
            {
                Debug.LogError($"TbKnockbackConfig crack_enabled는 0 또는 1이어야 한다: {crackEnabled} - 0(끔)으로 처리한다");
                crackEnabled = 0;
            }
            CrackEnabled = crackEnabled == 1;
            CrackHitsToCollapse = PositiveOrDefault(crackHitsToCollapse, 2, "crack_hits_to_collapse");
            CrackCollapseSeconds = PositiveOrDefault(crackCollapseSeconds, 1f, "crack_collapse_seconds");
            if (CrackCollapseSeconds < MinCrackCollapseSeconds)
            {
                Debug.LogError($"TbKnockbackConfig crack_collapse_seconds는 {MinCrackCollapseSeconds}초 이상이어야 한다(예고가 왕복 시간보다 길어야 모두가 같은 틱에 안다): {crackCollapseSeconds} - {MinCrackCollapseSeconds}로 올린다");
                CrackCollapseSeconds = MinCrackCollapseSeconds;
            }
            EdgeMode = edgeMode;
            HazardDamagePerSecond = hazardDamagePerSecond;
            HazardSpeedScale = hazardSpeedScale;
            CrateFirstSeconds = crateFirstSeconds;
            CrateIntervalSeconds = PositiveOrDefault(crateIntervalSeconds, 20f, "crate_interval_seconds");
            CrateWarnSeconds = PositiveOrDefault(crateWarnSeconds, 1.5f, "crate_warn_seconds");
            CratePickupRadius = PositiveOrDefault(cratePickupRadius, 0.9f, "crate_pickup_radius");
            BlastRadius = PositiveOrDefault(blastRadius, 2.5f, "blast_radius");
            MatchDurationSeconds = matchDurationSeconds;
            MoveSpeed = moveSpeed;
            MoveGain = moveGain;
            ArenaRadius = arenaRadius;
            TileSize = tileSize;
            HoleRadius = holeRadius;
            FallDepth = fallDepth;
            SpawnRadius = spawnRadius;
            ShotSpeed = shotSpeed;
            ShotRange = shotRange;
            ShotRadius = PositiveOrDefault(shotRadius, 0.28f, "shot_radius");
            HitRadius = hitRadius;
            AmmoMax = ammoMax;
            ReloadSeconds = reloadSeconds;
            FireCooldownSeconds = fireCooldownSeconds;
            Recoil = recoil;
            DamagePerHit = damagePerHit;
            KnockbackBase = knockbackBase;
            KnockbackScale = knockbackScale;
            KnockbackCarry = knockbackCarry;
            StunBase = stunBase;
            StunScale = stunScale;
            StunGain = stunGain;
            BodyRestitution = bodyRestitution;
            ZoneFirstRevealSeconds = zoneFirstRevealSeconds;
            ZoneStages = zoneStages;
            Pillars = pillars ?? KnockbackPillarLayout.None;
        }

        //  0 이하면 상자가 안 주워지거나 일정이 꼬이므로 기본값으로 쓴다. 클·서가 같은 생성자를 지나 같은 값이 된다.
        private static int PositiveOrDefault(int value, int fallback, string column)
        {
            if (value > 0) return value;
            Debug.LogError($"TbKnockbackConfig {column}는 0보다 커야 한다: {value} - {fallback}로 처리한다");
            return fallback;
        }

        private static float PositiveOrDefault(float value, float fallback, string column)
        {
            if (value > 0f) return value;
            Debug.LogError($"TbKnockbackConfig {column}는 0보다 커야 한다: {value} - {fallback}로 처리한다");
            return fallback;
        }

        //  올림이라 0.26초는 13틱 — 시간이 모자라 일찍 풀리지 않는다.
        public int Ticks(float seconds) => (int)System.Math.Ceiling(seconds / TickInterval - 1e-4);

        public int CrateFirstTicks => Ticks(CrateFirstSeconds);
        public int CrateIntervalTicks => Ticks(CrateIntervalSeconds);
        public int CrateWarnTicks => Ticks(CrateWarnSeconds);
        public int CrackCollapseTicks => Ticks(CrackCollapseSeconds);

        /// <summary>위험 지대에서 위험도가 1 오르는 간격(틱). 0이면 오르지 않는다.</summary>
        public int HazardDamageIntervalTicks => HazardDamagePerSecond > 0f
            ? Mathf.Max(1, Mathf.RoundToInt(1f / HazardDamagePerSecond / TickInterval))
            : 0;

        public long MatchDurationTicks(float tickInterval)
            => (long)System.Math.Round(MatchDurationSeconds / tickInterval);

        public int CapsuleStartTicks => Ticks(CapsuleStartSeconds);
        public int CapsuleDropWarnTicks => Ticks(CapsuleDropWarnSeconds);
        public int CapsuleWaveFirstTicks => Ticks(CapsuleWaveFirstSeconds);
        public int CapsuleWaveIntervalTicks => Ticks(CapsuleWaveIntervalSeconds);
        public int CapsuleWaveLastTicks => Ticks(CapsuleWaveLastSeconds);
        public int ItemLifeTicks => Ticks(ItemLifeSeconds);

        /// <summary>그 틱에 착지하는 캡슐이 사라지는 틱.</summary>
        public long CapsuleExpireTick(long landTick) => CapsuleLifeSeconds > 0f ? landTick + Ticks(CapsuleLifeSeconds) : KnockbackCapsules.Unbroken;

        /// <summary>그 틱에 시작한 충전 한 칸에 걸리는 틱. 속사 중이면 짧다.</summary>
        public int ReloadTicksAt(KnockbackGun gun, long tick) => Ticks(tick < gun.RapidEndTick ? RapidReloadSeconds : ReloadSeconds);

        public float GloveSizeScale(int glove) => 1f + glove * GloveRadiusPerLevel;
        public float GloveForceScale(int glove) => 1f + glove * GloveForcePerLevel;

        /// <summary>이 탄의 반지름. 몸·기둥·캡슐에 닿는 판정과 그림이 모두 이 값을 쓴다.</summary>
        public float ShotRadiusOf(in KnockbackShot shot) => ShotRadius * GloveSizeScale(shot.Glove);
        public int SuperWindupTicks => Ticks(SuperWindupSeconds);

        /// <summary>탄 칸 최대. 스탯이 없으면(옛 맵) 설정값 그대로.</summary>
        public int AmmoMaxFor(KnockbackLoadout loadout) => AmmoMax + (loadout?.AmmoBonus ?? 0);

        /// <summary>걷기 목표 속도. 위험 지대 감속은 이동 시스템이 이 위에 곱한다.</summary>
        public float MoveSpeedFor(KnockbackLoadout loadout) => ScaledMoveSpeed(MoveSpeed, loadout, SpeedPerLevel);

        /// <summary>새로 쏘는 탄의 사거리.</summary>
        public float ShotRangeFor(KnockbackLoadout loadout) => ShotRange + (loadout?.RangeLevel ?? 0) * RangePerLevel;

        /// <summary>사거리 스탯이 다 오른 탄의 사거리. 지운 탄 기록을 언제까지 들고 있을지 정할 때 쓴다.</summary>
        public float MaxShotRange => ShotRange + KnockbackLoadout.MaxRangeLevel * System.Math.Max(0f, RangePerLevel);

        //  설정과 이동 시스템이 같은 식을 쓰게 한 곳에 둔다.
        internal static float ScaledMoveSpeed(float moveSpeed, KnockbackLoadout loadout, float speedPerLevel)
            => moveSpeed * (1f + (loadout?.SpeedLevel ?? 0) * speedPerLevel);

        public KnockbackFloor CreateFloor() => new KnockbackFloor(ArenaRadius, TileSize, HoleRadius, EdgeMode == 1, Ticks(SuddenDeathSeconds), CrackEnabled ? CrackCollapseTicks : 0);

        //  바닥은 월드와 이동 시스템이 같은 한 개를 나눠 쓴다(칸이 무너지면 둘이 같은 상태를 봐야 한다).
        //  캡슐 목록도 마찬가지 — 이동 시스템이 가진 한 개를 월드가 그대로 내보인다(KnockbackWorld.Capsules).
        public KnockbackMoveSystem CreateMoveSystem(KnockbackFloor floor, GameFramework.Physics.ICollisionQuery query, int layerMask,
                                                    KnockbackCapsules capsules = null)
            => new KnockbackMoveSystem(floor, query, layerMask, MoveSpeed, MoveGain, StunGain, HazardSpeedScale,
                                       capsules ?? new KnockbackCapsules(CapsuleRadius), SpeedPerLevel);
    }
}
