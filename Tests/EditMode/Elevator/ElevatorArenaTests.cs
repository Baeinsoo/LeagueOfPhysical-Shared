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

            d0.enabled = false;
            doors.Pose(0, 100);
            Assert.That(d0.enabled, Is.True, "판 전에는 닫힘(열려 있던 문도 닫는다)");
            doors.Pose(100 + 399, 100);
            Assert.That(d0.enabled, Is.False, "열림");
            doors.Pose(0, 100);
            Assert.That(d0.enabled, Is.True);
            doors.Pose(100 + 399, 100);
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

        // ---- 벽·문 위치 (min/max가 뒤바뀌면 빨강) ----

        static bool Cast(Vector3 from, Vector3 dir, float dist)
        {
            Physics.SyncTransforms();
            return Physics.CapsuleCast(from, from + Vector3.up * 0.5f, 0.2f, dir, dist);
        }

        [Test]
        public void OuterWalls_BlockSweeps()
        {
            Build(new ElevatorDoors());
            Assert.That(Cast(new Vector3(0f, 0.3f, -3.0f), Vector3.back, 2f), Is.True, "남쪽");
            Assert.That(Cast(new Vector3(-11f, 0.3f, 0f), Vector3.left, 2f), Is.True, "서쪽");
            Assert.That(Cast(new Vector3(11f, 0.3f, 0f), Vector3.right, 2f), Is.True, "동쪽");
            Assert.That(Cast(new Vector3(-10f, 0.3f, 3f), Vector3.forward, 2f), Is.True, "위 벽 왼쪽");
            Assert.That(Cast(new Vector3(0f, 0.3f, 3f), Vector3.forward, 2f), Is.True, "위 벽 가운데");
            Assert.That(Cast(new Vector3(10f, 0.3f, 3f), Vector3.forward, 2f), Is.True, "위 벽 오른쪽");
            // 안쪽에서는 막히지 않는다(벽이 바깥쪽에 붙었다)
            Assert.That(Cast(new Vector3(0f, 0.3f, -3.0f), Vector3.forward, 2f), Is.False);
        }

        [Test]
        public void CarWalls_BlockFromInsideAndLeaveTheInteriorFree()
        {
            var doors = new ElevatorDoors();
            Build(doors);
            for (int car = 0; car < 2; car++)
            {
                var r = ElevatorLayout.Car(car);
                float cx = r.CenterX;
                Assert.That(Cast(new Vector3(cx, 0.3f, 5.5f), Vector3.forward, 2f), Is.True, "뒷벽 " + car);
                Assert.That(Cast(new Vector3(cx, 0.3f, 5.5f), Vector3.left, 4f), Is.True, "왼쪽 옆벽 " + car);
                Assert.That(Cast(new Vector3(cx, 0.3f, 5.5f), Vector3.right, 4f), Is.True, "오른쪽 옆벽 " + car);
                // 칸 안쪽 폭은 그대로 걸을 수 있다
                Assert.That(Cast(new Vector3(r.MinX + 0.5f, 0.3f, 5.0f), Vector3.right, r.MaxX - r.MinX - 1.0f), Is.False, "안쪽 폭 " + car);
            }
        }

        [Test]
        public void Car1Door_ClosedBlocksOpenPasses()
        {
            var doors = new ElevatorDoors();
            Build(doors);
            // 2호기: 시작 300틱 뒤 도착. tick 300+100 열림, 300+450 닫힘.
            doors.Pose(400, 0);
            Assert.That(Cast(new Vector3(5.3f, 0.3f, 3f), Vector3.forward, 2f), Is.False, "열림");
            doors.Pose(750, 0);
            Assert.That(Cast(new Vector3(5.3f, 0.3f, 3f), Vector3.forward, 2f), Is.True, "닫힘");
            Assert.That(Cast(new Vector3(-5.3f, 0.3f, 3f), Vector3.forward, 2f), Is.False, "1호기 문은 따로(750에 열림)");
        }

        // ---- 문턱선: 닫히는 문에 겹친 몸은 어느 쪽으로 풀려나는가 ----

        CapsuleCollider Body(float x, float z)
        {
            var go = new GameObject("body");
            _made.Add(go);
            go.transform.position = new Vector3(x, 0f, z);
            var c = go.AddComponent<CapsuleCollider>();
            c.radius = 0.35f; c.height = 1.5f; c.center = new Vector3(0f, 0.75f, 0f);
            return c;
        }

        UnityEngine.Vector3 LastPush;
        float Resolve(CapsuleCollider body)
        {
            Physics.SyncTransforms();
            var push = GameFramework.Physics.KinematicDepenetration.ComputePushOut(body, body.transform.position, body.transform.rotation, ~0);
            LastPush = push;
            return push.z;
        }

        [TestCase(-5.3f, 4.14f, false)]
        [TestCase(-5.3f, 4.16f, true)]
        [TestCase(5.3f, 4.14f, false)]
        [TestCase(5.3f, 4.16f, true)]
        // 문틀에 닿을 만큼 붙은 몸(벽 때문에 중심이 문틀에서 0.35 m 안으로는 못 들어온다)도 한쪽으로만 풀린다
        [TestCase(-7.34f, 4.14f, false)]
        [TestCase(-7.34f, 4.16f, true)]
        [TestCase(-3.26f, 4.14f, false)]
        [TestCase(-3.26f, 4.16f, true)]
        public void ClosedDoor_Overlap_ResolvesToOneSideByDoorLine(float x, float z, bool rider)
        {
            var doors = new ElevatorDoors();
            Build(doors);
            doors.Pose(450, 0);  // 1호기 닫힘
            doors.Pose(750, 0);  // 둘 다 닫힘이 되는 틱을 쓰기 위해 아래에서 직접 켠다
            foreach (var d in Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
                if (d.name.StartsWith("Door")) d.enabled = true;
            var body = Body(x, z);
            float push = Resolve(body);
            float endZ = z + push;
            if (rider) Assert.That(endZ, Is.GreaterThanOrEqualTo(4.65f - 0.02f), $"탄 사람 z={endZ} push={LastPush}");
            else Assert.That(endZ, Is.LessThanOrEqualTo(3.65f + 0.02f), $"밖 z={endZ} push={LastPush}");
        }
    }
}
