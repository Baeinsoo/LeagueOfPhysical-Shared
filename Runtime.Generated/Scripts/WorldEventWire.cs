using GameFramework.World;
using UnityEngine;

// hand-written(생성물 아님). generate_protos.sh는 Protobuf/·MessageInitializer만 지우므로 이 파일은 보존됨.
namespace LOP
{
    /// <summary>
    /// 연출 WorldEvent ↔ 와이어(WorldEventToC oneof) 순수 변환. 클·서 공유 — 같은 매핑이라 drift 없음.
    /// 데미지/발동 같은 transient 연출만 다룬다(durable HP 등은 스냅샷 소관, 여기 없음).
    /// </summary>
    public static class WorldEventWire
    {
        /// <summary>연출 WorldEvent를 oneof 와이어 레코드로. 매핑 없는 타입은 null(서버가 무시).</summary>
        public static WorldEventToC ToWire(WorldEvent e)
        {
            switch (e)
            {
                case DamageDealtEvent d:
                    return new WorldEventToC
                    {
                        Damage = new DamageEventToC
                        {
                            AttackerId = d.attackerId,
                            TargetId   = d.targetId,
                            ActionCode = "attack",
                            DamageType = "physical",
                            Damage     = d.amount,
                            IsCritical = d.isCritical,
                            IsDodged   = d.isDodged,
                            IsBlocked  = false,
                        }
                    };
                case AbilityActivatedEvent a:
                    return new WorldEventToC
                    {
                        AbilityActivated = new AbilityActivatedToC
                        {
                            EntityId  = a.entityId,
                            AbilityId = a.abilityId,
                        }
                    };
                case ArcheryShotFiredEvent s:
                    return new WorldEventToC
                    {
                        ArcheryShot = new ArcheryShotToC
                        {
                            ShooterId = s.shooterId,
                            FireTick  = s.fireTick,
                            Origin    = new ProtoVector3 { X = s.origin.x, Y = s.origin.y, Z = s.origin.z },
                            Velocity  = new ProtoVector3 { X = s.velocity.x, Y = s.velocity.y, Z = s.velocity.z },
                        }
                    };
                case ArcheryTargetHitEvent h:
                    return new WorldEventToC
                    {
                        ArcheryHit = new ArcheryHitToC
                        {
                            ShooterId     = h.shooterId,
                            FireTick      = h.fireTick,
                            Points        = h.points,
                            WaveIndex     = h.waveIndex,
                            SlotIndex     = h.slotIndex,
                            HitTick       = h.hitTick,
                            StunUntilTick = h.stunUntilTick,
                            Streak        = h.streak,
                            BonusPoints   = h.bonusPoints,
                        }
                    };
                case ArcheryRoundResultEvent r:
                {
                    var msg = new ArcheryRoundResultToC { RoundIndex = r.roundIndex, Multiplier = r.multiplier };
                    foreach (var p in r.placements)
                    {
                        msg.Placements.Add(new ArcheryRoundPlacementToC
                        {
                            ShooterId = p.ShooterId, Hit = p.Hit,
                            FaceX = p.FaceOffset.x, FaceY = p.FaceOffset.y,
                            Distance = p.Distance, Rank = p.Rank, Points = p.Points,
                        });
                    }
                    return new WorldEventToC { ArcheryRoundResult = msg };
                }
                case KnockbackShotFiredEvent ks:
                    return new WorldEventToC
                    {
                        KnockbackShot = new KnockbackShotToC
                        {
                            ShooterId = ks.shooterId,
                            FireTick  = ks.fireTick,
                            OriginX   = ks.origin.x,
                            OriginZ   = ks.origin.y,
                            DirX      = ks.direction.x,
                            DirZ      = ks.direction.y,
                            IsBomb    = ks.isBomb,
                            Range     = ks.range,
                            Lane      = ks.lane,
                            PressedTick = ks.pressedTick,
                            Glove     = ks.glove,
                        }
                    };
                case KnockbackHitEvent kh:
                    return new WorldEventToC
                    {
                        KnockbackHit = new KnockbackHitToC
                        {
                            ShooterId = kh.shooterId,
                            FireTick  = kh.fireTick,
                            VictimId  = kh.victimId,
                            DirX      = kh.direction.x,
                            DirZ      = kh.direction.y,
                            Lane      = kh.lane,
                        }
                    };
                case KnockbackBlastEvent kb:
                    return new WorldEventToC
                    {
                        KnockbackBlast = new KnockbackBlastToC
                        {
                            ShooterId = kb.shooterId,
                            X         = kb.position.x,
                            Z         = kb.position.y,
                            Tick      = kb.tick,
                        }
                    };
                case KnockbackPickupEvent kp:
                    return new WorldEventToC
                    {
                        KnockbackPickup = new KnockbackPickupToC
                        {
                            ActorId  = kp.actorId ?? "",
                            Source   = (int)kp.source,
                            ItemKind = kp.itemKind,
                            X        = kp.position.x,
                            Z        = kp.position.y,
                            Id       = kp.id,
                            ToGauge  = kp.toGauge,
                            GaugeGain = kp.gaugeGain,
                        }
                    };
                case KnockbackSuperEvent su:
                    return new WorldEventToC
                    {
                        KnockbackSuper = new KnockbackSuperToC
                        {
                            UserId    = su.userId,
                            StartTick = su.startTick,
                            SlamTick  = su.slamTick,
                            X         = su.position.x,
                            Z         = su.position.y,
                            Cancelled = su.cancelled,
                        }
                    };
                case KnockbackShieldBlockEvent sb:
                    return new WorldEventToC
                    {
                        KnockbackShieldBlock = new KnockbackShieldBlockToC
                        {
                            BlockerId = sb.blockerId,
                            ShooterId = sb.shooterId ?? "",
                            FireTick  = sb.fireTick,
                            Lane      = sb.lane,
                            DirX      = sb.direction.x,
                            DirZ      = sb.direction.y,
                            Super     = sb.super,
                        }
                    };
                case SkydiveRespawnEvent sr:
                    return new WorldEventToC
                    {
                        SkydiveRespawn = new SkydiveRespawnToC
                        {
                            EntityId = sr.entityId ?? "",
                            Cause    = (int)sr.cause,
                            PadId    = sr.padId,
                        }
                    };
                default:
                    return null;
            }
        }

        /// <summary>oneof 와이어 레코드를 연출 WorldEvent로. 미인식 case는 null(클라가 무시).</summary>
        public static WorldEvent FromWire(WorldEventToC rec)
        {
            switch (rec.EventCase)
            {
                case WorldEventToC.EventOneofCase.Damage:
                    return new DamageDealtEvent(
                        targetId:   rec.Damage.TargetId,
                        attackerId: rec.Damage.AttackerId,
                        amount:     (int)rec.Damage.Damage,
                        isCritical: rec.Damage.IsCritical,
                        isDodged:   rec.Damage.IsDodged);
                case WorldEventToC.EventOneofCase.AbilityActivated:
                    return new AbilityActivatedEvent(
                        rec.AbilityActivated.EntityId,
                        rec.AbilityActivated.AbilityId);
                case WorldEventToC.EventOneofCase.ArcheryShot:
                    return new ArcheryShotFiredEvent(
                        shooterId: rec.ArcheryShot.ShooterId,
                        fireTick:  rec.ArcheryShot.FireTick,
                        origin:    new Vector3(rec.ArcheryShot.Origin.X, rec.ArcheryShot.Origin.Y, rec.ArcheryShot.Origin.Z),
                        velocity:  new Vector3(rec.ArcheryShot.Velocity.X, rec.ArcheryShot.Velocity.Y, rec.ArcheryShot.Velocity.Z));
                case WorldEventToC.EventOneofCase.ArcheryHit:
                    return new ArcheryTargetHitEvent(
                        shooterId:     rec.ArcheryHit.ShooterId,
                        fireTick:      rec.ArcheryHit.FireTick,
                        points:        rec.ArcheryHit.Points,
                        waveIndex:     rec.ArcheryHit.WaveIndex,
                        slotIndex:     rec.ArcheryHit.SlotIndex,
                        hitTick:       rec.ArcheryHit.HitTick,
                        stunUntilTick: rec.ArcheryHit.StunUntilTick,
                        streak:        rec.ArcheryHit.Streak,
                        bonusPoints:   rec.ArcheryHit.BonusPoints);
                case WorldEventToC.EventOneofCase.ArcheryRoundResult:
                {
                    var list = new System.Collections.Generic.List<ArcheryRoundPlacement>();
                    foreach (var p in rec.ArcheryRoundResult.Placements)
                    {
                        list.Add(new ArcheryRoundPlacement(p.ShooterId, p.Hit, new Vector2(p.FaceX, p.FaceY),
                                                           p.Distance, p.Rank, p.Points));
                    }
                    return new ArcheryRoundResultEvent(rec.ArcheryRoundResult.RoundIndex,
                                                       rec.ArcheryRoundResult.Multiplier, list);
                }
                case WorldEventToC.EventOneofCase.KnockbackShot:
                    return new KnockbackShotFiredEvent(
                        shooterId: rec.KnockbackShot.ShooterId,
                        fireTick:  rec.KnockbackShot.FireTick,
                        origin:    new Vector2(rec.KnockbackShot.OriginX, rec.KnockbackShot.OriginZ),
                        direction: new Vector2(rec.KnockbackShot.DirX, rec.KnockbackShot.DirZ),
                        isBomb:    rec.KnockbackShot.IsBomb,
                        range:     rec.KnockbackShot.Range,
                        lane:      rec.KnockbackShot.Lane,
                        pressedTick: rec.KnockbackShot.PressedTick,
                        glove:     rec.KnockbackShot.Glove);
                case WorldEventToC.EventOneofCase.KnockbackHit:
                    return new KnockbackHitEvent(
                        shooterId: rec.KnockbackHit.ShooterId,
                        fireTick:  rec.KnockbackHit.FireTick,
                        victimId:  rec.KnockbackHit.VictimId,
                        direction: new Vector2(rec.KnockbackHit.DirX, rec.KnockbackHit.DirZ),
                        lane:      rec.KnockbackHit.Lane);
                case WorldEventToC.EventOneofCase.KnockbackPickup:
                    return new KnockbackPickupEvent(
                        actorId:  rec.KnockbackPickup.ActorId,
                        source:   (KnockbackPickupSource)rec.KnockbackPickup.Source,
                        itemKind: rec.KnockbackPickup.ItemKind,
                        position: new Vector2(rec.KnockbackPickup.X, rec.KnockbackPickup.Z),
                        id:       rec.KnockbackPickup.Id,
                        toGauge:  rec.KnockbackPickup.ToGauge,
                        gaugeGain: rec.KnockbackPickup.GaugeGain);
                case WorldEventToC.EventOneofCase.KnockbackBlast:
                    return new KnockbackBlastEvent(
                        shooterId: rec.KnockbackBlast.ShooterId,
                        position:  new Vector2(rec.KnockbackBlast.X, rec.KnockbackBlast.Z),
                        tick:      rec.KnockbackBlast.Tick);
                case WorldEventToC.EventOneofCase.KnockbackSuper:
                    return new KnockbackSuperEvent(
                        userId:    rec.KnockbackSuper.UserId,
                        startTick: rec.KnockbackSuper.StartTick,
                        slamTick:  rec.KnockbackSuper.SlamTick,
                        position:  new Vector2(rec.KnockbackSuper.X, rec.KnockbackSuper.Z),
                        cancelled: rec.KnockbackSuper.Cancelled);
                case WorldEventToC.EventOneofCase.KnockbackShieldBlock:
                    return new KnockbackShieldBlockEvent(
                        blockerId: rec.KnockbackShieldBlock.BlockerId,
                        shooterId: rec.KnockbackShieldBlock.ShooterId,
                        fireTick:  rec.KnockbackShieldBlock.FireTick,
                        lane:      rec.KnockbackShieldBlock.Lane,
                        direction: new Vector2(rec.KnockbackShieldBlock.DirX, rec.KnockbackShieldBlock.DirZ),
                        super:     rec.KnockbackShieldBlock.Super);
                case WorldEventToC.EventOneofCase.SkydiveRespawn:
                    return new SkydiveRespawnEvent(
                        entityId: rec.SkydiveRespawn.EntityId,
                        cause:    (SkydiveRespawnCause)rec.SkydiveRespawn.Cause,
                        padId:    rec.SkydiveRespawn.PadId);
                default:
                    return null;
            }
        }
    }
}
