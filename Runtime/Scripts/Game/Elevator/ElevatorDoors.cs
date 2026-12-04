using UnityEngine;

namespace LOP.Elevator
{
    /// <summary>
    /// 두 엘리베이터 문 콜라이더. 문은 움직이지 않고 켜고 끄기만 한다 — 닫힘이면 켜져서 막는다.
    /// 켜짐 여부는 틱의 식(<see cref="ElevatorCycle"/>)에서만 나오므로 클라 예측·되감기 재생과 서버가 같은 틱에 같은 문을 본다.
    /// </summary>
    public sealed class ElevatorDoors
    {
        readonly Collider[] _doors = new Collider[ElevatorConfig.Cars];

        public bool Bound { get; private set; }

        /// <summary>묶기 전 상태를 닫힘으로 맞춘다(판 전에는 닫혀 있어야 한다).</summary>
        public void Bind(Collider door0, Collider door1)
        {
            _doors[0] = door0;
            _doors[1] = door1;
            Bound = door0 != null && door1 != null;
            if (!Bound)
            {
                if (door0 != null || door1 != null) Debug.LogWarning("[Elevator] 문 콜라이더가 하나만 묶였다 — 문 없이 돈다");
                return;
            }
            door0.enabled = true;
            door1.enabled = true;
        }

        /// <summary>묶이기 전에는 아무것도 안 한다. 맵 씬이 내려가 콜라이더가 파괴됐어도 안전하다.</summary>
        public void Pose(long tick, long startTick)
        {
            if (!Bound) return;
            for (int car = 0; car < _doors.Length; car++)
            {
                if (_doors[car] == null) continue;
                bool closed = ElevatorCycle.DoorClosed(car, tick, startTick);
                if (_doors[car].enabled != closed) _doors[car].enabled = closed;
            }
        }
    }
}
