using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using GameFramework.World;

namespace LOP.Tests
{
    public class WorldEventWireTests
    {
        // 매퍼가 모르는 WorldEvent — null 반환 검증용(테스트 로컬 더미)
        private sealed record UnmappedEvent : WorldEvent;

        [Test]
        public void ToWire_Damage_MapsToOneofAndFields()
        {
            var wire = WorldEventWire.ToWire(new DamageDealtEvent("t1", "a1", 30, isCritical: true, isDodged: false));
            Assert.That(wire.EventCase, Is.EqualTo(WorldEventToC.EventOneofCase.Damage));
            Assert.That(wire.Damage.TargetId, Is.EqualTo("t1"));
            Assert.That(wire.Damage.AttackerId, Is.EqualTo("a1"));
            Assert.That(wire.Damage.Damage, Is.EqualTo(30));
            Assert.That(wire.Damage.IsCritical, Is.True);
            Assert.That(wire.Damage.IsDodged, Is.False);
        }

        [Test]
        public void ToWire_Ability_MapsToOneofAndFields()
        {
            var wire = WorldEventWire.ToWire(new AbilityActivatedEvent("e1", 42));
            Assert.That(wire.EventCase, Is.EqualTo(WorldEventToC.EventOneofCase.AbilityActivated));
            Assert.That(wire.AbilityActivated.EntityId, Is.EqualTo("e1"));
            Assert.That(wire.AbilityActivated.AbilityId, Is.EqualTo(42));
        }

        [Test]
        public void ToWire_UnmappedEvent_ReturnsNull()
        {
            Assert.That(WorldEventWire.ToWire(new UnmappedEvent()), Is.Null);
        }

        [Test]
        public void FromWire_Damage_RoundTrips()
        {
            var wire = WorldEventWire.ToWire(new DamageDealtEvent("t1", "a1", 30, true, false));
            var e = (DamageDealtEvent)WorldEventWire.FromWire(wire);
            Assert.That(e.targetId, Is.EqualTo("t1"));
            Assert.That(e.attackerId, Is.EqualTo("a1"));
            Assert.That(e.amount, Is.EqualTo(30));
            Assert.That(e.isCritical, Is.True);
            Assert.That(e.isDodged, Is.False);
        }

        [Test]
        public void FromWire_Ability_RoundTrips()
        {
            var wire = WorldEventWire.ToWire(new AbilityActivatedEvent("e1", 42));
            var e = (AbilityActivatedEvent)WorldEventWire.FromWire(wire);
            Assert.That(e.entityId, Is.EqualTo("e1"));
            Assert.That(e.abilityId, Is.EqualTo(42));
        }

        [Test]
        public void FromWire_EmptyOneof_ReturnsNull()
        {
            Assert.That(WorldEventWire.FromWire(new WorldEventToC()), Is.Null);
        }

        [Test]
        public void 적중_사건은_와이어를_왕복해도_그대로다()
        {
            var original = new ArcheryTargetHitEvent("e7", 1234L, 4);
            var restored = (ArcheryTargetHitEvent)WorldEventWire.FromWire(WorldEventWire.ToWire(original));

            Assert.AreEqual(original.shooterId, restored.shooterId);
            Assert.AreEqual(original.fireTick,  restored.fireTick);
            Assert.AreEqual(original.points,    restored.points);
        }

        [Test]
        public void 적중_사건의_표적_자리와_사격_금지가_와이어를_왕복한다()
        {
            var sent = new ArcheryTargetHitEvent("e7", 1200, -3, waveIndex: 5, slotIndex: 2, hitTick: 1234, stunUntilTick: 1309);
            var back = (ArcheryTargetHitEvent)WorldEventWire.FromWire(WorldEventWire.ToWire(sent));
            Assert.AreEqual(sent, back);   // record라 값으로 비교된다
        }

        [Test]
        public void 적중_사건의_기본값도_와이어를_왕복한다()
        {
            var sent = new ArcheryTargetHitEvent("e1", 10, 2);
            var back = (ArcheryTargetHitEvent)WorldEventWire.FromWire(WorldEventWire.ToWire(sent));
            Assert.AreEqual(sent, back);
        }

        [Test]
        public void 라운드_결과는_와이어를_왕복해도_같다()
        {
            var placements = new List<ArcheryRoundPlacement>
            {
                new ArcheryRoundPlacement("e1", true, new Vector2(0.03f, -0.01f), 0.0316f, 0, 6),
                new ArcheryRoundPlacement("e2", false, Vector2.zero, 0f, 1, 0),
            };
            var wire = WorldEventWire.ToWire(new ArcheryRoundResultEvent(11, 2, placements));
            var back = (ArcheryRoundResultEvent)WorldEventWire.FromWire(wire);

            Assert.AreEqual(11, back.roundIndex);
            Assert.AreEqual(2, back.multiplier);
            Assert.AreEqual(2, back.placements.Count);
            Assert.AreEqual("e1", back.placements[0].ShooterId);
            Assert.IsTrue(back.placements[0].Hit);
            Assert.AreEqual(0.03f, back.placements[0].FaceOffset.x, 1e-6f);
            Assert.AreEqual(-0.01f, back.placements[0].FaceOffset.y, 1e-6f);
            Assert.AreEqual(0.0316f, back.placements[0].Distance, 1e-6f);
            Assert.AreEqual(6, back.placements[0].Points);
            Assert.IsFalse(back.placements[1].Hit);
            Assert.AreEqual(1, back.placements[1].Rank);
        }

        [Test]
        public void 넉백_터짐_사건은_와이어를_왕복한다()
        {
            var wire = WorldEventWire.ToWire(new KnockbackBlastEvent("e1", new Vector2(3.5f, -2f), 321));
            Assert.AreEqual(WorldEventToC.EventOneofCase.KnockbackBlast, wire.EventCase);
            var back = (KnockbackBlastEvent)WorldEventWire.FromWire(wire);

            Assert.AreEqual("e1", back.shooterId);
            Assert.AreEqual(3.5f, back.position.x, 1e-6f);
            Assert.AreEqual(-2f, back.position.y, 1e-6f);
            Assert.AreEqual(321, back.tick);
        }

        [Test]
        public void 넉백_맞음_사건은_탄_방향을_싣는다()
        {
            var wire = WorldEventWire.ToWire(new KnockbackHitEvent("s", 40, "v", new Vector2(0.6f, -0.8f)));
            var back = (KnockbackHitEvent)WorldEventWire.FromWire(wire);
            Assert.AreEqual("s", back.shooterId);
            Assert.AreEqual(40, back.fireTick);
            Assert.AreEqual("v", back.victimId);
            Assert.AreEqual(0.6f, back.direction.x, 1e-6f);
            Assert.AreEqual(-0.8f, back.direction.y, 1e-6f);
        }

        [Test]
        public void 넉백_줍기_사건은_와이어를_왕복한다()
        {
            var wire = WorldEventWire.ToWire(new KnockbackPickupEvent("p", KnockbackPickupSource.Item, 4, new Vector2(1.5f, -3f), 77));
            Assert.AreEqual(WorldEventToC.EventOneofCase.KnockbackPickup, wire.EventCase);
            var back = (KnockbackPickupEvent)WorldEventWire.FromWire(wire);
            Assert.AreEqual("p", back.actorId);
            Assert.AreEqual(KnockbackPickupSource.Item, back.source);
            Assert.AreEqual(4, back.itemKind);
            Assert.AreEqual(1.5f, back.position.x, 1e-6f);
            Assert.AreEqual(-3f, back.position.y, 1e-6f);
            Assert.AreEqual(77, back.id);
        }

        [Test]
        public void 넉백_필살기_사건은_와이어를_왕복한다()
        {
            var wire = WorldEventWire.ToWire(new KnockbackSuperEvent("e2", 100, 115, new Vector2(-4f, 6.5f), true));
            Assert.AreEqual(WorldEventToC.EventOneofCase.KnockbackSuper, wire.EventCase);
            var back = (KnockbackSuperEvent)WorldEventWire.FromWire(wire);

            Assert.AreEqual("e2", back.userId);
            Assert.AreEqual(100, back.startTick);
            Assert.AreEqual(115, back.slamTick);
            Assert.AreEqual(-4f, back.position.x, 1e-6f);
            Assert.AreEqual(6.5f, back.position.y, 1e-6f);
            Assert.IsTrue(back.cancelled);
        }

        [Test]
        public void 넉백_탄_사거리는_와이어를_왕복한다()
        {
            var wire = WorldEventWire.ToWire(new KnockbackShotFiredEvent("e3", 50, Vector2.zero, Vector2.up, false, 15f));
            var back = (KnockbackShotFiredEvent)WorldEventWire.FromWire(wire);
            Assert.AreEqual(15f, back.range, 1e-6f);
            var big = new KnockbackShotFiredEvent("e3", 50, Vector2.zero, Vector2.up, glove: 2);
            Assert.AreEqual(big, WorldEventWire.FromWire(WorldEventWire.ToWire(big)));
        }

        [Test]
        public void ShieldBlockAndPickupToGauge_RoundTrip()
        {
            var block = (KnockbackShieldBlockEvent)WorldEventWire.FromWire(
                WorldEventWire.ToWire(new KnockbackShieldBlockEvent("b", "a", 12, 2, new Vector2(0.6f, 0.8f), true)));
            Assert.AreEqual(("b", "a", 12L, 2, true), (block.blockerId, block.shooterId, block.fireTick, block.lane, block.super));
            Assert.AreEqual(0.8f, block.direction.y, 1e-6f);
            var pick = (KnockbackPickupEvent)WorldEventWire.FromWire(
                WorldEventWire.ToWire(new KnockbackPickupEvent("a", KnockbackPickupSource.Item, 1, Vector2.zero, 3, true)));
            Assert.IsTrue(pick.toGauge);
        }

        [Test]
        public void PickupGaugeGain_RoundTrips()
        {
            var pick = (KnockbackPickupEvent)WorldEventWire.FromWire(
                WorldEventWire.ToWire(new KnockbackPickupEvent("a", KnockbackPickupSource.Item, 1, Vector2.zero, 3, true, 9)));
            Assert.AreEqual(9, pick.gaugeGain, "게이지가 실제로 오른 양(100 근처면 15보다 작다)");
        }

        [Test]
        public void ShotAndHit_LaneRoundTrips()
        {
            var shot = (KnockbackShotFiredEvent)WorldEventWire.FromWire(
                WorldEventWire.ToWire(new KnockbackShotFiredEvent("e3", 50, Vector2.zero, Vector2.up, false, 0f, 2)));
            Assert.AreEqual(2, shot.lane);
            Assert.AreEqual(0, shot.pressedTick);
            var late = (KnockbackShotFiredEvent)WorldEventWire.FromWire(
                WorldEventWire.ToWire(new KnockbackShotFiredEvent("e3", 50, Vector2.zero, Vector2.up, false, 0f, 2, 45)));
            Assert.AreEqual(45, late.pressedTick);
            var hit = (KnockbackHitEvent)WorldEventWire.FromWire(
                WorldEventWire.ToWire(new KnockbackHitEvent("s", 40, "v", Vector2.right, 1)));
            Assert.AreEqual(1, hit.lane);
        }
    }
}
