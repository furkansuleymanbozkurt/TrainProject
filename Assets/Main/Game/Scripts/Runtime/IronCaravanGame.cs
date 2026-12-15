using System;
using Game.Simulation;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Runtime
{
    /// <summary>
    /// Owns one <see cref="GameSession"/> and the views around it. Reads the throttle, drives the
    /// simulation clock, turns simulation events into sounds and UI, and restarts runs.
    /// </summary>
    public sealed class IronCaravanGame : MonoBehaviour
    {
        [SerializeField] private RailKit rails = new RailKit();
        [SerializeField] private CameraFollow cameraRig;
        [SerializeField] private Camera viewCamera;

        private GameSession _session;
        private Transform _worldRoot;
        private TrackView _trackView;
        private TrainView _trainView;
        private WorldView _worldView;
        private BuildController _builder;
        private GameUI _ui;
        private Sfx _sfx;

        private bool _started;
        private float _clackDistance;
        private float _chuffTimer;

        public GameSession Session => _session;
        public Sfx Sfx => _sfx;
        public Camera ViewCamera => viewCamera;
        public RailKit Rails => rails;
        public BuildController Builder => _builder;
        public WorldView World => _worldView;
        public bool Started => _started;
        public bool Running => _started && _session != null && _session.State == SessionState.Playing;

        /// <summary>Fires after a new session and its views exist.</summary>
        public event Action SessionStarted;

        private void Awake()
        {
            if (viewCamera == null) viewCamera = Camera.main;
            if (cameraRig == null && viewCamera != null) cameraRig = viewCamera.GetComponent<CameraFollow>();

            _sfx = GetComponent<Sfx>();
            if (_sfx == null) _sfx = gameObject.AddComponent<Sfx>();

            _builder = GetComponent<BuildController>();
            if (_builder == null) _builder = gameObject.AddComponent<BuildController>();

            _ui = GetComponent<GameUI>();
            if (_ui == null) _ui = gameObject.AddComponent<GameUI>();
        }

        private void Start()
        {
            NewSession();
            _ui.Init(this);
            _ui.ShowTitle();
        }

        /// <summary>Called by the title screen.</summary>
        public void Begin()
        {
            _started = true;
            _sfx.PlayMusic();
            _sfx.Whistle();
            _ui.Toast("Kervanköy'den Tuzlu'ya tahıl taşı. Hat kurdukça kazancın büyür.");
        }

        /// <summary>Throws away the current run and starts the level again.</summary>
        public void Restart()
        {
            NewSession();
            _ui.Rebind();
            _started = true;
            _sfx.Whistle();
        }

        private void NewSession()
        {
            if (_session != null) Unhook(_session);
            if (_worldRoot != null) Destroy(_worldRoot.gameObject);

            _session = new GameSession(LevelDefinition.Steppe());
            Hook(_session);

            _worldRoot = new GameObject("World").transform;
            _worldView = new GameObject("Scenery").AddComponent<WorldView>();
            _worldView.transform.SetParent(_worldRoot, false);
            _worldView.Build(_session);

            _trackView = new GameObject("Track").AddComponent<TrackView>();
            _trackView.transform.SetParent(_worldRoot, false);
            _trackView.Bind(_session.Grid, rails);

            _trainView = new GameObject("Train").AddComponent<TrainView>();
            _trainView.transform.SetParent(_worldRoot, false);
            _trainView.Bind(_session.Train);

            _builder.Bind(this);

            if (cameraRig != null)
            {
                float size = GameSession.CellSize;
                cameraRig.Target = _trainView.Locomotive;
                cameraRig.PlayerControl = true;
                cameraRig.SetBounds(new Rect(0f, 0f, _session.Grid.Width * size, _session.Grid.Height * size));
                cameraRig.Snap();
            }

            _clackDistance = 0f;
            SessionStarted?.Invoke();
        }

        private void Hook(GameSession s)
        {
            s.Message += OnMessage;
            s.Income += OnIncome;
            s.Docked += OnDocked;
            s.StateChanged += OnStateChanged;
            s.NetworkChanged += OnNetworkChanged;
        }

        private void Unhook(GameSession s)
        {
            s.Message -= OnMessage;
            s.Income -= OnIncome;
            s.Docked -= OnDocked;
            s.StateChanged -= OnStateChanged;
            s.NetworkChanged -= OnNetworkChanged;
        }

        private void OnDestroy()
        {
            if (_session != null) Unhook(_session);
        }

        private void Update()
        {
            if (!Running) return;

            var keyboard = Keyboard.current;
            float throttle = 0f;
            if (keyboard != null)
            {
                if (keyboard.wKey.isPressed) throttle += 1f;
                if (keyboard.sKey.isPressed) throttle -= 1f;
                if (keyboard.hKey.wasPressedThisFrame) _sfx.Whistle();
                if (keyboard.mKey.wasPressedThisFrame) _sfx.SetMuted(!_sfx.Muted);
            }

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            _session.Tick(dt, throttle);
            TrainSounds(dt);
        }

        private void TrainSounds(float dt)
        {
            float speed = Mathf.Abs(_session.Train.Speed);
            if (speed < 0.05f) return;

            // One clack per rail joint: rail models are 3 units long.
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

        /// <summary>Shows a build or edit outcome to the player.</summary>
        public void Report(EditResult result)
        {
            switch (result)
            {
                case EditResult.Ok: return;
                case EditResult.NoChange: return;
                case EditResult.OutOfBounds: _ui.Toast("Harita dışı."); break;
                case EditResult.NotBuildable: _ui.Toast("Buraya ray döşenemez."); break;
                case EditResult.UnderTrain: _ui.Toast("Trenin altında değişiklik yapılamaz."); break;
                case EditResult.NoMoney: _ui.Toast("Para yetmiyor."); break;
                case EditResult.NothingToDo: _ui.Toast("Yapılacak bir şey yok."); break;
            }
            _sfx.Error();
        }

        public void Toast(string text) => _ui.Toast(text);

        private void OnMessage(string text) => _ui.Toast(text);

        private void OnIncome(int amount, string what)
        {
            if (amount <= 0) return;
            _sfx.Coin();
            _ui.Income(amount, what);
        }

        private void OnDocked(City city)
        {
            _sfx.Whistle();
            _ui.OnDocked(city);
        }

        private void OnStateChanged(SessionState state)
        {
            _ui.ShowEnd(state);
            if (state == SessionState.Won) _sfx.Whistle();
            else _sfx.Error();
        }

        private void OnNetworkChanged() => _ui.RefreshCities();
    }
}
