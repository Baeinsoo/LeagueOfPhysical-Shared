using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>서버의 맞음 판정 식. 탄 목록과 서 있는 몸들만 받아 "누가 어느 탄에 맞았나"를 돌려준다.</summary>
    public static class KnockbackHits
    {
        /// <summary>탄이 그 틱에 지나온 선분(쏜 틱이면 원점 → 이번 자리). 서버 판정과 클라 기둥 막기가 같은 선분을 쓰게 한 곳에 둔다.</summary>
        /// <summary>
        /// 같은 산탄(쏜 사람·쏜 틱이 같은 갈래들)은 한 몸을 한 번만 민다. 이 몸이 그 산탄에 이미 맞았으면 true —
        /// 그 갈래는 몸을 지나간다. 기억은 부르는 쪽(서버 맞음 판정)이 들고, 맞을 때 (쏜 사람, 쏜 틱, 맞은 몸)을 넣는다.
        /// </summary>
        public static bool AlreadyHitByVolley(System.Collections.Generic.HashSet<(string shooterId, long fireTick, string victimId)> memory,
                                              in KnockbackShot shot, string victimId)
            => memory != null && memory.Contains((shot.ShooterId, shot.FireTick, victimId));

        public static void Segment(in KnockbackShot shot, long tick, KnockbackConfig cfg, float dt, out Vector2 from, out Vector2 to)
        {
            from = tick == shot.FireTick ? shot.Origin : shot.PositionWithinRange(tick - 1, cfg.ShotSpeed, cfg.ShotRange, dt);
            to = shot.PositionWithinRange(tick, cfg.ShotSpeed, cfg.ShotRange, dt);
        }

        /// <summary>탄이 그 틱 선분에서 몸의 원(몸 + 탄 반지름)에 처음 닿은 자리. 폭탄이 몸에 맞아 터지는 자리다.</summary>
        public static Vector2 HitPoint(in KnockbackShot shot, Vector2 bodyPosition, long tick, KnockbackConfig cfg, float dt)
        {
            Segment(shot, tick, cfg, dt, out var from, out var to);
            KnockbackHitTest.SegmentHitsCircle(from, to, bodyPosition, cfg.HitRadius + cfg.ShotRadiusOf(shot), out float t);
            return Vector2.Lerp(from, to, t);
        }

        private static readonly List<(int id, Vector2 position)> NoCapsules = new List<(int, Vector2)>();

        /// <summary>
        /// 탄마다 이번 틱에 지나온 선분(앞 틱 자리 → 이번 틱 자리, 쏜 틱이면 원점 → 이번 틱 자리, 사거리 끝에서 자름)을
        /// 자기 아닌 몸의 원(몸 + 탄 반지름)에 대어, 가장 먼저 닿는 몸 하나만 고른다.
        /// 같은 틱에 두 탄이 한 몸을 맞히면 둘 다 나온다. 결과 순서는 탄 목록 순서다.
        /// 같은 선분에서 서 있는 기둥이 몸보다 먼저 닿으면 그 몸은 맞지 않는다(기둥 뒤에 숨기).
        /// 떨어지는 몸·탈락한 몸은 부르는 쪽이 targets에서 뺀다.
        /// </summary>
        public static List<(KnockbackShot shot, string victimId)> Find(
            IReadOnlyList<KnockbackShot> shots,
            IReadOnlyList<(string id, Vector2 position)> targets,
            IReadOnlyList<Vector2> standingPillars, float pillarRadius,
            long tick, KnockbackConfig cfg, float dt)
            => Find(shots, targets, standingPillars, pillarRadius, NoCapsules, 0f, tick, cfg, dt);

        /// <summary>캡슐까지 막는 판정. 같은 선분에서 살아 있는 캡슐이 몸보다 먼저 닿으면 그 몸은 맞지 않는다.</summary>
        public static List<(KnockbackShot shot, string victimId)> Find(
            IReadOnlyList<KnockbackShot> shots,
            IReadOnlyList<(string id, Vector2 position)> targets,
            IReadOnlyList<Vector2> standingPillars, float pillarRadius,
            IReadOnlyList<(int id, Vector2 position)> aliveCapsules, float capsuleRadius,
            long tick, KnockbackConfig cfg, float dt)
        {
            var hits = new List<(KnockbackShot, string)>();
            Find(shots, targets, standingPillars, pillarRadius, aliveCapsules, capsuleRadius, tick, cfg, dt, hits);
            return hits;
        }

        /// <summary>같은 판정을 주어진 목록에 담는다(목록은 먼저 비운다). 매 틱 도는 곳이 새 목록을 만들지 않게.</summary>
        public static void Find(
            IReadOnlyList<KnockbackShot> shots,
            IReadOnlyList<(string id, Vector2 position)> targets,
            IReadOnlyList<Vector2> standingPillars, float pillarRadius,
            long tick, KnockbackConfig cfg, float dt,
            List<(KnockbackShot shot, string victimId)> hits)
            => Find(shots, targets, standingPillars, pillarRadius, NoCapsules, 0f, tick, cfg, dt, hits);

        public static void Find(
            IReadOnlyList<KnockbackShot> shots,
            IReadOnlyList<(string id, Vector2 position)> targets,
            IReadOnlyList<Vector2> standingPillars, float pillarRadius,
            IReadOnlyList<(int id, Vector2 position)> aliveCapsules, float capsuleRadius,
            long tick, KnockbackConfig cfg, float dt,
            List<(KnockbackShot shot, string victimId)> hits)
        {
            hits.Clear();
            for (int i = 0; i < shots.Count; i++)
            {
                var shot = shots[i];
                if (tick < shot.FireTick)
                {
                    continue;
                }

                Segment(shot, tick, cfg, dt, out Vector2 from, out Vector2 to);
                float wall = Mathf.Min(FirstPillar(from, to, standingPillars, pillarRadius + cfg.ShotRadiusOf(shot)),
                                       FirstCapsule(from, to, aliveCapsules, capsuleRadius + cfg.ShotRadiusOf(shot), out _));
                if (FirstBody(shot, from, to, targets, cfg.HitRadius + cfg.ShotRadiusOf(shot), out string victim) < wall)
                {
                    hits.Add((shot, victim));
                }
            }
        }

        /// <summary>
        /// 이번 틱 선분이 몸·기둥보다 먼저 닿는 살아 있는 캡슐을 탄마다 하나 고른다(목록은 먼저 비운다).
        /// point는 탄이 캡슐 원(캡슐 + 탄 반지름)에 처음 닿은 자리 — 폭탄이 거기서 터진다.
        /// targets·기둥·캡슐은 <see cref="Find"/>에 넘기는 것과 같은 것을 넘긴다. 쏜 사람 자신은 막지 않는다.
        /// 결과 순서는 탄 목록 순서다.
        /// </summary>
        public static void FindCapsuleHits(
            IReadOnlyList<KnockbackShot> shots,
            IReadOnlyList<(string id, Vector2 position)> targets,
            IReadOnlyList<Vector2> standingPillars, float pillarRadius,
            IReadOnlyList<(int id, Vector2 position)> aliveCapsules, float capsuleRadius,
            long tick, KnockbackConfig cfg, float dt,
            List<(KnockbackShot shot, int capsuleId, Vector2 point)> into)
        {
            into.Clear();
            for (int i = 0; i < shots.Count; i++)
            {
                var shot = shots[i];
                if (tick < shot.FireTick)
                {
                    continue;
                }

                Segment(shot, tick, cfg, dt, out Vector2 from, out Vector2 to);
                float capsuleT = FirstCapsule(from, to, aliveCapsules, capsuleRadius + cfg.ShotRadiusOf(shot), out int capsuleId);
                if (capsuleT == float.MaxValue
                    || FirstPillar(from, to, standingPillars, pillarRadius + cfg.ShotRadiusOf(shot)) <= capsuleT
                    || FirstBody(shot, from, to, targets, cfg.HitRadius + cfg.ShotRadiusOf(shot), out _) <= capsuleT)
                {
                    continue;
                }
                into.Add((shot, capsuleId, Vector2.Lerp(from, to, capsuleT)));
            }
        }

        //  아래 셋은 선분에서 처음 닿는 비율 t(0~1)를, 없으면 float.MaxValue를 돌려준다. 같으면 앞 번호가 이긴다.
        private static float FirstPillar(Vector2 from, Vector2 to, IReadOnlyList<Vector2> pillars, float reach)
        {
            float first = float.MaxValue;
            for (int p = 0; p < pillars.Count; p++)
            {
                if (KnockbackHitTest.SegmentHitsCircle(from, to, pillars[p], reach, out float t) && t < first)
                {
                    first = t;
                }
            }
            return first;
        }

        private static float FirstCapsule(Vector2 from, Vector2 to, IReadOnlyList<(int id, Vector2 position)> capsules, float reach, out int id)
        {
            float first = float.MaxValue;
            id = 0;
            for (int c = 0; c < capsules.Count; c++)
            {
                if (KnockbackHitTest.SegmentHitsCircle(from, to, capsules[c].position, reach, out float t) && t < first)
                {
                    first = t;
                    id = capsules[c].id;
                }
            }
            return first;
        }

        private static float FirstBody(in KnockbackShot shot, Vector2 from, Vector2 to,
                                       IReadOnlyList<(string id, Vector2 position)> targets, float reach, out string victim)
        {
            float first = float.MaxValue;
            victim = null;
            for (int j = 0; j < targets.Count; j++)
            {
                var target = targets[j];
                if (target.id == shot.ShooterId)
                {
                    continue;
                }
                if (KnockbackHitTest.SegmentHitsCircle(from, to, target.position, reach, out float t) && t < first)
                {
                    first = t;
                    victim = target.id;
                }
            }
            return first;
        }
    }
}
