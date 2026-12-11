using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 쏠 수 있는지 정하고 탄 수·연사 간격·반동을 처리한다. 탄을 장부에 넣고 사건을 내는 일은 월드가 맡는다.
    /// </summary>
    public sealed class KnockbackFireSystem
    {
        /// <summary>탄이 몸 안에서 시작하지 않게 몸 앞으로 내미는 거리(m). 자동 조준이 닿는 거리를 잴 때도 쓴다.</summary>
        public const float MuzzleOffset = 0.7f;

        readonly KnockbackConfig config;

        public KnockbackFireSystem(KnockbackConfig config)
        {
            this.config = config;
        }

        public bool TryFire(GameFramework.World.Entity body, long tick, out KnockbackShot shot)
        {
            shot = default;
            var gun = body.Get<KnockbackGun>();
            var input = body.Get<InputBuffer>()?.Current;
            var transform = body.Get<GameFramework.World.Transform>();
            var velocity = body.Get<GameFramework.World.Velocity>();
            if (body.Get<GameFramework.World.Simulated>() == null || gun == null || input == null
                || transform == null || velocity == null)
            {
                return false;
            }
            // 날려지는 중이거나 바닥 없이 떨어지는 중엔 못 쏜다(눌린 입력은 그냥 버려진다).
            var ground = body.Get<GameFramework.World.GroundState>();
            if (tick < (body.Get<KnockbackBody>()?.KnockbackEndTick ?? long.MinValue)
                || (ground != null && !ground.IsGrounded))
            {
                return false;
            }
            if (!input.Fire || gun.Ammo < 1 || tick < gun.CooldownEndTick)
            {
                return false;
            }

            float yaw = input.AimYaw * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
            var origin = new Vector2(transform.Position.X, transform.Position.Z) + direction * MuzzleOffset;
            var loadout = body.Get<KnockbackLoadout>();
            //  사거리 스탯이 없으면 0을 실어 옛 탄과 같게 둔다.
            float range = loadout != null && loadout.RangeLevel > 0 ? config.ShotRangeFor(loadout) : 0f;
            shot = new KnockbackShot(body.Id, tick, origin, direction, gun.Skill == KnockbackSkill.Bomb, range);
            if (gun.Skill == KnockbackSkill.Bomb)
            {
                gun.Skill = KnockbackSkill.None;
            }

            // 가득 차 있다가 처음 줄어든 순간에만 충전 시계를 시작한다(이미 돌고 있으면 그대로).
            if (gun.Ammo == config.AmmoMaxFor(loadout))
            {
                gun.NextReloadTick = tick + config.Ticks(config.ReloadSeconds);
            }
            gun.Ammo--;
            gun.CooldownEndTick = tick + config.Ticks(config.FireCooldownSeconds);

            var linear = velocity.Linear;
            linear.X -= direction.x * config.Recoil;
            linear.Z -= direction.y * config.Recoil;
            velocity.Linear = linear;
            return true;
        }

        public void Reload(GameFramework.World.Entity body, long tick)
        {
            var gun = body.Get<KnockbackGun>();
            if (gun == null || tick < gun.NextReloadTick)
            {
                return;
            }
            gun.Ammo++;
            gun.NextReloadTick = gun.Ammo >= config.AmmoMaxFor(body.Get<KnockbackLoadout>())
                ? long.MaxValue
                : gun.NextReloadTick + config.Ticks(config.ReloadSeconds);
        }
    }
}
