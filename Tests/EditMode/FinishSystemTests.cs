using GameFramework.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace LOP.Tests
{
    /// <summary>
    /// 결승선 통과 판정. 서버가 등수를 매길 때 쓰는 것과 <b>같은 식</b>(FinishLineOverlap)을 쓰되,
    /// 몸 바운드를 콜라이더가 아니라 진실원본에서 조립한다 — 되돌리기 재생 중엔 콜라이더가 얼어 있어
    /// 같은 코드가 라이브와 재생에서 다른 답을 내기 때문이다.
    /// </summary>
    public class FinishSystemTests
    {
        private const float Radius = 0.45f;
        private const float Height = 0.9f;

        //  결승선은 x=100에 두께 2로 선다 — 근접면이 99다.
        private static FinishLineBounds Line()
        {
            var line = new FinishLineBounds(FinishAxis.X);
            line.Register(new Bounds(new Vector3(100f, 0f, 0f), new Vector3(2f, 50f, 2f)));
            return line;
        }

        private static Entity Bird(float x)
        {
            var bird = new Entity("bird");
            bird.Add(new GameFramework.World.Transform { Position = new System.Numerics.Vector3(x, 0f, 0f) });
            bird.Add(new CapsuleShape(Radius, Height));
            bird.Add(new FinishState());
            return bird;
        }

        [Test]
        public void 아직이면_틱이_없음_표시다()
        {
            var bird = Bird(50f);

            new FinishSystem(Line(), FinishAxis.X, increasing: true).Tick(bird, 10);

            Assert.AreEqual(FinishState.NotFinished, bird.Get<FinishState>().FinishedTick);
            Assert.IsFalse(bird.Get<FinishState>().Finished);
        }

        [Test]
        public void 부리가_닿으면_통과다()
        {
            //  근접면 99. 중심 98.6이면 부리는 99.05라 닿았다 — 중심 기준이면 아직이다.
            var bird = Bird(98.6f);

            new FinishSystem(Line(), FinishAxis.X, increasing: true).Tick(bird, 10);

            Assert.IsTrue(bird.Get<FinishState>().Finished);
            Assert.AreEqual(10, bird.Get<FinishState>().FinishedTick);
            Assert.That(bird.Get<FinishState>().Depth, Is.EqualTo(0.05f).Within(1e-3f));
        }

        [Test]
        public void 부리가_아직_안_닿았으면_통과가_아니다()
        {
            //  중심 98.5면 부리는 98.95라 근접면 99에 못 미친다.
            var bird = Bird(98.5f);

            new FinishSystem(Line(), FinishAxis.X, increasing: true).Tick(bird, 10);

            Assert.IsFalse(bird.Get<FinishState>().Finished);
        }

        [Test]
        public void 처음_넘은_틱만_기록한다()
        {
            //  등수는 처음 닿은 순간이 정답이다. 뒤 틱이 덮어쓰면 더 오래 달린 사람이 유리해진다.
            var bird = Bird(99f);
            var system = new FinishSystem(Line(), FinishAxis.X, increasing: true);

            system.Tick(bird, 10);
            bird.Get<GameFramework.World.Transform>().Position = new System.Numerics.Vector3(200f, 0f, 0f);
            system.Tick(bird, 11);

            Assert.AreEqual(10, bird.Get<FinishState>().FinishedTick);
            Assert.That(bird.Get<FinishState>().Depth, Is.EqualTo(0.45f).Within(1e-3f));
        }

        [Test]
        public void 아래로_달리는_축도_같은_규칙이다()
        {
            //  Skydive는 y가 작아지는 방향이다. 몸의 아랫면이 선의 윗면을 지나면 통과.
            var line = new FinishLineBounds(FinishAxis.Y);
            line.Register(new Bounds(new Vector3(0f, 10f, 0f), new Vector3(50f, 2f, 50f)));

            var diver = new Entity("diver");
            //  캡슐은 발밑이 기준이라(collider.center.y = height/2) 바운드 아랫면이 곧 위치의 y다.
            diver.Add(new GameFramework.World.Transform { Position = new System.Numerics.Vector3(0f, 10.9f, 0f) });
            diver.Add(new CapsuleShape(Radius, Height));
            diver.Add(new FinishState());

            new FinishSystem(line, FinishAxis.Y, increasing: false).Tick(diver, 7);

            Assert.IsTrue(diver.Get<FinishState>().Finished);
            Assert.AreEqual(7, diver.Get<FinishState>().FinishedTick);
        }

        [Test]
        public void 누운_몸은_길이로_결승선에_닿는다()
        {
            //  반지름 0.45·세로두께 0.9(=반지름×2)인 누운 몸(Axis=X, Length=1.28). 세운 몸이라면
            //  부리가 98.85(center+radius)라 근접면(99)에 아직 못 미치지만, 누운 몸은
            //  98.4+0.64(=Length/2)=99.04로 넘는다 — BodyBounds가 가로 치수에 Length를 써야 한다.
            var bird = new Entity("lyingBird");
            bird.Add(new GameFramework.World.Transform { Position = new System.Numerics.Vector3(98.4f, 0f, 0f) });
            bird.Add(CapsuleShape.Lying(Radius, 1.28f));
            bird.Add(new FinishState());

            new FinishSystem(Line(), FinishAxis.X, increasing: true).Tick(bird, 20);

            Assert.IsTrue(bird.Get<FinishState>().Finished);
            Assert.AreEqual(20, bird.Get<FinishState>().FinishedTick);
            Assert.That(bird.Get<FinishState>().Depth, Is.EqualTo(0.04f).Within(1e-3f));
        }

        [Test]
        public void 결승선을_모르면_아무도_통과하지_않는다()
        {
            //  맵이 아직 안 올라온 순간이 실제로 있다. 그때 전원 통과로 읽으면 판이 즉시 끝난다.
            //  대신 크게 알려야 한다 — 조용히 넘어가면 판이 시간 상한까지 가는데 원인을 못 찾는다.
            //  (실제로 그렇게 오해한 적이 있다.) 그 알림이 실제로 나오는지도 여기서 함께 지킨다.
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("결승선을 모른다"));

            var bird = Bird(9999f);

            new FinishSystem(new FinishLineBounds(FinishAxis.X), FinishAxis.X, increasing: true).Tick(bird, 10);

            Assert.IsFalse(bird.Get<FinishState>().Finished);
        }

        // ── 기수 머리 원(spec 2026-12-10) ──
        //  실측 머리(뒤로 0.07)는 앞끝이 x+0.24라 몸통 앞끝(x+0.45)보다 뒤 — 결과가 안 바뀐다.
        //  표 값이 바뀌어 머리가 앞으로 나와도 맞게, 앞으로 0.3 내민 머리(앞끝 x+0.61)로 본다.

        [Test]
        public void 머리가_몸통보다_앞에_있으면_머리가_닿는_틱에_통과다()
        {
            var bird = Bird(98.5f);   // 몸통 앞끝 98.95 — 몸통만이면 아직
            bird.Add(new FlappyHeadShape(new FlappyHead(0.31f, 0.70f, -0.3f)));   // 머리 앞끝 99.11

            new FinishSystem(Line(), FinishAxis.X, increasing: true).Tick(bird, 10);

            Assert.IsTrue(bird.Get<FinishState>().Finished);
            Assert.That(bird.Get<FinishState>().Depth, Is.EqualTo(0.11f).Within(1e-3f));
        }

        [Test]
        public void 실측_머리는_몸통_앞끝을_넘지_않아_결과가_같다()
        {
            var bird = Bird(98.5f);
            bird.Add(new FlappyHeadShape(new FlappyHead(0.31f, 0.70f, 0.07f)));

            new FinishSystem(Line(), FinishAxis.X, increasing: true).Tick(bird, 10);

            Assert.IsFalse(bird.Get<FinishState>().Finished);
        }
    }
}
