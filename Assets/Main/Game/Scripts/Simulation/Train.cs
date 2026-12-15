using System;
using System.Collections.Generic;

namespace Game.Simulation
{
    public enum WagonKind
    {
        Cargo,
        Passenger
    }

    public sealed class Wagon
    {
        public const int CargoCapacity = 10;
        public const int Seats = 6;

        private readonly List<Passenger> _riders = new List<Passenger>(Seats);

        public WagonKind Kind { get; }
        public Good Good { get; private set; }
        public int Amount { get; private set; }

        public Wagon(WagonKind kind)
        {
            Kind = kind;
        }

        public IReadOnlyList<Passenger> Riders => _riders;
        public int Capacity => Kind == WagonKind.Cargo ? CargoCapacity : Seats;
        public int Load => Kind == WagonKind.Cargo ? Amount : _riders.Count;
        public int Free => Capacity - Load;
        public bool IsEmpty => Load == 0;

        public static int Price(WagonKind kind) => kind == WagonKind.Cargo ? 120 : 150;

        public bool Accepts(Good good) => Kind == WagonKind.Cargo && Free > 0 && (Amount == 0 || Good == good);

        public int AddCargo(Good good, int units)
        {
            if (!Accepts(good) || units <= 0) return 0;
            int taken = Math.Min(units, Free);
            Good = good;
            Amount += taken;
            return taken;
        }

        public int TakeCargo(Good good, int units)
        {
            if (Kind != WagonKind.Cargo || Amount == 0 || Good != good) return 0;
            int taken = Math.Min(units, Amount);
            Amount -= taken;
            return taken;
        }

        public bool Seat(Passenger passenger)
        {
            if (Kind != WagonKind.Passenger || _riders.Count >= Seats) return false;
            _riders.Add(passenger);
            return true;
        }

        /// <summary>Lets off everyone bound for <paramref name="city"/> and returns the fares.</summary>
        public int Alight(int city, out int count)
        {
            int fares = 0;
            count = 0;
            for (int i = _riders.Count - 1; i >= 0; i--)
            {
                if (_riders[i].To != city) continue;
                fares += _riders[i].Fare;
                count++;
                _riders.RemoveAt(i);
            }
            return fares;
        }
    }

    /// <summary>A locomotive and its wagons. Every car rides its own walker the same distance, so the train bends through curves and switches.</summary>
    public sealed class Train
    {
        public const int MaxWagons = 6;
        public const float Spacing = 2.9f;

        private const float BaseMaxSpeed = 12f;
        private const float BaseAcceleration = 5f;

        private readonly List<Wagon> _wagons = new List<Wagon>();
        private readonly List<TrackWalker> _cars = new List<TrackWalker>();

        public TrackWalker Head { get; }
        public float Speed { get; set; }

        public Train(TrackWalker head)
        {
            Head = head ?? throw new ArgumentNullException(nameof(head));
        }

        public IReadOnlyList<Wagon> Wagons => _wagons;
        public IReadOnlyList<TrackWalker> Cars => _cars;

        public float MaxSpeed => BaseMaxSpeed - 0.6f * _wagons.Count;
        public float Acceleration => BaseAcceleration / (1f + 0.12f * _wagons.Count);

        public bool IsEmpty
        {
            get
            {
                foreach (var w in _wagons)
                    if (!w.IsEmpty) return false;
                return true;
            }
        }

        public int CargoOf(Good good)
        {
            int total = 0;
            foreach (var w in _wagons)
                if (w.Kind == WagonKind.Cargo && w.Amount > 0 && w.Good == good) total += w.Amount;
            return total;
        }

        public int FreeSeats
        {
            get
            {
                int total = 0;
                foreach (var w in _wagons)
                    if (w.Kind == WagonKind.Passenger) total += w.Free;
                return total;
            }
        }

        public int Riders
        {
            get
            {
                int total = 0;
                foreach (var w in _wagons)
                    if (w.Kind == WagonKind.Passenger) total += w.Load;
                return total;
            }
        }

        /// <summary>Couples a wagon behind the last car. Fails when the rails behind are too short.</summary>
        public bool TryAddWagon(WagonKind kind)
        {
            if (_wagons.Count >= MaxWagons) return false;

            var last = _cars.Count > 0 ? _cars[_cars.Count - 1] : Head;
            var walker = last.Clone();
            float moved = walker.Advance(-Spacing);
            if (moved > -Spacing + 0.001f) return false;

            _wagons.Add(new Wagon(kind));
            _cars.Add(walker);
            return true;
        }

        public bool Occupies(Cell cell)
        {
            if (Head.Cell == cell) return true;
            foreach (var car in _cars)
                if (car.Cell == cell) return true;
            return false;
        }

        /// <summary>
        /// Moves the whole train. The car in front for this direction goes first; the rest follow
        /// the distance it managed, so a dead end stops everyone together.
        /// </summary>
        public float Move(float distance)
        {
            if (distance == 0f) return 0f;

            var leader = distance > 0f || _cars.Count == 0 ? Head : _cars[_cars.Count - 1];
            float moved = leader.Advance(distance);

            if (leader != Head) Head.Advance(moved);
            foreach (var car in _cars)
                if (car != leader) car.Advance(moved);

            return moved;
        }

        public bool Seat(Passenger passenger)
        {
            foreach (var w in _wagons)
                if (w.Seat(passenger)) return true;
            return false;
        }
    }
}
