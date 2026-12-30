using Game.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Runtime
{
    /// <summary>
    /// Owns one <see cref="GameSession"/> and the views around it. Reads the driver's keys, drives the
    /// simulation clock, turns simulation events into sounds and messages, and moves between menu and levels.
    /// </summary>
    public sealed class RailTownGame : MonoBehaviour
    {
        private enum Phase
        {
            Menu,
            Playing,
            Paused,
            Ended
        }

        private const float MaxStep = 1f / 30f;

        [SerializeField] private CameraFollow cameraRig;
        [SerializeField] private Camera viewCamera;

        private GameSession _session;
        private Transform _worldRoot;
        private TrainView _trainView;
        private WorldView _worldView;
        private RouteView _routeView;
        private BuildController _builder;
        private GameUI _ui;
        private Sfx _sfx;
        private Phase _phase = Phase.Menu;
        private int _level = -1;
        private float _clackDistance;
        private float _chuffTimer;

        public GameSession Session => _session;
        public Sfx Sfx => _sfx;
        public Camera ViewCamera => viewCamera;
        public CameraFollow CameraRig => cameraRig;
        public BuildController Builder => _builder;
        public WorldView World => _worldView;
        public RouteView Markers => _routeView;
        public GameUI UI => _ui;
        public bool Running => _phase == Phase.Playing;
        public int SpeedFactor { get; private set; } = 1;

        public StationPanel Station => _ui.Hud.Station;
        public RectTransform RailButton => _ui.Hud.RailButton;
        public RectTransform GoalBox => _ui.Hud.GoalBox;

        // Runs first: prepares the parts of the game
        private void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (cameraRig == null && viewCamera != null) cameraRig = viewCamera.GetComponent<CameraFollow>();
            _sfx = Ensure<Sfx>();
            _builder = Ensure<BuildController>();
            _ui = Ensure<GameUI>();
            VisualKit.Instance.Prepare();
        }

        private T Ensure<T>() where T : Component
        {
            var c = GetComponent<T>();
            return c != null ? c : gameObject.AddComponent<T>();
        }

        // Opens the main menu
        private void Start()
        {
            _ui.Init(this);
            _sfx.PlayMusic();
            ToMenu();
        }

        // ----- flow -----

        public bool HasLevel(string id) => IndexOf(id) >= 0;

        private static int IndexOf(string id)
        {
            var levels = LevelCatalogAsset.Levels;
            for (int i = 0; i < levels.Length; i++)
                if (levels[i].id == id) return i;
            return -1;
        }

        // Goes back to the main menu
        public void ToMenu()
        {
            if (_phase == Phase.Playing || _phase == Phase.Paused) SaveRun();
            _phase = Phase.Menu;
            _level = -1;
            SpeedFactor = 1;
            _ui.CloseHud();
            Open(new GameSession(LevelCatalog.Menu().Parse()));
            cameraRig.PlayerControl = false;
            cameraRig.Cinematic = true;
            cameraRig.Zoom = 19f;
            _ui.Menus.ShowTitle();
        }

        // Starts a level from the beginning
        public void StartLevel(int index)
        {
            Profile.DropRun();
            Play(index, new GameSession(LevelCatalogAsset.Levels[index].Parse()));
        }

        // Continues the saved game
        public void ContinueRun()
        {
            var save = Profile.LoadRun();
            int index = save == null ? -1 : IndexOf(save.level);
            var session = index < 0 ? null : GameSession.Load(LevelCatalogAsset.Levels[index].Parse(), save);
            if (session == null)
            {
                Debug.LogWarning("The saved run does not fit this version, deleting it.");
                Profile.DropRun();
                _ui.Menus.ShowTitle();
                return;
            }
            Play(index, session);
        }

        // Starts the same level again
        public void Restart() => StartLevel(_level);

        // Goes to the next level
        public void NextLevel()
        {
            var levels = LevelCatalogAsset.Levels;
            if (_level + 1 < levels.Length) StartLevel(_level + 1);
            else ToMenu();
        }

        /// <summary>Stays on the map after a win, without a goal.</summary>
        public void PlayOn()
        {
            _session.PlayOn();
            _phase = Phase.Playing;
            _ui.Menus.CloseAll();
            _ui.ShowHud(true);
        }

        private void Play(int index, GameSession session)
        {
            _level = index;
            SpeedFactor = 1;
            _ui.CloseHud();
            Open(session);
            session.StationAssist = Profile.Assist;
            _phase = Phase.Playing;
            cameraRig.Cinematic = false;
            cameraRig.PlayerControl = true;
            cameraRig.Zoom = 17f;
            cameraRig.Snap();
            _ui.OpenHud(index == 0 && !Profile.TutorialDone && session.Elapsed <= 0f);
            _sfx.Whistle();
            _trainView.Puff();
            if (_ui.Tutorial == null) _ui.Toast(session.Level.Name);
        }

        // Stops the game time
        public void Pause()
        {
            if (_phase != Phase.Playing) return;
            _phase = Phase.Paused;
            _sfx.Click();
            _ui.ShowHud(false);
            _ui.Menus.ShowPause();
        }

        // Continues after a pause
        public void Resume()
        {
            if (_phase != Phase.Paused) return;
            _phase = Phase.Playing;
            _ui.Menus.CloseAll();
            _ui.ShowHud(true);
        }

        // Closes the game
        public void Quit()
        {
            Profile.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // Saves the game to a file
        private void SaveRun()
        {
            if (_session != null && _level >= 0 && _session.State == SessionState.Playing) Profile.SaveRun(_session.Save());
        }

        private void OnApplicationQuit()
        {
            if (_phase == Phase.Playing || _phase == Phase.Paused) SaveRun();
        }

        // Builds the world for a session
        private void Open(GameSession session)
        {
            Unhook();
            if (_worldRoot != null) Destroy(_worldRoot.gameObject);
            _session = session;
            _session.Message += OnMessage;
            _session.Income += OnIncome;
            _session.Docked += OnDocked;
            _session.StateChanged += OnStateChanged;
            _session.TownGrew += OnTownGrew;
            _session.TownLinked += OnTownLinked;
            _session.ContractOffered += OnContractOffered;
            _session.ContractDone += OnContractDone;
            _session.TurnedAround += OnTurnedAround;

            _worldRoot = new GameObject("World").transform;
            _worldView = Child<WorldView>("Scenery");
            _worldView.Build(_session);
            Child<TrackView>("Track").Bind(_session.Grid, _worldView);
            _trainView = Child<TrainView>("Train");
            _trainView.Bind(_session.Train);
            _routeView = Child<RouteView>("Route");
            _routeView.Bind(_session);
            _builder.Bind(this);

            float size = GameSession.CellSize;
            cameraRig.Target = _trainView.Locomotive;
            cameraRig.SetBounds(new Rect(0f, 0f, _session.Grid.Width * size, _session.Grid.Height * size));
            _clackDistance = 0f;
        }

        private T Child<T>(string childName) where T : Component
        {
            var c = new GameObject(childName).AddComponent<T>();
            c.transform.SetParent(_worldRoot, false);
            return c;
        }

        // Stops listening to the old session
        private void Unhook()
        {
            if (_session == null) return;
            _session.Message -= OnMessage;
            _session.Income -= OnIncome;
            _session.Docked -= OnDocked;
            _session.StateChanged -= OnStateChanged;
            _session.TownGrew -= OnTownGrew;
            _session.TownLinked -= OnTownLinked;
            _session.ContractOffered -= OnContractOffered;
            _session.ContractDone -= OnContractDone;
            _session.TurnedAround -= OnTurnedAround;
        }

        private void OnDestroy() => Unhook();

        // ----- every frame -----

        // Runs every frame: reads the keys and moves the game
        private void Update()
        {
            if (_session == null) return;
            float throttle = 0f;
            if (_phase == Phase.Menu) throttle = 0.6f;
            else ReadKeys(ref throttle);

            if (_phase != Phase.Menu && _phase != Phase.Playing)
            {
                _sfx.Roll(0f);
                return;
            }

            float left = Mathf.Min(Time.deltaTime, 0.1f) * SpeedFactor;
            while (left > 1e-5f && _session.State == SessionState.Playing)
            {
                float dt = Mathf.Min(left, MaxStep);
                _session.Tick(dt, throttle);
                left -= dt;
            }
            TrainSounds(Mathf.Min(Time.deltaTime, 0.1f));
        }

        // Reads the keyboard
        private void ReadKeys(ref float throttle)
        {
            var k = Keyboard.current;
            if (k == null) return;

            if (k.escapeKey.wasPressedThisFrame) Escape();
            if (_phase != Phase.Playing) return;

            var mouse = Mouse.current;
            if (mouse != null && mouse.rightButton.wasReleasedThisFrame && !cameraRig.RightDragged) _builder.Cancel();

            if (k.wKey.isPressed) throttle += 1f;
            if (k.sKey.isPressed) throttle -= 1f;
            if (k.spaceKey.isPressed && Mathf.Abs(_session.Train.Speed) > 0.05f) throttle = -Mathf.Sign(_session.Train.Speed);
            if (k.hKey.wasPressedThisFrame)
            {
                _sfx.Whistle();
                _trainView.Puff();
            }
            if (k.mKey.wasPressedThisFrame) _sfx.SetMuted(!_sfx.Muted);
            if (k.tKey.wasPressedThisFrame) TurnTrain();
            if (k.tabKey.wasPressedThisFrame) CycleSpeed();
        }

        private void Escape()
        {
            if (_ui.Menus.SettingsOpen) _ui.Menus.CloseSettings();
            else if (_phase == Phase.Paused) Resume();
            else if (_phase == Phase.Playing && !_builder.Cancel()) Pause();
        }

        // Plays the train sounds
        private void TrainSounds(float dt)
        {
            float speed = Mathf.Abs(_session.Train.Speed);
            _sfx.Roll(_phase == Phase.Menu ? speed * 0.4f : speed);
            if (speed < 0.05f || _phase == Phase.Menu) return;

            _clackDistance += speed * dt;
            if (_clackDistance >= 3f)
            {
                _clackDistance -= 3f;
                _sfx.Clack(speed);
            }

            _chuffTimer -= dt * (0.8f + speed * 0.35f);
            if (_chuffTimer <= 0f)
            {
                _chuffTimer = 1f;
                _sfx.Chuff(speed);
            }
        }

        // ----- player commands from the UI -----

        // Sets the next stop
        public void ChooseTown(int city)
        {
            if (!Running) return;
            if (_session.SetDestination(city)) _sfx.Switch();
            else _sfx.Error();
        }

        // Turns the train around (T)
        public void TurnTrain()
        {
            if (!Running) return;
            if (!_session.TurnAround()) _sfx.Error();
        }

        // Camera follows the train (F)
        public void FollowTrain() => cameraRig.SetFollow(true);

        // Changes the game speed
        public void CycleSpeed()
        {
            SpeedFactor = SpeedFactor % 3 + 1;
            _sfx.Click();
        }

        public void OnRailsLaid(TrackPlan plan)
        {
            for (int i = 0; i < plan.Count && i < 12; i++)
                if (plan.Changes(i)) _worldView.Dust(plan.CellAt(i));
        }

        /// <summary>Shows a build or edit outcome to the player.</summary>
        public void Report(EditResult result)
        {
            switch (result)
            {
                case EditResult.Ok:
                case EditResult.NoChange: return;
                case EditResult.OutOfBounds: _ui.Toast("Outside the map."); break;
                case EditResult.NotBuildable: _ui.Toast("No rails here. A station connects only at its two ends."); break;
                case EditResult.UnderTrain: _ui.Toast("You cannot change rails under the train."); break;
                case EditResult.NoMoney: _ui.Toast("Not enough money for this line."); break;
                case EditResult.NothingToDo: _ui.Toast("Nothing to do."); break;
            }
            _sfx.Error();
        }

        public void Toast(string text) => _ui.Toast(text);

        // ----- simulation events -----

        private void OnMessage(string text) => _ui.Toast(text);

        // Runs when we earn money
        private void OnIncome(int amount, string what)
        {
            if (amount <= 0 || _phase == Phase.Menu) return;
            _sfx.Coin();
            _ui.Hud?.Income(amount, what);
        }

        // Runs when the train arrives at a station
        private void OnDocked(City city)
        {
            if (_phase == Phase.Menu) return;
            _sfx.Bell();
            _trainView.Puff();
            SaveRun();
        }

        private void OnTurnedAround()
        {
            if (_phase == Phase.Menu) return;
            _sfx.Switch();
            _trainView.Puff();
        }

        // Runs when a town grows
        private void OnTownGrew(City city)
        {
            _worldView.GrowTown(city);
            if (_phase == Phase.Menu) return;
            _sfx.Upgrade();
            _ui.Toast($"{city.Name} has grown: it is now a {city.Rank.ToLowerInvariant()}!");
        }

        // Runs when a town is connected
        private void OnTownLinked(City city)
        {
            if (_phase == Phase.Menu) return;
            _sfx.Fanfare();
            _ui.Toast($"{city.Name} is connected!");
        }

        private void OnContractOffered(Contract c)
        {
            if (_phase == Phase.Menu) return;
            _sfx.Telegraph();
            _ui.Toast($"Telegram: {_session.Cities[c.City].Name} wants {c.Units} {Goods.Name(c.Good)}.");
        }

        private void OnContractDone(Contract c)
        {
            if (_phase == Phase.Menu) return;
            _sfx.Fanfare();
            _ui.Hud?.Income(c.Reward, "order reward");
        }

        // Runs when the player wins or loses
        private void OnStateChanged(SessionState state)
        {
            if (_phase == Phase.Menu || state == SessionState.Playing) return;
            _phase = Phase.Ended;
            Profile.DropRun();
            _builder.Cancel();
            _ui.ShowHud(false);

            int stars = 0;
            bool hasNext = false;
            if (state == SessionState.Won)
            {
                stars = _session.Level.StarsFor(_session.Elapsed);
                if (_level == 0) Profile.TutorialDone = true;
                Profile.Finish(_session.Level.Id, stars, _session.Elapsed);
                hasNext = _level + 1 < LevelCatalogAsset.Levels.Length;
                _sfx.Fanfare();
            }
            else _sfx.Error();
            _ui.Menus.ShowEnd(state, stars, hasNext);
        }
    }
}
