using System;

namespace Game.Simulation
{
    public enum SessionState
    {
        Playing,
        Won,
        Lost
    }

    /// <summary>
    /// One run of the game, free of Unity: map, money, towns, train and the rules that tie them.
    /// Station: load, board, add wagons. Journey: throttle and switches. Market: sell and drop off.
    /// Growth: lay rails to reach new towns.
    /// </summary>
    public sealed class GameSession
    {
        public const float CellSize = 6f;
        public const float DockSpeed = 0.3f;
        private const float Friction = 2.5f;
        private const float UpkeepBase = 0.5f;
        private const float UpkeepPerWagon = 0.12f;

        private readonly bool[] _flood;
        private readonly bool[] _connected;
        private readonly Random _rng;
        private float _upkeep;
        private bool _networkDirty = true;
        private bool _wasBlocked;

        public LevelDefinition Level { get; }
        public TrackGrid Grid { get; }
        public Wallet Wallet { get; }
        public TrackEditor Editor { get; }
        public City[] Cities { get; }
        public Train Train { get; }
        public SessionState State { get; private set; }
        public City DockedCity { get; private set; }
        public int ConnectedCount { get; private set; }
        public float Elapsed { get; private set; }
        public int Earned { get; private set; }
        public int Delivered { get; private set; }

        public event Action<string> Message;
        /// <summary>Money gained by a sale or a fare, with a short reason.</summary>
        public event Action<int, string> Income;
        public event Action<City> Docked;
        public event Action<SessionState> StateChanged;
        public event Action NetworkChanged;

        public GameSession(LevelDefinition level)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            _rng = new Random(level.Seed);
            Grid = new TrackGrid(level.Width, level.Height);
            Wallet = new Wallet(level.StartMoney);
            Editor = new TrackEditor(Grid, Wallet, IsUnderTrain);
            _flood = new bool[Grid.CellCount];

            Cities = new City[level.Cities.Length];
            _connected = new bool[Cities.Length];
            for (int i = 0; i < Cities.Length; i++)
            {
                var s = level.Cities[i];
                Cities[i] = new City(i, s.Name, s.Platform, s.EastWest, s.PassengerInterval, s.Produces, s.Wants);
            }

            foreach (var cell in level.Obstacles) Grid.MarkBlocked(cell);

            foreach (var city in Cities)
            {
                var piece = new TrackPiece(PieceKind.Straight, city.EastWest ? 1 : 0);
                Grid.MarkStation(city.Platform, piece);
                Grid.MarkStation(city.PlatformEnd, piece);
                foreach (var lot in BuildingLots(city)) Grid.MarkBlocked(lot);
            }

            foreach (var placed in level.StarterRails) Grid.Set(placed.Cell, placed.Piece);

            var home = Cities[level.StartCity];
            var head = new TrackWalker(Grid, CellSize, home.PlatformEnd, home.EastWest ? Side.West : Side.South, CellSize * 0.75f);
            Train = new Train(head);
            if (level.StartWagons != null)
                foreach (var kind in level.StartWagons) Train.TryAddWagon(kind);

            Grid.Changed += _ => _networkDirty = true;
            RefreshNetwork();
            DockedCity = home;
        }

        /// <summary>The two cells beside a platform where the town's houses stand.</summary>
        public static Cell[] BuildingLots(City city)
        {
            var side = city.EastWest ? Side.North : Side.East;
            return new[] { city.Platform.Step(side), city.PlatformEnd.Step(side) };
        }

        public bool IsConnected(int city) => city >= 0 && city < _connected.Length && _connected[city];

        public bool IsUnderTrain(Cell cell) => Train != null && Train.Occupies(cell);

        public bool IsWon => ConnectedCount == Cities.Length && Wallet.Money >= Level.TargetMoney;

        /// <summary>Advances the world. Throttle: +1 is W (forward), -1 is S (brake, then reverse).</summary>
        public void Tick(float dt, float throttle)
        {
            if (State != SessionState.Playing || dt <= 0f) return;
            Elapsed += dt;

            if (_networkDirty) RefreshNetwork();

            foreach (var city in Cities)
            {
                var c = city;
                city.Tick(dt, () => PickDestination(c.Index), to => FareBetween(c.Index, to));
            }

            Drive(dt, throttle);
            UpdateDock();
            PayUpkeep(dt);
            CheckEnd();
        }

        public int BuyGood(Good good)
        {
            var city = DockedCity;
            if (city == null) { Say("Önce bir istasyonda dur."); return 0; }
            if (!city.Produces(good)) { Say($"{city.Name} {Goods.Name(good)} üretmiyor."); return 0; }

            Wagon target = null;
            foreach (var w in Train.Wagons)
                if (w.Accepts(good) && w.Amount > 0) { target = w; break; }
            if (target == null)
                foreach (var w in Train.Wagons)
                    if (w.Accepts(good)) { target = w; break; }
            if (target == null) { Say("Boş yük vagonu yok."); return 0; }

            int bought = 0;
            while (target.Free > 0)
            {
                int price = city.BuyPrice(good);
                if (!Wallet.TrySpend(price)) break;
                target.AddCargo(good, 1);
                city.NoteBought(good, 1);
                bought++;
            }

            if (bought == 0) Say("Para yetmiyor.");
            return bought;
        }

        public int SellGood(Good good)
        {
            var city = DockedCity;
            if (city == null) { Say("Önce bir istasyonda dur."); return 0; }
            if (Train.CargoOf(good) == 0) return 0;

            int revenue = 0;
            int units = 0;
            foreach (var w in Train.Wagons)
            {
                while (w.TakeCargo(good, 1) == 1)
                {
                    revenue += city.SellPrice(good);
                    city.NoteSold(good, 1);
                    units++;
                }
            }

            Wallet.Add(revenue);
            Earned += revenue;
            Income?.Invoke(revenue, $"{units} {Goods.Name(good)}");
            CheckEnd();
            return revenue;
        }

        public bool BuyWagon(WagonKind kind)
        {
            if (DockedCity == null) { Say("Vagon sadece istasyonda alınır."); return false; }
            if (Train.Wagons.Count >= Train.MaxWagons) { Say($"En fazla {Train.MaxWagons} vagon."); return false; }

            int price = Wagon.Price(kind);
            if (!Wallet.CanPay(price)) { Say("Para yetmiyor."); return false; }
            if (!Train.TryAddWagon(kind)) { Say("Arkada yeni vagona yer yok. Daha uzun ray döşe."); return false; }

            Wallet.TrySpend(price);
            Train.Speed = 0f;
            BoardAndAlight();
            return true;
        }

        public EditResult ToggleSwitch(Cell cell)
        {
            var result = Editor.ToggleSwitch(cell);
            if (result == EditResult.UnderTrain) Say("Tren makasın üstündeyken çevrilemez.");
            return result;
        }

        private void Drive(float dt, float throttle)
        {
            float speed = Train.Speed;
            float accel = Train.Acceleration;
            float max = Train.MaxSpeed;

            if (throttle > 0.01f)
                speed += throttle * accel * (speed < 0f ? 2f : 1f) * dt;
            else if (throttle < -0.01f)
                speed += throttle * accel * (speed > 0f ? 2f : 1f) * dt;
            else
                speed = MoveTowards(speed, 0f, Friction * dt);

            speed = Math.Clamp(speed, -max * 0.5f, max);

            float wanted = speed * dt;
            float moved = Train.Move(wanted);
            bool blocked = Math.Abs(moved) < Math.Abs(wanted) - 0.0001f;
            if (blocked)
            {
                if (!_wasBlocked && Math.Abs(speed) > 2f) Say("Ray bitti. Geri gitmek için S.");
                speed = 0f;
            }
            _wasBlocked = blocked;
            Train.Speed = speed;
        }

        private void UpdateDock()
        {
            City now = null;
            if (Math.Abs(Train.Speed) < DockSpeed)
                foreach (var city in Cities)
                    if (city.IsPlatform(Train.Head.Cell)) { now = city; break; }

            if (now != DockedCity)
            {
                DockedCity = now;
                if (now != null) Docked?.Invoke(now);
            }

            if (DockedCity != null) BoardAndAlight();
        }

        private void BoardAndAlight()
        {
            var city = DockedCity;
            if (city == null) return;

            int fares = 0;
            int people = 0;
            foreach (var w in Train.Wagons)
            {
                fares += w.Alight(city.Index, out int n);
                people += n;
            }

            if (people > 0)
            {
                Wallet.Add(fares);
                Earned += fares;
                Delivered += people;
                Income?.Invoke(fares, $"{people} yolcu");
            }

            if (Train.FreeSeats > 0)
                city.Board(p => IsConnected(p.To), Train.Seat);
        }

        private void PayUpkeep(float dt)
        {
            if (Math.Abs(Train.Speed) < DockSpeed) return;
            _upkeep += (UpkeepBase + UpkeepPerWagon * Train.Wagons.Count) * dt;
            if (_upkeep < 1f) return;

            int whole = (int)_upkeep;
            _upkeep -= whole;
            Wallet.Add(-whole);
        }

        private void CheckEnd()
        {
            if (State != SessionState.Playing) return;

            if (_networkDirty) RefreshNetwork();

            if (IsWon) SetState(SessionState.Won);
            else if (Wallet.Money <= 0 && Train.IsEmpty) SetState(SessionState.Lost);
        }

        private void SetState(SessionState state)
        {
            State = state;
            Train.Speed = 0f;
            StateChanged?.Invoke(state);
        }

        private void RefreshNetwork()
        {
            _networkDirty = false;
            Grid.Flood(Cities[Level.StartCity].Platform, _flood);

            int count = 0;
            for (int i = 0; i < Cities.Length; i++)
            {
                bool linked = Grid.IsVisited(_flood, Cities[i].Platform) || Grid.IsVisited(_flood, Cities[i].PlatformEnd);
                if (linked && !_connected[i] && i != Level.StartCity) Say($"{Cities[i].Name} hatta bağlandı!");
                _connected[i] = linked;
                if (linked) count++;
            }

            ConnectedCount = count;
            NetworkChanged?.Invoke();
        }

        private int PickDestination(int from)
        {
            int pick = _rng.Next(Cities.Length - 1);
            return pick >= from ? pick + 1 : pick;
        }

        private int FareBetween(int from, int to) =>
            12 + 5 * Cities[from].Platform.ManhattanTo(Cities[to].Platform);

        private void Say(string text) => Message?.Invoke(text);

        private static float MoveTowards(float value, float target, float step)
        {
            if (Math.Abs(target - value) <= step) return target;
            return value + Math.Sign(target - value) * step;
        }
    }
}
