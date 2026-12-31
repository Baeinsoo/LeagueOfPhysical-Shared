using System;
using UnityEngine;

namespace LOP
{
    /// <summary>한 틱의 장애물 도형(게임 평면 x·y). 원·둥근 막대(캡슐)·기울어진 상자.</summary>
    public readonly struct FlightShape
    {
        //  상자 = 가운데 (X, Y) + 반 크기 (A, B) + 기울기(Cos, Sin). 둥근 막대·원 = 두 끝점 (X, Y)–(A, B) + 반지름 R.
        public readonly bool IsBox;
        public readonly float X, Y, A, B, Cos, Sin, R;
        /// <summary>가로로 차지하는 범위. 가까운 것만 추릴 때 수없이 읽어서 만들 때 한 번 구해 둔다.</summary>
        public readonly float MinX, MaxX;

        private FlightShape(bool isBox, float x, float y, float a, float b, float cos, float sin, float r)
        {
            IsBox = isBox; X = x; Y = y; A = a; B = b; Cos = cos; Sin = sin; R = r;
            float half = isBox ? Math.Abs(a * cos) + Math.Abs(b * sin) : r;
            MinX = (isBox ? x : Math.Min(x, a)) - half;
            MaxX = (isBox ? x : Math.Max(x, a)) + half;
        }

        public static FlightShape Box(float x, float y, float halfWidth, float halfHeight, float radians = 0f)
            => new FlightShape(true, x, y, halfWidth, halfHeight, (float)Math.Cos(radians), (float)Math.Sin(radians), 0f);

        public static FlightShape Rod(float x0, float y0, float x1, float y1, float radius) => new FlightShape(false, x0, y0, x1, y1, 1f, 0f, radius);

        public static FlightShape Disc(float x, float y, float radius) => Rod(x, y, x, y, radius);

        /// <summary>반지름 r인 원이 닿나.</summary>
        public bool Touches(float px, float py, float r)
        {
            float dx, dy;
            if (IsBox)
            {
                float lx = (px - X) * Cos + (py - Y) * Sin, ly = (py - Y) * Cos - (px - X) * Sin;
                dx = Math.Max(0f, Math.Abs(lx) - A);
                dy = Math.Max(0f, Math.Abs(ly) - B);
                return dx * dx + dy * dy < r * r;
            }
            float ux = A - X, uy = B - Y, len = ux * ux + uy * uy;
            float u = len > 0f ? Math.Max(0f, Math.Min(1f, ((px - X) * ux + (py - Y) * uy) / len)) : 0f;
            dx = px - X - ux * u;
            dy = py - Y - uy * u;
            return dx * dx + dy * dy < (r + R) * (r + R);
        }

        /// <summary>콜라이더의 지금 자세를 게임 평면 도형으로 옮긴다. 상자·공·캡슐만 안다.</summary>
        public static FlightShape Of(Collider c)
        {
            Transform t = c.transform;
            switch (c)
            {
                case BoxCollider box:
                {
                    Vector3 p = t.TransformPoint(box.center);
                    return Box(p.x, p.y, box.size.x * 0.5f, box.size.y * 0.5f, t.eulerAngles.z * Mathf.Deg2Rad);
                }
                case SphereCollider ball:
                {
                    Vector3 p = t.TransformPoint(ball.center);
                    return Disc(p.x, p.y, ball.radius);
                }
                case CapsuleCollider rod:
                {
                    Vector3 half = Vector3.up * (rod.height * 0.5f - rod.radius);
                    Vector3 a = t.TransformPoint(rod.center - half), b = t.TransformPoint(rod.center + half);
                    return Rod(a.x, a.y, b.x, b.y, rod.radius);
                }
                default: throw new NotSupportedException($"{c.name}: {c.GetType().Name}");
            }
        }
    }
}
