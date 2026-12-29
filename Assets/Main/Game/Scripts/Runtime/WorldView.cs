using System.Collections.Generic;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>The land around the rails: faceted steppe, river, rocks, poplars and the towns.</summary>
    public sealed class WorldView : MonoBehaviour
    {
        private const float Cell = GameSession.CellSize;
        private const float Step = 2f;
        private const float Margin = 72f;
        private const float WaterLevel = -0.5f;

        private readonly MeshForge _forge = new MeshForge();
        private Transform[] _decor;
        private TownView[] _towns;
        private GameSession _session;
        private bool[] _wet;
        private bool _river;
        private ParticleSystem _dust;
        private float _width, _depth;

        public Transform[] CityAnchors { get; private set; }

        public void Build(GameSession session)
        {
            _session = session;
            var grid = session.Grid;
            _width = grid.Width * Cell;
            _depth = grid.Height * Cell;
            _wet = new bool[grid.CellCount];
            foreach (var c in session.Level.Water)
            {
                _wet[grid.Index(c)] = true;
                _river = true;
            }

            BuildGround(session.Level.Seed);
            if (_river) BuildWater();
            BuildObstacles(session.Level);
            BuildSurroundings(session.Level.Seed);

            _decor = new Transform[grid.CellCount];
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                    BuildDecor(new Cell(x, y), session.Level.Seed);

            CityAnchors = new Transform[session.Cities.Length];
            _towns = new TownView[session.Cities.Length];
            foreach (var city in session.Cities)
            {
                var town = new GameObject($"Town {city.Name}").AddComponent<TownView>();
                town.transform.SetParent(transform, false);
                town.Bind(city, _forge);
                _towns[city.Index] = town;
                CityAnchors[city.Index] = town.Anchor;
            }
        }

        public void ShowDecor(Cell cell, bool visible)
        {
            if (_decor == null) return;
            var d = _decor[_session.Grid.Index(cell)];
            if (d != null) d.gameObject.SetActive(visible);
        }

        /// <summary>A puff of dust where rails were laid.</summary>
        public void Dust(Cell cell)
        {
            if (_dust == null)
            {
                _dust = TrainView.BuildParticles("Dust", transform, Vector3.zero, new Color(0.88f, 0.73f, 0.53f, 0.7f), 0.8f, 1.2f, new Vector2(0.8f, 1.6f), 1.8f);
                var emission = _dust.emission;
                emission.rateOverTime = 0f;
                var shape = _dust.shape;
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.radius = 1.8f;
            }
            _dust.transform.localPosition = TrackGeometry.CellCenter(cell, Cell).ToUnity() + Vector3.up * 0.3f;
            _dust.Emit(7);
        }

        public void GrowTown(City city) => _towns[city.Index].Rebuild(true);

        // ----- ground -----

        private bool Wet(int x, int y)
        {
            // The river runs on past the edge of the map.
            var grid = _session.Grid;
            return _wet[Mathf.Clamp(y, 0, grid.Height - 1) * grid.Width + Mathf.Clamp(x, 0, grid.Width - 1)];
        }

        private float Height(float x, float z)
        {
            float bed = 0f;
            if (_river)
            {
                int cx = Mathf.FloorToInt(x / Cell), cy = Mathf.FloorToInt(z / Cell);
                float dry = float.MaxValue;
                for (int i = -1; i <= 1; i++)
                    for (int j = -1; j <= 1; j++)
                    {
                        if (Wet(cx + i, cy + j)) continue;
                        float px = Mathf.Clamp(x, (cx + i) * Cell, (cx + i + 1) * Cell);
                        float pz = Mathf.Clamp(z, (cy + j) * Cell, (cy + j + 1) * Cell);
                        dry = Mathf.Min(dry, (x - px) * (x - px) + (z - pz) * (z - pz));
                    }
                bed = -1.5f * Mathf.SmoothStep(0f, 1f, Mathf.Sqrt(dry) / 2f);
                if (bed < -0.05f) return bed;
            }

            float dx = Mathf.Max(0f, Mathf.Max(-x, x - _width)), dz = Mathf.Max(0f, Mathf.Max(-z, z - _depth));
            float away = Mathf.Sqrt(dx * dx + dz * dz);
            if (away < 2f) return 0f;
            float hills = Mathf.PerlinNoise(x * 0.035f + 40f, z * 0.035f + 90f);
            float amount = Mathf.Clamp01((away - 2f) / 26f);
            // The far side may rise, the near side stays low so that it never hides the map.
            float far = Mathf.Clamp01((x - _width) / 30f) + Mathf.Clamp01((z - _depth) / 30f);
            float riverGap = _river ? Mathf.Clamp01(NearestRiver(x, z) / 14f) : 1f;
            return amount * riverGap * (hills * hills * (3f + 9f * Mathf.Clamp01(far)));
        }

        private float NearestRiver(float x, float z)
        {
            int cx = Mathf.FloorToInt(x / Cell), cy = Mathf.FloorToInt(z / Cell);
            for (int d = 0; d < 4; d++)
                if (Wet(cx + d, cy) || Wet(cx - d, cy) || Wet(cx, cy + d) || Wet(cx, cy - d)) return Mathf.Max(0f, (d - 1) * Cell);
            return 100f;
        }

        private void BuildGround(int seed)
        {
            Color[] shades = { Palette.Hex(0xDDAF76), Palette.Hex(0xE1B47B), Palette.Hex(0xDAAB70), Palette.Hex(0xE4B980), Palette.Hex(0xD6AE6C), Palette.Hex(0xCBAA66) };
            Color bank = Palette.Hex(0xB98A56), mud = Palette.Hex(0x8C6B4A);
            int nx = Mathf.CeilToInt((_width + 2f * Margin) / Step), nz = Mathf.CeilToInt((_depth + 2f * Margin) / Step);

            // Shaken grid points: no visible squares, and river banks that wander a little.
            var points = new Vector3[(nx + 1) * (nz + 1)];
            for (int j = 0; j <= nz; j++)
                for (int i = 0; i <= nx; i++)
                {
                    float x = -Margin + (i + (MeshForge.Hash(i, j, seed + 40) - 0.5f) * 0.72f) * Step;
                    float z = -Margin + (j + (MeshForge.Hash(i, j, seed + 41) - 0.5f) * 0.72f) * Step;
                    points[j * (nx + 1) + i] = new Vector3(x, Height(x, z), z);
                }

            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    Vector3 P(int a, int b) => points[b * (nx + 1) + a];
                    Vector3 p00 = P(i, j), p10 = P(i + 1, j), p01 = P(i, j + 1), p11 = P(i + 1, j + 1);
                    Vector3 below = (p00 + p11) * 0.5f - Vector3.up * 50f;
                    for (int half = 0; half < 2; half++)
                    {
                        float low = half == 0 ? Mathf.Min(p00.y, Mathf.Min(p10.y, p11.y)) : Mathf.Min(p00.y, Mathf.Min(p01.y, p11.y));
                        float patch = Mathf.PerlinNoise(p00.x * 0.045f + seed, p00.z * 0.045f + 7f);
                        float grain = MeshForge.Hash(i, j, seed + half);
                        int shade = Mathf.Clamp((int)(patch * 5.6f + grain * 0.9f - 0.5f), 0, shades.Length - 1);
                        _forge.Paint(low < -0.7f ? mud : low < -0.05f ? bank : shades[shade]);
                        if (half == 0) _forge.Tri(p00, p10, p11, below);
                        else _forge.Tri(p00, p01, p11, below);
                    }
                }
            _forge.Build("Ground", transform, false);
        }

        private void BuildWater()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "River";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(_width * 0.5f, WaterLevel, _depth * 0.5f);
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = new Vector3(_width + 2f * Margin, _depth + 2f * Margin, 1f);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = VisualKit.Instance.water;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ----- rocks and plants -----

        private void BuildObstacles(LevelDefinition level)
        {
            foreach (var c in level.Obstacles)
            {
                Vector3 center = TrackGeometry.CellCenter(c, Cell).ToUnity();
                int seed = c.X * 57 + c.Y * 131 + level.Seed;
                int near = 0;
                foreach (var o in level.Obstacles) if (o.ManhattanTo(c) == 1) near++;
                Mesa(center, 2.7f + 0.35f * Mathf.Min(near, 2), 2f + near * 0.6f + MeshForge.Hash(seed, 1, 1) * 1.3f, seed);
            }
            foreach (var c in level.Trees)
            {
                Vector3 center = TrackGeometry.CellCenter(c, Cell).ToUnity();
                int seed = c.X * 91 + c.Y * 17 + level.Seed;
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 1.257f + MeshForge.Hash(seed, i, 0);
                    float r = i == 0 ? 0f : 1.5f + MeshForge.Hash(seed, i, 1) * 0.7f;
                    Tree(center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r), 0.8f + MeshForge.Hash(seed, i, 2) * 0.5f, seed + i, i % 3 != 0);
                }
            }
            if (level.Obstacles.Length + level.Trees.Length > 0) _forge.Build("Obstacles", transform);
        }

        /// <summary>Layered sandstone block.</summary>
        private void Mesa(Vector3 center, float radius, float height, int seed)
        {
            Color[] bands = { Palette.Hex(0x9C5F40), Palette.Hex(0xB87650), Palette.Hex(0x8B5239), Palette.Hex(0xC78C60) };
            _forge.Matrix = Matrix4x4.identity;
            const int sides = 9;
            int layers = Mathf.Max(3, Mathf.RoundToInt(height / 0.8f));

            Vector3 P(int layer, int side)
            {
                side %= sides;
                float a = side * Mathf.PI * 2f / sides;
                float taper = 1f - 0.38f * Mathf.Pow((float)layer / layers, 1.4f);
                float ledge = layer % 2 == 0 ? 1f : 0.94f;
                float k = radius * taper * ledge * (0.86f + 0.26f * MeshForge.Hash(seed, side, 0) + 0.08f * MeshForge.Hash(seed, side, layer));
                return center + new Vector3(Mathf.Cos(a) * k, height * layer / layers + (layer > 0 ? 0.25f * MeshForge.Hash(seed, layer, side + 20) : -0.2f), Mathf.Sin(a) * k);
            }

            for (int l = 0; l < layers; l++)
            {
                Vector3 inside = center + Vector3.up * (height * (l + 0.5f) / layers);
                for (int s = 0; s < sides; s++)
                    _forge.Paint(bands[(l + seed) % bands.Length & 3]).Quad(P(l, s), P(l, s + 1), P(l + 1, s + 1), P(l + 1, s), inside);
            }
            Vector3 top = center + Vector3.up * (height + 0.3f);
            for (int s = 0; s < sides; s++) _forge.Paint(s % 2 == 0 ? Palette.Hex(0xD9A26E) : Palette.Hex(0xD2986A)).Tri(top, P(layers, s), P(layers, s + 1), center);

            for (int i = 0; i < 3; i++)
            {
                float a = MeshForge.Hash(seed, i, 50) * 6.28f;
                float r = 0.35f + 0.4f * MeshForge.Hash(seed, i, 51);
                _forge.Paint(bands[i]).Blob(center + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * (radius * 0.98f), new Vector3(r, r * 0.8f, r), 0.25f, seed + i, 3, 6);
            }
        }

        private void Tree(Vector3 foot, float scale, int seed, bool poplar)
        {
            TownView.Tree(_forge, foot, scale, seed, poplar);
        }

        private void BuildDecor(Cell cell, int seed)
        {
            var grid = _session.Grid;
            if (grid.UseOf(cell) != CellUse.Free) return;
            int id = cell.X * 73 + cell.Y * 179 + seed;
            int n = (int)(MeshForge.Hash(id, 0, 0) * 5f) - 1;
            if (n <= 0) return;

            Vector3 corner = new Vector3(cell.X * Cell, 0f, cell.Y * Cell);
            for (int i = 0; i < n; i++)
            {
                Vector3 at = corner + new Vector3(0.7f + 4.6f * MeshForge.Hash(id, i, 1), 0f, 0.7f + 4.6f * MeshForge.Hash(id, i, 2));
                float kind = MeshForge.Hash(id, i, 3);
                if (kind < 0.62f) Tuft(at, 0.7f + 0.6f * MeshForge.Hash(id, i, 4), id + i);
                else if (kind < 0.82f) _forge.Paint(kind < 0.72f ? Palette.Leaf : Palette.LeafDark).Blob(at + Vector3.up * 0.18f, new Vector3(0.42f, 0.32f, 0.42f), 0.25f, id + i, 3, 6);
                else _forge.Paint(Palette.Hex(0xB98962)).Blob(at + Vector3.up * 0.06f, new Vector3(0.36f, 0.22f, 0.28f), 0.3f, id + i, 3, 6);
            }
            _decor[grid.Index(cell)] = _forge.Build($"Decor {cell}", transform);
        }

        private void Tuft(Vector3 at, float scale, int seed)
        {
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.256f + MeshForge.Hash(seed, k, 9);
                Vector3 lean = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                _forge.Paint(k % 2 == 0 ? Palette.Grass : Palette.Hex(0xCDB765));
                _forge.Tube(at + lean * 0.06f, at + (lean * 0.28f + Vector3.up * (0.55f + 0.2f * (k % 2))) * scale, 0.055f, 0f, 3, false);
            }
        }

        private void BuildSurroundings(int seed)
        {
            for (int i = 0; i < 90; i++)
            {
                float x = -Margin * 0.8f + MeshForge.Hash(seed, i, 1) * (_width + 1.6f * Margin);
                float z = -Margin * 0.8f + MeshForge.Hash(seed, i, 2) * (_depth + 1.6f * Margin);
                float dx = Mathf.Max(-x, x - _width), dz = Mathf.Max(-z, z - _depth);
                float away = Mathf.Max(dx, dz);
                if (away < 5f || Height(x, z) < 0f || (_river && NearestRiver(x, z) < 6f)) continue;

                bool far = x > _width || z > _depth;
                Vector3 at = new Vector3(x, Height(x, z) - 0.15f, z);
                float pick = MeshForge.Hash(seed, i, 3);
                if (far && away > 14f && pick < 0.45f) Mesa(at, 4f + 6f * pick, 4f + 12f * MeshForge.Hash(seed, i, 4), seed + i);
                else if (pick < 0.75f)
                    for (int k = 0; k < 3; k++)
                        Tree(at + new Vector3(MeshForge.Hash(i, k, 5) * 4f, 0f, MeshForge.Hash(i, k, 6) * 4f - 2f), 0.8f + 0.5f * MeshForge.Hash(i, k, 7), seed + i * 3 + k, pick < 0.6f);
                else _forge.Paint(Palette.Hex(0xA66B49)).Blob(at + Vector3.up * 0.3f, new Vector3(1.4f, 1f, 1.1f) * (0.6f + pick * 0.6f), 0.3f, seed + i, 4, 7);
            }
            _forge.Build("Surroundings", transform);
        }
    }
}
