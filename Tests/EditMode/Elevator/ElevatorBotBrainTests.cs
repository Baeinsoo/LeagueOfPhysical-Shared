using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator.Tests
{
    public class ElevatorBotBrainTests
    {
        const long Start = 100;
        
        // 100틱 시작: 1호기는 100~500 열림(닫힘 500), 2호기는 400~800 열림.
        static ElevatorMatchState Make(int capacity, int players = 2)
        {
            var m = new ElevatorMatch(9);
            for (int i = 0; i < players; i++) m.AddPlayer("b" + i);
            m.Start(Start);
            var s = m.State;
            s.Capacity = capacity;
            s.Cars[0].Floor = 3;
            s.Cars[1].Floor = 5;
            s.Boxes.Clear();
            return s;
        }

        static ElevatorBox AddBox(ElevatorMatchState s, int id, Vector2 pos, int weight, int floor)
        {
            var b = new ElevatorBox { Id = id, Pos = pos, Weight = weight, Floor = floor };
            s.Boxes.Add(b);
            return b;
        }

        static void Hold(ElevatorMatchState s, string who, ElevatorBox b)
        {
            b.Holder = who;
            s.Players[who].CarriedBoxId = b.Id;
        }

        [Test]
        public void SameSeed_SameDecisions()
        {
            List<string> Run(uint seed)
            {
                var s = Make(4);
                Hold(s, "b0", AddBox(s, 1, Vector2.Zero, 5, 3));
                s.Cars[0].Load = 5;
                var brain = new ElevatorBotBrain(seed);
                var log = new List<string>();
                for (long t = 120; t < 420; t++)
                {
                    brain.Think("b0", new Vector2(-5f, 5.5f), t, s, out var mv, out var g);
                    log.Add($"{mv.X:F3},{mv.Y:F3},{g}");
                }
                return log;
            }
            var a = Run(42);
            Assert.AreEqual(a, Run(42));
            Assert.IsTrue(a.Any(x => x.Split(',')[1].StartsWith("-1.0") || x.Split(',')[1].StartsWith("-0.99")), "알아채고 나가는 틱이 있어야 이 비교가 의미가 있다");
        }

        [Test]
        public void EmptyHanded_GoesToBoxForOpenCar()
        {
            var s = Make(10);
            AddBox(s, 1, new Vector2(-8f, 0f), 3, 3);
            AddBox(s, 2, new Vector2(-3.5f, 0f), 5, 4);
            var brain = new ElevatorBotBrain(1);

            brain.Think("b0", new Vector2(-4f, 0f), 150, s, out var mv, out var grab);
            Assert.Less(mv.X, -0.9f, "층이 맞는 먼 짐 쪽으로 간다");
            Assert.IsFalse(grab);

            brain.Think("b0", new Vector2(-7.7f, 0f), 151, s, out mv, out grab);
            Assert.IsTrue(grab);
            brain.Think("b0", new Vector2(-7.7f, 0f), 152, s, out mv, out grab);
            Assert.IsFalse(grab, "한 번 누르면 20틱 쉰다");
            brain.Think("b0", new Vector2(-7.7f, 0f), 171, s, out mv, out grab);
            Assert.IsTrue(grab);
        }

        [Test]
        public void EmptyHanded_IgnoresBoxesWhoseFloorHasNoOpenCar()
        {
            var s = Make(10);
            AddBox(s, 1, new Vector2(-8f, 0f), 3, 4);
            new ElevatorBotBrain(1).Think("b0", new Vector2(-4f, 0f), 150, s, out var mv, out var grab);
            Assert.AreEqual(Vector2.Zero, mv);
            Assert.IsFalse(grab);
        }

        [Test]
        public void Holding_NoOpenCarOfThatFloor_Drops()
        {
            var s = Make(10);
            Hold(s, "b0", AddBox(s, 1, Vector2.Zero, 2, 6));
            new ElevatorBotBrain(1).Think("b0", new Vector2(-4f, 0f), 150, s, out _, out var grab);
            Assert.IsTrue(grab);

            var s2 = Make(10);
            Hold(s2, "b0", AddBox(s2, 1, Vector2.Zero, 2, 3));
            new ElevatorBotBrain(1).Think("b0", new Vector2(-4f, 0f), 150, s2, out _, out grab);
            Assert.IsFalse(grab, "그 층 차가 있으면 놓지 않는다");
        }

        [Test]
        public void LastSecond_DoesNotBoardNewly()
        {
            var s = Make(10);
            Hold(s, "b0", AddBox(s, 1, Vector2.Zero, 2, 3));
            var brain = new ElevatorBotBrain(1);

            brain.Think("b0", new Vector2(-5.3f, 2.6f), 460, s, out var mv, out _);
            Assert.AreEqual(0, ElevatorCycle.TicksToClose(0, 460, Start) - 40);
            Assert.AreEqual(Vector2.Zero, mv, "문 앞(칸 가운데, z 2.6)에서 기다린다");
            brain.Think("b0", new Vector2(-5.3f, 0f), 460, s, out mv, out _);
            Assert.Greater(mv.Y, 0.9f, "문 앞으로는 간다");

            brain.Think("b0", new Vector2(-5.3f, 2.6f), 300, s, out mv, out _);
            Assert.Greater(mv.Y, 0f, "시간이 넉넉하면 탄다");
        }

        [Test]
        public void Overloaded_EventuallyLeavesOrDrops()
        {
            bool EverInside(int cap, Vector2 pos, Func<Vector2, bool> moveOk)
            {
                var s = Make(cap);
                Hold(s, "b0", AddBox(s, 1, Vector2.Zero, 5, 3));
                s.Cars[0].Load = ElevatorLayout.InCar(0, pos) ? 5 : 0;
                var brain = new ElevatorBotBrain(7);
                for (long t = 120; t < 440; t++)
                {
                    brain.Think("b0", pos, t, s, out var mv, out var g);
                    if (g || moveOk(mv)) return true;
                }
                return false;
            }
            // 안: 정원 4 < 짐 5. 문 앞(아래, -z)으로 나간다. 같은 자리·정원 넉넉하면 안 나간다.
            var inside = new Vector2(-5.3f, 5.5f);
            Assert.IsTrue(EverInside(4, inside, mv => mv.Y < 0));
            Assert.IsFalse(EverInside(13, inside, mv => mv.Y < 0));
            // 밖: 내려놓는다. 넉넉하면 놓지 않는다.
            var outside = new Vector2(-5.3f, 2.0f);
            Assert.IsTrue(EverInside(4, outside, mv => false));
            Assert.IsFalse(EverInside(13, outside, mv => false));
        }

        [Test]
        public void Locked_NoMoveNoGrab()
        {
            var s = Make(10);
            AddBox(s, 1, new Vector2(-4f, 0f), 3, 3);
            s.Players["b0"].FreezeUntilTick = 200;
            var brain = new ElevatorBotBrain(1);
            brain.Think("b0", new Vector2(-4f, 0f), 150, s, out var mv, out var grab);
            Assert.AreEqual(Vector2.Zero, mv);
            Assert.IsFalse(grab);
            brain.Think("b0", new Vector2(-4f, 0f), 200, s, out mv, out grab);
            Assert.IsTrue(grab, "비틀이 풀리면 움직인다");
        }

        [TestCase(1u)]
        [TestCase(2u)]
        [TestCase(3u)]
        public void FourBots_FullMatch_ScoresAboveZero(uint seed)
        {
            var (score, _, over) = RunMatch(seed, 7);
            Assert.AreEqual(ElevatorPhase.Over, over);
            Assert.Greater(score, 0);
        }

        // 봇은 정원을 틱마다 3.2%로 알아채서 넘치는 일이 드물다. 정원을 빠듯하게 줄이고 여러 판을 합쳐 본다.
        [Test]
        public void FourBots_TightCapacity_OverloadHappensAtLeastOnce()
        {
            int total = 0;
            for (uint seed = 1; seed <= 8; seed++)
            {
                var (_, overloads, over) = RunMatch(seed, 3);
                Assert.AreEqual(ElevatorPhase.Over, over);
                total += overloads;
            }
            Assert.Greater(total, 0);
        }

        static (int score, int overloads, ElevatorPhase phase) RunMatch(uint seed, int capacity)
        {
            var m = new ElevatorMatch(seed);
            var ids = new[] { "b0", "b1", "b2", "b3" };
            var pos = new Dictionary<string, Vector2>();
            var brains = new Dictionary<string, ElevatorBotBrain>();
            for (int i = 0; i < ids.Length; i++)
            {
                m.AddPlayer(ids[i]);
                pos[ids[i]] = ElevatorLayout.SeatPosition(i);
                brains[ids[i]] = new ElevatorBotBrain(seed * 31u + (uint)i);
            }
            m.Start(Start);
            var s = m.State;
            s.Capacity = capacity;
            int overloads = 0;
            var ej = new List<ElevatorEjection>();

            for (long t = Start; t < Start + ElevatorConfig.MatchTicks + 10 && s.Phase != ElevatorPhase.Over; t++)
            {
                foreach (var id in ids)
                {
                    brains[id].Think(id, pos[id], t, s, out var mv, out var grab);
                    mv = ElevatorRules.ClampMove(mv, s.CarriedWeight(id));
                    if (ElevatorRules.MoveLocked(s.Players[id], pos[id], t, Start)) mv = Vector2.Zero;
                    pos[id] = Step(pos[id], mv * ElevatorConfig.MoveSpeed * ElevatorConfig.TickSeconds, t);
                    if (grab) m.TryGrab(id, pos[id], t);
                }
                ej.Clear();
                m.Tick(t, id => pos[id], ej);
                foreach (var e in ej) pos[e.EntityId] = e.To;
                if (ej.Count > 0) overloads++;
            }

            return (ids.Sum(id => s.Players[id].Score), overloads, s.Phase);
        }

        // 복도·칸 벽으로 자르고, 닫힌 문선(z 4.15)은 못 넘게 한다.
        static Vector2 Step(Vector2 p, Vector2 d, long tick)
        {
            var q = p + d;
            q.X = Math.Max(ElevatorLayout.HallMinX, Math.Min(ElevatorLayout.HallMaxX, q.X));
            int car = ElevatorLayout.Car(0).MinX <= q.X && q.X <= ElevatorLayout.Car(0).MaxX ? 0
                : ElevatorLayout.Car(1).MinX <= q.X && q.X <= ElevatorLayout.Car(1).MaxX ? 1 : -1;
            float maxZ = ElevatorLayout.HallMaxZ;
            if (car >= 0 && !ElevatorCycle.DoorClosed(car, tick, Start)) maxZ = ElevatorLayout.CarMaxZ;
            if (p.Y > ElevatorLayout.DoorLineZ) maxZ = ElevatorLayout.CarMaxZ;
            q.Y = Math.Max(ElevatorLayout.HallMinZ, Math.Min(maxZ, q.Y));
            // 칸 안에 있던 몸이 칸 벽 밖으로 못 나가게
            if (p.Y > ElevatorLayout.DoorLineZ && car < 0) q.X = p.X;
            return q;
        }
    }
}
