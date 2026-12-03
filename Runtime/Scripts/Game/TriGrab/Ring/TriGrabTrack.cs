using System;
using System.Numerics;

namespace LOP.TriGrab
{
    /// <summary>
    /// 육상 트랙 모양 판의 기하(시안 V33b의 track/pathS/pathTan/stadD/stadN/stadClamp).
    /// 트랙 = 가운데 선분(x ∈ [−HalfLength, HalfLength], y = 0)에서 거리 r 이내의 점들. 좌표는 (x, y = 게임 z).
    /// 길 위 자리는 호 길이 s로 잰다 — 길 가운데(반지름 Seat)를 기준으로 한 바퀴가 <see cref="Perimeter"/>.
    /// s = 0은 y = +r 쪽 직선 가운데, x가 커지는 쪽으로 가서 오른쪽 끝을 돌고 위쪽 직선, 왼쪽 끝을 돌아 한 바퀴.
    /// </summary>
    public static class TriGrabTrack
    {
        /// <summary>직선 절반 길이. 트랙 가로:세로가 시안처럼 약 2.2가 되게 잡았다.</summary>
        public const float HalfLength = 7.0f;
        /// <summary>카드가 머무는 거리 한계(시안 48).</summary>
        public const float CardWall = 2.77f;
        /// <summary>필드(잔디, 울타리 안쪽 면) 반지름(시안 DISC 56).</summary>
        public const float Field = 3.23f;
        /// <summary>울타리 두께.</summary>
        public const float FenceThickness = 0.4f;
        /// <summary>
        /// 길 가운데 — 몸이 서는 자리. 시안 비율은 필드에 맞추고, 길은 몸이 커서 울타리 바깥 면 + 몸 0.7 + 여유 0.4.
        /// </summary>
        public const float Seat = Field + FenceThickness + 1.1f;
        public const float FenceOuter = Seat - 1.1f;
        public const float WallInner = Seat + 1.1f;

        const double Arc = Math.PI * Seat;
        public const double Perimeter = 4 * HalfLength + 2 * Math.PI * Seat;

        static double Wrap(double s) => ((s % Perimeter) + Perimeter) % Perimeter;

        /// <summary>s를 −둘레/2 ~ 둘레/2로(두 s 사이 가까운 쪽 차이).</summary>
        public static double WrapDelta(double d) => ((d + Perimeter / 2) % Perimeter + Perimeter) % Perimeter - Perimeter / 2;

        /// <summary>길 위 s에서 가운데 선분까지 거리 r인 점. r을 줄이면 안쪽 평행 곡선.</summary>
        public static Vector2 Point(double s, double r)
        {
            PointD(s, r, out double x, out double y);
            return new Vector2((float)x, (float)y);
        }

        public static void PointD(double s, double r, out double x, out double y)
        {
            s = Wrap(s);
            if (s < HalfLength) { x = s; y = r; return; }
            s -= HalfLength;
            if (s < Arc) { double t = s / Seat; x = HalfLength + r * Math.Sin(t); y = r * Math.Cos(t); return; }
            s -= Arc;
            if (s < 2 * HalfLength) { x = HalfLength - s; y = -r; return; }
            s -= 2 * HalfLength;
            if (s < Arc) { double t = s / Seat; x = -HalfLength - r * Math.Sin(t); y = -r * Math.Cos(t); return; }
            s -= Arc;
            x = -HalfLength + s;
            y = r;
        }

        /// <summary>점에서 가장 가까운 길 위 s.</summary>
        public static double PathS(Vector2 p) => PathS(p.X, p.Y);

        public static double PathS(double x, double y)
        {
            if (x > HalfLength) return HalfLength + Math.Atan2(x - HalfLength, y) * Seat;
            if (x < -HalfLength) return 3 * HalfLength + Arc + Math.Atan2(-(x + HalfLength), -y) * Seat;
            if (y >= 0) return x >= 0 ? x : Perimeter + x;
            return HalfLength + Arc + (HalfLength - x);
        }

        /// <summary>s가 커지는 쪽으로 길을 따라가는 단위 방향.</summary>
        public static Vector2 Tangent(double s)
        {
            s = Wrap(s);
            if (s < HalfLength || s >= Perimeter - HalfLength) return new Vector2(1, 0);
            s -= HalfLength;
            if (s < Arc) { double t = s / Seat; return new Vector2((float)Math.Cos(t), (float)-Math.Sin(t)); }
            s -= Arc;
            if (s < 2 * HalfLength) return new Vector2(-1, 0);
            s -= 2 * HalfLength;
            double u = s / Seat;
            return new Vector2((float)-Math.Cos(u), (float)Math.Sin(u));
        }

        static double ClampX(double x) => Math.Max(-HalfLength, Math.Min(HalfLength, x));

        /// <summary>가운데 선분까지 거리.</summary>
        public static float SpineDistance(Vector2 p) => (float)SpineDistance(p.X, p.Y);

        public static double SpineDistance(double x, double y)
        {
            double dx = x - ClampX(x);
            return Math.Sqrt(dx * dx + y * y);
        }

        /// <summary>가운데 선분에서 멀어지는 단위 방향. 선분 위의 점이면 y 부호 쪽.</summary>
        public static Vector2 Outward(Vector2 p)
        {
            double dx = p.X - ClampX(p.X), d = Math.Sqrt(dx * dx + (double)p.Y * p.Y);
            if (d < 1e-6) return new Vector2(0, p.Y < 0 ? -1 : 1);
            return new Vector2((float)(dx / d), (float)(p.Y / d));
        }

        /// <summary>거리가 r보다 멀면 r로 당긴다. 당겼으면 true.</summary>
        public static bool Clamp(ref Vector2 p, float r)
        {
            double d = SpineDistance(p.X, p.Y);
            if (d <= r) return false;
            var n = Outward(p);
            p = new Vector2((float)ClampX(p.X) + n.X * r, n.Y * r);
            return true;
        }
    }
}
