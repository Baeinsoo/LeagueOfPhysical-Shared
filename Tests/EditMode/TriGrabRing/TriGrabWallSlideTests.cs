using System.Collections.Generic;
using GameFramework.Physics;
using NUnit.Framework;
using UnityEngine;

namespace LOP.TriGrab.Tests
{
    /// <summary>
    /// 지은 트랙 벽에 실제 물리(PhysX sweep)와 같은 이동 커널로 몸을 밀어 본다.
    /// 둥근 끝 바깥 벽에서 화면 한 방향으로 밀면 몸은 벽을 따라 미끄러져야 하고, 중간에 서면 안 된다(12-03 판: 이음매에서 섰다).
    /// </summary>
    public class TriGrabWallSlideTests
    {
        readonly List<GameObject> _made = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made) if (go != null) Object.DestroyImmediate(go);
            _made.Clear();
            Physics.SyncTransforms();
        }

        void Build()
        {
            var built = TriGrabArenaFit.Fit(new List<GameObject>());
            _made.Add(built);
            Physics.SyncTransforms();
        }

        // 오른쪽 둥근 끝 중심에서 본 각도(도).
        static float AngleAtRightEnd(Vector3 p) => Mathf.Atan2(p.z, p.x - TriGrabTrack.HalfLength) * Mathf.Rad2Deg;

        // 길 가운데 startDeg에서 (h, v) 입력으로 ticks만큼 걷는다. 끝 각도와, untilDeg에 닿기 전 가장 오래 선 틱 수를 돌려준다.
        static (float endDeg, int longestStall) Walk(float startDeg, float h, float v, int ticks, float untilDeg, bool up)
        {
            const float dt = 0.02f;
            var query = new UnityCollisionQuery();
            float a = startDeg * Mathf.Deg2Rad;
            var pos = new Vector3(TriGrabTrack.HalfLength + Mathf.Cos(a) * TriGrabTrack.Seat, 0.02f, Mathf.Sin(a) * TriGrabTrack.Seat);
            var vel = Vector3.zero;
            int stall = 0, longest = 0;
            for (int t = 0; t < ticks; t++)
            {
                vel = MovementMotor.CalcVelocity(new MovementInput(vel, h, v, TriGrabConfig.MoveSpeed, 100f, dt)).velocity;
                vel.y += -9.81f * 2f * dt;
                var r = KinematicMover.Move(new KinematicMoveInput(pos, vel, BodySizes.CharacterRadius, BodySizes.CharacterHeight,
                    dt, ~0, stepOffset: 0.1f), query);
                float moved = Vector3.Distance(new Vector3(r.position.x, 0, r.position.z), new Vector3(pos.x, 0, pos.z));
                pos = r.position;
                vel = r.velocity;
                float deg = AngleAtRightEnd(pos);
                bool before = up ? deg < untilDeg : deg > untilDeg;
                if (before && moved < 0.002f) { stall++; longest = Mathf.Max(longest, stall); }
                else stall = 0;
            }
            return (AngleAtRightEnd(pos), longest);
        }

        [Test]
        public void 오른쪽으로_밀면_둥근_끝을_따라_끝까지_미끄러진다()
        {
            Build();
            var r = Walk(-70f, 1f, 0f, 200, -8f, up: true);
            TestContext.Out.WriteLine($"[trigrab-slide] +x end={r.endDeg:F1} longestStall={r.longestStall}");
            Assert.Greater(r.endDeg, -8f, "끝(0°) 근처까지 간다");
            Assert.LessOrEqual(r.longestStall, 2, "중간에 서지 않는다");
        }

        [Test]
        public void 위로_밀면_둥근_끝을_따라_위쪽_곧은_길까지_간다()
        {
            Build();
            var r = Walk(-20f, 0f, 1f, 200, 80f, up: true);
            TestContext.Out.WriteLine($"[trigrab-slide] +z end={r.endDeg:F1} longestStall={r.longestStall}");
            Assert.Greater(r.endDeg, 80f);
            Assert.LessOrEqual(r.longestStall, 2, "중간에 서지 않는다");
        }
    }
}
