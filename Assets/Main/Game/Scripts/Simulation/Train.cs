using System;
using System.Collections.Generic;
using Game.Collections;

namespace Game.Simulation
{
    public enum WagonKind
    {
        Cargo,
        Passenger
    }

    public enum UpgradeKind
    {
        /// <summary>Top speed.</summary>
        Engine = 0,
        /// <summary>Acceleration and a smaller coal bill.</summary>
        Boiler = 1,
        /// <summary>Room in every cargo wagon.</summary>
        Hopper = 2,
        /// <summary>Better coaches, better fares.</summary>
        Comfort = 3
    }

    public static class Upgrades
    {
        public const int Count = 4;
        public const int MaxLevel = 3;

        private static readonly int[] Prices = { 160, 320, 600 };
        private static readonly string[] Names = { "Engine", "Boiler", "Hopper", "Comfort" };
        private static readonly string[] Effects = { "Higher top speed", "Speeds up faster, burns less coal", "Cargo wagons hold +4 units", "Tickets cost 20% more" };

        public static string Name(UpgradeKind kind) => Names[(int)kind];
        public static string Effect(UpgradeKind kind) => Effects[(int)kind];
        /// <summary>Price of going from <paramref name="level"/> to the next one, or 0 at the top.</summary>
        public static int Price(int level) => level < MaxLevel ? Prices[level] : 0;
    }

    public sealed class Wagon
    {
        public const int CargoCapacity = 10;
        public const int Seats = 6;

        private readonly List<Passenger> _riders = new List<Passenger>(Seats);

        public WagonKind Kind { get; }
        public Good Good { get; private set; }
        public int Amount { get; private set; }
        /// <summary>Extra room from the hopper upgrade.</summary>
        public int Bonus { get; internal set; }
        public TrackWalker Walker { get; internal set; }

        // Creates an empty wagon
        public Wagon(WagonKind kind)
        {
            Kind = kind;
        }

        public IReadOnlyList<Passenger> Riders => _riders;
        public int Capacity => Kind == WagonKind.Cargo ? CargoCapacity + Bonus : Seats;
        public int Load => Kind == WagonKind.Cargo ? Amount : _riders.Count;
        public int Free => Capacity - Load;
        public bool IsEmpty => Load == 0;

        public static int Price(WagonKind kind) => kind == WagonKind.Cargo ? 120 : 150;

        // Can this wagon take this good?
        public bool Accepts(Good good) => Kind == WagonKind.Cargo && Free > 0 && (Amount == 0 || Good == good);

        // Loads goods into the wagon
        public int AddCargo(Good good, int units)
        {
            if (!Accepts(good) || units <= 0) return 0;
            int taken = Math.Min(units, Free);
            Good = good;
            Amount += taken;
            return taken;
        }

        // Takes goods out of the wagon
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

    /// <summary>
    /// A locomotive and its wagon chain. Every car rides its own walker the same distance, so the
    /// train bends through curves and junctions.
    /// </summary>
    public sealed class Train
    {
        public const int MaxWagons = 6;
        public const float Spacing = 2.9f;
        /// <summary>Locomotive and tender to the first wagon.</summary>
        public const float LocoSpacing = 4.1f;

        private const float BaseMaxSpeed = 9.5f;
        private const float BaseAcceleration = 4f;

        private readonly int[] _upgrades = new int[Upgrades.Count];

        public TrackWalker Head { get; private set; }
        public DoublyLinkedList<Wagon> Wagons { get; } = new DoublyLinkedList<Wagon>();
        public float Speed { get; set; }
        /// <summary>Goes up whenever wagons are added, removed or reordered.</summary>
        public int Version { get; private set; }

        // Creates a train with only a locomotive
        public Train(TrackWalker head)
        {
            Head = head ?? throw new ArgumentNullException(nameof(head));
        }

        /// <summary>Puts a bare locomotive somewhere else, when a saved run is restored.</summary>
        internal void Relocate(TrackWalker head) => Head = head;

        public TrackWalker Rear => Wagons.Tail != null ? Wagons.Tail.Value.Walker : Head;

        // Level of an upgrade
        public int UpgradeLevel(UpgradeKind kind) => _upgrades[(int)kind];

        // Changes the level of an upgrade
        public void SetUpgrade(UpgradeKind kind, int level)
        {
            _upgrades[(int)kind] = Math.Clamp(level, 0, Upgrades.MaxLevel);
            foreach (var w in Wagons) w.Bonus = CargoBonus;
        }

        private int CargoBonus => 4 * _upgrades[(int)UpgradeKind.Hopper];
        public float MaxSpeed => BaseMaxSpeed + 2.2f * _upgrades[(int)UpgradeKind.Engine] - 0.45f * Wagons.Count;
        public float Acceleration => (BaseAcceleration + 1.3f * _upgrades[(int)UpgradeKind.Boiler]) / (1f + 0.1f * Wagons.Count);
        public float FareFactor => 1f + 0.2f * _upgrades[(int)UpgradeKind.Comfort];
        public float CoalFactor => 1f - 0.15f * _upgrades[(int)UpgradeKind.Boiler];

        public bool IsEmpty
        {
            get
            {
                foreach (var w in Wagons)
                    if (!w.IsEmpty) return false;
                return true;
            }
        }

        // How much of this good is on the train?
        public int CargoOf(Good good)
        {
            int total = 0;
            foreach (var w in Wagons)
                if (w.Kind == WagonKind.Cargo && w.Amount > 0 && w.Good == good) total += w.Amount;
            return total;
        }

        // How much more of this good can we load?
        public int RoomFor(Good good)
        {
            int total = 0;
            foreach (var w in Wagons)
                if (w.Accepts(good)) total += w.Free;
            return total;
        }

        public int FreeSeats
        {
            get
            {
                int total = 0;
                foreach (var w in Wagons)
                    if (w.Kind == WagonKind.Passenger) total += w.Free;
                return total;
            }
        }

        public int Riders
        {
            get
            {
                int total = 0;
                foreach (var w in Wagons)
                    if (w.Kind == WagonKind.Passenger) total += w.Load;
                return total;
            }
        }

        /// <summary>Couples a wagon behind the last car. If the rails behind are too short the train first pulls forward.</summary>
        public bool TryAddWagon(WagonKind kind)
        {
            if (Wagons.Count >= MaxWagons) return false;

            float gap = Wagons.Count == 0 ? LocoSpacing : Spacing;
            var walker = Rear.Clone();
            float missing = gap + walker.Advance(-gap);
            if (missing > 0.001f)
            {
                var probe = Head.Clone();
                if (probe.Advance(missing) < missing - 0.001f) return false;
                Move(missing);
                walker = Rear.Clone();
                if (walker.Advance(-gap) > -gap + 0.01f) return false;
            }

            Wagons.AddLast(new Wagon(kind) { Walker = walker, Bonus = CargoBonus });
            Version++;
            return true;
        }

        // Removes a wagon and closes the gap
        public void RemoveWagon(LinkedNode<Wagon> node)
        {
            Wagons.Remove(node);
            Respace();
            Version++;
        }

        /// <summary>The locomotive runs around to the other end: the chain is reversed and faces back.</summary>
        public void TurnAround()
        {
            Head = Rear.Reversed();
            Wagons.Reverse();
            Speed = 0f;
            Respace();
            Version++;
        }

        /// <summary>Throws the junction under a standing locomotive so that it leaves through another side.</summary>
        internal void SteerHead(Side exit)
        {
            if (Head.Exit == exit) return;
            Head.Steer(exit);
            Respace();
        }

        // Puts the wagons at the right distance again
        private void Respace()
        {
            var ahead = Head;
            float gap = LocoSpacing;
            for (var n = Wagons.Head; n != null; n = n.Next)
            {
                n.Value.Walker = ahead.Clone();
                n.Value.Walker.Advance(-gap);
                ahead = n.Value.Walker;
                gap = Spacing;
            }
        }

        // Is any part of the train on this cell?
        public bool Occupies(Cell cell)
        {
            if (Head.Cell == cell) return true;
            foreach (var w in Wagons)
                if (w.Walker.Cell == cell) return true;
            return false;
        }

        /// <summary>
        /// Moves the whole train. The car in front for this direction goes first; the rest follow
        /// the distance it managed, so a dead end stops everyone together.
        /// </summary>
        public float Move(float distance)
        {
            if (distance == 0f) return 0f;

            var leader = distance > 0f ? Head : Rear;
            float moved = leader.Advance(distance);

            if (leader != Head) Head.Advance(moved);
            foreach (var w in Wagons)
                if (w.Walker != leader) w.Walker.Advance(moved);

            return moved;
        }

        public bool Seat(Passenger passenger)
        {
            foreach (var w in Wagons)
                if (w.Seat(passenger)) return true;
            return false;
        }
    }
}
