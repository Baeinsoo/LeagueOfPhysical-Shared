using GameFramework.World;
using NUnit.Framework;

namespace LOP.Tests
{
    /// <summary>
    /// 대시 중 날갯짓(12-27 사용자 결정): 대시를 끊고 날아오른다. 쓴 칸은 안 돌려주고, 막 시작한 대시는 못 끊는다.
    /// 시험 설정의 대시는 0.2초(10틱)다.
    /// </summary>
    public class FlappyWorldDashCancelTests
    {
        private const float Dt = 0.02f;
        private const int GuardTicks = 6;   // 0.12초

        private static FlappyWorld Make(out Entity bird, float charge = 1.5f)
        {
            var world = FlappyWorldFixture.Create(new FlappyWorldFixture.NeverHit(), out bird);
            world.GameplayStartTick = 0;
            bird.Get<FlappyDash>().Charge = charge;
            if (bird.Get<OneShotReadiness>() == null) { bird.Add(new OneShotReadiness()); }
            return world;
        }

        private static void Step(FlappyWorld world, Entity bird, long tick, bool flap = false, bool dash = false)
        {
            bird.Get<InputBuffer>().Current = new InputCommand { Jump = flap, Dash = dash };
            world.Tick(tick, Dt);
        }

        private static System.Numerics.Vector3 Velocity(Entity bird) => bird.Get<Velocity>().Linear;

        private static bool Dashing(Entity bird) => bird.Get<FlappyDash>().DashRemaining > 0f;

        [Test]
        public void 대시_중_날갯짓하면_대시가_끝나고_평소_속도로_날아오른다()
        {
            var world = Make(out var bird);
            var plain = Make(out var other);
            Step(plain, other, 1, flap: true);

            Step(world, bird, 1, dash: true);
            for (long t = 2; t <= GuardTicks; t++) { Step(world, bird, t); }
            Assert.IsTrue(Dashing(bird), "전제: 대시 중");
            Step(world, bird, GuardTicks + 1, flap: true);

            Assert.IsFalse(Dashing(bird));
            Assert.AreEqual(Velocity(other).Y, Velocity(bird).Y, 1e-4f, "그 틱에 평소 날갯짓과 똑같이 뜬다");
            Assert.AreEqual(Velocity(other).X, Velocity(bird).X, 1e-4f, "전진은 바로 평소 속도");
        }

        [Test]
        public void 막_시작한_대시는_날갯짓으로_안_끊긴다()
        {
            var world = Make(out var bird);
            Step(world, bird, 1, flap: true, dash: true);
            for (long t = 2; t <= GuardTicks; t++)
            {
                Step(world, bird, t, flap: true);
                Assert.IsTrue(Dashing(bird), $"{t}틱");
                Assert.AreEqual(0f, Velocity(bird).Y, 1e-4f, "여전히 수평 직선");
            }
        }

        [Test]
        public void 무시된_날갯짓은_예약되지_않는다()
        {
            var world = Make(out var bird);
            Step(world, bird, 1, dash: true);
            Step(world, bird, 2, flap: true);
            for (long t = 3; t <= GuardTicks + 2; t++) { Step(world, bird, t); }
            Assert.IsTrue(Dashing(bird));
        }

        [Test]
        public void 끊어도_쓴_칸은_안_돌려주고_남은_몫은_그대로다()
        {
            var world = Make(out var bird, charge: 1.5f);
            Step(world, bird, 1, dash: true);
            float left = bird.Get<FlappyDash>().Charge;
            for (long t = 2; t <= GuardTicks; t++) { Step(world, bird, t); }
            float before = bird.Get<FlappyDash>().Charge;
            Step(world, bird, GuardTicks + 1, flap: true);
            Assert.Less(left, 1f);
            Assert.AreEqual(before, bird.Get<FlappyDash>().Charge, 0.01f);
        }

        [Test]
        public void 끊은_다음_틱에_남은_칸으로_바로_다시_대시할_수_있다()
        {
            var world = Make(out var bird, charge: 2f);
            Step(world, bird, 1, dash: true);
            for (long t = 2; t <= GuardTicks; t++) { Step(world, bird, t); }
            Step(world, bird, GuardTicks + 1, flap: true);
            Step(world, bird, GuardTicks + 2, dash: true);
            Assert.IsTrue(Dashing(bird));
        }

        [Test]
        public void 늦은_날갯짓을_살릴지는_그_틱에_대시를_끊을_수_있었나로_정한다()
        {
            var world = Make(out var bird);
            var readiness = bird.Get<OneShotReadiness>();
            Step(world, bird, 1, dash: true);
            for (long t = 2; t <= GuardTicks + 1; t++) { Step(world, bird, t); }
            Assert.IsFalse(readiness.FlapReady(GuardTicks), "못 끊는 동안");
            Assert.IsTrue(Dashing(bird), "전제: 아직 대시 중");
            Assert.IsTrue(readiness.FlapReady(GuardTicks + 1), "끊을 수 있는 틱");
        }

        [Test]
        public void 서버_값으로_되돌린_대시도_같은_틱부터_끊을_수_있다()
        {
            //  남은 시간은 와이어에서 틱 수로 온다 — 매 틱 빼 온 값과 끝자리가 달라도 경계가 한 틱 밀리면 안 된다.
            var world = Make(out var bird);
            Step(world, bird, 1, dash: true);
            for (long t = 2; t <= GuardTicks; t++) { Step(world, bird, t); }
            var dash = bird.Get<FlappyDash>();
            dash.DashRemaining = FlappyTickDuration.RemainingSeconds(FlappyTickDuration.EndTick(dash.DashRemaining, GuardTicks, Dt), GuardTicks, Dt);
            Step(world, bird, GuardTicks + 1, flap: true);
            Assert.IsFalse(Dashing(bird));
        }

        [Test]
        public void 대시를_끊은_날갯짓은_연속_날갯짓에_한_번만_센다()
        {
            var rules = new FlappyMapRulesField();
            rules.Set(chaser: false, manualDash: true, diveCharge: true);
            var world = FlappyWorldFixture.CreateWithCombo(new FlappyWorldFixture.NeverHit(), rules, out var bird);
            world.GameplayStartTick = 0;
            bird.Get<FlappyDash>().DashRemaining = 0.2f;
            for (long t = 1; t <= 5; t++) { Step(world, bird, t, flap: true); }
            Assert.AreEqual(0, bird.Get<FlappyFlapCombo>().Count, "못 끊는 동안의 난타는 안 센다");
            Step(world, bird, 6, flap: true);
            Assert.AreEqual(1, bird.Get<FlappyFlapCombo>().Count);
        }

        [Test]
        public void 결승_뒤에는_날갯짓이_대시를_건드리지_않는다()
        {
            var world = Make(out var bird);
            var finish = bird.Get<FinishState>();
            if (finish == null) { finish = new FinishState(); bird.Add(finish); }
            finish.FinishedTick = 0;
            bird.Get<FlappyDash>().DashRemaining = 0.06f;
            Step(world, bird, 1, flap: true);
            Assert.IsTrue(Dashing(bird));
        }

        //  늦게 온 입력은 도착 뒤 첫 틱에 몰려 켜진다. 누른 순서가 결과를 바꾸므로 그 순서를 지켜야 한다.
        private static void ServerStep(FlappyWorld world, Entity bird, LateOneShotSystem late, long tick, bool flap = false, bool dash = false)
        {
            var buffer = bird.Get<InputBuffer>();
            buffer.LateOneShotWindow = 10;
            buffer.Current = new InputCommand { Jump = flap, Dash = dash };
            late.Resolve(buffer, tick, bird.Get<OneShotReadiness>());
            world.Tick(tick, Dt);
        }

        [Test]
        public void 대시와_그걸_끊은_날갯짓이_함께_늦으면_날아오른_채로_끝난다()
        {
            var world = Make(out var bird);
            var late = new LateOneShotSystem();
            for (long t = 1; t <= 8; t++) { ServerStep(world, bird, late, t); }
            late.Note(bird.Get<InputBuffer>(), 1, jump: false, dash: true, serverTick: 9);
            late.Note(bird.Get<InputBuffer>(), 8, jump: true, dash: false, serverTick: 9);
            float before = bird.Get<FlappyDash>().Charge;
            ServerStep(world, bird, late, 9);

            Assert.IsFalse(Dashing(bird), "나중에 누른 날갯짓이 이긴다");
            Assert.Greater(Velocity(bird).Y, 0f);
            Assert.AreEqual(before - 1f, bird.Get<FlappyDash>().Charge, 0.05f, "쓴 칸은 쓴 것이다");
        }

        [Test]
        public void 막_시작한_대시에_무시됐을_날갯짓은_함께_늦어도_대시를_못_끊는다()
        {
            var world = Make(out var bird);
            var late = new LateOneShotSystem();
            for (long t = 1; t <= 4; t++) { ServerStep(world, bird, late, t); }
            late.Note(bird.Get<InputBuffer>(), 1, jump: false, dash: true, serverTick: 5);
            late.Note(bird.Get<InputBuffer>(), 4, jump: true, dash: false, serverTick: 5);
            ServerStep(world, bird, late, 5);
            Assert.IsTrue(Dashing(bird));
        }

        [TestCase(10, 10, TestName = "끊고_다시_지른_대시가_날갯짓과_함께_늦어도_산다")]
        [TestCase(9, 10, TestName = "끊은_날갯짓이_먼저_오고_다시_지른_대시가_다음_틱에_와도_산다")]
        [TestCase(10, 11, TestName = "둘_다_늦고_대시가_더_늦어도_산다")]
        public void 끊고_바로_다시_지른_대시가_늦어도_산다(int flapArrives, int dashArrives)
        {
            var world = Make(out var bird, charge: 2f);
            var late = new LateOneShotSystem();
            for (long t = 1; t <= dashArrives; t++)
            {
                if (t == flapArrives) { late.Note(bird.Get<InputBuffer>(), 8, jump: true, dash: false, serverTick: t); }
                if (t == dashArrives) { late.Note(bird.Get<InputBuffer>(), 9, jump: false, dash: true, serverTick: t); }
                ServerStep(world, bird, late, t, dash: t == 1);
            }
            Assert.AreEqual(0.2f, bird.Get<FlappyDash>().DashRemaining, 1e-4f, "새 대시가 막 시작했다");
            Assert.Less(bird.Get<FlappyDash>().Charge, 0.5f, "두 칸을 썼다");
        }

        [Test]
        public void 대시_중에_누른_대시는_늦게_와도_안_산다()
        {
            var world = Make(out var bird, charge: 2f);
            var late = new LateOneShotSystem();
            for (long t = 1; t <= 12; t++)
            {
                if (t == 12) { late.Note(bird.Get<InputBuffer>(), 9, jump: false, dash: true, serverTick: t); }
                ServerStep(world, bird, late, t, dash: t == 1);
            }
            Assert.IsFalse(Dashing(bird));
        }

        [TestCase(1, 12, 0, TestName = "대시와_같이_누른_날갯짓은_끊은_게_아니다")]
        [TestCase(3, 12, 0, TestName = "막_시작한_대시에_무시된_날갯짓은_끊은_게_아니다")]
        [TestCase(3, 10, 10, TestName = "도착한_틱에_날갯짓이_있어도_대시_중에_누른_대시는_안_산다")]
        public void 끊지_못한_날갯짓_뒤에_대시_중에_누른_대시는_늦게_와도_안_산다(int ignoredFlap, int arrives, int laterFlap)
        {
            var world = Make(out var bird, charge: 2f);
            var late = new LateOneShotSystem();
            for (long t = 1; t <= arrives; t++)
            {
                if (t == arrives) { late.Note(bird.Get<InputBuffer>(), 9, jump: false, dash: true, serverTick: t); }
                ServerStep(world, bird, late, t, flap: t == ignoredFlap || t == laterFlap, dash: t == 1);
            }
            Assert.IsFalse(Dashing(bird));
            Assert.GreaterOrEqual(bird.Get<FlappyDash>().Charge, 1f, "칸을 쓰지 않았다");
        }

        [Test]
        public void 대시를_끊은_날갯짓이_더_새_날갯짓에_밀려도_다시_지른_대시는_산다()
        {
            var world = Make(out var bird, charge: 2f);
            var late = new LateOneShotSystem();
            for (long t = 1; t <= 10; t++)
            {
                if (t == 10)
                {
                    late.Note(bird.Get<InputBuffer>(), 7, jump: true, dash: false, serverTick: t);
                    late.Note(bird.Get<InputBuffer>(), 8, jump: false, dash: true, serverTick: t);
                    late.Note(bird.Get<InputBuffer>(), 9, jump: true, dash: false, serverTick: t);
                }
                ServerStep(world, bird, late, t, dash: t == 1);
            }
            Assert.AreEqual(0.2f, bird.Get<FlappyDash>().DashRemaining, 1e-4f);
        }

        [Test]
        public void 끊을_수_있을_때_둘을_같이_누르면_끊고_새로_대시한다()
        {
            var world = Make(out var bird, charge: 2f);
            Step(world, bird, 1, dash: true);
            for (long t = 2; t <= GuardTicks; t++) { Step(world, bird, t); }
            Step(world, bird, GuardTicks + 1, flap: true, dash: true);
            Assert.AreEqual(0.2f, bird.Get<FlappyDash>().DashRemaining, 1e-4f);
        }
    }
}
