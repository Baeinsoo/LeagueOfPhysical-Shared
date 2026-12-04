using System;
using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator
{
    public readonly struct ElevatorCarRect
    {
        public readonly float MinX;
        public readonly float MaxX;
        public ElevatorCarRect(float minX, float maxX) { MinX = minX; MaxX = maxX; }
        public float CenterX => (MinX + MaxX) * 0.5f;
    }

    /// <summary>복도·엘리베이터 칸·자리 좌표. Vector2는 (x, z).</summary>
    public static class ElevatorLayout
    {
        public const float HallMinX = -12f, HallMaxX = 12f, HallMinZ = -4f, HallMaxZ = 4f;
        public const float CarMinZ = 4f, CarMaxZ = 7f, WallMinZ = 4f, WallMaxZ = 4.3f, DoorLineZ = 4.15f, Jamb = 0.3f;
        public const float BoxMinX = -10.75f, BoxMaxX = 10.75f, BoxMinZ = -2.9f, BoxMaxZ = 1.5f, DropMaxZ = 3.6f;
        public const float EjectZ = 3.0f, EjectSpacing = 0.9f, EjectInset = 0.5f, SeatZ = -3.3f, SeatSpanX = 9f;

        public static ElevatorCarRect Car(int car)
        {
            return car == 0 ? new ElevatorCarRect(-8.0f, -2.6f) : new ElevatorCarRect(2.6f, 8.0f);
        }

        /// <summary>문턱선(DoorLineZ)보다 안쪽이어야 "탔다". 닫히는 문에 겹친 몸은 이 선 기준으로 한쪽으로 밀려난다.</summary>
        public static bool InCar(int car, Vector2 p)
        {
            var r = Car(car);
            return p.X >= r.MinX && p.X <= r.MaxX && p.Y > DoorLineZ && p.Y <= CarMaxZ;
        }

        public static int CarAt(Vector2 p)
        {
            for (int c = 0; c < ElevatorConfig.Cars; c++)
                if (InCar(c, p)) return c;
            return -1;
        }

        public static Vector2 EjectPosition(int car, int order, int count)
        {
            var r = Car(car);
            float x = r.CenterX + (order - (count - 1) * 0.5f) * EjectSpacing;
            x = Math.Max(r.MinX + EjectInset, Math.Min(r.MaxX - EjectInset, x));
            return new Vector2(x, EjectZ);
        }

        public static Vector2 SeatPosition(int seat)
        {
            return new Vector2(-SeatSpanX + 2f * SeatSpanX * seat / 7f, SeatZ);
        }

        /// <summary>출발 자리에서 +z(엘리베이터 쪽)를 본다.</summary>
        public static float SeatYaw => 0f;
    }
}
