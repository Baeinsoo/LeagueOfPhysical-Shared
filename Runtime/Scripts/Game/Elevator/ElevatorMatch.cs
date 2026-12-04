using System;
using System.Collections.Generic;
using Vector2 = System.Numerics.Vector2;

namespace LOP.Elevator
{
    /// <summary>판 엔진. 서버만 돌린다. 몸 자리는 부르는 쪽이 넘겨 주고, 튕겨 낼 몸은 ejections로 돌려준다.</summary>
    public sealed class ElevatorMatch
    {
        readonly ElevatorMatchState _state = new ElevatorMatchState();
        ElevatorRng _rng;
        int _nextBoxId;
        long _lastTick = long.MinValue;
        readonly HashSet<string> _inactive = new HashSet<string>();

        public ElevatorMatch(uint seed)
        {
            _state.Seed = seed;
            _rng = new ElevatorRng(seed);
        }

        public ElevatorMatchState State => _state;

        public const int MaxPlayers = 8;

        /// <summary>8명을 넘기면 InvalidOperationException.</summary>
        public ElevatorPlayer AddPlayer(string entityId)
        {
            if (_state.Players.TryGetValue(entityId, out var existing)) return existing;
            if (_state.PlayerOrder.Count >= MaxPlayers) throw new InvalidOperationException("플레이어는 최대 " + MaxPlayers + "명이다.");
            var p = new ElevatorPlayer { EntityId = entityId, Seat = _state.PlayerOrder.Count };
            _state.Players[entityId] = p;
            _state.PlayerOrder.Add(entityId);
            return p;
        }

        /// <summary>
        /// 시작 틱은 세상에 하나여야 한다 — 문(<see cref="ElevatorWorld"/>)은 world.GameplayStartTick으로 열리고 닫히므로
        /// 서버는 <c>match.Start(world.GameplayStartTick)</c>로 같은 값을 넘긴다(<see cref="ElevatorWorld.CheckStart"/>로 확인).
        /// </summary>
        public void Start(long startTick)
        {
            if (_state.Phase != ElevatorPhase.Waiting) return;
            _lastTick = startTick - 1;
            _state.StartTick = startTick;
            _state.EndTick = startTick + ElevatorConfig.MatchTicks;
            _state.Capacity = ElevatorConfig.CapacityFor(_state.PlayerOrder.Count);
            _state.Cars[0].Floor = RandomFloor();
            _state.Cars[1].Floor = RandomFloorOtherThan(_state.Cars[0].Floor);
            TopUpBoxes();
            _state.Phase = ElevatorPhase.Live;
            _state.Version++;
        }

        /// <summary>
        /// 판 도중 나간 사람은 끈다. 그 사람의 짐은 다음 Tick에 발밑 바닥에 놓이고, 칸의 승객·짐 합에서 빠진다(정원을 차지하지 않는다).
        /// 몸은 남고 점수도 남는다. 돌아오면 다시 켠다.
        /// </summary>
        public void SetActive(string entityId, bool active)
        {
            if (active) _inactive.Remove(entityId);
            else if (_state.Players.ContainsKey(entityId)) _inactive.Add(entityId);
        }

        void DropInactiveBoxes(Func<string, Vector2> bodyXz)
        {
            if (_inactive.Count == 0) return;
            foreach (var id in _state.PlayerOrder)
            {
                if (!_inactive.Contains(id)) continue;
                var p = _state.Players[id];
                if (p.CarriedBoxId < 0) continue;
                var held = _state.Box(p.CarriedBoxId);
                var pos = bodyXz(id);
                if (held != null)
                {
                    held.Holder = "";
                    held.Pos = new Vector2(pos.X, Math.Min(pos.Y, ElevatorLayout.DropMaxZ));
                }
                p.CarriedBoxId = -1;
                _state.Version++;
            }
        }

        public bool TryGrab(string entityId, Vector2 bodyPos, long tick)
        {
            if (_inactive.Contains(entityId)) return false;
            if (_state.Phase != ElevatorPhase.Live) return false;
            if (!_state.Players.TryGetValue(entityId, out var p)) return false;
            if (!ElevatorRules.CanGrab(p, bodyPos, tick, _state.StartTick)) return false;

            if (p.CarriedBoxId >= 0)
            {
                var held = _state.Box(p.CarriedBoxId);
                if (held != null)
                {
                    held.Holder = "";
                    held.Pos = new Vector2(bodyPos.X, Math.Min(bodyPos.Y, ElevatorLayout.DropMaxZ));
                }
                p.CarriedBoxId = -1;
                _state.Version++;
                return true;
            }

            ElevatorBox best = null;
            float bestSq = 0f;
            float radiusSq = ElevatorConfig.PickupRadius * ElevatorConfig.PickupRadius;
            foreach (var b in _state.Boxes)
            {
                if (b.Held) continue;
                float sq = Vector2.DistanceSquared(b.Pos, bodyPos);
                if (sq > radiusSq) continue;
                if (best == null || sq < bestSq || (sq == bestSq && b.Id < best.Id))
                {
                    best = b;
                    bestSq = sq;
                }
            }
            if (best == null) return false;
            best.Holder = entityId;
            p.CarriedBoxId = best.Id;
            _state.Version++;
            return true;
        }

        /// <summary>
        /// 매 틱 한 번 부른다. 같은 틱·지난 틱은 무시하고, 틱이 건너뛰어졌으면 놓친 닫힘·열림을 순서대로 처리한다.
        /// bodyXz는 PlayerOrder의 모든 플레이어에 대해 자리를 돌려줘야 한다.
        /// </summary>
        public void Tick(long tick, Func<string, Vector2> bodyXz, List<ElevatorEjection> ejections)
        {
            if (_state.Phase != ElevatorPhase.Live) return;
            if (tick <= _lastTick) return;

            DropInactiveBoxes(bodyXz);

            long start = _state.StartTick;
            var ejected = new HashSet<string>();
            long last = Math.Min(tick, _state.EndTick - 1);
            for (long u = _lastTick + 1; u <= last; u++)
            {
                for (int c = 0; c < ElevatorConfig.Cars; c++)
                {
                    int cycle = ElevatorCycle.CycleAt(c, u, start);
                    if (cycle < 0 || u != ElevatorCycle.CloseTick(c, cycle, start)) continue;
                    CloseCar(c, u, bodyXz, ejections, ejected);
                }

                for (int c = 0; c < ElevatorConfig.Cars; c++)
                {
                    int cycle = ElevatorCycle.CycleAt(c, u, start);
                    if (cycle < 1 || u != ElevatorCycle.OpenTick(c, cycle, start)) continue;
                    if (!ElevatorCycle.Opens(c, cycle, start)) continue;
                    var car = _state.Cars[c];
                    car.Cycle = cycle;
                    car.Floor = RandomFloorOtherThan(_state.Cars[1 - c].Floor);
                    car.LastResult = ElevatorCloseResult.None;
                    car.LastScored = 0;
                    TopUpBoxes();
                    _state.Version++;
                }
            }
            _lastTick = tick;

            if (tick >= _state.EndTick)
            {
                _state.Phase = ElevatorPhase.Over;
                _state.Version++;
                return;
            }

            for (int c = 0; c < ElevatorConfig.Cars; c++)
            {
                int load = 0;
                foreach (var id in _state.PlayerOrder)
                {
                    if (ejected.Contains(id)) continue;
                    if (!_inactive.Contains(id) && ElevatorLayout.InCar(c, bodyXz(id))) load += _state.CarriedWeight(id);
                }
                if (load != _state.Cars[c].Load)
                {
                    _state.Cars[c].Load = load;
                    _state.Version++;
                }
            }
        }

        void CloseCar(int c, long tick, Func<string, Vector2> bodyXz, List<ElevatorEjection> ejections, HashSet<string> ejected)
        {
            var car = _state.Cars[c];
            var riders = new List<string>();
            int load = 0;
            foreach (var id in _state.PlayerOrder)
            {
                if (_inactive.Contains(id) || !ElevatorLayout.InCar(c, bodyXz(id))) continue;
                riders.Add(id);
                load += _state.CarriedWeight(id);
            }

            car.LastCloseTick = tick;
            if (load > _state.Capacity)
            {
                car.LastResult = ElevatorCloseResult.Overload;
                car.LastScored = 0;
                for (int i = 0; i < riders.Count; i++)
                {
                    ejections.Add(new ElevatorEjection(riders[i], ElevatorLayout.EjectPosition(c, i, riders.Count)));
                    _state.Players[riders[i]].FreezeUntilTick = tick + ElevatorConfig.FreezeTicks;
                    ejected.Add(riders[i]);
                }
            }
            else
            {
                car.LastResult = ElevatorCloseResult.Departed;
                int scored = 0;
                foreach (var id in riders)
                {
                    var p = _state.Players[id];
                    if (p.CarriedBoxId < 0) continue;
                    var box = _state.Box(p.CarriedBoxId);
                    if (box == null) continue;
                    p.LastGainTick = tick;
                    if (box.Floor == car.Floor)
                    {
                        p.Score += box.Weight;
                        p.Delivered++;
                        p.LastGain = box.Weight;
                        scored += box.Weight;
                        _state.Boxes.Remove(box);
                        p.CarriedBoxId = -1;
                    }
                    else
                    {
                        p.LastGain = 0;
                    }
                }
                car.LastScored = scored;
            }
            _state.Version++;
        }

        public List<(string entityId, int place)> Placements()
        {
            var order = new List<string>(_state.PlayerOrder);
            // List.Sort는 불안정하므로 등록 순번을 같이 비교해 같은 점수의 순서를 고정한다.
            var index = new Dictionary<string, int>();
            for (int i = 0; i < order.Count; i++) index[order[i]] = i;
            order.Sort((a, b) =>
            {
                int s = _state.Players[b].Score.CompareTo(_state.Players[a].Score);
                return s != 0 ? s : index[a].CompareTo(index[b]);
            });

            var result = new List<(string, int)>();
            for (int i = 0; i < order.Count; i++)
            {
                int score = _state.Players[order[i]].Score;
                int place = 1;
                foreach (var id in order)
                    if (_state.Players[id].Score > score) place++;
                result.Add((order[i], place));
            }
            return result;
        }

        int RandomFloor() => ElevatorConfig.MinFloor + _rng.Next(ElevatorConfig.MaxFloor - ElevatorConfig.MinFloor + 1);

        int RandomFloorOtherThan(int other)
        {
            int f;
            do f = RandomFloor(); while (f == other);
            return f;
        }

        void TopUpBoxes()
        {
            int[] carFloors = { _state.Cars[0].Floor, _state.Cars[1].Floor };
            int floorBoxes = 0;
            foreach (var b in _state.Boxes) if (!b.Held) floorBoxes++;

            while (floorBoxes < ElevatorConfig.BoxTarget)
            {
                int floor = _rng.NextDouble() < ElevatorConfig.NewBoxOnCarFloorChance
                    ? carFloors[_rng.Next(ElevatorConfig.Cars)]
                    : RandomFloor();
                float x = ElevatorLayout.BoxMinX + (float)_rng.NextDouble() * (ElevatorLayout.BoxMaxX - ElevatorLayout.BoxMinX);
                float z = ElevatorLayout.BoxMinZ + (float)_rng.NextDouble() * (ElevatorLayout.BoxMaxZ - ElevatorLayout.BoxMinZ);
                int weight = ElevatorConfig.BoxMinWeight + _rng.Next(ElevatorConfig.BoxMaxWeight - ElevatorConfig.BoxMinWeight + 1);
                _state.Boxes.Add(new ElevatorBox { Id = _nextBoxId++, Pos = new Vector2(x, z), Weight = weight, Floor = floor });
                floorBoxes++;
            }

            foreach (var b in _state.Boxes)
            {
                if (b.Held || b.Floor == carFloors[0] || b.Floor == carFloors[1]) continue;
                if (_rng.NextDouble() < ElevatorConfig.RefloorChance)
                    b.Floor = carFloors[_rng.Next(ElevatorConfig.Cars)];
            }
        }
    }
}
