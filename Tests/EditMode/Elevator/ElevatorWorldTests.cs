using System.Collections.Generic;
using GameFramework.World;
using LOP.Elevator;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class ElevatorWorldTests
    {
        class FakeQuery : GameFramework.Physics.ICollisionQuery
        {
            public GameFramework.Physics.CollisionHit CapsuleCast(Vector3 p1, Vector3 p2, float radius, Vector3 dir, float dist, int mask)
                => GameFramework.Physics.CollisionHit.None;
            public GameFramework.Physics.CollisionHit Raycast(Vector3 origin, Vector3 direction, float distance, int layerMask)
                => GameFramework.Physics.CollisionHit.None;
            public GameFramework.Physics.CollisionHit[] OverlapSphere(Vector3 center, float radius, int layerMask)
                => System.Array.Empty<GameFramework.Physics.CollisionHit>();
        }

        // 물리 질의가 시작되는 순간(SyncTransforms) 문이 어떤 상태였는지 적어 둔다.
        class RecordingBridge : IMotionBridge
        {
            public Collider Door;
            public readonly List<bool> DoorAtSync = new List<bool>();
            public void SyncTransforms() => DoorAtSync.Add(Door.enabled);
            public System.Numerics.Vector3 Depenetrate(Entity e) => System.Numerics.Vector3.Zero;
            public void Separate(Entity e) { }
            public void PushMotion(Entity e) { }
        }

        GameObject _arena;

        [TearDown]
        public void TearDown()
        {
            if (_arena != null) Object.DestroyImmediate(_arena);
        }

        (ElevatorWorld world, RecordingBridge bridge, Collider door0) Make()
        {
            var doors = new ElevatorDoors();
            _arena = ElevatorArena.Fit(new List<GameObject>(), doors);
            var door0 = _arena.transform.Find("Door0").GetComponent<Collider>();
            var bridge = new RecordingBridge { Door = door0 };
            var registry = new EntityRegistry();
            var world = new ElevatorWorld(registry, new WorldEventBuffer(),
                new MovementSystem(new StatsSystem(), new MotionContributionSystem()),
                new AbilitySystem(new ManaSystem()), new StatusEffectSystem(new StatsSystem()),
                new AbilityEffectExecutor(null), new KinematicMoveSystem(new FakeQuery(), ~0), bridge,
                new AbilityActivator(new AbilitySystem(new ManaSystem()), _ => null, registry, new WorldEventBuffer()),
                doors);
            world.GameplayStartTick = 0;
            return (world, bridge, door0);
        }

        [Test]
        public void World_ReplaySameTick_SameDoor()
        {
            var (world, bridge, door) = Make();

            world.Tick(399, 0.02f);
            Assert.That(door.enabled, Is.False);
            world.Tick(400, 0.02f);
            Assert.That(door.enabled, Is.True);
            world.Tick(399, 0.02f);
            Assert.That(door.enabled, Is.False, "되감아 같은 틱을 다시 돌려도 같은 문");
            // 틱마다 SyncTransforms가 두 번(문 세운 직후, 이동 페이즈 앞) 불리고 둘 다 그 틱 문을 본다.
            Assert.That(bridge.DoorAtSync, Is.EqualTo(new[] { false, false, true, true, false, false }));
        }

        [Test]
        public void World_BeforeStart_DoorsClosed()
        {
            var (world, bridge, door) = Make();
            door.enabled = false;
            world.GameplayStartTick = long.MaxValue;
            world.Tick(10, 0.02f);
            Assert.That(door.enabled, Is.True);
        }

        [Test]
        public void CheckStart_DetectsMismatch()
        {
            var (world, _, _) = Make();
            var m = new ElevatorMatch(1); m.AddPlayer("a");
            m.Start(0);
            Assert.IsTrue(world.CheckStart(m));
            var m2 = new ElevatorMatch(1); m2.AddPlayer("a");
            m2.Start(5);
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("시작 틱 불일치"));
            Assert.IsFalse(world.CheckStart(m2));
        }

        [Test]
        public void CharacterSpeed_SetsMoveSpeed()
        {
            var e = new Entity("e");
            ElevatorCharacterSpeed.Apply(e);
            Assert.That(new StatsSystem().GetValue(e.Get<Stats>(), (int)EntityStatType.MoveSpeed), Is.EqualTo(4.8f));
            e.Get<Stats>().BaseStats[(int)EntityStatType.MoveSpeed] = 9f;
            ElevatorCharacterSpeed.Apply(e);
            Assert.That(new StatsSystem().GetValue(e.Get<Stats>(), (int)EntityStatType.MoveSpeed), Is.EqualTo(4.8f));
        }
    }
}
