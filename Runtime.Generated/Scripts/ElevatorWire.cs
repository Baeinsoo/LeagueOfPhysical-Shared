using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator
{
    /// <summary>판 상태 ↔ 와이어 메시지.</summary>
    public static class ElevatorWire
    {
        /// <param name="tick">보내는 순간의 서버 틱.</param>
        public static ElevatorStateToC ToWire(ElevatorMatchState s, long tick)
        {
            var w = new ElevatorStateToC
            {
                Version = s.Version,
                Phase = (int)s.Phase,
                StartTick = s.StartTick,
                EndTick = s.EndTick,
                Seed = s.Seed,
                Capacity = s.Capacity,
                Tick = tick,
            };
            foreach (var c in s.Cars)
            {
                w.Cars.Add(new ElevatorCarWire
                {
                    Index = c.Index, Floor = c.Floor, Cycle = c.Cycle, Load = c.Load,
                    LastResult = (int)c.LastResult, LastCloseTick = c.LastCloseTick, LastScored = c.LastScored,
                });
            }
            foreach (var b in s.Boxes)
            {
                w.Boxes.Add(new ElevatorBoxWire
                {
                    Id = b.Id, X = b.Pos.X, Z = b.Pos.Y, Weight = b.Weight, Floor = b.Floor, Holder = b.Holder ?? "",
                });
            }
            foreach (var id in s.PlayerOrder)
            {
                var p = s.Players[id];
                w.Players.Add(new ElevatorPlayerWire
                {
                    EntityId = p.EntityId, Seat = p.Seat, Score = p.Score, CarriedBoxId = p.CarriedBoxId,
                    FreezeUntilTick = p.FreezeUntilTick, Delivered = p.Delivered,
                    LastGain = p.LastGain, LastGainTick = p.LastGainTick,
                });
            }
            return w;
        }

        public static ElevatorMatchState FromWire(ElevatorStateToC w)
        {
            var s = new ElevatorMatchState
            {
                Version = w.Version,
                Phase = (ElevatorPhase)w.Phase,
                StartTick = w.StartTick,
                EndTick = w.EndTick,
                Seed = w.Seed,
                Capacity = w.Capacity,
            };
            foreach (var c in w.Cars)
            {
                if (c.Index < 0 || c.Index >= s.Cars.Length) continue;
                var car = s.Cars[c.Index];
                car.Floor = c.Floor; car.Cycle = c.Cycle; car.Load = c.Load;
                car.LastResult = (ElevatorCloseResult)c.LastResult;
                car.LastCloseTick = c.LastCloseTick; car.LastScored = c.LastScored;
            }
            foreach (var b in w.Boxes)
            {
                s.Boxes.Add(new ElevatorBox
                {
                    Id = b.Id, Pos = new Vector2(b.X, b.Z), Weight = b.Weight, Floor = b.Floor, Holder = b.Holder ?? "",
                });
            }
            foreach (var p in w.Players)
            {
                s.Players[p.EntityId] = new ElevatorPlayer
                {
                    EntityId = p.EntityId, Seat = p.Seat, Score = p.Score, CarriedBoxId = p.CarriedBoxId,
                    FreezeUntilTick = p.FreezeUntilTick, Delivered = p.Delivered,
                    LastGain = p.LastGain, LastGainTick = p.LastGainTick,
                };
                s.PlayerOrder.Add(p.EntityId);
            }
            return s;
        }
    }
}
