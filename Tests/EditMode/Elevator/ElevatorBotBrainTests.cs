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
            // 문 앞에서 정원을 못 맞추는 짐으로 시드마다 한 번씩 굴린다.
            List<bool> Run()
            {
                var log = new List<bool>();
                for (uint seed = 1; seed <= 40; seed++)
                {
                    var s = Make(4);
                    Hold(s, "b0", AddBox(s, 1, Vector2.Zero, 5, 3));
                    new ElevatorBotBrain(seed, 0.5f).Think("b0", new Vector2(-5.3f, 2.7f), 150, s, out _, out var g);
                    log.Add(g);
                }
                return log;
            }
            var a = Run();
            Assert.AreEqual(a, Run());
            Assert.IsTrue(a.Contains(true) && a.Contains(false), "시드에 따라 갈리는 판정이라야 비교가 의미가 있다");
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
        public void Overloaded_AtDoorFront_NoticesOnce()
        {
            var front = new Vector2(-5.3f, 2.7f);
            // 눈치 빠름(1.0): 문 앞에서 내려놓는다. 정원이 넉넉하면 안 놓는다.
            var s = Make(4); Hold(s, "b0", AddBox(s, 1, Vector2.Zero, 5, 3));
            new ElevatorBotBrain(7, 1.0f).Think("b0", front, 150, s, out _, out var grab);
            Assert.IsTrue(grab);
            var roomy = Make(13); Hold(roomy, "b0", AddBox(roomy, 1, Vector2.Zero, 5, 3));
            new ElevatorBotBrain(7, 1.0f).Think("b0", front, 150, roomy, out var mv, out grab);
            Assert.IsFalse(grab);
            Assert.Greater(mv.Y, 0f);
            // 눈치 없음(0): 알아채지 못하고 탄다.
            var blind = Make(4); Hold(blind, "b0", AddBox(blind, 1, Vector2.Zero, 5, 3));
            var brain = new ElevatorBotBrain(7, 0f);
            for (long t = 150; t < 160; t++)
            {
                brain.Think("b0", front, t, blind, out mv, out grab);
                Assert.IsFalse(grab);
            }
            Assert.Greater(mv.Y, 0f);
        }

        [Test]
        public void Overloaded_FarFromDoor_DoesNotRollYet()
        {
            var s = Make(4); Hold(s, "b0", AddBox(s, 1, Vector2.Zero, 5, 3));
            var brain = new ElevatorBotBrain(7, 1.0f);
            for (long t = 120; t < 300; t++)
            {
                brain.Think("b0", new Vector2(-5.3f, 0f), t, s, out _, out var grab);
                Assert.IsFalse(grab, "걸어오는 동안엔 눈치를 보지 않는다");
            }
        }

        [Test]
        public void TwoBoxesClose_NearerWrongFloor_BotEndsUpHoldingTheRightOne()
        {
            var m = new ElevatorMatch(9);
            m.AddPlayer("b0"); m.AddPlayer("b1");
            m.Start(Start);
            var s = m.State;
            s.Capacity = 13; s.Cars[0].Floor = 3; s.Cars[1].Floor = 5;
            s.Boxes.Clear();
            var right = AddBox(s, 1, new Vector2(-4.0f, 0f), 3, 3);
            AddBox(s, 2, new Vector2(-3.7f, 0f), 3, 6);   // 안 열린 층: 목표 아님, 더 가깝다
            var pos = new Vector2(-3.6f, 0f);
            var brain = new ElevatorBotBrain(1);
            for (long t = 110; t < 300 && s.Players["b0"].CarriedBoxId < 0; t++)
            {
                brain.Think("b0", pos, t, s, out var mv, out var grab);
                pos += mv * ElevatorConfig.MoveSpeed * ElevatorConfig.TickSeconds;
                if (grab) m.TryGrab("b0", pos, t);
            }
            Assert.AreEqual(1, s.Players["b0"].CarriedBoxId);
        }

        [Test]
        public void DroppedRejectedBox_NotRePickedWithinExpiry()
        {
            var s = Make(4);
            var box = AddBox(s, 1, new Vector2(-5.3f, 2.7f), 5, 3);
            Hold(s, "b0", box);
            var brain = new ElevatorBotBrain(7, 1.0f);
            var front = new Vector2(-5.3f, 2.7f);
            brain.Think("b0", front, 150, s, out _, out var grab);
            Assert.IsTrue(grab, "정원 초과를 알아채 내려놓는다");
            box.Holder = ""; s.Players["b0"].CarriedBoxId = -1;
            for (long t = 151; t < 150 + 300; t += 10)
            {
                brain.Think("b0", front, t, s, out _, out grab);
                Assert.IsFalse(grab, "내려놓은 짐을 바로 다시 줍지 않는다 t=" + t);
            }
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
            var (score, _, over) = RunMatch(seed, 7, 0.8f);
            Assert.AreEqual(ElevatorPhase.Over, over);
            Assert.Greater(score, 0);
        }

        [Test]
        public void FourBots_DefaultSkill_OverloadsOnMostSeeds()
        {
            int seedsWith = 0; const int N = 20;
            for (uint seed = 1; seed <= N; seed++)
                if (RunMatch(seed, 7, 0.8f).overloads > 0) seedsWith++;
            Assert.GreaterOrEqual(seedsWith, N * 6 / 10, "봇이 정원 초과를 자주 내야 한다: " + seedsWith + "/" + N);
        }

        [Test]
        public void FourBots_FullSkill_OverloadsOnlyFromSimultaneousArrivals()
        {
            int def = 0, sharp = 0;
            for (uint seed = 1; seed <= 20; seed++)
            {
                def += RunMatch(seed, 7, 0.8f).overloads;
                sharp += RunMatch(seed, 7, 1.0f).overloads;
            }
            Assert.Less(sharp, def);
        }

        static (int score, int overloads, ElevatorPhase phase) RunMatch(uint seed, int capacity, float notice = 0.8f)
        {
            var m = new ElevatorMatch(seed);
            var ids = new[] { "b0", "b1", "b2", "b3" };
            var pos = new Dictionary<string, Vector2>();
            var brains = new Dictionary<string, ElevatorBotBrain>();
            for (int i = 0; i < ids.Length; i++)
            {
                m.AddPlayer(ids[i]);
                pos[ids[i]] = ElevatorLayout.SeatPosition(i);
                brains[ids[i]] = new ElevatorBotBrain(seed * 31u + (uint)i, notice);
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
