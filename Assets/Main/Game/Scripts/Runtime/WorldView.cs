using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>Static scenery for a session: sand with a faint build grid, towns by their platforms, rocks on blocked cells, dunes around the edge.</summary>
    public sealed class WorldView : MonoBehaviour
    {
        private Texture2D _gridTexture;
        private Material _groundMaterial;

        public Transform[] CityAnchors { get; private set; }

        public void Build(GameSession session)
        {
            Clear();

            float size = GameSession.CellSize;
            var grid = session.Grid;
            var rng = new System.Random(session.Level.Seed);

            BuildGround(grid.Width * size, grid.Height * size, grid.Width, grid.Height);

            CityAnchors = new Transform[session.Cities.Length];
            foreach (var city in session.Cities) CityAnchors[city.Index] = BuildCity(city, rng);

            foreach (var cell in session.Level.Obstacles) BuildRocks(cell, rng);
            BuildBorder(grid.Width, grid.Height, rng);
        }

        private void Clear()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Destroy(transform.GetChild(i).gameObject);
        }

        private void OnDestroy()
        {
            if (_gridTexture != null) Destroy(_gridTexture);
            if (_groundMaterial != null) Destroy(_groundMaterial);
        }

        private void BuildGround(float width, float depth, int cellsX, int cellsY)
        {
            if (_gridTexture == null)
            {
                const int res = 64;
                _gridTexture = new Texture2D(res, res, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                var pixels = new Color[res * res];
                for (int y = 0; y < res; y++)
                    for (int x = 0; x < res; x++)
                    {
                        bool line = x == 0 || y == 0;
                        float grain = Mathf.PerlinNoise(x * 0.21f, y * 0.21f) * 0.06f;
                        Color c = line ? Color.Lerp(Palette.Sand, Palette.SandDark, 0.55f) : Palette.Sand * (0.97f + grain);
                        c.a = 1f;
                        pixels[y * res + x] = c;
                    }
                _gridTexture.SetPixels(pixels);
                _gridTexture.Apply(true);

                _groundMaterial = new Material(Palette.LitShader());
                _groundMaterial.mainTexture = _gridTexture;
                if (_groundMaterial.HasProperty("_BaseMap")) _groundMaterial.SetTexture("_BaseMap", _gridTexture);
                if (_groundMaterial.HasProperty("_Smoothness")) _groundMaterial.SetFloat("_Smoothness", 0f);
                _groundMaterial.mainTextureScale = new Vector2(cellsX, cellsY);
                if (_groundMaterial.HasProperty("_BaseMap")) _groundMaterial.SetTextureScale("_BaseMap", new Vector2(cellsX, cellsY));
            }

            var board = GameObject.CreatePrimitive(PrimitiveType.Quad);
            board.name = "Build Area";
            Destroy(board.GetComponent<Collider>());
            board.transform.SetParent(transform, false);
            board.transform.localPosition = new Vector3(width * 0.5f, 0.005f, depth * 0.5f);
            board.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            board.transform.localScale = new Vector3(width, depth, 1f);
            board.GetComponent<Renderer>().sharedMaterial = _groundMaterial;

            // Wide plain under and around the build area.
            Palette.Prim(PrimitiveType.Cube, transform, new Vector3(width * 0.5f, -0.25f, depth * 0.5f), new Vector3(width + 200f, 0.5f, depth + 200f), Palette.SandDark, "Plain");
        }

        private Transform BuildCity(City city, System.Random rng)
        {
            float size = GameSession.CellSize;
            var root = new GameObject($"Town {city.Name}").transform;
            root.SetParent(transform, false);

            Vector3 a = TrackGeometry.CellCenter(city.Platform, size).ToUnity();
            Vector3 b = TrackGeometry.CellCenter(city.PlatformEnd, size).ToUnity();
            Vector3 mid = (a + b) * 0.5f;
            Vector3 along = (b - a).normalized;
            Vector3 lotDir = city.EastWest ? Vector3.forward : Vector3.right;
            float yaw = city.EastWest ? 0f : 90f;
            Quaternion facing = Quaternion.Euler(0f, yaw, 0f);

            // Platform slab along the track, on the town side.
            Vector3 platform = mid + lotDir * 2.3f + Vector3.up * 0.25f;
            var slab = Palette.Prim(PrimitiveType.Cube, root, platform, Vector3.one, Palette.Stone, "Platform", facing);
            slab.transform.localScale = new Vector3(11f, 0.5f, 1.4f);
            Palette.Prim(PrimitiveType.Cube, root, platform + Vector3.up * 1.6f + lotDir * 0.2f, new Vector3(6f, 0.15f, 1.6f), Palette.Rust, "Canopy", facing);
            for (int i = -1; i <= 1; i += 2)
                Palette.Prim(PrimitiveType.Cylinder, root, platform + along * (2.6f * i) + Vector3.up * 0.8f + lotDir * 0.4f, new Vector3(0.15f, 0.8f, 0.15f), Palette.Wood, "Post");

            // Station house and town houses on the two lots.
            Vector3 lotA = TrackGeometry.CellCenter(city.Platform.Step(city.EastWest ? Side.North : Side.East), size).ToUnity();
            Vector3 lotB = TrackGeometry.CellCenter(city.PlatformEnd.Step(city.EastWest ? Side.North : Side.East), size).ToUnity();
            House(root, lotA - lotDir * 0.6f, facing, 3.2f, 2.2f, Palette.Adobe, Palette.Clay);
            House(root, lotB + along * 0.8f + lotDir * 0.4f, facing, 2.4f, 1.8f, Palette.Cream, Palette.Rust);
            House(root, lotB - along * 1.6f + lotDir * 1.6f, facing, 1.8f, 1.4f, Palette.Adobe, Palette.Clay);
            WaterTower(root, lotA + along * -1.8f + lotDir * 1.8f);

            Vector3 yard = lotA + along * 1.4f + lotDir * 1.6f;
            foreach (Good good in System.Enum.GetValues(typeof(Good)))
                if (city.Produces(good)) Industry(root, yard, good, rng);

            var anchor = new GameObject("Label Anchor").transform;
            anchor.SetParent(root, false);
            anchor.localPosition = mid + lotDir * 3f + Vector3.up * 5f;
            return anchor;
        }

        private static void House(Transform root, Vector3 at, Quaternion facing, float width, float height, Color wall, Color roof)
        {
            Palette.Prim(PrimitiveType.Cube, root, at + Vector3.up * (height * 0.5f), new Vector3(width, height, width * 0.8f), wall, "House", facing);
            var r = Palette.Prim(PrimitiveType.Cube, root, at + Vector3.up * (height + 0.2f), new Vector3(width * 1.08f, 0.4f, width * 0.9f), roof, "Roof", facing);
            Palette.Prim(PrimitiveType.Cube, root, at + facing * new Vector3(0f, height * 0.35f, -width * 0.41f), new Vector3(width * 0.25f, height * 0.6f, 0.05f), Palette.Wood, "Door", facing);
            r.transform.localScale = new Vector3(width * 1.08f, 0.4f, width * 0.9f);
        }

        private static void WaterTower(Transform root, Vector3 at)
        {
            for (int i = 0; i < 4; i++)
            {
                Vector3 leg = new Vector3(i < 2 ? -0.5f : 0.5f, 1.2f, i % 2 == 0 ? -0.5f : 0.5f);
                Palette.Prim(PrimitiveType.Cylinder, root, at + leg, new Vector3(0.12f, 1.2f, 0.12f), Palette.Wood, "Leg");
            }
            Palette.Prim(PrimitiveType.Cylinder, root, at + Vector3.up * 3f, new Vector3(1.6f, 0.7f, 1.6f), Palette.Wood, "Tank");
            Palette.Prim(PrimitiveType.Cylinder, root, at + Vector3.up * 3.8f, new Vector3(1.75f, 0.1f, 1.75f), Palette.Iron, "Lid");
        }

        private static void Industry(Transform root, Vector3 at, Good good, System.Random rng)
        {
            Color c = Palette.GoodColor(good);
            switch (good)
            {
                case Good.Coal:
                    Palette.Prim(PrimitiveType.Cube, root, at + Vector3.up * 1.8f, new Vector3(0.9f, 3.6f, 0.9f), Palette.Wood, "Headframe");
                    Palette.Prim(PrimitiveType.Sphere, root, at + new Vector3(1.2f, 0.3f, 0.6f), new Vector3(1.8f, 0.9f, 1.6f), c, "Coal Heap");
                    break;
                case Good.Grain:
                    Palette.Prim(PrimitiveType.Cylinder, root, at + Vector3.up * 1.6f, new Vector3(1.3f, 1.6f, 1.3f), Palette.Cream, "Silo");
                    Palette.Prim(PrimitiveType.Sphere, root, at + Vector3.up * 3.2f, new Vector3(1.3f, 0.7f, 1.3f), Palette.Rust, "Silo Cap");
                    break;
                case Good.Cotton:
                    for (int i = 0; i < 4; i++)
                        Palette.Prim(PrimitiveType.Cube, root, at + new Vector3((i % 2) * 0.9f, 0.4f + (i / 2) * 0.8f, 0f), new Vector3(0.8f, 0.7f, 1f), c, "Bale");
                    break;
                default:
                    for (int i = 0; i < 3; i++)
                        Palette.Prim(PrimitiveType.Sphere, root, at + new Vector3(i * 0.9f - 0.9f, 0.3f, (float)rng.NextDouble() * 0.6f), new Vector3(1f, 0.7f, 1f), c, "Salt Pile");
                    break;
            }
        }

        private void BuildRocks(Cell cell, System.Random rng)
        {
            Vector3 center = TrackGeometry.CellCenter(cell, GameSession.CellSize).ToUnity();
            int count = 2 + rng.Next(2);
            for (int i = 0; i < count; i++)
            {
                Vector3 offset = new Vector3((float)rng.NextDouble() * 3f - 1.5f, 0f, (float)rng.NextDouble() * 3f - 1.5f);
                float s = 1.6f + (float)rng.NextDouble() * 2.2f;
                var rot = Quaternion.Euler((float)rng.NextDouble() * 20f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 20f);
                Palette.Prim(PrimitiveType.Cube, transform, center + offset + Vector3.up * (s * 0.3f), new Vector3(s, s * 0.8f, s * 0.9f), i == 0 ? Palette.Rock : Palette.Clay, "Rock", rot);
            }
        }

        private void BuildBorder(int cellsX, int cellsY, System.Random rng)
        {
            float size = GameSession.CellSize;
            float w = cellsX * size;
            float d = cellsY * size;
            for (int i = 0; i < 70; i++)
            {
                float t = (float)rng.NextDouble();
                int edge = rng.Next(4);
                float out1 = 2f + (float)rng.NextDouble() * 14f;
                Vector3 p = edge == 0 ? new Vector3(t * w, 0f, -out1)
                          : edge == 1 ? new Vector3(t * w, 0f, d + out1)
                          : edge == 2 ? new Vector3(-out1, 0f, t * d)
                          : new Vector3(w + out1, 0f, t * d);

                if (rng.NextDouble() < 0.3)
                {
                    float h = 1.5f + (float)rng.NextDouble() * 1.5f;
                    Palette.Prim(PrimitiveType.Cylinder, transform, p + Vector3.up * h * 0.5f, new Vector3(0.45f, h * 0.5f, 0.45f), Palette.Cactus, "Cactus");
                    Palette.Prim(PrimitiveType.Cylinder, transform, p + new Vector3(0.45f, h * 0.55f, 0f), new Vector3(0.3f, 0.45f, 0.3f), Palette.Cactus, "Arm", Quaternion.Euler(0f, 0f, 30f));
                }
                else
                {
                    float s = 3f + (float)rng.NextDouble() * 6f;
                    Palette.Prim(PrimitiveType.Sphere, transform, p, new Vector3(s * 1.6f, s * 0.5f, s), Palette.SandDark, "Dune",
                        Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f));
                }
            }
        }
    }
}
