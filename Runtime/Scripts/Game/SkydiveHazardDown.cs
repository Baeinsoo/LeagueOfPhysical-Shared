using System.Collections.Generic;

namespace LOP
{
    /// <summary>
    /// 레이저에 쓰러졌던 몸의 보호 시간. 부활 자리 근처를 지나는 빔에 곧바로 다시 죽는 고리를 막는다.
    /// <see cref="EndTick"/> 전에는 레이저 판정을 건너뛴다(문·착지는 그대로 — 한쪽 보호가 다른 죽음을 막으면 이상하다).
    /// </summary>
    public class SkydiveLaserGrace : GameFramework.World.Component
    {
        public long EndTick;
    }

    /// <summary>
    /// 셔터에 끼었나·레이저에 닿았나. <b>공유 구체 코드</b>라 클·서가 같은 틱에 같은 답을 낸다 —
    /// 공유 월드가 이동 뒤(Detection)에 부른다(스펙 §8.7, 착지 반죽과 같은 자리).
    /// </summary>
    public static class SkydiveHazardDown
    {
        public const float LaserGraceSeconds = 2f;

        /// <summary>지금 자리에서 닫힌 셔터 판과 겹치나. 셔터 판은 틱의 식이라 되감아 다시 돌려도 같은 답이다.</summary>
        public static bool CrushedByDoor(GameFramework.World.Entity diver, IReadOnlyList<DoorVolume> doors,
                                         long tick, in SkydiveConfig config)
        {
            if (doors == null || doors.Count == 0)
            {
                return false;
            }
            UnityEngine.Vector3 p = GameFramework.World.EntityMotionExtensions.GetPosition(diver);
            //  이동이 쓰는 캡슐과 같은 규격 — 축을 반지름만큼 안으로 당긴다.
            var bottom = new System.Numerics.Vector3(p.x, p.y + config.BodyRadius, p.z);
            var top = new System.Numerics.Vector3(p.x, p.y + config.BodyHeight - config.BodyRadius, p.z);
            for (int i = 0; i < doors.Count; i++)
            {
                if (DoorGeometry.Crushes(doors[i].ToDoor(), tick, bottom, top, config.BodyRadius))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 이번 틱에 <paramref name="from"/>(틱 시작 자리)에서 지금 자리까지 지나오며 빔에 닿았나.
        /// 보호 시간 안이면 거짓. <paramref name="exhausted"/>는 판정 반복이 상한에 닿아 관대하게 통과시킨 횟수.
        /// </summary>
        public static bool HitByLaser(GameFramework.World.Entity diver, IReadOnlyList<Laser> lasers,
                                      UnityEngine.Vector3 from, long tick, in SkydiveConfig config, out int exhausted)
        {
            exhausted = 0;
            if (lasers == null || lasers.Count == 0)
            {
                return false;
            }
            var grace = diver.Get<SkydiveLaserGrace>();
            if (grace != null && tick < grace.EndTick)
            {
                return false;
            }
            UnityEngine.Vector3 to = GameFramework.World.EntityMotionExtensions.GetPosition(diver);
            float radius = config.BodyRadius;
            float height = config.BodyHeight;
            //  이동이 쓰는 캡슐과 같은 규격이어야 한다 — 안 당기면 판정 캡슐이 실제 몸보다 44% 커진다.
            var bottomFrom = new System.Numerics.Vector3(from.x, from.y + radius, from.z);
            var topFrom = new System.Numerics.Vector3(from.x, from.y + height - radius, from.z);
            var bottomTo = new System.Numerics.Vector3(to.x, to.y + radius, to.z);
            var topTo = new System.Numerics.Vector3(to.x, to.y + height - radius, to.z);
            for (int i = 0; i < lasers.Count; i++)
            {
                bool hit = LaserSweep.Hit(lasers[i], tick, bottomFrom, topFrom, bottomTo, topTo,
                                          radius, out _, out bool capped);
                if (hit)
                {
                    return true;
                }
                if (capped)
                {
                    exhausted++;
                }
            }
            return false;
        }

        /// <summary>
        /// 레이저로 쓰러진 몸에 부활 뒤 보호를 붙인다(쓰러짐 끝 틱 + 2초). 내가 건 쓰러짐이든 서버가 알려 준
        /// 쓰러짐이든 같은 값이 나와야 클·서가 갈리지 않으므로, 쓰러진 동안 매 틱 다시 맞춘다.
        /// </summary>
        public static void GuardAfterLaser(GameFramework.World.Entity diver, float deltaTime)
        {
            var downed = diver.Get<SkydiveDowned>();
            if (downed == null || downed.Cause != SkydiveRespawnCause.Laser)
            {
                return;
            }
            var grace = diver.Get<SkydiveLaserGrace>();
            if (grace == null)
            {
                grace = new SkydiveLaserGrace();
                diver.Add(grace);
            }
            grace.EndTick = FlappyTickDuration.EndTick(LaserGraceSeconds, downed.EndTick, deltaTime);
        }
    }
}
