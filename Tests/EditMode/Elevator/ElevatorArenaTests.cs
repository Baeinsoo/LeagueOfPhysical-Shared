using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace LOP.Elevator.Tests
{
    public class ElevatorArenaTests
    {
        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
        }

        GameObject Build(ElevatorDoors doors, List<GameObject> roots = null)
        {
            roots = roots ?? new List<GameObject>();
            var arena = ElevatorArena.Fit(roots, doors);
            if (!_made.Contains(arena)) _made.Add(arena);
            return arena;
        }

        [Test]
        public void Fit_BuildsDoorsAndWalls_Once()
        {
            var doors = new ElevatorDoors();
            Assert.That(doors.Bound, Is.False);
            var roots = new List<GameObject>();
            var first = Build(doors, roots);
            roots.Add(first);
            var second = ElevatorArena.Fit(roots, doors);

            Assert.That(second, Is.SameAs(first), "이미 있으면 새로 짓지 않는다");
            Assert.That(doors.Bound, Is.True);
            Assert.That(first.transform.Find("Door0"), Is.Not.Null);
            Assert.That(first.transform.Find("Door1"), Is.Not.Null);
            // 바깥 3 + 위 3 + 칸마다 (옆 2 + 뒤 1 + 문 1) × 2
            Assert.That(first.GetComponentsInChildren<BoxCollider>().Length, Is.EqualTo(14));
        }

        [Test]
        public void Doors_Pose_FollowsCycle()
        {
            var doors = new ElevatorDoors();
            var arena = Build(doors);
            var d0 = arena.transform.Find("Door0").GetComponent<BoxCollider>();

            doors.Pose(0, 100);
            Assert.That(d0.enabled, Is.True, "판 전에는 닫힘");
            doors.Pose(100 + 399, 100);
            Assert.That(d0.enabled, Is.False, "열림");
            doors.Pose(100 + 400, 100);
            Assert.That(d0.enabled, Is.True, "닫힘");
            doors.Pose(100 + 600, 100);
            Assert.That(d0.enabled, Is.False, "다음 주기 열림");
        }

        [Test]
        public void Pose_BeforeBind_DoesNothing()
        {
            Assert.DoesNotThrow(() => new ElevatorDoors().Pose(10, 0));
        }

        // 문 앞(z 3.0)에서 칸 쪽으로 캡슐을 쓸어 본다.
        static bool Sweep()
        {
            Physics.SyncTransforms();
            var from = new Vector3(-5f, 0.5f, 3.0f);
            return Physics.CapsuleCast(from, from + Vector3.up * 0.5f, 0.35f, Vector3.forward, 2f);
        }

        [Test]
        public void ClosedDoor_BlocksSweep()
        {
            var doors = new ElevatorDoors();
            Build(doors);

            doors.Pose(450, 0);
            Assert.That(Sweep(), Is.True, "닫힌 틱엔 막힌다");
            doors.Pose(10, 0);
            Assert.That(Sweep(), Is.False, "열린 틱엔 통과");
            doors.Pose(1050, 0);
            Assert.That(Sweep(), Is.True, "다시 닫힘");
        }
    }
}
