using GameFramework.World;
using NUnit.Framework;

namespace LOP.Tests
{
    public class StaminaSystemTests
    {
        const float Tolerance = 1e-3f;

        static SkydiveConfig Config()
            => new SkydiveConfig(
                spreadFallSpeed: 60f, diveFallSpeed: 90f, glideFallSpeed: 6f,
                spreadMoveSpeed: 12f, diveMoveSpeed: 9f, glideMoveSpeed: 14f,
                spreadTurnAccel: 22f, diveTurnAccel: 6f, glideTurnAccel: 18f,
                fallApproach: 29f, postureRate: 4f,
                bodyRadius: 0.4f, bodyHeight: 1.8f, groundY: 0f,
                staminaMax: 100f, glideDrain: 20f, groundRecover: 40f, emergencyGlideTime: 1f,
                groundMoveSpeed: 4f, groundAccel: 100f, jumpPower: 11f, poseClearance: 5f, fallBrake: 150f,
                glideWindLag: 0.2f, spreadWindLag: 2.06f, diveWindLag: 3.1f,
                landingLethalSpeed: 15f,
                restitution: 0.35f);

        static Entity Diver(float stamina, bool gliding)
        {
            var e = new Entity("diver-1");
            e.Add(new Posture { Axis = 0f, Gliding = gliding });
            e.Add(new Stamina { Current = stamina });
            return e;
        }

        [Test]
        public void 패러세일을_켜면_줄어든다()
        {
            var e = Diver(100f, gliding: true);

            new StaminaSystem().Tick(e, 0.5f, Config(), grounded: false);

            Assert.AreEqual(90f, e.Get<Stamina>().Current, Tolerance);   // 20/s × 0.5s
        }

        [Test]
        public void 자유낙하는_공짜다()
        {
            var e = Diver(100f, gliding: false);

            new StaminaSystem().Tick(e, 1f, Config(), grounded: false);

            Assert.AreEqual(100f, e.Get<Stamina>().Current, Tolerance);
        }

        [Test]
        public void 공중에서는_회복되지_않는다()
        {
            var e = Diver(10f, gliding: false);

            new StaminaSystem().Tick(e, 1f, Config(), grounded: false);

            Assert.AreEqual(10f, e.Get<Stamina>().Current, Tolerance);
        }

        [Test]
        public void 발_딛고_있으면_회복된다()
        {
            var e = Diver(10f, gliding: false);

            new StaminaSystem().Tick(e, 0.5f, Config(), grounded: true);

            Assert.AreEqual(30f, e.Get<Stamina>().Current, Tolerance);   // 40/s × 0.5s
        }

        [Test]
        public void 다_떨어지면_패러세일이_저절로_접힌다()
        {
            var e = Diver(5f, gliding: true);

            new StaminaSystem().Tick(e, 1f, Config(), grounded: false);

            Assert.AreEqual(0f, e.Get<Stamina>().Current, Tolerance);
            Assert.IsFalse(e.Get<Posture>().Gliding, "잔고가 0이면 접혀야 한다");
        }

        [Test]
        public void 잔고가_0이어도_마지막_펼침이_한_번_허용된다()
        {
            var e = Diver(0f, gliding: false);
            var sys = new StaminaSystem();

            Assert.IsTrue(sys.TryStartGlide(e, Config()), "첫 비상 펼침은 허용된다");
            Assert.IsTrue(e.Get<Posture>().Gliding);

            // 비상 시간이 끝나면 접힌다
            sys.Tick(e, 1.1f, Config(), grounded: false);
            Assert.IsFalse(e.Get<Posture>().Gliding);

            Assert.IsFalse(sys.TryStartGlide(e, Config()), "두 번째는 허용되지 않는다");
        }

        [Test]
        public void 잔고가_있으면_비상_횟수를_쓰지_않는다()
        {
            var e = Diver(50f, gliding: false);
            var sys = new StaminaSystem();

            Assert.IsTrue(sys.TryStartGlide(e, Config()));

            Assert.IsFalse(e.Get<Stamina>().EmergencyUsed, "잔고로 폈으면 비상 횟수는 그대로다");
        }

        //  왕눈처럼 바닥나면 탈진, 땅에서 다 찰 때까지 유지된다(고리가 그동안 빨강으로 찬다).
        [Test]
        public void 바닥나면_탈진_일정량_찰_때까지_못_편다()
        {
            //  젤다처럼 바닥나면 못 펴지만, 젤다와 달리 다 찰 때까지 기다리지 않고 일정량(30%)이 차면 바로 편다.
            var e = Diver(10f, gliding: true);
            var sys = new StaminaSystem();

            sys.Tick(e, 0.4f, Config(), grounded: false);
            Assert.IsFalse(e.Get<Stamina>().Exhausted, "아직 2 남았다");
            sys.Tick(e, 0.2f, Config(), grounded: false);
            Assert.IsTrue(e.Get<Stamina>().Exhausted, "바닥");

            sys.Tick(e, 0.5f, Config(), grounded: true);
            Assert.AreEqual(20f, e.Get<Stamina>().Current, Tolerance);
            Assert.IsTrue(e.Get<Stamina>().Exhausted, "20 — 아직 30%가 안 찼다");
            Assert.IsFalse(sys.TryStartGlide(e, Config()), "탈진 중엔 잔고가 있어도 못 편다");
            Assert.IsFalse(e.Get<Posture>().Gliding);

            sys.Tick(e, 0.3f, Config(), grounded: true);
            Assert.AreEqual(32f, e.Get<Stamina>().Current, Tolerance);
            Assert.IsFalse(e.Get<Stamina>().Exhausted, "30%를 넘었다");
            Assert.IsTrue(sys.TryStartGlide(e, Config()), "바로 편다");
        }

        //  탈진이 아니면 적게 남아도 편다 — 막는 건 "바닥난 뒤"뿐이다.
        [Test]
        public void 탈진이_아니면_조금_남아도_편다()
        {
            var e = Diver(5f, gliding: false);
            Assert.IsTrue(new StaminaSystem().TryStartGlide(e, Config()));
        }

        [Test]
        public void 비상_펼침_중에도_탈진은_유지()
        {
            var e = Diver(0f, gliding: false);
            e.Get<Stamina>().Exhausted = true;
            var sys = new StaminaSystem();
            Assert.IsTrue(sys.TryStartGlide(e, Config()));
            sys.Tick(e, 0.5f, Config(), grounded: false);
            Assert.IsTrue(e.Get<Stamina>().Exhausted);
        }

        //  되살아나기는 한 번에 다 채운다 — 탈진도 그 순간 풀린다.
        [Test]
        public void 되살아나면_탈진이_풀린다()
        {
            var e = Diver(0f, gliding: false);
            e.Get<Stamina>().Exhausted = true;
            e.Add(new GameFramework.World.Transform());
            e.Add(new GameFramework.World.Velocity());
            int order = 0;
            SkydiveRespawn.ApplyAt(e, UnityEngine.Vector3.zero, 100f, ref order);
            Assert.AreEqual(100f, e.Get<Stamina>().Current, Tolerance);
            Assert.IsFalse(e.Get<Stamina>().Exhausted);
        }

        [Test]
        public void 되감기_사진에_탈진이_담긴다()
        {
            var e = Diver(30f, gliding: false);
            e.Get<Stamina>().Exhausted = true;
            var snap = SkydiveSavedState.Capture(e);
            e.Get<Stamina>().Exhausted = false;
            snap.RestoreTo(e);
            Assert.IsTrue(e.Get<Stamina>().Exhausted);
        }
    }
}
