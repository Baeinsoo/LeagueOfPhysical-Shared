using System;
using System.Collections.Generic;
using UnityEngine;

namespace LOP
{
    /// <summary>
    /// 뜯겨 올라간 땅덩이의 모양 처방. 윗면이 y=0, 아래로 <see cref="Depth"/>만큼 두껍다.
    /// 각도는 도(°)이고 점 (x,z)의 각도는 atan2(-z, x) — 웹 시안과 같은 방향이다.
    /// </summary>
    [Serializable]
    public struct StormIslandShape
    {
        public float Radius, Depth;

        /// <summary>틈마다 (시작 각도, 폭). 부채꼴로 가운데에서 가장자리까지 비어 있다.</summary>
        public Vector2[] Gaps;

        public int Seed;
    }

    public static class StormIsland
    {
        // 틈의 두 변이 금 간 듯 지그재그 — 가운데에서 가장자리 쪽 0.8까지 6칸으로 나눠 번갈아 ±2.9° 흔들린다.
        private const float CrackRadians = 0.05f;
        private const float CrackReach = 0.8f;
        private const int CrackSegments = 6;

        /// <summary>가장자리가 이보다 작아지지 않는다 — 원통 벽(60m)과 흔들림을 넘어 닿아, 벽을 따라 늘 열려 있는 길이 없게 한다. 통로는 틈뿐이다.</summary>
        public const float MinEdge = 63f;

        public static float EdgeRadius(in StormIslandShape s, float degrees)
        {
            float th = degrees * Mathf.Deg2Rad;
            float p1 = StormJitter.Jitter(s.Seed, 0) * 6f;
            float p2 = StormJitter.Jitter(s.Seed, 1) * 6f;
            return Mathf.Max(MinEdge, s.Radius * (0.88f + 0.06f * Mathf.Sin(3f * th + p1) + 0.05f * Mathf.Sin(7f * th + p2)));
        }

        // 가장자리 대비 거리 비율(0~1)에서 틈이 얼마나 옆으로 밀렸는지(도).
        private static float CrackOffsetDegrees(float fraction)
        {
            if (fraction <= 0f || fraction >= CrackReach) return 0f;
            float x = fraction / CrackReach * CrackSegments;
            int k = (int)x;
            float t = x - k;
            float a = CrackVertex(k), b = CrackVertex(k + 1);
            return Mathf.Lerp(a, b, t) * Mathf.Rad2Deg;
        }

        private static float CrackVertex(int k)
        {
            if (k <= 0 || k >= CrackSegments) return 0f;
            return (k % 2 == 1 ? 1f : -1f) * CrackRadians;
        }

        private static float Wrap360(float a) => a - Mathf.Floor(a / 360f) * 360f;

        public static bool IsSolid(in StormIslandShape s, float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float degrees = Mathf.Atan2(-z, x) * Mathf.Rad2Deg;
            float edge = EdgeRadius(s, degrees);
            if (r > edge) return false;
            if (s.Gaps == null) return true;
            float shifted = degrees - CrackOffsetDegrees(r / edge);
            foreach (Vector2 g in s.Gaps)
            {
                if (Wrap360(shifted - g.x) <= g.y) return false;
            }
            return true;
        }

        /// <summary>서브메시 0 = 윗면(풀), 1 = 아랫면·옆면(흙). 틈 부채꼴은 비어 있다.</summary>
        public static Mesh BuildMesh(in StormIslandShape s)
        {
            var verts = new List<Vector3>();
            var top = new List<int>();
            var rest = new List<int>();

            foreach (Wedge w in Wedges(s))
            {
                AddWedge(s, w, verts, top, rest);
            }

            var mesh = new Mesh { name = "StormIsland", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(top, 0);
            mesh.SetTriangles(rest, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private struct Wedge
        {
            public float From, To;
            public bool Closed;
        }

        private static List<Wedge> Wedges(in StormIslandShape s)
        {
            var list = new List<Wedge>();
            if (s.Gaps == null || s.Gaps.Length == 0)
            {
                list.Add(new Wedge { From = 0f, To = 360f, Closed = true });
                return list;
            }
            var gaps = new List<Vector2>();
            foreach (Vector2 g in s.Gaps) gaps.Add(new Vector2(Wrap360(g.x), g.y));
            gaps.Sort((a, b) => a.x.CompareTo(b.x));
            for (int i = 0; i < gaps.Count; i++)
            {
                float from = gaps[i].x + gaps[i].y;
                float to = i + 1 < gaps.Count ? gaps[i + 1].x : gaps[0].x + 360f;
                if (to > from) list.Add(new Wedge { From = from, To = to });
            }
            return list;
        }

        // 가운데에서 가장자리까지의 고리들 — 금 간 변의 꺾이는 자리마다 고리를 하나씩 둔다.
        private static readonly float[] Rings = BuildRings();

        private static float[] BuildRings()
        {
            var f = new List<float> { 0f };
            for (int k = 1; k <= CrackSegments; k++) f.Add(CrackReach * k / CrackSegments);
            f.Add(0.9f);
            f.Add(1f);
            return f.ToArray();
        }

        private static void AddWedge(in StormIslandShape s, Wedge w, List<Vector3> verts, List<int> top, List<int> rest)
        {
            StormIslandShape shape = s;
            float span = w.To - w.From;
            int n = Mathf.Max(2, Mathf.CeilToInt(span / 2.5f));
            int last = Rings.Length - 1;
            float depth = shape.Depth;

            Vector3 Pos(int ring, int j, float y)
            {
                if (ring == 0) return new Vector3(0f, y, 0f);
                float f = Rings[ring];
                float off = w.Closed ? 0f : CrackOffsetDegrees(f);
                float deg = Mathf.Lerp(w.From + off, w.To + off, (float)j / n);
                float edge = EdgeRadius(shape, deg);
                float th = deg * Mathf.Deg2Rad;
                return new Vector3(f * edge * Mathf.Cos(th), y, -f * edge * Mathf.Sin(th));
            }

            void Tri(List<int> idx, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), outward) < 0f)
                {
                    Vector3 t = b; b = c; c = t;
                }
                int i0 = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                idx.Add(i0); idx.Add(i0 + 1); idx.Add(i0 + 2);
            }

            void Quad(List<int> idx, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
            {
                Tri(idx, a, b, c, outward);
                Tri(idx, a, c, d, outward);
            }

            for (int m = 0; m < last; m++)
            {
                for (int j = 0; j < n; j++)
                {
                    if (m == 0)
                    {
                        Tri(top, Pos(0, 0, 0f), Pos(1, j, 0f), Pos(1, j + 1, 0f), Vector3.up);
                        Tri(rest, Pos(0, 0, -depth), Pos(1, j, -depth), Pos(1, j + 1, -depth), Vector3.down);
                    }
                    else
                    {
                        Quad(top, Pos(m, j, 0f), Pos(m, j + 1, 0f), Pos(m + 1, j + 1, 0f), Pos(m + 1, j, 0f), Vector3.up);
                        Quad(rest, Pos(m, j, -depth), Pos(m, j + 1, -depth), Pos(m + 1, j + 1, -depth), Pos(m + 1, j, -depth), Vector3.down);
                    }
                }
            }

            for (int j = 0; j < n; j++)
            {
                float mid = Mathf.Lerp(w.From, w.To, (j + 0.5f) / n) * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(mid), 0f, -Mathf.Sin(mid));
                Quad(rest, Pos(last, j, 0f), Pos(last, j + 1, 0f), Pos(last, j + 1, -depth), Pos(last, j, -depth), outward);
            }

            if (w.Closed) return;
            float thFrom = w.From * Mathf.Deg2Rad, thTo = w.To * Mathf.Deg2Rad;
            var outFrom = new Vector3(Mathf.Sin(thFrom), 0f, Mathf.Cos(thFrom));
            var outTo = new Vector3(-Mathf.Sin(thTo), 0f, -Mathf.Cos(thTo));
            for (int m = 0; m < last; m++)
            {
                Quad(rest, Pos(m, 0, 0f), Pos(m + 1, 0, 0f), Pos(m + 1, 0, -depth), Pos(m, 0, -depth), outFrom);
                Quad(rest, Pos(m, n, 0f), Pos(m + 1, n, 0f), Pos(m + 1, n, -depth), Pos(m, n, -depth), outTo);
            }
        }
    }
}
