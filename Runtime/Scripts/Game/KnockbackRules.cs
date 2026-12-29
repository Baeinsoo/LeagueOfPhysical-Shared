using UnityEngine;

namespace LOP
{
    /// <summary>탄에 맞았을 때의 넉백 규칙. 피해%가 쌓일수록 더 세게, 더 오래 날아간다.</summary>
    public static class KnockbackRules
    {
        public static void ApplyHit(KnockbackBody body, GameFramework.World.Velocity velocity, Vector2 shotDirection,
                                    long tick, KnockbackConfig config, float dt, int glove = 0)
        {
            body.DamagePercent += config.DamagePerHit;
            if (AtDangerLimit(body.DamagePercent, config))
            {
                //  서버가 그 자리에서 탈락시킨다 — 밀면 소식이 오기 전에 내 화면의 몸만 멀리 날아가 있다.
                velocity.Linear = new System.Numerics.Vector3(0f, velocity.Linear.Y, 0f);
                body.KnockbackEndTick = StunEndTick(body, tick, config);
                return;
            }
            float strength = (config.KnockbackBase + body.DamagePercent * config.KnockbackScale) * config.GloveForceScale(glove);

            var dir = shotDirection.sqrMagnitude > 0f ? shotDirection.normalized : Vector2.zero;
            var v = velocity.Linear;
            // 원래 달리던 속도도 조금 남겨, 달려가며 맞은 쪽이 자연스럽게 이어 밀린다.
            velocity.Linear = new System.Numerics.Vector3(
                dir.x * strength + v.X * config.KnockbackCarry,
                v.Y,
                dir.y * strength + v.Z * config.KnockbackCarry);

            body.KnockbackEndTick = StunEndTick(body, tick, config);
        }

        /// <summary>위험도가 한계에 닿았나. 한계가 0이면 늘 false.</summary>
        public static bool AtDangerLimit(int damagePercent, KnockbackConfig config)
            => config.DangerLimit > 0 && damagePercent >= config.DangerLimit;

        /// <summary>방패를 들고 있으면 써 버리고 true — 그 밀림(탄·폭발·필살기)은 통째로 막는다.</summary>
        public static bool TryShieldBlock(KnockbackGun gun)
        {
            if (gun == null || gun.Skill != KnockbackSkill.Shield)
            {
                return false;
            }
            gun.Skill = KnockbackSkill.None;
            return true;
        }

        /// <summary>지금 위험도로 날리면 언제까지 날려지는지. 탄에 맞을 때와 몸에 부딪힐 때가 같은 식을 쓴다.</summary>
        public static long StunEndTick(KnockbackBody body, long tick, KnockbackConfig config)
            => tick + config.Ticks(config.StunBase + body.DamagePercent * config.StunScale);
    }
}
