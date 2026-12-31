using System;
using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 플래피 봇의 눈. 안 움직이는 맵은 물리에 물어 칸마다 한 번만 기억하고, 움직이는 장애물은 앞으로 <see cref="Horizon"/>틱까지의 도형을 들고 있는다.
    /// 장애물은 박자대로만 움직이므로 미리 세워 보면 그대로 맞는다 — 사람이 몇 번 보고 박자를 외우는 것과 같다.
    /// </summary>
    public sealed class FlappyBotSight
    {
        public const int Horizon = 130;
        private const float Cell = 0.1f;

        private readonly Action<long, float> poseMovers;
        private readonly int layerMask;
        private readonly List<Collider> movers = new List<Collider>();
        private readonly FlightShape[][] shapes = new FlightShape[Horizon + 2][];
        private readonly Dictionary<long, bool> solid = new Dictionary<long, bool>();
        private readonly Collider[] hits = new Collider[32];
        private long filledTo = long.MinValue;

        /// <param name="poseMovers">장애물을 그 틱 자세로 세우는 일(<see cref="FlappyWorld.PoseMovers"/>).</param>
        public FlappyBotSight(Action<long, float> poseMovers, int layerMask)
        {
            this.poseMovers = poseMovers;
            this.layerMask = layerMask;
        }

        public int MoverCount => movers.Count;

        /// <summary>
        /// 매 틱 한 번. 처음엔 앞날을 한꺼번에 채우고, 그 뒤로는 맨 끝 한 틱만 더 세운다. 끝나면 장애물을 이 틱 자세로 되돌린다.
        /// 맵이 올라온 뒤에 불러야 한다 — 처음 부를 때 장애물을 찾아 둔다.
        /// </summary>
        public void Advance(long tick, float deltaTime)
        {
            if (filledTo == long.MinValue)
            {
                foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
                {
                    if (c.isTrigger == false && (layerMask & (1 << c.gameObject.layer)) != 0 && FlappyMoverOverlap.IsMover(c)
                        && (c is BoxCollider || c is SphereCollider || c is CapsuleCollider))
                    {
                        movers.Add(c);
                    }
                }
                for (int i = 0; i < shapes.Length; i++) { shapes[i] = new FlightShape[movers.Count]; }
                filledTo = tick - 1;
            }
            if (movers.Count == 0) { filledTo = tick + Horizon; return; }
            if (filledTo < tick - 1) { filledTo = tick - 1; }
            bool posed = false;
            while (filledTo < tick + Horizon)
            {
                filledTo++;
                poseMovers(filledTo, deltaTime);
                FlightShape[] into = shapes[Slot(filledTo)];
                for (int i = 0; i < into.Length; i++) { into[i] = FlightShape.Of(movers[i]); }
                posed = true;
            }
            if (posed) { poseMovers(tick, deltaTime); }
        }

        private long turnTakenAt = long.MinValue;

        /// <summary>이번 틱에 아직 아무도 길게 생각하지 않았으면 차례를 가져간다.</summary>
        public bool TakeTurn(long tick)
        {
            if (turnTakenAt == tick) { return false; }
            turnTakenAt = tick;
            return true;
        }

        /// <summary>그 틱의 장애물 도형. <see cref="Advance"/>가 채운 범위 안에서만 맞다.</summary>
        public FlightShape[] ShapesAt(long tick) => shapes[Slot(Math.Min(tick, filledTo))];

        private int Slot(long tick) => (int)(tick % shapes.Length);

        /// <summary>안 움직이는 맵이 이 자리의 원을 막나. 10 cm 칸으로 나눠 기억한다.</summary>
        public bool MapBlocks(float x, float y, float radius)
        {
            int cx = Mathf.RoundToInt(x / Cell), cy = Mathf.RoundToInt(y / Cell);
            long key = ((long)(cx + 1_000_000) << 32) | ((long)(cy + 100_000) << 8) | (long)Mathf.Clamp(Mathf.RoundToInt(radius * 100f), 0, 255);
            if (solid.TryGetValue(key, out bool blocked)) { return blocked; }
            int count = Physics.OverlapSphereNonAlloc(new Vector3(cx * Cell, cy * Cell, 0f), radius, hits, layerMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count && blocked == false; i++) { blocked = FlappyMoverOverlap.IsMover(hits[i]) == false; }
            solid[key] = blocked;
            return blocked;
        }
    }
}
