using NUnit.Framework;
using UnityEngine;

namespace LOP.Tests
{
    public class MovingImpactTests
    {
        [Test]
        public void 무거운_물체가_빠르게_치면_다가온_속도에_가깝게_전해진다()
        {
            float impact = MovingImpact.Strength(new Vector3(20f, 0f, 0f), Vector3.zero, Vector3.right, 10000f);
            Assert.That(impact, Is.EqualTo(20f).Within(0.3f));
        }

        [Test]
        public void 깃털처럼_가벼운_물체는_거의_전하지_않는다()
        {
            float impact = MovingImpact.Strength(new Vector3(20f, 0f, 0f), Vector3.zero, Vector3.right, 0.1f);
            Assert.Less(impact, 0.05f);
        }

        [Test]
        public void 몸과_같은_무게면_절반이_전해진다()
        {
            float impact = MovingImpact.Strength(new Vector3(20f, 0f, 0f), Vector3.zero, Vector3.right, MovingImpact.BodyMass);
            Assert.That(impact, Is.EqualTo(10f).Within(0.01f));
        }

        [Test]
        public void 물체가_다가오지_않으면_몸이_달려들어도_충격이_없다()
        {
            //  멈춘 통나무에 몸이 달려든 것 — 내가 박은 것이지 맞은 게 아니다.
            float impact = MovingImpact.Strength(Vector3.zero, new Vector3(-20f, 0f, 0f), Vector3.right, 10000f);
            Assert.AreEqual(0f, impact);
        }

        [Test]
        public void 몸이_물체로_달려들어도_세기는_물체가_다가온_만큼이다()
        {
            //  리뷰 Critical: 몸 속도를 더하면 올라오는 섬에 떨어진 몸이 낙하 속도만큼 튕겼다.
            float impact = MovingImpact.Strength(new Vector3(5f, 0f, 0f), new Vector3(-60f, 0f, 0f), Vector3.right, 10000f);
            Assert.That(impact, Is.EqualTo(5f).Within(0.1f));
        }

        [Test]
        public void 몸이_멀어지고_있으면_그만큼_약하다()
        {
            float impact = MovingImpact.Strength(new Vector3(20f, 0f, 0f), new Vector3(15f, 0f, 0f), Vector3.right, 10000f);
            Assert.That(impact, Is.EqualTo(5f).Within(0.1f));
        }

        [Test]
        public void 같이_움직이면_충격이_없다()
        {
            float impact = MovingImpact.Strength(new Vector3(20f, 0f, 0f), new Vector3(20f, 0f, 0f), Vector3.right, 10000f);
            Assert.AreEqual(0f, impact);
        }

        [Test]
        public void 약하면_밀려나지도_기절하지도_않는다()
        {
            Assert.AreEqual(0f, MovingImpact.Knockback(MovingImpact.MinImpact - 0.01f));
            Assert.AreEqual(0f, MovingImpact.StunSeconds(MovingImpact.MinImpact - 0.01f));
        }

        [Test]
        public void 셀수록_멀리_밀려나고_상한이_있다()
        {
            Assert.That(MovingImpact.Knockback(8f), Is.EqualTo(9.6f).Within(0.01f));
            Assert.Greater(MovingImpact.Knockback(20f), MovingImpact.Knockback(8f));
            Assert.AreEqual(MovingImpact.MaxKnockback, MovingImpact.Knockback(100f));
        }

        [Test]
        public void 중간_세기는_밀리기만_하고_세게_맞아야_기절한다()
        {
            Assert.AreEqual(0f, MovingImpact.StunSeconds(8f));
            Assert.That(MovingImpact.StunSeconds(22f), Is.EqualTo(0.5f).Within(0.01f));
            Assert.AreEqual(MovingImpact.MaxStunSeconds, MovingImpact.StunSeconds(100f));
        }
    }
}
