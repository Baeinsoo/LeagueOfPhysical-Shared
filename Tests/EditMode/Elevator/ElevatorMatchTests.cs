using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator.Tests
{
    public class ElevatorMatchTests
    {
        const long Start = 100;
        static readonly Vector2 InCar0 = new Vector2(-5f, 5.5f);
        static readonly Vector2 Hall = new Vector2(0f, 0f);

        Dictionary<string, Vector2> _pos;
        List<ElevatorEjection> _ej;

        [SetUp] public void SetUp() { _pos = new Dictionary<string, Vector2>(); _ej = new List<ElevatorEjection>(); }

        ElevatorMatch Make(uint seed, int players, bool start = true)
        {
            var m = new ElevatorMatch(seed);
            for (int i = 0; i < players; i++) { string id = "p" + i; m.AddPlayer(id); _pos[id] = Hall; }
            if (start) m.Start(Start);
            return m;
        }

        void Tick(ElevatorMatch m, long tick) { _ej.Clear(); m.Tick(tick, id => _pos[id], _ej); }

        // 바닥 짐을 비우고 시험용 짐 하나를 정확한 자리에 둔다.
        static ElevatorBox PutBox(ElevatorMatch m, int id, Vector2 pos, int weight, int floor)
        {
            var b = new ElevatorBox { Id = id, Pos = pos, Weight = weight, Floor = floor };
            m.State.Boxes.Add(b);
            return b;
        }

        // id의 짐을 들고 칸 0 안에 선다.
        void Carry(ElevatorMatch m, string id, int boxId, int weight, int floor)
        {
            PutBox(m, boxId, new Vector2(0, 0), weight, floor);
            _pos[id] = Hall;
            Assert.IsTrue(m.TryGrab(id, Hall, Start + 10));
            Assert.AreEqual(boxId, m.State.Players[id].CarriedBoxId);
            _pos[id] = InCar0;
        }

        static long Close0 => Start + 400;

        [Test] public void SameSeed_SameBoxesAndFloors()
        {
            var a = Make(7, 4); var b = Make(7, 4);
            Assert.AreEqual(a.State.Cars[0].Floor, b.State.Cars[0].Floor);
            Assert.AreEqual(a.State.Cars[1].Floor, b.State.Cars[1].Floor);
            Assert.AreEqual(a.State.Boxes.Count, b.State.Boxes.Count);
            for (int i = 0; i < a.State.Boxes.Count; i++)
            {
                Assert.AreEqual(a.State.Boxes[i].Pos, b.State.Boxes[i].Pos);
                Assert.AreEqual(a.State.Boxes[i].Weight, b.State.Boxes[i].Weight);
                Assert.AreEqual(a.State.Boxes[i].Floor, b.State.Boxes[i].Floor);
            }
        }

        [Test] public void DifferentSeed_Differs()
        {
            var a = Make(1, 4); var b = Make(2, 4);
            bool differs = false;
            for (int i = 0; i < a.State.Boxes.Count; i++)
                if (a.State.Boxes[i].Pos != b.State.Boxes[i].Pos) differs = true;
            Assert.IsTrue(differs);
        }

        [Test] public void Start_Fills11Boxes_InsideArea_Weights1to5()
        {
            var m = Make(3, 4);
            Assert.AreEqual(ElevatorPhase.Live, m.State.Phase);
            Assert.AreEqual(Start + 4500, m.State.EndTick);
            Assert.AreEqual(11, m.State.Boxes.Count);
            foreach (var b in m.State.Boxes)
            {
                Assert.GreaterOrEqual(b.Pos.X, ElevatorLayout.BoxMinX); Assert.LessOrEqual(b.Pos.X, ElevatorLayout.BoxMaxX);
                Assert.GreaterOrEqual(b.Pos.Y, ElevatorLayout.BoxMinZ); Assert.LessOrEqual(b.Pos.Y, ElevatorLayout.BoxMaxZ);
                Assert.GreaterOrEqual(b.Weight, 1); Assert.LessOrEqual(b.Weight, 5);
                Assert.IsFalse(b.Held);
            }
            Assert.AreEqual(11, m.State.Boxes.Select(b => b.Id).Distinct().Count());
        }

        [Test] public void Start_CarFloorsDiffer_InRange()
        {
            for (uint seed = 0; seed < 60; seed++)
            {
                var m = Make(seed, 2);
                int f0 = m.State.Cars[0].Floor, f1 = m.State.Cars[1].Floor;
                Assert.AreNotEqual(f0, f1, "seed " + seed);
                Assert.That(f0, Is.InRange(2, 7)); Assert.That(f1, Is.InRange(2, 7));
            }
        }

        [Test] public void Capacity_ByPlayerCount()
        {
            foreach (var (n, cap) in new[] { (2, 7), (4, 10), (5, 10), (6, 13), (8, 13) })
                Assert.AreEqual(cap, Make(1, n).State.Capacity, "players " + n);
        }

        [Test] public void Grab_PicksNearestWithinRadius()
        {
            var m = Make(1, 2); m.State.Boxes.Clear();
            PutBox(m, 50, new Vector2(0.9f, 0f), 3, 2);
            PutBox(m, 51, new Vector2(0.3f, 0f), 2, 2);
            PutBox(m, 52, new Vector2(-0.31f, 0f), 4, 2);
            Assert.IsTrue(m.TryGrab("p0", Hall, Start + 5));
            Assert.AreEqual(51, m.State.Players["p0"].CarriedBoxId);
            Assert.AreEqual("p0", m.State.Box(51).Holder);
            Assert.IsTrue(m.State.Box(51).Held);
        }

        [Test] public void Grab_NothingInRadius_False()
        {
            var m = Make(1, 2); m.State.Boxes.Clear();
            PutBox(m, 50, new Vector2(1.5f, 0f), 3, 2);
            int v = m.State.Version;
            Assert.IsFalse(m.TryGrab("p0", Hall, Start + 5));
            Assert.AreEqual(-1, m.State.Players["p0"].CarriedBoxId);
            Assert.AreEqual(v, m.State.Version);
        }

        [Test] public void Grab_WhileHolding_Drops_ZClampedTo3_6()
        {
            var m = Make(1, 2); m.State.Boxes.Clear();
            PutBox(m, 50, Hall, 3, 2);
            Assert.IsTrue(m.TryGrab("p0", Hall, Start + 5));
            Assert.IsTrue(m.TryGrab("p0", new Vector2(1f, 3.9f), Start + 6));
            var b = m.State.Box(50);
            Assert.IsFalse(b.Held);
            Assert.AreEqual(-1, m.State.Players["p0"].CarriedBoxId);
            Assert.AreEqual(1f, b.Pos.X, 1e-5f);
            Assert.AreEqual(3.6f, b.Pos.Y, 1e-5f);
            // 낮은 z는 그대로 놓인다.
            Assert.IsTrue(m.TryGrab("p0", new Vector2(1f, 3.9f), Start + 7));
            Assert.IsTrue(m.TryGrab("p0", new Vector2(2f, 1f), Start + 8));
            Assert.AreEqual(1f, m.State.Box(50).Pos.Y, 1e-5f);
        }

        [Test] public void Grab_WhileFrozen_Ignored()
        {
            var m = Make(1, 2); m.State.Boxes.Clear();
            PutBox(m, 50, Hall, 3, 2);
            m.State.Players["p0"].FreezeUntilTick = Start + 30;
            Assert.IsFalse(m.TryGrab("p0", Hall, Start + 29));
            Assert.IsTrue(m.TryGrab("p0", Hall, Start + 30));
        }

        [Test] public void Grab_InsideClosedCar_Ignored()
        {
            var m = Make(1, 2); m.State.Boxes.Clear();
            PutBox(m, 50, InCar0, 3, 2);
            Assert.IsFalse(m.TryGrab("p0", InCar0, Close0 + 10));   // 닫힘
            Assert.IsTrue(m.TryGrab("p0", InCar0, Start + 10));     // 열림(같은 자리)
        }

        [Test] public void Grab_NotLive_Ignored()
        {
            var m = Make(1, 2, start: false);
            PutBox(m, 50, Hall, 3, 2);
            Assert.IsFalse(m.TryGrab("p0", Hall, Start));
            m.Start(Start);
            m.State.Boxes.Clear(); PutBox(m, 50, Hall, 3, 2);
            Tick(m, Start + 4500);
            Assert.AreEqual(ElevatorPhase.Over, m.State.Phase);
            Assert.IsFalse(m.TryGrab("p0", Hall, Start + 4500));
        }

        [Test] public void Close_MatchingFloor_ScoresWeight_BoxGone()
        {
            var m = Make(1, 2);
            int floor = m.State.Cars[0].Floor;
            Carry(m, "p0", 900, 4, floor);
            Tick(m, Close0);
            var p = m.State.Players["p0"];
            Assert.AreEqual(ElevatorCloseResult.Departed, m.State.Cars[0].LastResult);
            Assert.AreEqual(4, p.Score); Assert.AreEqual(1, p.Delivered);
            Assert.AreEqual(4, p.LastGain); Assert.AreEqual(Close0, p.LastGainTick);
            Assert.AreEqual(-1, p.CarriedBoxId);
            Assert.IsNull(m.State.Box(900));
            Assert.AreEqual(4, m.State.Cars[0].LastScored);
            Assert.AreEqual(Close0, m.State.Cars[0].LastCloseTick);
            Assert.AreEqual(0, _ej.Count);
        }

        [Test] public void Close_WrongFloor_KeepsBox_LastGainZero()
        {
            var m = Make(1, 2);
            int floor = m.State.Cars[0].Floor;
            Carry(m, "p0", 900, 4, floor == 7 ? 6 : floor + 1);
            Tick(m, Close0);
            var p = m.State.Players["p0"];
            Assert.AreEqual(0, p.Score);
            Assert.AreEqual(0, p.LastGain); Assert.AreEqual(Close0, p.LastGainTick);
            Assert.AreEqual(900, p.CarriedBoxId);
            Assert.IsNotNull(m.State.Box(900));
            Assert.AreEqual(ElevatorCloseResult.Departed, m.State.Cars[0].LastResult);
        }

        [Test] public void Close_LoadEqualsCapacity_Departs()
        {
            var m = Make(1, 2);   // 정원 7
            int floor = m.State.Cars[0].Floor;
            Carry(m, "p0", 900, 4, floor);
            Carry(m, "p1", 901, 3, floor);
            Tick(m, Close0);
            Assert.AreEqual(ElevatorCloseResult.Departed, m.State.Cars[0].LastResult);
            Assert.AreEqual(7, m.State.Players["p0"].Score + m.State.Players["p1"].Score);
        }

        [Test] public void Close_Overload_EjectsAllRiders_IncludingEmptyHanded_NoScore_Freeze30()
        {
            var m = Make(1, 3);   // 정원 7
            int floor = m.State.Cars[0].Floor;
            Carry(m, "p0", 900, 4, floor);
            Carry(m, "p1", 901, 4, floor);
            _pos["p2"] = InCar0;  // 빈손
            Tick(m, Close0);
            Assert.AreEqual(ElevatorCloseResult.Overload, m.State.Cars[0].LastResult);
            Assert.AreEqual(3, _ej.Count);
            CollectionAssert.AreEquivalent(new[] { "p0", "p1", "p2" }, _ej.Select(e => e.EntityId).ToArray());
            for (int i = 0; i < 3; i++)
                Assert.AreEqual(ElevatorLayout.EjectPosition(0, i, 3), _ej[i].To);
            foreach (var id in new[] { "p0", "p1", "p2" })
            {
                Assert.AreEqual(0, m.State.Players[id].Score);
                Assert.AreEqual(Close0 + 30, m.State.Players[id].FreezeUntilTick);
            }
            Assert.AreEqual(900, m.State.Players["p0"].CarriedBoxId);   // 짐은 든 채
            Assert.AreEqual(0, m.State.Cars[0].LastScored);
        }

        [Test] public void Close_OnlyRidersCount()
        {
            var m = Make(1, 2);
            int floor = m.State.Cars[0].Floor;
            Carry(m, "p0", 900, 5, floor);
            Carry(m, "p1", 901, 5, floor);
            _pos["p1"] = new Vector2(-5f, 4.15f);   // 문턱선 위 = 밖
            Tick(m, Close0);
            Assert.AreEqual(ElevatorCloseResult.Departed, m.State.Cars[0].LastResult);
            Assert.AreEqual(5, m.State.Players["p0"].Score);
            Assert.AreEqual(0, m.State.Players["p1"].Score);
            Assert.AreEqual(901, m.State.Players["p1"].CarriedBoxId);
        }

        [Test] public void Reopen_NewFloor_DiffersFromOtherCar_TopsUpTo11()
        {
            var m = Make(5, 2);
            m.State.Boxes.RemoveRange(0, 4);
            int v = m.State.Version;
            Tick(m, Start + 600);
            Assert.AreEqual(1, m.State.Cars[0].Cycle);
            Assert.AreNotEqual(m.State.Cars[1].Floor, m.State.Cars[0].Floor);
            Assert.That(m.State.Cars[0].Floor, Is.InRange(2, 7));
            Assert.AreEqual(11, m.State.Boxes.Count(b => !b.Held));
            Assert.AreEqual(ElevatorCloseResult.None, m.State.Cars[0].LastResult);
            Assert.Greater(m.State.Version, v);
        }

        [Test] public void Load_Change_BumpsVersion()
        {
            var m = Make(1, 2);
            Carry(m, "p0", 900, 3, 2);
            int v = m.State.Version;
            Tick(m, Start + 20);
            Assert.AreEqual(3, m.State.Cars[0].Load);
            Assert.AreEqual(v + 1, m.State.Version);
            Tick(m, Start + 21);
            Assert.AreEqual(v + 1, m.State.Version);
            _pos["p0"] = Hall;
            Tick(m, Start + 22);
            Assert.AreEqual(0, m.State.Cars[0].Load);
            Assert.AreEqual(v + 2, m.State.Version);
        }

        [Test] public void Over_At4500()
        {
            var m = Make(1, 2);
            Tick(m, Start + 4499);
            Assert.AreEqual(ElevatorPhase.Live, m.State.Phase);
            Tick(m, Start + 4500);
            Assert.AreEqual(ElevatorPhase.Over, m.State.Phase);
        }

        [Test] public void Placements_Ties()
        {
            var m = Make(1, 3);
            m.State.Players["p0"].Score = 5; m.State.Players["p1"].Score = 3; m.State.Players["p2"].Score = 5;
            var r = m.Placements();
            Assert.AreEqual(new[] { ("p0", 1), ("p2", 1), ("p1", 3) }, r.ToArray());
        }
        [Test] public void Tick_SameTickTwice_ChangesNothing()
        {
            var m = Make(1, 3);
            m.State.Capacity = 4;
            Carry(m, "p0", 900, 3, 2); Carry(m, "p1", 901, 3, 2);
            Tick(m, Close0 - 1);
            Tick(m, Close0);
            Assert.AreEqual(2, _ej.Count);
            int v = m.State.Version; long freeze = m.State.Players["p0"].FreezeUntilTick;
            _pos["p0"] = InCar0; _pos["p1"] = InCar0;
            Tick(m, Close0);
            Tick(m, Close0 - 5);
            Assert.AreEqual(0, _ej.Count);
            Assert.AreEqual(v, m.State.Version);
            Assert.AreEqual(freeze, m.State.Players["p0"].FreezeUntilTick);
        }

        [Test] public void Tick_SkippedCloseTick_StillClosesOnce()
        {
            var m = Make(1, 2);
            Carry(m, "p0", 900, 4, m.State.Cars[0].Floor);
            Tick(m, Close0 - 1);
            Tick(m, Close0 + 2);
            Assert.AreEqual(ElevatorCloseResult.Departed, m.State.Cars[0].LastResult);
            Assert.AreEqual(4, m.State.Players["p0"].Score);
            Assert.AreEqual(Close0, m.State.Cars[0].LastCloseTick);
            Tick(m, Close0 + 3);
            Assert.AreEqual(4, m.State.Players["p0"].Score);
        }

        [Test] public void Grab_Tie_LowerId_AndExactRadiusInclusive()
        {
            var m = Make(1, 2);
            m.State.Boxes.Clear();
            PutBox(m, 52, new Vector2(1f, 0f), 2, 2);
            PutBox(m, 51, new Vector2(-1f, 0f), 2, 2);
            Assert.IsTrue(m.TryGrab("p0", Hall, Start + 10));
            Assert.AreEqual(51, m.State.Players["p0"].CarriedBoxId);

            var m2 = Make(1, 2);
            m2.State.Boxes.Clear();
            PutBox(m2, 60, new Vector2(1.001f, 0f), 2, 2);
            Assert.IsFalse(m2.TryGrab("p0", Hall, Start + 10));
        }

        [Test] public void Car1_CloseAndReopen()
        {
            var m = Make(3, 2);
            var inCar1 = new Vector2(5f, 5.5f);
            m.State.Boxes.Clear();
            PutBox(m, 900, Hall, 3, m.State.Cars[1].Floor);
            Assert.IsTrue(m.TryGrab("p0", Hall, Start + 10));
            _pos["p0"] = inCar1;
            long close1 = Start + 700, open1 = Start + 900;
            Tick(m, close1);
            Assert.AreEqual(ElevatorCloseResult.Departed, m.State.Cars[1].LastResult);
            Assert.AreEqual(3, m.State.Players["p0"].Score);
            Assert.AreEqual(close1, m.State.Cars[1].LastCloseTick);
            Tick(m, open1);
            Assert.AreEqual(1, m.State.Cars[1].Cycle);
            Assert.AreEqual(ElevatorCloseResult.None, m.State.Cars[1].LastResult);
            Assert.AreNotEqual(m.State.Cars[0].Floor, m.State.Cars[1].Floor);
        }

        [Test] public void Overload_EjectedRiders_NotCountedInLoad()
        {
            var m = Make(1, 3);
            m.State.Capacity = 4;
            Carry(m, "p0", 900, 3, 2); Carry(m, "p1", 901, 3, 2);
            Tick(m, Close0 - 1);
            Assert.AreEqual(6, m.State.Cars[0].Load);
            Tick(m, Close0);
            Assert.AreEqual(2, _ej.Count);
            Assert.AreEqual(0, m.State.Cars[0].Load);
        }

        [Test] public void SameSeed_SameFloorsAndBoxes_OverThreeCycles()
        {
            var a = Make(11, 3); var b = Make(11, 3);
            var floorsA = new List<int>();
            for (long t = Start; t <= Start + 1900; t++)
            {
                Tick(a, t); Tick(b, t);
                if ((t - Start) % 100 == 0) { floorsA.Add(a.State.Cars[0].Floor * 10 + a.State.Cars[1].Floor); }
                Assert.AreEqual(a.State.Cars[0].Floor, b.State.Cars[0].Floor);
                Assert.AreEqual(a.State.Cars[1].Floor, b.State.Cars[1].Floor);
            }
            Assert.AreEqual(a.State.Boxes.Select(x => (x.Id, x.Pos, x.Floor, x.Weight)).ToArray(),
                            b.State.Boxes.Select(x => (x.Id, x.Pos, x.Floor, x.Weight)).ToArray());
            Assert.AreEqual(3, a.State.Cars[0].Cycle);
            Assert.Greater(floorsA.Distinct().Count(), 1);
        }

        [Test] public void Rng_KnownVector_Mulberry32()
        {
            var r = new ElevatorRng(0);
            Assert.AreEqual(1144304738u, r.NextU());
            Assert.AreEqual(1416247u, r.NextU());
            Assert.AreEqual(958946056u, r.NextU());
            var r2 = new ElevatorRng(12345);
            Assert.AreEqual(4207900869u, r2.NextU());
        }

        [Test] public void Over_BumpsVersionOnce()
        {
            var m = Make(1, 2);
            Tick(m, Start + 4499);
            int v = m.State.Version;
            Tick(m, Start + 4500);
            Assert.AreEqual(v + 1, m.State.Version);
            Tick(m, Start + 4500);
            Tick(m, Start + 4501);
            Assert.AreEqual(v + 1, m.State.Version);
        }

        [Test] public void Reopen_ReRollsFloor_ForSomeSeed()
        {
            bool changed = false;
            for (uint seed = 1; seed <= 20; seed++)
            {
                var m = Make(seed, 2);
                int before = m.State.Cars[0].Floor;
                Tick(m, Start + 600);
                Assert.AreNotEqual(m.State.Cars[1].Floor, m.State.Cars[0].Floor);
                if (m.State.Cars[0].Floor != before) changed = true;
            }
            Assert.IsTrue(changed);
        }

        [Test] public void Start_OnlyFromWaiting_AddPlayerCapped_ClampNaN()
        {
            var m = Make(1, 2);
            m.Start(5000);
            Assert.AreEqual(Start, m.State.StartTick);
            var big = new ElevatorMatch(1);
            for (int i = 0; i < 8; i++) big.AddPlayer("x" + i);
            Assert.Throws<System.InvalidOperationException>(() => big.AddPlayer("x8"));
            Assert.AreEqual(Vector2.Zero, ElevatorRules.ClampMove(new Vector2(float.NaN, 1f), 0));
            Assert.AreEqual(Vector2.Zero, ElevatorRules.ClampMove(new Vector2(float.PositiveInfinity, 1f), 0));
        }

        [Test] public void LastCycle_AfterLastRealClose_CarDoesNotReopen()
        {
            var m = Make(1, 2);
            for (long t = Start; t <= Start + 4499; t++) Tick(m, t);
            Assert.AreEqual(6, m.State.Cars[0].Cycle);   // 4200의 주기 7은 열리지 않는다
            Assert.AreEqual(6, m.State.Cars[1].Cycle);
        }

        [Test] public void Inactive_DropsBoxAtFeet_Once_AndCannotGrab()
        {
            var m = Make(1, 2);
            Carry(m, "p0", 900, 3, m.State.Cars[0].Floor);
            _pos["p0"] = new Vector2(2f, 3.9f);          // z가 놓기 한도(3.6)를 넘는 자리 — 한도로 자른다
            m.SetActive("p0", false);
            int v = m.State.Version;
            Tick(m, Start + 20);
            Assert.AreEqual(-1, m.State.Players["p0"].CarriedBoxId);
            var box = m.State.Box(900);
            Assert.IsFalse(box.Held);
            Assert.AreEqual(2f, box.Pos.X, 1e-4f);
            Assert.AreEqual(ElevatorLayout.DropMaxZ, box.Pos.Y, 1e-4f);
            Assert.Greater(m.State.Version, v);
            Assert.IsFalse(m.TryGrab("p0", box.Pos, Start + 21));
            m.SetActive("p0", true);
            Assert.IsTrue(m.TryGrab("p0", box.Pos, Start + 22));   // 양성 대조: 돌아오면 다시 든다
        }

        [Test] public void Inactive_InCar_NotRider_NotLoad_NotEjected()
        {
            var m = Make(1, 3);   // 정원 7
            int floor = m.State.Cars[0].Floor;
            Carry(m, "p0", 900, 4, floor);
            Carry(m, "p1", 901, 4, floor);
            _pos["p2"] = InCar0;
            m.SetActive("p1", false);
            Tick(m, Start + 20);
            Assert.AreEqual(-1, m.State.Players["p1"].CarriedBoxId);   // 나간 사람 짐은 바닥으로
            Assert.AreEqual(4, m.State.Cars[0].Load);                  // p0만
            Tick(m, Close0);
            Assert.AreEqual(ElevatorCloseResult.Departed, m.State.Cars[0].LastResult);
            Assert.AreEqual(0, _ej.Count);
            Assert.AreEqual(4, m.State.Players["p0"].Score + m.State.Players["p1"].Score + m.State.Players["p2"].Score);
            Assert.AreEqual(0, m.State.Players["p1"].Score);
        }

        [Test] public void Inactive_InOverloadedCar_NotEjected_ActiveRidersAre()
        {
            var m = Make(1, 3);   // 정원 7
            int floor = m.State.Cars[0].Floor;
            Carry(m, "p0", 900, 4, floor);
            Carry(m, "p1", 901, 4, floor);
            _pos["p2"] = InCar0;   // 나간 빈손 — 초과 때 같이 튕겨 나가면 안 된다
            m.SetActive("p2", false);
            Tick(m, Close0);
            Assert.AreEqual(ElevatorCloseResult.Overload, m.State.Cars[0].LastResult);
            CollectionAssert.AreEquivalent(new[] { "p0", "p1" }, _ej.Select(e => e.EntityId).ToArray());
            Assert.AreEqual(0, m.State.Players["p2"].FreezeUntilTick);
        }
    }
}
