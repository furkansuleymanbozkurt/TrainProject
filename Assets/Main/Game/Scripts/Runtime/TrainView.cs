using System.Collections.Generic;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>The steam train: a 4-4-0 with tender, open wagons and coaches, posed every frame from the simulation's walkers.</summary>
    public sealed class TrainView : MonoBehaviour
    {
        private const float TenderBehind = 1.95f;
        private const float DriverRadius = 0.5f;
        private const float CarRadius = 0.3f;

        private sealed class Car
        {
            public Wagon Wagon;
            public Transform Root;
            public Transform Load;
            public Transform[] Axles;
            public int LoadKey = -1;
        }

        private readonly MeshForge _forge = new MeshForge();
        private readonly List<Car> _cars = new List<Car>();
        private readonly List<Transform> _drivers = new List<Transform>();
        private readonly List<Transform> _pilots = new List<Transform>();
        private Train _train;
        private int _version = -1;
        private Transform _loco, _tender, _body, _rods;
        private TrackWalker _tenderWalker;
        private ParticleSystem _smoke, _steam;
        private float _travel;
        private float _recoil;
        private float _lastSpeed;

        public Transform Locomotive => _loco;

        public void Bind(Train train)
        {
            _train = train;
            _tenderWalker = train.Head.Clone();
            BuildLocomotive();
            Sync();
            Pose(true);
        }

        /// <summary>A burst of steam, with the whistle.</summary>
        public void Puff()
        {
            if (_steam != null) _steam.Emit(14);
        }

        private void LateUpdate()
        {
            if (_train == null) return;
            Sync();
            Pose(false);
        }

        private void Sync()
        {
            if (_version != _train.Version)
            {
                _version = _train.Version;
                for (int i = _cars.Count - 1; i >= 0; i--)
                {
                    bool kept = false;
                    foreach (var w in _train.Wagons) kept |= w == _cars[i].Wagon;
                    if (kept) continue;
                    Destroy(_cars[i].Root.gameObject);
                    _cars.RemoveAt(i);
                }
                foreach (var w in _train.Wagons)
                {
                    bool known = false;
                    foreach (var c in _cars) known |= c.Wagon == w;
                    if (!known) _cars.Add(BuildWagon(w));
                }
            }

            foreach (var car in _cars) SyncLoad(car);
        }

        private void SyncLoad(Car car)
        {
            var w = car.Wagon;
            int key = w.Load == 0 ? 0 : w.Kind == WagonKind.Passenger ? w.Load : 1 + (int)w.Good * 10 + Mathf.CeilToInt(4f * w.Load / w.Capacity);
            if (key == car.LoadKey) return;
            car.LoadKey = key;
            if (car.Load != null) Destroy(car.Load.gameObject);
            car.Load = null;
            if (key == 0) return;

            if (w.Kind == WagonKind.Passenger)
            {
                for (int i = 0; i < w.Load; i++)
                    Person(_forge, new Vector3(i % 2 == 0 ? -0.42f : 0.42f, 1.0f, -0.75f + (i / 2) * 0.72f), i * 7 + 3, 0.72f);
            }
            else CargoHeap(_forge, w.Good, Mathf.CeilToInt(4f * w.Load / w.Capacity) / 4f);
            car.Load = _forge.Build("Load", car.Root);
        }

        private void Pose(bool snap)
        {
            float dt = Time.deltaTime;
            Place(_loco, _train.Head, snap);
            _tenderWalker.CopyFrom(_train.Head);
            _tenderWalker.Advance(-TenderBehind);
            Place(_tender, _tenderWalker, snap);
            foreach (var car in _cars) Place(car.Root, car.Wagon.Walker, snap);

            float speed = _train.Speed;
            _travel += speed * dt;
            Spin(_drivers, _travel / DriverRadius);
            Spin(_pilots, _travel / CarRadius);
            foreach (var car in _cars)
                for (int i = 0; i < car.Axles.Length; i++) car.Axles[i].localRotation = Quaternion.Euler(_travel / CarRadius * Mathf.Rad2Deg, 0f, 0f);

            float a = _travel / DriverRadius;
            _rods.localPosition = new Vector3(0f, DriverRadius + RailForge.RailTop - Mathf.Sin(a) * 0.2f, Mathf.Cos(a) * 0.2f);

            // The body rocks a little: with the pistons, and back when pulling away.
            float pull = dt > 0f ? Mathf.Clamp((speed - _lastSpeed) / dt, -8f, 8f) : 0f;
            _lastSpeed = speed;
            _recoil = Mathf.Lerp(_recoil, pull, 1f - Mathf.Exp(-6f * dt));
            float sway = Mathf.Sin(a) * Mathf.Clamp01(Mathf.Abs(speed) / 6f);
            _body.localRotation = Quaternion.Euler(-_recoil * 0.12f, 0f, sway * 0.5f);
            _body.localPosition = new Vector3(0f, Mathf.Abs(sway) * 0.015f, 0f);

            var emission = _smoke.emission;
            emission.rateOverTime = 2.5f + Mathf.Abs(speed) * 1.6f + Mathf.Max(0f, _recoil) * 2.5f;
        }

        private static void Spin(List<Transform> wheels, float radians)
        {
            var rotation = Quaternion.Euler(radians * Mathf.Rad2Deg, 0f, 0f);
            for (int i = 0; i < wheels.Count; i++) wheels[i].localRotation = rotation;
        }

        private static void Place(Transform model, TrackWalker walker, bool snap)
        {
            walker.Sample(out var p, out var f);
            var pos = p.ToUnity();
            var rot = Quaternion.LookRotation(f.ToUnity(), Vector3.up);

            // Small corrections are eased; a jump (turning around, restart) is taken at once.
            if (snap || (model.position - pos).sqrMagnitude > 9f)
            {
                model.SetPositionAndRotation(pos, rot);
                return;
            }
            float k = 1f - Mathf.Exp(-24f * Time.deltaTime);
            model.SetPositionAndRotation(Vector3.Lerp(model.position, pos, Mathf.Max(k, 0.5f)), Quaternion.Slerp(model.rotation, rot, k));
        }

        // ----- models -----

        private Transform Wheel(Transform parent, Vector3 at, float radius, Color color, bool spokes)
        {
            foreach (float side in new[] { -0.62f, 0.62f })
            {
                float face = Mathf.Sign(side) * 0.07f;
                var hub = new Vector3(side, 0f, 0f);
                _forge.Paint(Palette.Steel, Finish.Metal).Tube(hub - new Vector3(0.06f, 0f, 0f), hub + new Vector3(0.06f, 0f, 0f), radius, radius, 14);
                _forge.Paint(Palette.Iron).Tube(hub, hub + new Vector3(face * 1.1f, 0f, 0f), radius * 0.86f, radius * 0.86f, 14);
                _forge.Paint(color);
                if (spokes)
                    for (int i = 0; i < 4; i++)
                        _forge.Box(hub + new Vector3(face * 1.3f, 0f, 0f), new Vector3(0.05f, radius * 1.66f, 0.08f), Quaternion.Euler(i * 45f, 0f, 0f));
                _forge.Tube(hub, hub + new Vector3(face * 1.8f, 0f, 0f), radius * 0.28f, radius * 0.22f, 8);
            }
            _forge.Paint(Palette.Iron).Tube(new Vector3(-0.6f, 0f, 0f), new Vector3(0.6f, 0f, 0f), 0.06f, 0.06f, 6);
            var axle = _forge.Build("Axle", parent);
            axle.localPosition = at;
            return axle;
        }

        private void BuildLocomotive()
        {
            _loco = new GameObject("Locomotive").transform;
            _loco.SetParent(transform, false);
            _body = new GameObject("Body").transform;
            _body.SetParent(_loco, false);

            const float axleY = RailForge.RailTop + DriverRadius;
            var along = Quaternion.identity;
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

            // Frame, footplate, buffer beam and cowcatcher.
            _forge.Paint(Palette.Iron).Bevel(V(0f, 0.92f, 0.45f), V(0.9f, 0.26f, 3.1f), 0.05f);
            _forge.Paint(Palette.RustDark).Bevel(V(0f, 1.12f, 0.1f), V(1.62f, 0.1f, 2.5f), 0.03f);
            _forge.Paint(Palette.Rust).Bevel(V(0f, 0.92f, 2.02f), V(1.5f, 0.3f, 0.16f), 0.04f);
            for (int i = -4; i <= 4; i++)
                _forge.Paint(i % 2 == 0 ? Palette.Rust : Palette.Brass).Tube(V(i * 0.16f, 0.82f, 2.06f), V(i * 0.085f, 0.46f, 2.62f), 0.045f, 0.045f, 4);
            _forge.Paint(Palette.Iron).Box(V(0f, 0.45f, 2.6f), V(0.85f, 0.08f, 0.1f));

            // Boiler with brass bands, smokebox and door.
            const float by = 1.68f;
            _forge.Paint(Palette.Teal, Finish.Metal).Tube(V(0f, by, -0.55f), V(0f, by, 1.3f), 0.55f, 0.52f, 14);
            _forge.Paint(Palette.Brass, Finish.Metal);
            foreach (float z in new[] { -0.4f, 0.15f, 0.7f, 1.25f }) _forge.Tube(V(0f, by, z), V(0f, by, z + 0.07f), 0.575f, 0.575f, 14);
            _forge.Paint(Palette.Iron, Finish.Metal).Tube(V(0f, by, 1.3f), V(0f, by, 1.95f), 0.58f, 0.58f, 14);
            _forge.Tube(V(0f, by, 1.95f), V(0f, by, 2.04f), 0.48f, 0.36f, 14);
            _forge.Paint(Palette.Brass, Finish.Metal).Tube(V(0f, by, 2.04f), V(0f, by, 2.1f), 0.1f, 0.07f, 8);

            // Balloon stack, domes, bell, lamp.
            _forge.Paint(Palette.Iron, Finish.Metal).Tube(V(0f, 2.15f, 1.6f), V(0f, 2.55f, 1.6f), 0.17f, 0.17f, 10);
            _forge.Tube(V(0f, 2.55f, 1.6f), V(0f, 3.0f, 1.6f), 0.18f, 0.42f, 10);
            _forge.Paint(Palette.Rust).Tube(V(0f, 3.0f, 1.6f), V(0f, 3.14f, 1.6f), 0.44f, 0.36f, 10);
            _forge.Paint(Palette.Iron).Tube(V(0f, 3.14f, 1.6f), V(0f, 3.18f, 1.6f), 0.3f, 0.26f, 10);
            foreach (float z in new[] { 0.95f, 0f })
            {
                _forge.Paint(Palette.Brass, Finish.Metal).Tube(V(0f, 2.12f, z), V(0f, 2.42f, z), 0.24f, 0.22f, 10);
                _forge.Tube(V(0f, 2.42f, z), V(0f, 2.58f, z), 0.22f, 0.08f, 10);
            }
            _forge.Paint(Palette.Iron).Box(V(0f, 2.3f, 0.5f), V(0.36f, 0.05f, 0.06f));
            _forge.Paint(Palette.Brass, Finish.Metal).Tube(V(0f, 2.28f, 0.5f), V(0f, 2.5f, 0.5f), 0.15f, 0.07f, 8);
            _forge.Paint(Palette.Rust).Bevel(V(0f, 2.36f, 2.0f), V(0.42f, 0.42f, 0.3f), 0.05f);
            _forge.Paint(Palette.Hex(0xFFE9A8), Finish.Glow).Tube(V(0f, 2.36f, 2.15f), V(0f, 2.36f, 2.2f), 0.16f, 0.15f, 10);

            // Cylinders.
            for (int s = -1; s <= 1; s += 2)
            {
                _forge.Paint(Palette.Rust).Bevel(V(0.74f * s, 0.98f, 1.55f), V(0.36f, 0.4f, 0.75f), 0.08f);
                _forge.Paint(Palette.Brass, Finish.Metal).Tube(V(0.74f * s, 0.98f, 1.92f), V(0.74f * s, 0.98f, 1.98f), 0.15f, 0.13f, 8);
                _forge.Paint(Palette.Brass, Finish.Metal).Tube(V(0.6f * s, 1.98f, -0.4f), V(0.6f * s, 1.98f, 1.8f), 0.025f, 0.025f, 4);
                _forge.Paint(Palette.RustDark).Tube(V(0.8f * s, 1.17f, 0.42f), V(0.6f * s, 1.17f, 0.42f), 0.5f, 0.5f, 12);
            }

            // Cab.
            _forge.Paint(Palette.Rust).Bevel(V(0f, 1.62f, -0.9f), V(1.5f, 0.95f, 0.95f), 0.05f);
            _forge.Paint(Palette.WoodDark);
            foreach (float x in new[] { -0.68f, 0.68f })
                foreach (float z in new[] { -1.3f, -0.5f })
                    _forge.Box(V(x, 2.4f, z), V(0.1f, 0.65f, 0.1f));
            _forge.Paint(Palette.Hex(0xFFD98A), Finish.Glow).Box(V(0f, 2.34f, -0.9f), V(1.1f, 0.42f, 0.5f));
            _forge.Paint(Palette.Iron).Bevel(V(0f, 2.78f, -0.92f), V(1.8f, 0.12f, 1.3f), 0.05f);
            _forge.Bevel(V(0f, 2.88f, -0.92f), V(1.2f, 0.12f, 1.1f), 0.05f);
            _forge.Paint(Palette.Brass).Box(V(0f, 1.72f, -0.9f), V(1.53f, 0.3f, 0.5f));
            _forge.Paint(Palette.Rust).Box(V(0f, 1.72f, -0.9f), V(1.54f, 0.2f, 0.4f));
            _forge.Build("Shell", _body);

            foreach (float z in new[] { 0.42f, -0.62f }) _drivers.Add(Wheel(_loco, V(0f, axleY, z), DriverRadius, Palette.Rust, true));
            _pilots.Add(Wheel(_loco, V(0f, RailForge.RailTop + CarRadius, 1.62f), CarRadius, Palette.Rust, false));

            _forge.Paint(Palette.Steel, Finish.Metal);
            for (int s = -1; s <= 1; s += 2)
            {
                _forge.Box(V(0.8f * s, 0f, -0.1f), V(0.06f, 0.11f, 1.25f));
                _forge.Box(V(0.85f * s, 0.03f, 0.85f), V(0.05f, 0.08f, 1.1f));
            }
            _rods = _forge.Build("Rods", _loco);

            _tender = new GameObject("Tender").transform;
            _tender.SetParent(transform, false);
            _forge.Paint(Palette.Iron).Bevel(V(0f, 0.92f, 0f), V(1.2f, 0.22f, 1.5f), 0.04f);
            _forge.Paint(Palette.Teal).Bevel(V(0f, 1.36f, 0f), V(1.45f, 0.72f, 1.45f), 0.07f);
            _forge.Paint(Palette.Brass).Box(V(0f, 1.62f, 0f), V(1.48f, 0.05f, 1.48f));
            _forge.Paint(Palette.GoodColor(Good.Coal)).Blob(V(0f, 1.72f, -0.05f), V(0.62f, 0.36f, 0.62f), 0.3f, 5);
            _forge.Build("Tender Body", _tender);
            foreach (float z in new[] { 0.45f, -0.45f }) _pilots.Add(Wheel(_tender, V(0f, RailForge.RailTop + CarRadius, z), CarRadius, Palette.Rust, false));

            _smoke = BuildParticles("Smoke", _loco, V(0f, 3.25f, 1.6f), new Color(0.97f, 0.95f, 0.92f, 0.85f), 2.6f, 1.5f, new Vector2(0.5f, 0.95f), 2.8f);
            _steam = BuildParticles("Steam", _loco, V(0.75f, 1f, 1.9f), new Color(1f, 1f, 1f, 0.7f), 0.9f, 2f, new Vector2(0.25f, 0.5f), 2f);
            _steam.transform.localRotation = Quaternion.Euler(-15f, 60f, 0f);
            var quiet = _steam.emission;
            quiet.rateOverTime = 0f;
        }

        private Car BuildWagon(Wagon wagon)
        {
            var root = new GameObject(wagon.Kind == WagonKind.Cargo ? "Cargo Wagon" : "Passenger Coach").transform;
            root.SetParent(transform, false);
            Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

            _forge.Paint(Palette.Iron).Bevel(V(0f, 0.86f, 0f), V(1.1f, 0.18f, 2.5f), 0.04f);
            _forge.Paint(Palette.Iron).Box(V(0f, 0.86f, 1.36f), V(0.14f, 0.12f, 0.34f));
            _forge.Box(V(0f, 0.86f, -1.36f), V(0.14f, 0.12f, 0.34f));

            if (wagon.Kind == WagonKind.Cargo)
            {
                _forge.Paint(Palette.Plank).Bevel(V(0f, 1.0f, 0f), V(1.6f, 0.12f, 2.45f), 0.03f);
                for (int s = -1; s <= 1; s += 2)
                {
                    for (int row = 0; row < 3; row++)
                    {
                        _forge.Paint(row % 2 == 0 ? Palette.Wood : Palette.Plank);
                        _forge.Box(V(0.78f * s, 1.17f + row * 0.21f, 0f), V(0.08f, 0.19f, 2.45f));
                        _forge.Box(V(0f, 1.17f + row * 0.21f, 1.2f * s), V(1.55f, 0.19f, 0.08f));
                    }
                    _forge.Paint(Palette.Iron);
                    foreach (float z in new[] { -1.18f, -0.4f, 0.4f, 1.18f }) _forge.Box(V(0.84f * s, 1.38f, z), V(0.06f, 0.66f, 0.1f));
                }
            }
            else
            {
                _forge.Paint(Palette.Navy).Bevel(V(0f, 1.24f, 0f), V(1.52f, 0.6f, 2.5f), 0.05f);
                _forge.Paint(Palette.Brass).Box(V(0f, 1.5f, 0f), V(1.55f, 0.06f, 2.52f));
                _forge.Paint(Palette.Cream);
                for (int s = -1; s <= 1; s += 2)
                    for (int i = 0; i < 4; i++)
                        _forge.Box(V(0.7f * s, 1.85f, -1.18f + i * 0.786f), V(0.1f, 0.66f, 0.12f));
                _forge.Paint(Palette.Navy).Bevel(V(0f, 2.2f, 0f), V(1.56f, 0.12f, 2.55f), 0.04f);
                _forge.Paint(Palette.Cream).Bevel(V(0f, 2.31f, 0f), V(1.7f, 0.12f, 2.72f), 0.05f);
                _forge.Bevel(V(0f, 2.43f, 0f), V(0.8f, 0.14f, 2.4f), 0.05f);
            }
            _forge.Build("Shell", root);

            return new Car
            {
                Wagon = wagon,
                Root = root,
                Axles = new[]
                {
                    Wheel(root, V(0f, RailForge.RailTop + CarRadius, 0.78f), CarRadius, Palette.StoneDark, false),
                    Wheel(root, V(0f, RailForge.RailTop + CarRadius, -0.78f), CarRadius, Palette.StoneDark, false)
                }
            };
        }

        private static void CargoHeap(MeshForge f, Good good, float fill)
        {
            Color c = Palette.GoodColor(good);
            Color shade = Color.Lerp(c, Color.black, 0.16f);
            int n = Mathf.Max(1, Mathf.RoundToInt(fill * 4f));
            switch (good)
            {
                case Good.Cotton:
                    for (int i = 0; i < n * 2; i++)
                    {
                        Vector3 at = new Vector3(i % 2 == 0 ? -0.36f : 0.36f, 1.4f + (i / 6) * 0.5f, -0.8f + (i / 2 % 3) * 0.8f);
                        f.Paint(i % 3 == 0 ? shade : c).Bevel(at, new Vector3(0.66f, 0.5f, 0.72f), 0.1f);
                        f.Paint(Palette.Wood).Box(at, new Vector3(0.68f, 0.52f, 0.06f));
                    }
                    break;
                case Good.Carpet:
                    for (int i = 0; i < n * 2; i++)
                    {
                        Vector3 at = new Vector3(-0.54f + (i % 4) * 0.36f, 1.28f + (i / 4) * 0.32f, 0f);
                        f.Paint(i % 3 == 0 ? Palette.Teal : i % 3 == 1 ? c : Palette.Navy).Tube(at - Vector3.forward * 1.05f, at + Vector3.forward * 1.05f, 0.17f, 0.17f, 8);
                        f.Paint(Palette.Brass).Tube(at - Vector3.forward * 1.08f, at - Vector3.forward * 0.96f, 0.18f, 0.18f, 8);
                    }
                    break;
                case Good.Iron:
                    for (int i = 0; i < n * 3; i++)
                        f.Paint(i % 2 == 0 ? c : shade, Finish.Metal).Box(new Vector3(-0.45f + (i % 3) * 0.45f, 1.16f + (i / 3) * 0.17f, 0f), new Vector3(0.38f, 0.14f, 2f));
                    break;
                default:
                    f.Paint(shade).Box(new Vector3(0f, 1.05f + 0.25f * fill, 0f), new Vector3(1.48f, 0.4f * fill + 0.1f, 2.3f));
                    for (int i = 0; i < 3; i++)
                        f.Paint(i == 1 ? c : Color.Lerp(c, shade, 0.5f)).Blob(new Vector3(0f, 1.2f + 0.35f * fill, -0.72f + i * 0.72f), new Vector3(0.68f, 0.2f + 0.3f * fill, 0.52f), 0.2f, 11 + i);
                    break;
            }
        }

        /// <summary>A little traveller: coat, head and hat.</summary>
        public static void Person(MeshForge f, Vector3 foot, int seed, float scale = 1f)
        {
            Color coat = (seed % 5) switch { 0 => Palette.Rust, 1 => Palette.Teal, 2 => Palette.Navy, 3 => Palette.Hex(0x7C5A86), _ => Palette.Brass };
            f.Paint(coat).Tube(foot, foot + Vector3.up * 0.75f * scale, 0.24f * scale, 0.13f * scale, 7);
            f.Paint(Palette.Hex(seed % 2 == 0 ? 0xE2B08A : 0xC98F68)).Blob(foot + Vector3.up * 0.9f * scale, Vector3.one * 0.17f * scale, 0f, seed, 4, 7);
            f.Paint(seed % 3 == 0 ? Palette.Cream : Palette.Iron).Tube(foot + Vector3.up * 0.98f * scale, foot + Vector3.up * 1.01f * scale, 0.25f * scale, 0.25f * scale, 8);
            f.Tube(foot + Vector3.up * 1.0f * scale, foot + Vector3.up * 1.18f * scale, 0.15f * scale, 0.13f * scale, 8);
        }

        public static ParticleSystem BuildParticles(string name, Transform parent, Vector3 at, Color color, float life, float speed, Vector2 size, float grow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.7f, life);
            main.startSpeed = speed;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = color;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.08f;

            var wind = ps.forceOverLifetime;
            wind.enabled = true;
            wind.space = ParticleSystemSimulationSpace.World;
            wind.x = -0.5f;
            wind.z = 0.25f;

            var over = ps.sizeOverLifetime;
            over.enabled = true;
            over.size = new ParticleSystem.MinMaxCurve(grow, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f));

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.78f, 0.74f, 0.7f), 0f), new GradientColorKey(Color.white, 0.35f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.08f), new GradientAlphaKey(0.5f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = VisualKit.Instance.smoke;
            return ps;
        }
    }
}
