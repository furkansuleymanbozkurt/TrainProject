using System;
using Game.Collections;

namespace Game.Simulation
{
    public readonly struct Passenger
    {
        public readonly int From;
        public readonly int To;
        public readonly int Fare;

        // Where from, where to, and the ticket price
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
        private const float LevelBonus = 0.1f;
        private const int TownPoints = 40;
        private const int CityPoints = 110;
        private const float MaxPressure = 0.6f;
        private const float RecoveryPerSecond = 0.01f;

        private readonly Demand[] _demand = new Demand[Goods.Count];
        private readonly float[] _glut = new float[Goods.Count];
        private readonly float[] _shortage = new float[Goods.Count];
        private readonly RingQueue<Passenger> _waiting = new RingQueue<Passenger>(MaxWaiting);
        private float _passengerTimer;

        public const int MaxLevel = 3;

        /// <summary>Grows with every delivery: goods the town wants and travellers who arrive.</summary>
        public int Growth { get; private set; }
        public int Level => Growth >= CityPoints ? 3 : Growth >= TownPoints ? 2 : 1;
        public float LevelProgress => Level == 3 ? 1f : Level == 2 ? (Growth - TownPoints) / (float)(CityPoints - TownPoints) : Growth / (float)TownPoints;
        public string Rank => Level == 3 ? "City" : Level == 2 ? "Town" : "Village";

        /// <summary>Adds deliveries; true when the town reaches a new level.</summary>
        public bool Grow(int points)
        {
            int before = Level;
            Growth += points;
            return Level > before;
        }

        public int Index { get; }
        public string Name { get; }
        /// <summary>First platform cell; the second is one step along the platform axis.</summary>
        public Cell Platform { get; }
        public bool EastWest { get; }
        public float PassengerInterval { get; }

        // Creates a town with its goods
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

        // Is this cell part of the station?
        public bool IsPlatform(Cell cell) => cell == Platform || cell == PlatformEnd;

        // Does the town make or want this good?
        public Demand DemandFor(Good good) => _demand[(int)good];

        // Does the town make this good?
        public bool Produces(Good good) => _demand[(int)good] == Demand.Produces;

        public int WaitingCount => _waiting.Count;

        // Price we pay here
        public int BuyPrice(Good good)
        {
            if (!Produces(good)) return 0;
            float price = Goods.BasePrice(good) * ProduceFactor * (1f + _shortage[(int)good]);
            return Math.Max(1, (int)MathF.Round(price));
        }

        // Money we get here
        public int SellPrice(Good good)
        {
            float factor = _demand[(int)good] == Demand.Wants ? WantFactor : _demand[(int)good] == Demand.Produces ? ProduceFactor * 0.8f : 1f;
            float price = Goods.BasePrice(good) * factor * (1f + LevelBonus * (Level - 1)) * (1f - _glut[(int)good]);
            return Math.Max(1, (int)MathF.Round(price));
        }

        // Buying makes the price go up
        public void NoteBought(Good good, int units) =>
            _shortage[(int)good] = Math.Min(MaxPressure, _shortage[(int)good] + units * PressurePerUnit);

        // Selling makes the price go down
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
            _passengerTimer += PassengerInterval * (1f - 0.2f * (Level - 1));

            if (_waiting.Count >= MaxWaiting) return;
            int to = pickDestination();
            if (to < 0 || to == Index) return;
            _waiting.Enqueue(new Passenger(Index, to, fareTo(to)));
        }

        // Copies the town into a save object
        public CitySave Save()
        {
            var save = new CitySave { growth = Growth, glut = (float[])_glut.Clone(), shortage = (float[])_shortage.Clone(), waiting = new RiderSave[_waiting.Count] };
            for (int i = 0; i < save.waiting.Length; i++)
            {
                var p = _waiting.Dequeue();
                save.waiting[i] = new RiderSave(p);
                _waiting.Enqueue(p);
            }
            return save;
        }

        // Reads the town back from a save
        public void Load(CitySave save)
        {
            Growth = save.growth;
            for (int i = 0; i < Goods.Count && i < save.glut.Length; i++)
            {
                _glut[i] = save.glut[i];
                _shortage[i] = save.shortage[i];
            }
            _waiting.Clear();
            foreach (var r in save.waiting) AddWaiting(r.ToPassenger());
        }

        // Adds a passenger to the queue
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
