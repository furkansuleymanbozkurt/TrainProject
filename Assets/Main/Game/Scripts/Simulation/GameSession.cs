using System;
using System.Collections.Generic;
using Game.Collections;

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
    /// Station: load, board, add wagons. Journey: pick a town, drive there. Market: sell and drop off.
    /// Growth: lay rails to reach new towns, improve the locomotive.
    /// </summary>
    public sealed class GameSession
    {
        public const float CellSize = 6f;
        public const float DockSpeed = 0.3f;
        public const int MaxContracts = 3;
        /// <summary>How long an empty purse and an empty train are tolerated.</summary>
        public const float BrokeSeconds = 20f;

        private const float Friction = 2.5f;
        private const float AssistBrake = 6f;
        private const float StopShort = CellSize * 0.25f;
        private const float UpkeepBase = 0.4f;
        private const float UpkeepPerWagon = 0.1f;
        private const float FirstContract = 40f;

        private readonly bool[] _flood;
        private readonly bool[] _connected;
        private readonly bool[] _everConnected;
        private readonly bool[] _traded = new bool[Goods.Count];
        private readonly Random _rng;
        private readonly RoutePlanner _planner;
        private readonly List<Contract> _contracts = new List<Contract>(MaxContracts);
        private readonly MarketRow[] _rows = new MarketRow[Goods.Count];
        private readonly MarketRow[] _scratch = new MarketRow[Goods.Count];
        private readonly Func<int>[] _pickers;
        private readonly Func<int, int>[] _fares;
        private readonly Func<Passenger, bool> _canBoard;
        private readonly Func<Passenger, bool> _seat;

        private float _upkeep;
        private float _contractTimer = FirstContract;
        private float _broke;
        private bool _networkDirty = true;
        private bool _wasBlocked;
        private bool _brakeLatch;
        private bool _throttleLatch;
        private bool _playOn;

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
        public int ContractsDone { get; private set; }
        /// <summary>The trip to the chosen town, or null when driving freely.</summary>
        public Route Route { get; private set; }
        public IReadOnlyList<Contract> Contracts => _contracts;
        /// <summary>Slows the train down in time to stop at the chosen town.</summary>
        public bool StationAssist { get; set; } = true;
        public bool ContractsEnabled { get; set; } = true;
        public bool Broke => _broke > 0f;

        public event Action<string> Message;
        /// <summary>Money gained by a sale or a fare, with a short reason.</summary>
        public event Action<int, string> Income;
        public event Action<City> Docked;
        public event Action<SessionState> StateChanged;
        public event Action NetworkChanged;
        public event Action RouteChanged;
        public event Action<City> TownGrew;
        public event Action<City> TownLinked;
        public event Action<Contract> ContractOffered;
        public event Action<Contract> ContractDone;
        public event Action TurnedAround;

        // Starts a level: map, money, towns and train
        public GameSession(LevelDefinition level)
        {
            Level = level ?? throw new ArgumentNullException(nameof(level));
            _rng = new Random(level.Seed);
            Grid = new TrackGrid(level.Width, level.Height);
            Wallet = new Wallet(level.StartMoney);
            Editor = new TrackEditor(Grid, Wallet, IsUnderTrain);
            _planner = new RoutePlanner(Grid, CellSize);
            _flood = new bool[Grid.CellCount];
            _canBoard = p => IsConnected(p.To);
            _seat = p => Train.Seat(p);

            Cities = new City[level.Cities.Length];
            _connected = new bool[Cities.Length];
            _everConnected = new bool[Cities.Length];
            _pickers = new Func<int>[Cities.Length];
            _fares = new Func<int, int>[Cities.Length];
            for (int i = 0; i < Cities.Length; i++)
            {
                var s = level.Cities[i];
                Cities[i] = new City(i, s.Name, s.Platform, s.EastWest, s.PassengerInterval, s.Produces, s.Wants);
                int from = i;
                _pickers[i] = () => PickDestination(from);
                _fares[i] = to => FareBetween(from, to);
                if (s.Produces != null) foreach (var g in s.Produces) _traded[(int)g] = true;
            }

            foreach (var cell in level.Obstacles) Grid.MarkBlocked(cell);
            foreach (var cell in level.Trees) Grid.MarkBlocked(cell);
            foreach (var cell in level.Water) Grid.MarkWater(cell);

            foreach (var city in Cities)
            {
                var piece = new TrackPiece(PieceKind.Straight, city.EastWest ? 1 : 0);
                Grid.MarkStation(city.Platform, piece);
                Grid.MarkStation(city.PlatformEnd, piece);
                foreach (var lot in BuildingLots(city)) Grid.MarkBlocked(lot);
            }

            foreach (var placed in level.StarterRails) Grid.Set(placed.Cell, placed.Piece);

            var home = Cities[level.StartCity];
            Train = new Train(new TrackWalker(Grid, CellSize, home.PlatformEnd, home.EastWest ? Side.West : Side.South, CellSize * 0.75f));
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

        // Is this town connected by rails?
        public bool IsConnected(int city) => city >= 0 && city < _connected.Length && _connected[city];

        // Is the train on this cell?
        public bool IsUnderTrain(Cell cell) => Train != null && Train.Occupies(cell);

        public bool IsWon => !Level.Endless && ConnectedCount == Cities.Length && Wallet.Money >= Level.TargetMoney;

        /// <summary>Advances the world. Throttle: +1 is W (forward), -1 is S (brake; press again to reverse).</summary>
        public void Tick(float dt, float throttle)
        {
            if (State != SessionState.Playing || dt <= 0f) return;
            Elapsed += dt;

            if (_networkDirty) RefreshNetwork();

            for (int i = 0; i < Cities.Length; i++) Cities[i].Tick(dt, _pickers[i], _fares[i]);

            FollowRoute();
            Drive(dt, throttle);
            UpdateDock();
            PayUpkeep(dt);
            TickContracts(dt);
            CheckEnd(dt);
        }

        // ----- station -----

        /// <summary>Fills one cargo wagon with a good made here.</summary>
        public int BuyGood(Good good)
        {
            var city = DockedCity;
            if (city == null) { Say("Stop at a station first."); return 0; }
            if (!city.Produces(good)) { Say($"{city.Name} does not make {Goods.Name(good)}."); return 0; }

            Wagon target = null;
            foreach (var w in Train.Wagons)
                if (w.Accepts(good) && w.Amount > 0) { target = w; break; }
            if (target == null)
                foreach (var w in Train.Wagons)
                    if (w.Accepts(good)) { target = w; break; }
            if (target == null) { Say("No free cargo wagon."); return 0; }

            int bought = 0;
            while (target.Free > 0)
            {
                int price = city.BuyPrice(good);
                if (!Wallet.TrySpend(price)) break;
                target.AddCargo(good, 1);
                city.NoteBought(good, 1);
                bought++;
            }

            if (bought == 0) Say("Not enough money.");
            return bought;
        }

        // Sells one kind of good to the town, returns the money
        public int SellGood(Good good)
        {
            var city = DockedCity;
            if (city == null) { Say("Stop at a station first."); return 0; }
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
            FillContracts(good, city, units);
            if (city.DemandFor(good) == Demand.Wants) Grow(city, units);
            CheckEnd(0f);
            return revenue;
        }

        /// <summary>Sells everything this town wants, and whatever an open order here asks for.</summary>
        public int SellWanted()
        {
            int total = 0;
            for (int g = 0; g < Goods.Count && DockedCity != null; g++)
            {
                var good = (Good)g;
                if (Train.CargoOf(good) > 0 && (DockedCity.DemandFor(good) == Demand.Wants || HasContract(good, DockedCity.Index)))
                    total += SellGood(good);
            }
            return total;
        }

        // Buys a new wagon at a station
        public bool BuyWagon(WagonKind kind)
        {
            if (DockedCity == null) { Say("You can buy wagons only at a station."); return false; }
            if (Train.Wagons.Count >= Train.MaxWagons) { Say($"You can have {Train.MaxWagons} wagons at most."); return false; }

            int price = Wagon.Price(kind);
            if (!Wallet.CanPay(price)) { Say("Not enough money."); return false; }
            if (!Train.TryAddWagon(kind)) { Say("No room for a new wagon. Lay some rails at the end of the station."); return false; }

            Wallet.TrySpend(price);
            Train.Speed = 0f;
            if (Route != null) Replan();
            BoardAndAlight();
            return true;
        }

        /// <summary>Sells an empty wagon for half its price.</summary>
        public bool SellWagon(LinkedNode<Wagon> node)
        {
            if (DockedCity == null) { Say("You can sell wagons only at a station."); return false; }
            if (!node.Value.IsEmpty) { Say("Empty the wagon first."); return false; }
            Train.RemoveWagon(node);
            Wallet.Add(Wagon.Price(node.Value.Kind) / 2);
            if (Route != null) Replan();
            return true;
        }

        // Buys an upgrade for the train
        public bool BuyUpgrade(UpgradeKind kind)
        {
            if (DockedCity == null) { Say("The workshop is open only at a station."); return false; }
            int level = Train.UpgradeLevel(kind);
            if (level >= Upgrades.MaxLevel) return false;
            if (!Wallet.TrySpend(Upgrades.Price(level))) { Say("Not enough money."); return false; }
            Train.SetUpgrade(kind, level + 1);
            return true;
        }

        /// <summary>Market table for the docked town, best trade first. The array is reused between calls.</summary>
        public MarketRow[] Market(out int count)
        {
            count = 0;
            var city = DockedCity;
            if (city == null) return _rows;

            for (int g = 0; g < Goods.Count; g++)
            {
                var good = (Good)g;
                if (!_traded[g] && Train.CargoOf(good) == 0) continue;

                int best = -1, price = 0;
                foreach (var c in Cities)
                {
                    if (c == city || !IsConnected(c.Index)) continue;
                    int p = c.SellPrice(good);
                    if (p <= price) continue;
                    price = p;
                    best = c.Index;
                }

                _rows[count++] = new MarketRow
                {
                    Good = good, Buy = city.BuyPrice(good), SellHere = city.SellPrice(good),
                    BestCity = best, BestPrice = price, Onboard = Train.CargoOf(good)
                };
            }

            MergeSort.Sort(_rows, count, _scratch, ByRank);
            return _rows;
        }

        private static readonly Comparison<MarketRow> ByRank = (a, b) => b.Rank.CompareTo(a.Rank);

        // ----- journey -----

        /// <summary>Plans the trip to a town. Junctions are set on the way; a standing train turns around if that is shorter.</summary>
        public bool SetDestination(int cityIndex)
        {
            var city = Cities[cityIndex];
            if (city == DockedCity) { Say($"You are already at {city.Name}."); return false; }

            bool standing = Math.Abs(Train.Speed) < DockSpeed;
            Route route;
            if (standing)
            {
                // Both ends may lead, and a junction under the leading car can still be thrown.
                var ahead = FindStanding(city, Train.Head.Cell, Train.Head.Entry);
                var behind = FindStanding(city, Train.Rear.Cell, Train.Rear.Exit);
                if (behind != null && (ahead == null || behind.Length < ahead.Length))
                {
                    TurnAround();
                    ahead = FindStanding(city, Train.Head.Cell, Train.Head.Entry);
                }
                if (ahead != null) Train.SteerHead(ahead.Steps[0].Exit);
                route = ahead;
            }
            else
            {
                route = Find(city, 1);
                var back = Find(city, -1);
                if (back != null && (route == null || back.Length * 1.6f + 12f < route.Length)) route = back;
            }

            if (route == null)
            {
                Say(standing ? $"There is no line to {city.Name}. Lay rails first." : $"Stop first, then choose {city.Name} again.");
                return false;
            }

            Route = route;
            _throttleLatch = false;
            RouteChanged?.Invoke();
            return true;
        }

        // Cancels the trip
        public void ClearDestination()
        {
            if (Route == null) return;
            Route = null;
            RouteChanged?.Invoke();
        }

        /// <summary>Runs the locomotive to the other end of a standing train.</summary>
        public bool TurnAround()
        {
            if (Math.Abs(Train.Speed) >= DockSpeed) { Say("Stop the train first."); return false; }
            Train.TurnAround();
            if (Route != null) Replan();
            TurnedAround?.Invoke();
            return true;
        }

        // Changes the way of a switch
        public EditResult ToggleSwitch(Cell cell)
        {
            var result = Editor.ToggleSwitch(cell);
            if (result == EditResult.UnderTrain) Say("You cannot change a switch under the train.");
            if (result == EditResult.Ok) ClearDestination();
            return result;
        }

        /// <summary>Metres of rail left to the stopping point of the route.</summary>
        public float RouteRemaining
        {
            get
            {
                if (Route == null) return 0f;
                float left = -StopShort;
                for (int i = Route.At; i < Route.Count; i++) left += TrackGeometry.Length(Route.Steps[i].Entry, Route.Steps[i].Exit, CellSize);
                var car = Leader(Route.Direction);
                return left - (Route.Direction > 0 ? car.Progress : car.PieceLength - car.Progress);
            }
        }

        private TrackWalker Leader(int direction) => direction > 0 ? Train.Head : Train.Rear;

        // Finds the shortest path to a town (Dijkstra)
        private Route Find(City city, int direction)
        {
            var car = Leader(direction);
            var route = direction > 0
                ? _planner.Find(car.Cell, car.Entry, car.Exit, city)
                : _planner.Find(car.Cell, car.Exit, car.Entry, city);
            if (route != null) route.Direction = direction;
            return route;
        }

        private Route FindStanding(City city, Cell cell, Side entry)
        {
            Route best = null;
            for (int s = 0; s < 4; s++)
            {
                if (!Grid[cell].CanLink(entry, (Side)s)) continue;
                var route = _planner.Find(cell, entry, (Side)s, city);
                if (route == null || (best != null && best.Length <= route.Length)) continue;
                route.Direction = 1;
                best = route;
            }
            return best;
        }

        // Finds the path again when needed
        private void Replan()
        {
            var city = Cities[Route.City];
            Route = Find(city, Route.Direction) ?? Find(city, -Route.Direction);
            RouteChanged?.Invoke();
        }

        // Sets the switches in front of the train
        private void FollowRoute()
        {
            if (Route == null) return;

            var cell = Leader(Route.Direction).Cell;
            if (Route.At + 1 < Route.Count && cell == Route.Steps[Route.At + 1].Cell) Route.At++;
            else if (cell != Route.Steps[Route.At].Cell)
            {
                Replan();
                if (Route == null) return;
            }

            for (int i = Route.At + 1; i < Route.Count && i <= Route.At + 3; i++)
            {
                var step = Route.Steps[i];
                var piece = Grid[step.Cell];
                if (!piece.IsJunction || Train.Occupies(step.Cell)) continue;
                int state = piece.StateFor(step.Entry, step.Exit);
                if (state != piece.State) Grid.Set(step.Cell, piece.WithState(state));
            }
        }

        // Moves the train: speed, brake and stopping at the station
        private void Drive(float dt, float throttle)
        {
            float speed = Train.Speed;
            float accel = Train.Acceleration;
            float max = Train.MaxSpeed;

            // S brakes first; it only reverses after it was let go. After an assisted stop W has to be let go too.
            if (Math.Abs(throttle) < 0.01f) _brakeLatch = _throttleLatch = false;
            if (_throttleLatch) throttle = 0f;
            if (throttle < 0f && speed > 0.01f || throttle > 0f && speed < -0.01f) _brakeLatch = true;

            if (_brakeLatch && Math.Abs(throttle) > 0.01f)
                speed = MoveTowards(speed, 0f, accel * 2.2f * dt);
            else if (Math.Abs(throttle) > 0.01f)
                speed += throttle * accel * dt;
            else
                speed = MoveTowards(speed, 0f, Friction * dt);

            speed = Math.Clamp(speed, -max * 0.6f, max);
            float wanted = speed * dt;

            bool arriving = false;
            if (StationAssist && Route != null && speed * Route.Direction > 0f)
            {
                float left = Math.Max(0f, RouteRemaining);
                float limit = MathF.Sqrt(2f * AssistBrake * left) + 0.4f;
                if (Math.Abs(speed) > limit) speed = limit * Route.Direction;
                wanted = speed * dt;
                if (Math.Abs(wanted) >= left - 0.02f)
                {
                    wanted = left * Route.Direction;
                    arriving = true;
                }
            }

            float moved = Train.Move(wanted);
            bool blocked = Math.Abs(moved) < Math.Abs(wanted) - 0.0001f;
            if (blocked)
            {
                if (!_wasBlocked && Math.Abs(speed) > 1.5f) Say("End of the line! Lay rails, or turn the train with T.");
                speed = 0f;
            }
            if (arriving)
            {
                speed = 0f;
                _throttleLatch = true;
            }
            _wasBlocked = blocked;
            Train.Speed = speed;
        }

        // Which town is the train standing at?
        private City CityUnderTrain()
        {
            foreach (var city in Cities)
                if (city.IsPlatform(Train.Head.Cell)) return city;
            foreach (var w in Train.Wagons)
                foreach (var city in Cities)
                    if (city.IsPlatform(w.Walker.Cell)) return city;
            return null;
        }

        // Checks if the train arrived at a station or left it
        private void UpdateDock()
        {
            City now = Math.Abs(Train.Speed) < DockSpeed ? CityUnderTrain() : null;

            if (now != DockedCity)
            {
                DockedCity = now;
                if (now != null)
                {
                    if (Route != null && Route.City == now.Index) ClearDestination();
                    Docked?.Invoke(now);
                }
            }

            if (DockedCity != null) BoardAndAlight();
        }

        // Passengers get off and pay, new ones get on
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
                fares = (int)MathF.Round(fares * Train.FareFactor);
                Wallet.Add(fares);
                Earned += fares;
                Delivered += people;
                Income?.Invoke(fares, $"{people} passenger{(people == 1 ? "" : "s")}");
                Grow(city, people * 2);
            }

            if (Train.FreeSeats > 0 && city.WaitingCount > 0) city.Board(_canBoard, _seat);
        }

        // Gives growth points to a town
        private void Grow(City city, int points)
        {
            if (city.Grow(points)) TownGrew?.Invoke(city);
        }

        // Pays for coal while the train moves
        private void PayUpkeep(float dt)
        {
            if (Math.Abs(Train.Speed) < DockSpeed) return;
            _upkeep += (UpkeepBase + UpkeepPerWagon * Train.Wagons.Count) * Train.CoalFactor * dt;
            if (_upkeep < 1f) return;

            int whole = (int)_upkeep;
            _upkeep -= whole;
            Wallet.Add(-whole);
        }

        // ----- orders -----

        // Is there an open order for this good in this town?
        public bool HasContract(Good good, int city)
        {
            foreach (var c in _contracts)
                if (c.Good == good && c.City == city) return true;
            return false;
        }

        // Counts down the orders and removes the late ones
        private void TickContracts(float dt)
        {
            for (int i = _contracts.Count - 1; i >= 0; i--)
            {
                var c = _contracts[i];
                c.TimeLeft -= dt;
                if (c.TimeLeft > 0f) continue;
                _contracts.RemoveAt(i);
                Say($"The order from {Cities[c.City].Name} ran out of time.");
            }

            if (!ContractsEnabled || _contracts.Count >= MaxContracts) return;
            _contractTimer -= dt;
            if (_contractTimer > 0f) return;
            _contractTimer = TryOffer() ? 35f + (float)_rng.NextDouble() * 25f : 10f;
        }

        // Creates a new order
        private bool TryOffer()
        {
            if (ConnectedCount < 2) return false;

            // A few random tries are enough; a miss just waits for the next one.
            for (int attempt = 0; attempt < 12; attempt++)
            {
                var city = Cities[_rng.Next(Cities.Length)];
                var good = (Good)_rng.Next(Goods.Count);
                if (!IsConnected(city.Index) || city.Produces(good) || HasContract(good, city.Index)) continue;

                City maker = null;
                foreach (var c in Cities)
                    if (c.Produces(good) && IsConnected(c.Index)) { maker = c; break; }
                if (maker == null) continue;

                int distance = maker.Platform.ManhattanTo(city.Platform);
                int units = Elapsed > 240f && _rng.Next(2) == 0 ? 20 : 10;
                int reward = (int)(units * Goods.BasePrice(good) * 0.9f) + 4 * distance + 30;
                var contract = new Contract(good, units, city.Index, reward / 5 * 5, 80f + 5f * distance + units * 3f);
                _contracts.Add(contract);
                ContractOffered?.Invoke(contract);
                return true;
            }
            return false;
        }

        // Adds sold goods to the open orders
        private void FillContracts(Good good, City city, int units)
        {
            for (int i = _contracts.Count - 1; i >= 0 && units > 0; i--)
            {
                var c = _contracts[i];
                if (c.Good != good || c.City != city.Index) continue;
                int used = Math.Min(units, c.Missing);
                c.Delivered += used;
                units -= used;
                if (c.Missing > 0) continue;

                _contracts.RemoveAt(i);
                ContractsDone++;
                Wallet.Add(c.Reward);
                Earned += c.Reward;
                ContractDone?.Invoke(c);
            }
        }

        // ----- goals -----

        /// <summary>After a win: keep the railway and play without a goal.</summary>
        public void PlayOn()
        {
            if (State != SessionState.Won) return;
            _playOn = true;
            State = SessionState.Playing;
        }

        // Checks if the player won or lost
        private void CheckEnd(float dt)
        {
            if (State != SessionState.Playing) return;
            if (_networkDirty) RefreshNetwork();

            if (IsWon && !_playOn)
            {
                SetState(SessionState.Won);
                return;
            }

            if (Wallet.Money > 0 || !Train.IsEmpty)
            {
                _broke = 0f;
                return;
            }

            if (_broke == 0f && dt > 0f) Say("Your purse and train are empty! Undo your last action or find passengers.");
            _broke += dt;
            if (_broke >= BrokeSeconds) SetState(SessionState.Lost);
        }

        // Changes the game state (playing, won, lost)
        private void SetState(SessionState state)
        {
            State = state;
            Train.Speed = 0f;
            StateChanged?.Invoke(state);
        }

        // Finds which towns are connected (BFS)
        private void RefreshNetwork()
        {
            _networkDirty = false;
            Grid.Flood(Cities[Level.StartCity].Platform, _flood);

            int count = 0;
            for (int i = 0; i < Cities.Length; i++)
            {
                bool linked = Grid.IsVisited(_flood, Cities[i].Platform) || Grid.IsVisited(_flood, Cities[i].PlatformEnd);
                bool fresh = linked && !_everConnected[i];
                _connected[i] = linked;
                if (linked) count++;
                if (!fresh) continue;
                _everConnected[i] = true;
                if (i != Level.StartCity) TownLinked?.Invoke(Cities[i]);
            }

            ConnectedCount = count;
            if (Route != null && Train != null) Replan();
            NetworkChanged?.Invoke();
        }

        // Picks a town for a new passenger
        private int PickDestination(int from)
        {
            if (!IsConnected(from) || ConnectedCount < 2) return -1;
            int skip = _rng.Next(ConnectedCount - 1);
            for (int i = 0; i < Cities.Length; i++)
            {
                if (i == from || !_connected[i]) continue;
                if (skip-- == 0) return i;
            }
            return -1;
        }

        // Ticket price: longer distance costs more
        private int FareBetween(int from, int to) =>
            6 + 2 * Cities[from].Platform.ManhattanTo(Cities[to].Platform);

        /// <summary>The next sensible move for a player who is not sure what to do.</summary>
        public Advice Advise()
        {
            var advice = new Advice { City = -1 };
            if (State != SessionState.Playing) return advice;

            if (DockedCity != null)
            {
                var rows = Market(out int count);
                for (int i = 0; i < count; i++)
                {
                    if (rows[i].Onboard == 0) continue;
                    if (DockedCity.DemandFor(rows[i].Good) != Demand.Wants && !HasContract(rows[i].Good, DockedCity.Index)) continue;
                    advice.Kind = AdviceKind.Sell;
                    advice.Good = rows[i].Good;
                    return advice;
                }

                for (int i = 0; i < count; i++)
                {
                    if (rows[i].Buy == 0 || rows[i].Profit < 3 || Train.RoomFor(rows[i].Good) == 0 || Wallet.Money < rows[i].Buy) continue;
                    advice.Kind = AdviceKind.Load;
                    advice.Good = rows[i].Good;
                    advice.City = rows[i].BestCity;
                    return advice;
                }
            }

            if (Route != null)
            {
                advice.City = Route.City;
                if (Math.Abs(Train.Speed) < 1f) advice.Kind = Route.Direction > 0 ? AdviceKind.Drive : AdviceKind.Reverse;
                return advice;
            }

            if (ConnectedCount < Cities.Length && (Wallet.Money > 330 || ConnectedCount < 2))
            {
                advice.Kind = AdviceKind.Connect;
                foreach (var c in Cities)
                    if (!IsConnected(c.Index)) { advice.City = c.Index; break; }
                return advice;
            }

            if (Math.Abs(Train.Speed) < 1f && ConnectedCount > 1) advice.Kind = AdviceKind.PickTown;
            return advice;
        }

        // ----- saving -----

        // Copies the game into a save object
        public SessionSave Save()
        {
            var save = new SessionSave
            {
                version = SessionSave.CurrentVersion, level = Level.Id, money = Wallet.Money, earned = Earned, delivered = Delivered,
                contractsDone = ContractsDone, elapsed = Elapsed, pieces = new int[Grid.CellCount],
                headX = Train.Head.Cell.X, headY = Train.Head.Cell.Y, headEntry = (int)Train.Head.Entry, headProgress = Train.Head.Progress,
                upgrades = new int[Upgrades.Count], wagons = new WagonSave[Train.Wagons.Count],
                cities = new CitySave[Cities.Length], contracts = new ContractSave[_contracts.Count]
            };

            for (int i = 0; i < save.pieces.Length; i++)
            {
                var p = Grid[new Cell(i % Grid.Width, i / Grid.Width)];
                save.pieces[i] = (int)p.Kind * 16 + p.Rotation * 4 + p.State;
            }
            for (int i = 0; i < save.upgrades.Length; i++) save.upgrades[i] = Train.UpgradeLevel((UpgradeKind)i);
            for (int i = 0; i < Cities.Length; i++) save.cities[i] = Cities[i].Save();

            int n = 0;
            foreach (var w in Train.Wagons)
            {
                var riders = new RiderSave[w.Riders.Count];
                for (int r = 0; r < riders.Length; r++) riders[r] = new RiderSave(w.Riders[r]);
                save.wagons[n++] = new WagonSave { kind = (int)w.Kind, good = (int)w.Good, amount = w.Amount, riders = riders };
            }
            for (int i = 0; i < _contracts.Count; i++)
            {
                var c = _contracts[i];
                save.contracts[i] = new ContractSave { good = (int)c.Good, units = c.Units, city = c.City, delivered = c.Delivered, reward = c.Reward, timeLeft = c.TimeLeft, duration = c.Duration };
            }
            return save;
        }

        /// <summary>Rebuilds a saved run on its level. Returns null when the save does not fit the level any more.</summary>
        public static GameSession Load(LevelDefinition level, SessionSave save)
        {
            if (save == null || save.version != SessionSave.CurrentVersion || save.level != level.Id) return null;
            if (save.pieces == null || save.pieces.Length != level.Width * level.Height) return null;
            if (save.cities == null || save.cities.Length != level.Cities.Length || save.wagons == null || save.upgrades == null) return null;

            var wagons = level.StartWagons;
            level.StartWagons = null;
            var s = new GameSession(level);
            level.StartWagons = wagons;

            for (int i = 0; i < save.pieces.Length; i++)
            {
                var cell = new Cell(i % level.Width, i / level.Width);
                int p = save.pieces[i];
                if (s.Grid.IsBuildable(cell)) s.Grid.Set(cell, new TrackPiece((PieceKind)(p / 16), (p / 4) & 3, p & 3));
            }

            var head = new Cell(save.headX, save.headY);
            if (!s.Grid[head].HasSide((Side)save.headEntry)) return null;
            s.Train.Relocate(new TrackWalker(s.Grid, CellSize, head, (Side)save.headEntry, save.headProgress));

            for (int i = 0; i < save.upgrades.Length && i < Upgrades.Count; i++) s.Train.SetUpgrade((UpgradeKind)i, save.upgrades[i]);
            foreach (var w in save.wagons)
            {
                if (!s.Train.TryAddWagon((WagonKind)w.kind)) return null;
                var wagon = s.Train.Wagons.Tail.Value;
                wagon.AddCargo((Good)w.good, w.amount);
                if (w.riders != null) foreach (var r in w.riders) wagon.Seat(r.ToPassenger());
            }
            for (int i = 0; i < s.Cities.Length; i++) s.Cities[i].Load(save.cities[i]);
            if (save.contracts != null)
                foreach (var c in save.contracts)
                    s._contracts.Add(new Contract((Good)c.good, c.units, c.city, c.reward, c.duration) { TimeLeft = c.timeLeft, Delivered = c.delivered });

            s.Wallet.Add(save.money - s.Wallet.Money);
            s.Earned = save.earned;
            s.Delivered = save.delivered;
            s.ContractsDone = save.contractsDone;
            s.Elapsed = save.elapsed;
            s.RefreshNetwork();
            s.DockedCity = s.CityUnderTrain();
            return s;
        }

        // Sends a message to the screen
        private void Say(string text) => Message?.Invoke(text);

        // Moves a number step by step to a target
        private static float MoveTowards(float value, float target, float step)
        {
            if (Math.Abs(target - value) <= step) return target;
            return value + Math.Sign(target - value) * step;
        }
    }
}
