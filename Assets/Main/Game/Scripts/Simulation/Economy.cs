using System;
using Game.Collections;

namespace Game.Simulation
{
    public enum Good
    {
        Coal = 0,
        Grain = 1,
        Cotton = 2,
        Salt = 3
    }

    public static class Goods
    {
        public const int Count = 4;

        private static readonly string[] Names = { "Kömür", "Tahıl", "Pamuk", "Tuz" };
        private static readonly int[] BasePrices = { 12, 10, 16, 14 };

        public static string Name(Good good) => Names[(int)good];
        public static int BasePrice(Good good) => BasePrices[(int)good];
    }

    public enum Demand
    {
        Produces,
        Neutral,
        Wants
    }

    public readonly struct Passenger
    {
        public readonly int From;
        public readonly int To;
        public readonly int Fare;

        public Passenger(int from, int to, int fare)
        {
            From = from;
            To = to;
            Fare = fare;
        }
    }

    /// <summary>
    /// A town with a station. Goods it produces are cheap here, goods it wants sell high.
    /// Selling floods the market and buying drains it; both drift back over time.
    /// </summary>
    public sealed class City
    {
        public const int MaxWaiting = 8;

        private const float ProduceFactor = 0.6f;
        private const float WantFactor = 1.9f;
        private const float PressurePerUnit = 0.012f;
        private const float MaxPressure = 0.6f;
        private const float RecoveryPerSecond = 0.01f;

        private readonly Demand[] _demand = new Demand[Goods.Count];
        private readonly float[] _glut = new float[Goods.Count];
        private readonly float[] _shortage = new float[Goods.Count];
        private readonly RingQueue<Passenger> _waiting = new RingQueue<Passenger>(MaxWaiting);
        private float _passengerTimer;

        public int Index { get; }
        public string Name { get; }
        /// <summary>First platform cell; the second is one step along the platform axis.</summary>
        public Cell Platform { get; }
        public bool EastWest { get; }
        public float PassengerInterval { get; }

        public City(int index, string name, Cell platform, bool eastWest, float passengerInterval, Good[] produces, Good[] wants)
        {
            Index = index;
            Name = name;
            Platform = platform;
            EastWest = eastWest;
            PassengerInterval = passengerInterval;

            for (int i = 0; i < _demand.Length; i++) _demand[i] = Demand.Neutral;
            if (wants != null) foreach (var g in wants) _demand[(int)g] = Demand.Wants;
            if (produces != null) foreach (var g in produces) _demand[(int)g] = Demand.Produces;

            _passengerTimer = passengerInterval * 0.5f;
        }

        public Cell PlatformEnd => Platform.Step(EastWest ? Side.East : Side.North);

        public bool IsPlatform(Cell cell) => cell == Platform || cell == PlatformEnd;

        public Demand DemandFor(Good good) => _demand[(int)good];

        public bool Produces(Good good) => _demand[(int)good] == Demand.Produces;

        public int WaitingCount => _waiting.Count;

        public int BuyPrice(Good good)
        {
            if (!Produces(good)) return 0;
            float price = Goods.BasePrice(good) * ProduceFactor * (1f + _shortage[(int)good]);
            return Math.Max(1, (int)MathF.Round(price));
        }

        public int SellPrice(Good good)
        {
            float factor = _demand[(int)good] == Demand.Wants ? WantFactor : _demand[(int)good] == Demand.Produces ? ProduceFactor * 0.8f : 1f;
            float price = Goods.BasePrice(good) * factor * (1f - _glut[(int)good]);
            return Math.Max(1, (int)MathF.Round(price));
        }

        public void NoteBought(Good good, int units) =>
            _shortage[(int)good] = Math.Min(MaxPressure, _shortage[(int)good] + units * PressurePerUnit);

        public void NoteSold(Good good, int units) =>
            _glut[(int)good] = Math.Min(MaxPressure, _glut[(int)good] + units * PressurePerUnit);

        /// <summary>Markets recover; a new traveller shows up every interval if there is room.</summary>
        public void Tick(float dt, Func<int> pickDestination, Func<int, int> fareTo)
        {
            for (int i = 0; i < Goods.Count; i++)
            {
                _glut[i] = Math.Max(0f, _glut[i] - RecoveryPerSecond * dt);
                _shortage[i] = Math.Max(0f, _shortage[i] - RecoveryPerSecond * dt);
            }

            if (PassengerInterval <= 0f || pickDestination == null) return;

            _passengerTimer -= dt;
            if (_passengerTimer > 0f) return;
            _passengerTimer += PassengerInterval;

            if (_waiting.Count >= MaxWaiting) return;
            int to = pickDestination();
            if (to < 0 || to == Index) return;
            _waiting.Enqueue(new Passenger(Index, to, fareTo(to)));
        }

        public void AddWaiting(Passenger passenger)
        {
            if (_waiting.Count < MaxWaiting) _waiting.Enqueue(passenger);
        }

        /// <summary>
        /// Boards travellers first come, first served. Someone whose town is not on the line
        /// steps aside and keeps their place among those still waiting.
        /// </summary>
        public int Board(Func<Passenger, bool> canBoard, Func<Passenger, bool> takeSeat)
        {
            int boarded = 0;
            int count = _waiting.Count;
            bool full = false;

            for (int i = 0; i < count; i++)
            {
                var p = _waiting.Dequeue();
                if (!full && canBoard(p))
                {
                    if (takeSeat(p))
                    {
                        boarded++;
                        continue;
                    }
                    full = true;
                }
                _waiting.Enqueue(p);
            }

            return boarded;
        }
    }
}
