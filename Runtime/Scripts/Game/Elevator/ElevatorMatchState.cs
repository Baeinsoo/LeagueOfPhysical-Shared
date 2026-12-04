using System.Collections.Generic;
using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator
{
    public enum ElevatorPhase { Waiting = 0, Live = 1, Over = 2 }
    public enum ElevatorCloseResult { None = 0, Departed = 1, Overload = 2 }

    public sealed class ElevatorBox
    {
        public int Id;
        public Vector2 Pos;
        public int Weight;
        public int Floor;
        public string Holder = "";
        public bool Held => Holder.Length > 0;
    }

    public sealed class ElevatorCar
    {
        public int Index;
        public int Cycle;
        public int Floor;
        public int Load;
        public ElevatorCloseResult LastResult;
        public long LastCloseTick = -1;
        public int LastScored;
    }

    public sealed class ElevatorPlayer
    {
        public string EntityId;
        public int Seat;
        public int Score;
        public int CarriedBoxId = -1;
        public long FreezeUntilTick;
        public int Delivered;
        public int LastGain;
        public long LastGainTick = -1;
    }

    public readonly struct ElevatorEjection
    {
        public readonly string EntityId;
        public readonly Vector2 To;
        public ElevatorEjection(string id, Vector2 to) { EntityId = id; To = to; }
    }

    public sealed class ElevatorMatchState
    {
        public ElevatorPhase Phase;
        public long StartTick = -1;
        public long EndTick = -1;
        public uint Seed;
        public int Capacity;
        public ElevatorCar[] Cars = { new ElevatorCar { Index = 0 }, new ElevatorCar { Index = 1 } };
        public List<ElevatorBox> Boxes = new List<ElevatorBox>();
        public Dictionary<string, ElevatorPlayer> Players = new Dictionary<string, ElevatorPlayer>();
        public List<string> PlayerOrder = new List<string>();
        /// <summary>눈에 보이는 상태가 실제로 바뀔 때만 오른다.</summary>
        public int Version;

        public ElevatorBox Box(int id)
        {
            for (int i = 0; i < Boxes.Count; i++)
                if (Boxes[i].Id == id) return Boxes[i];
            return null;
        }

        public int CarriedWeight(string entityId)
        {
            if (!Players.TryGetValue(entityId, out var p) || p.CarriedBoxId < 0) return 0;
            var b = Box(p.CarriedBoxId);
            return b == null ? 0 : b.Weight;
        }
    }
}
