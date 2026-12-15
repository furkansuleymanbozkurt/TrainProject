using System.Collections.Generic;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>Low-poly 1800s steam train built from primitives, posed every frame from the simulation's walkers.</summary>
    public sealed class TrainView : MonoBehaviour
    {
        private const float RideHeight = 0.35f;

        private readonly List<Transform> _wagons = new List<Transform>();
        private readonly List<Transform> _loads = new List<Transform>();
        private Train _train;
        private Transform _loco;
        private Transform _wheelsRoot;
        private ParticleSystem _smoke;
        private Material _smokeMaterial;
        private float _wheelSpin;

        public Transform Locomotive => _loco;

        public void Bind(Train train)
        {
            _train = train;
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
            _wagons.Clear();
            _loads.Clear();

            _loco = BuildLocomotive();
            Sync();
            Pose(true);
        }

        private void OnDestroy()
        {
            if (_smokeMaterial != null) Destroy(_smokeMaterial);
        }

        private void LateUpdate()
        {
            if (_train == null) return;
            Sync();
            Pose(false);
        }

        /// <summary>Adds models for wagons bought since the last frame and refreshes cargo piles.</summary>
        private void Sync()
        {
            var wagons = _train.Wagons;
            while (_wagons.Count < wagons.Count)
            {
                var w = wagons[_wagons.Count];
                var model = BuildWagon(w.Kind, out var load);
                _wagons.Add(model);
                _loads.Add(load);
            }

            for (int i = 0; i < wagons.Count; i++)
            {
                var w = wagons[i];
                var load = _loads[i];
                if (load == null) continue;

                float fill = w.Capacity > 0 ? (float)w.Load / w.Capacity : 0f;
                load.gameObject.SetActive(fill > 0f);
                if (fill <= 0f) continue;

                if (w.Kind == WagonKind.Cargo)
                {
                    load.localScale = new Vector3(1.5f, 0.2f + 0.9f * fill, 2.3f);
                    load.localPosition = new Vector3(0f, 0.9f + load.localScale.y * 0.5f, 0f);
                    var r = load.GetComponent<Renderer>();
                    r.sharedMaterial = Palette.Mat(Palette.GoodColor(w.Good));
                }
                else
                {
                    // Heads in the windows: one lit pane per rider.
                    for (int c = 0; c < load.childCount; c++) load.GetChild(c).gameObject.SetActive(c < w.Load);
                }
            }
        }

        private void Pose(bool snap)
        {
            Place(_loco, _train.Head, snap);
            for (int i = 0; i < _wagons.Count && i < _train.Cars.Count; i++) Place(_wagons[i], _train.Cars[i], snap);

            float speed = _train.Speed;
            _wheelSpin += speed * Time.deltaTime * 120f;
            if (_wheelsRoot != null)
                for (int i = 0; i < _wheelsRoot.childCount; i++)
                    _wheelsRoot.GetChild(i).localRotation = Quaternion.Euler(_wheelSpin, 0f, 90f);

            if (_smoke != null)
            {
                var emission = _smoke.emission;
                emission.rateOverTime = 3f + Mathf.Abs(speed) * 2.2f;
            }
        }

        private static void Place(Transform model, TrackWalker walker, bool snap)
        {
            walker.Sample(out var p, out var f);
            var pos = p.ToUnity() + Vector3.up * RideHeight;
            var rot = Quaternion.LookRotation(f.ToUnity(), Vector3.up);
            if (snap)
            {
                model.SetPositionAndRotation(pos, rot);
                return;
            }
            model.SetPositionAndRotation(pos, Quaternion.Slerp(model.rotation, rot, 1f - Mathf.Exp(-20f * Time.deltaTime)));
        }

        private Transform BuildLocomotive()
        {
            var root = new GameObject("Locomotive").transform;
            root.SetParent(transform, false);

            Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.55f, -0.1f), new Vector3(1.5f, 0.35f, 3.3f), Palette.Iron, "Frame");
            Palette.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 1.25f, 0.35f), new Vector3(1.15f, 1.15f, 1.15f), Palette.Rust, "Boiler", Quaternion.Euler(90f, 0f, 0f));
            Palette.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 1.25f, 1.5f), new Vector3(1.2f, 0.05f, 1.2f), Palette.Iron, "Smokebox", Quaternion.Euler(90f, 0f, 0f));
            Palette.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 2.15f, 1.2f), new Vector3(0.38f, 0.45f, 0.38f), Palette.Iron, "Chimney");
            Palette.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 2.62f, 1.2f), new Vector3(0.6f, 0.08f, 0.6f), Palette.Iron, "Chimney Cap");
            Palette.Prim(PrimitiveType.Sphere, root, new Vector3(0f, 1.9f, 0.3f), new Vector3(0.45f, 0.4f, 0.45f), Palette.Brass, "Dome");
            Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.55f, -1.15f), new Vector3(1.45f, 1.6f, 1.1f), Palette.Wood, "Cab");
            Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 2.45f, -1.15f), new Vector3(1.7f, 0.12f, 1.4f), Palette.Iron, "Cab Roof");
            Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.75f, -0.58f), new Vector3(1.1f, 0.5f, 0.05f), Palette.Cream, "Window");
            Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.45f, 1.85f), new Vector3(1.3f, 0.35f, 0.35f), Palette.Rust, "Cowcatcher", Quaternion.Euler(-35f, 0f, 0f));
            Palette.Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 1.3f, 1.56f), new Vector3(0.35f, 0.05f, 0.35f), Palette.Brass, "Headlamp", Quaternion.Euler(90f, 0f, 0f));

            _wheelsRoot = new GameObject("Wheels").transform;
            _wheelsRoot.SetParent(root, false);
            for (int i = 0; i < 3; i++)
                for (int s = -1; s <= 1; s += 2)
                    Palette.Prim(PrimitiveType.Cylinder, _wheelsRoot, new Vector3(0.68f * s, 0.45f, 0.9f - i * 0.95f), new Vector3(0.8f, 0.06f, 0.8f), Palette.Rust, "Wheel", Quaternion.Euler(0f, 0f, 90f));

            _smoke = BuildSmoke(root, new Vector3(0f, 2.7f, 1.2f));
            return root;
        }

        private Transform BuildWagon(WagonKind kind, out Transform load)
        {
            var root = new GameObject(kind == WagonKind.Cargo ? "Cargo Wagon" : "Passenger Wagon").transform;
            root.SetParent(transform, false);

            Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.55f, 0f), new Vector3(1.4f, 0.3f, 2.6f), Palette.Iron, "Frame");
            for (int i = -1; i <= 1; i += 2)
                for (int s = -1; s <= 1; s += 2)
                    Palette.Prim(PrimitiveType.Cylinder, root, new Vector3(0.66f * s, 0.38f, 0.85f * i), new Vector3(0.6f, 0.05f, 0.6f), Palette.Iron, "Wheel", Quaternion.Euler(0f, 0f, 90f));

            if (kind == WagonKind.Cargo)
            {
                Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 0.85f, 0f), new Vector3(1.6f, 0.3f, 2.5f), Palette.Wood, "Bed");
                for (int s = -1; s <= 1; s += 2)
                    Palette.Prim(PrimitiveType.Cube, root, new Vector3(0.78f * s, 1.15f, 0f), new Vector3(0.08f, 0.5f, 2.5f), Palette.Wood, "Side");
                load = Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.2f, 0f), new Vector3(1.5f, 0.5f, 2.3f), Palette.Sand, "Load").transform;
            }
            else
            {
                Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 1.45f, 0f), new Vector3(1.55f, 1.5f, 2.6f), new Color(0.32f, 0.42f, 0.36f), "Coach");
                Palette.Prim(PrimitiveType.Cube, root, new Vector3(0f, 2.28f, 0f), new Vector3(1.7f, 0.15f, 2.8f), Palette.Iron, "Roof");
                load = new GameObject("Riders").transform;
                load.SetParent(root, false);
                for (int i = 0; i < Wagon.Seats; i++)
                {
                    float z = -0.9f + (i / 2) * 0.9f;
                    float x = i % 2 == 0 ? -0.79f : 0.79f;
                    Palette.Prim(PrimitiveType.Cube, load, new Vector3(x, 1.65f, z), new Vector3(0.04f, 0.45f, 0.55f), Palette.Brass, "Window");
                }
            }

            return root;
        }

        private ParticleSystem BuildSmoke(Transform parent, Vector3 at)
        {
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
            if (shader == null) return null;

            var go = new GameObject("Smoke");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.startLifetime = 2.2f;
            main.startSpeed = 1.6f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.1f);
            main.startColor = new Color(0.92f, 0.9f, 0.86f, 0.7f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 200;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.1f;

            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.2f));

            var color = ps.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(new Color(0.95f, 0.93f, 0.9f), 0f), new GradientColorKey(new Color(0.6f, 0.58f, 0.56f), 1f) },
                new[] { new GradientAlphaKey(0.75f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;

            _smokeMaterial = new Material(shader);
            if (_smokeMaterial.HasProperty("_Surface")) _smokeMaterial.SetFloat("_Surface", 1f);
            _smokeMaterial.SetOverrideTag("RenderType", "Transparent");
            _smokeMaterial.renderQueue = 3000;
            _smokeMaterial.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _smokeMaterial.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            _smokeMaterial.SetInt("_ZWrite", 0);
            _smokeMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = _smokeMaterial;
            return ps;
        }
    }
}
