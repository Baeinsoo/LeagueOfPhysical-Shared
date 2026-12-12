using GameFramework.World;
using NUnit.Framework;

namespace LOP.Tests
{
    /// <summary>
    /// <see cref="FlappyBodyShape.For"/> — BodyLength가 지름보다 크면 누운(X) 캡슐,
    /// 아니면 지금까지대로 선(Y) 캡슐을 뽑아야 한다. 클·서 FlappyBirdCreator가 공유하는
    /// 이 한 식이 틀리면 둘 중 하나가 다른 몸을 세운다.
    /// </summary>
    public class FlappyBodyShapeTests
    {
        private static FlappyConfig Config(float bodyLength)
            => new FlappyConfig(forwardSpeed: 4.5f, flapImpulse: 10.125f, gravity: 33.75f, maxFallSpeed: 11.25f,
                                bodyRadius: 0.45f, bodyHeight: 0.9f, restitution: 0.35f,
                                stunTime: 0.8f, invulnTime: 0.6f,
                                dashMult: 2f, dashDuration: 0.2f, dashChargeBase: 0.13f, dashChargeDive: 1.2f,
                                bodyLength: bodyLength);

        [Test]
        public void BodyLength가_1_28이면_누운_캡슐이다()
        {
            CapsuleShape shape = FlappyBodyShape.For(Config(1.28f));

            Assert.That(shape.Axis, Is.EqualTo(CapsuleAxis.X));
            Assert.That(shape.Length, Is.EqualTo(1.28f));
            Assert.That(shape.Height, Is.EqualTo(0.9f));
        }

        [Test]
        public void BodyLength가_0이면_선_캡슐이다()
        {
            CapsuleShape shape = FlappyBodyShape.For(Config(0f));

            Assert.That(shape.Axis, Is.EqualTo(CapsuleAxis.Y));
            Assert.That(shape.Height, Is.EqualTo(0.9f));
        }

        [Test]
        public void BodyLength가_지름과_같으면_아직_선_캡슐이다()
        {
            //  경계값 — 지름(반지름×2 = 0.9)과 "같으면" 누운 게 아니다(엄격한 초과만 누움).
            //  FlappyChaserSystem의 꼬리 판정도 이 경계를 같은 식(IsLying)으로 봐야 한다.
            Assert.That(FlappyBodyShape.IsLying(Config(0.9f)), Is.False);

            CapsuleShape shape = FlappyBodyShape.For(Config(0.9f));
            Assert.That(shape.Axis, Is.EqualTo(CapsuleAxis.Y));
            Assert.That(shape.Height, Is.EqualTo(0.9f));
        }

        private static FlappyConfig HeadConfig(float headRadius)
            => new FlappyConfig(forwardSpeed: 4.5f, flapImpulse: 10.125f, gravity: 33.75f, maxFallSpeed: 11.25f,
                                bodyRadius: 0.45f, bodyHeight: 0.9f, restitution: 0.35f,
                                stunTime: 0.8f, invulnTime: 0.6f,
                                dashMult: 2f, dashDuration: 0.2f, dashChargeBase: 0.13f, dashChargeDive: 1.2f,
                                headRadius: headRadius, headUp: 0.70f, headBack: 0.07f);

        [Test]
        public void 머리_반지름이_0이면_머리가_없다()
        {
            Assert.That(FlappyBodyShape.HeadFor(HeadConfig(0f)).Exists, Is.False);
            Assert.That(FlappyBodyShape.TopHeight(HeadConfig(0f)), Is.EqualTo(0.9f).Within(1e-4f));
        }

        [Test]
        public void 머리_실측값이_그대로_실린다()
        {
            FlappyHead head = FlappyBodyShape.HeadFor(HeadConfig(0.31f));

            Assert.That(head.Exists, Is.True);
            Assert.That(head.Radius, Is.EqualTo(0.31f));
            Assert.That(head.Up, Is.EqualTo(0.70f));
            Assert.That(head.Back, Is.EqualTo(0.07f));
        }

        [Test]
        public void 머리가_있으면_판정_키는_1_46이다()
        {
            Assert.That(FlappyBodyShape.TopHeight(HeadConfig(0.31f)), Is.EqualTo(1.46f).Within(1e-4f));
        }

        [Test]
        public void 머리_중심은_몸통_중심에서_뒤로_위로()
        {
            FlappyHead head = FlappyBodyShape.HeadFor(HeadConfig(0.31f));

            UnityEngine.Vector3 center = head.CenterFrom(new UnityEngine.Vector3(10f, 5f, 0f));

            Assert.That(center.x, Is.EqualTo(9.93f).Within(1e-4f));
            Assert.That(center.y, Is.EqualTo(5.70f).Within(1e-4f));
            Assert.That(center.z, Is.EqualTo(0f));
        }

        [Test]
        public void 머리_컴포넌트가_없는_엔티티는_머리가_없다()
        {
            var entity = new Entity("e");
            Assert.That(FlappyBodyShape.HeadOf(entity).Exists, Is.False);

            entity.Add(new FlappyHeadShape(FlappyBodyShape.HeadFor(HeadConfig(0.31f))));
            Assert.That(FlappyBodyShape.HeadOf(entity).Radius, Is.EqualTo(0.31f));
        }
    }
}
