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

        /// <summary>한 발만 보는 쪽(시험·옛 호출)용: 쏘면 가운데 갈래를 돌려준다. 산탄이면 나머지 갈래는 버려진다.</summary>
        public bool TryFire(GameFramework.World.Entity body, long tick, out KnockbackShot shot)
        {
            scratch.Clear();
            bool fired = TryFire(body, tick, scratch);
            shot = fired ? scratch[0] : default;
            return fired;
        }

        private readonly System.Collections.Generic.List<KnockbackShot> scratch = new System.Collections.Generic.List<KnockbackShot>(3);

        /// <summary>쏠 수 있으면 나간 탄을 <paramref name="into"/>에 더한다(보통 한 발, 산탄이면 갈래 0·1·2 세 발). 탄 칸은 한 칸, 반동은 한 번.</summary>
        public bool TryFire(GameFramework.World.Entity body, long tick, System.Collections.Generic.List<KnockbackShot> into)
        {
            var gun = body.Get<KnockbackGun>();
            var input = body.Get<InputBuffer>()?.Current;
            var transform = body.Get<GameFramework.World.Transform>();
            var velocity = body.Get<GameFramework.World.Velocity>();
            if (body.Get<GameFramework.World.Simulated>() == null || gun == null || input == null
                || transform == null || velocity == null)
            {
                return false;
            }
            if (CanAct(body, tick) == false)
            {
                return false;
            }
            //  늦게 온 발사는 쏜 사람 화면처럼 누른 틱부터 연사·충전을 센다. 제때 온 것은 두 틱이 같다.
            long pressedTick = input.FirePressedTick ?? tick;
            if (!input.Fire || gun.Ammo < 1 || pressedTick < gun.CooldownEndTick)
            {
                return false;
            }

            float yaw = input.AimYaw * Mathf.Deg2Rad;
            var direction = new Vector2(Mathf.Sin(yaw), Mathf.Cos(yaw));
            var origin = new Vector2(transform.Position.X, transform.Position.Z) + direction * MuzzleOffset;
            var loadout = body.Get<KnockbackLoadout>();
            //  사거리 스탯이 없으면 0을 실어 옛 탄과 같게 둔다.
            float range = loadout != null && loadout.RangeLevel > 0 ? config.ShotRangeFor(loadout) : 0f;
            bool plain = gun.Skill != KnockbackSkill.Bomb && gun.Skill != KnockbackSkill.Spread;
            into.Add(new KnockbackShot(body.Id, tick, origin, direction, gun.Skill == KnockbackSkill.Bomb, range,
                                       glove: plain && loadout != null ? loadout.GloveLevel : 0));
            if (gun.Skill == KnockbackSkill.Spread)
            {
                //  갈래 1은 겨눈 방향에서 왼쪽(−각), 2는 오른쪽(+각). 총구는 각 방향으로 같은 거리.
                for (int lane = 1; lane <= 2; lane++)
                {
                    float side = (input.AimYaw + (lane == 1 ? -config.SpreadAngleDegrees : config.SpreadAngleDegrees)) * Mathf.Deg2Rad;
                    var sideDirection = new Vector2(Mathf.Sin(side), Mathf.Cos(side));
                    var sideOrigin = new Vector2(transform.Position.X, transform.Position.Z) + sideDirection * MuzzleOffset;
                    into.Add(new KnockbackShot(body.Id, tick, sideOrigin, sideDirection, false, range, lane));
                }
            }
            var usedSkill = gun.Skill == KnockbackSkill.Shield ? KnockbackSkill.None : gun.Skill;
            Charge(gun, loadout, pressedTick, usedSkill);
            Remember(gun, pressedTick, usedSkill, tick);

            var linear = velocity.Linear;
            linear.X -= direction.x * config.Recoil;
            linear.Z -= direction.y * config.Recoil;
            velocity.Linear = linear;
            return true;
        }

        /// <summary>날려지는 중이거나 바닥 없이 떨어지는 중엔 못 쏜다(눌린 입력은 그냥 버려진다).</summary>
        public static bool CanAct(GameFramework.World.Entity body, long tick)
        {
            var ground = body.Get<GameFramework.World.GroundState>();
            return tick >= (body.Get<KnockbackBody>()?.KnockbackEndTick ?? long.MinValue)
                && (ground == null || ground.IsGrounded);
        }

        /// <summary>한 발 값을 총에서 뺀다: 탄 한 칸, 충전·연사 시계, 쓴 스킬.</summary>
        public void Charge(KnockbackGun gun, KnockbackLoadout loadout, long pressedTick, KnockbackSkill usedSkill)
        {
            if (usedSkill != KnockbackSkill.None && gun.Skill == usedSkill)
            {
                gun.Skill = KnockbackSkill.None;
            }
            if (usedSkill == KnockbackSkill.Rapid)
            {
                gun.RapidEndTick = pressedTick + config.Ticks(config.RapidSeconds);
                //  이미 차고 있던 칸도 빠른 충전으로 당긴다. 늦게 온 발사면 누른 뒤에 새로 차기 시작한 칸일 수 있어,
                //  그때는 그 칸이 시작한 틱부터 센다 — 쏜 사람 화면과 같은 틱에 차게.
                if (gun.NextReloadTick != long.MaxValue)
                {
                    long from = System.Math.Max(pressedTick, gun.NextReloadTick - config.Ticks(config.ReloadSeconds));
                    gun.NextReloadTick = System.Math.Min(gun.NextReloadTick, from + config.ReloadTicksAt(gun, pressedTick));
                }
            }

            // 가득 차 있다가 처음 줄어든 순간에만 충전 시계를 시작한다(이미 돌고 있으면 그대로).
            if (gun.Ammo == config.AmmoMaxFor(loadout))
            {
                gun.NextReloadTick = pressedTick + config.ReloadTicksAt(gun, pressedTick);
            }
            gun.Ammo--;
            gun.CooldownEndTick = pressedTick + config.Ticks(config.FireCooldownSeconds);
        }

        private readonly System.Collections.Generic.List<long> forgotten = new System.Collections.Generic.List<long>();

        private void Remember(KnockbackGun gun, long pressedTick, KnockbackSkill usedSkill, long tick)
        {
            forgotten.Clear();
            foreach (long t in gun.RecentFires.Keys)
            {
                if (t < tick - LateOneShotSystem.HistoryTicks * 2) forgotten.Add(t);
            }
            foreach (long t in forgotten) gun.RecentFires.Remove(t);
            gun.RecentFires[pressedTick] = usedSkill;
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
                : gun.NextReloadTick + config.ReloadTicksAt(gun, gun.NextReloadTick);
        }
    }
}
