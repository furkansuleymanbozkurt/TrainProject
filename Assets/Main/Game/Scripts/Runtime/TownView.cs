using System.Collections.Generic;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>
    /// One town. Local x runs along the platform, local z points from the track to the houses.
    /// Rebuilt with more buildings each time the town grows; waiting travellers stand on the platform.
    /// </summary>
    public sealed class TownView : MonoBehaviour
    {
        private City _city;
        private MeshForge _forge;
        private Transform _buildings;
        private Transform _spinner;
        private readonly Transform[] _crowd = new Transform[City.MaxWaiting];
        private float _pop = 1f;

        public Transform Anchor { get; private set; }

        public void Bind(City city, MeshForge forge)
        {
            _city = city;
            _forge = forge;

            Vector3 a = TrackGeometry.CellCenter(city.Platform, GameSession.CellSize).ToUnity();
            Vector3 b = TrackGeometry.CellCenter(city.PlatformEnd, GameSession.CellSize).ToUnity();
            transform.localPosition = (a + b) * 0.5f;
            transform.localRotation = Quaternion.Euler(0f, city.EastWest ? 0f : 90f, 0f);

            BuildPlatform();
            for (int i = 0; i < _crowd.Length; i++)
            {
                TrainView.Person(_forge, Vector3.zero, i * 7 + city.Index * 3 + 1, 1.05f);
                _crowd[i] = _forge.Build("Traveller", transform);
                _crowd[i].localPosition = new Vector3(-3.6f + i * 1.02f, 0.62f, 1.95f + (i % 3) * 0.24f);
                _crowd[i].gameObject.SetActive(false);
            }

            Anchor = new GameObject("Label Anchor").transform;
            Anchor.SetParent(transform, false);
            Anchor.localPosition = new Vector3(0f, 5.4f, 5f);
            Rebuild(false);
        }

        public void Rebuild(bool celebrate)
        {
            if (_buildings != null) Destroy(_buildings.gameObject);
            _spinner = null;
            BuildHouses(_city.Level);
            if (celebrate) _pop = 0f;
        }

        private void Update()
        {
            if (_city == null) return;
            float t = Time.time;
            for (int i = 0; i < _crowd.Length; i++)
            {
                bool here = i < _city.WaitingCount;
                if (_crowd[i].gameObject.activeSelf != here) _crowd[i].gameObject.SetActive(here);
                if (!here) continue;
                var p = _crowd[i].localPosition;
                p.y = 0.62f + Mathf.Abs(Mathf.Sin(t * 2.2f + i * 1.7f)) * 0.07f;
                _crowd[i].localPosition = p;
            }

            if (_spinner != null) _spinner.Rotate(0f, 0f, 38f * Time.deltaTime, Space.Self);
            if (_pop < 1f)
            {
                _pop = Mathf.Min(1f, _pop + Time.deltaTime * 1.6f);
                float s = _pop < 1f ? 1f + Mathf.Sin(_pop * Mathf.PI * 3f) * 0.12f * (1f - _pop) : 1f;
                _buildings.localScale = new Vector3(1f, Mathf.Min(1f, 0.4f + _pop) * s, 1f);
            }
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        private void BuildPlatform()
        {
            _forge.Paint(Palette.Stone).Bevel(V(0f, 0.28f, 2.2f), V(11.4f, 0.56f, 1.5f), 0.05f);
            _forge.Paint(Palette.Cream).Box(V(0f, 0.575f, 1.52f), V(11.3f, 0.04f, 0.14f));
            for (int i = 0; i < 14; i++)
                _forge.Paint(i % 2 == 0 ? Palette.Hex(0xA8998A) : Palette.Hex(0xB5A696)).Box(V(-5.25f + i * 0.81f, 0.575f, 2.28f), V(0.78f, 0.05f, 1.28f));

            foreach (float x in new[] { -5.3f, 5.3f })
            {
                _forge.Paint(Palette.Iron).Tube(V(x, 0.56f, 2.5f), V(x, 2.7f, 2.5f), 0.07f, 0.05f, 6);
                _forge.Paint(Palette.Hex(0xFFE0A0), Finish.Glow).Tube(V(x, 2.62f, 2.5f), V(x, 2.95f, 2.5f), 0.1f, 0.18f, 6);
                _forge.Paint(Palette.Iron).Tube(V(x, 2.95f, 2.5f), V(x, 3.1f, 2.5f), 0.22f, 0.04f, 6);
            }

            // Crates and a bench.
            _forge.Paint(Palette.Plank).Bevel(V(4.4f, 0.84f, 2.55f), V(0.55f, 0.5f, 0.5f), 0.04f);
            _forge.Paint(Palette.Wood).Bevel(V(3.8f, 0.8f, 2.6f), V(0.42f, 0.42f, 0.42f), 0.04f);
            _forge.Paint(Palette.WoodDark).Box(V(-4.4f, 0.86f, 2.65f), V(1.2f, 0.08f, 0.36f));
            _forge.Box(V(-4.85f, 0.7f, 2.65f), V(0.08f, 0.3f, 0.3f));
            _forge.Box(V(-3.95f, 0.7f, 2.65f), V(0.08f, 0.3f, 0.3f));
            _forge.Build("Platform", transform);
        }

        private void BuildHouses(int level)
        {
            Good? made = null;
            for (int g = 0; g < Goods.Count && made == null; g++)
                if (_city.Produces((Good)g)) made = (Good)g;
            int style = _city.Index;
            Color[] roofs = { Palette.Rust, Palette.Clay, Palette.Teal, Palette.RustDark };
            Color[] walls = { Palette.Adobe, Palette.Cream, Palette.Hex(0xE3BE92), Palette.Hex(0xD9C3A0) };

            Station(roofs[style % 4]);
            House(V(1.45f, 0f, 4.75f), 2.1f, 1.75f, 1.9f, walls[(style + 1) % 4], roofs[(style + 1) % 4], 90f);
            House(V(-4.55f, 0f, 7.3f), 2.2f, 1.7f, 2f, walls[(style + 2) % 4], roofs[(style + 2) % 4], 0f);
            Tree(_forge, V(-2.1f, 0f, 7.9f), 0.9f, style * 5 + 1, true);

            if (level >= 2)
            {
                House(V(-1.0f, 0f, 7.35f), 1.9f, 2.6f, 1.8f, walls[style % 4], roofs[(style + 3) % 4], 90f);
                House(V(1.7f, 0f, 7.5f), 2f, 2.1f, 1.8f, walls[(style + 3) % 4], roofs[style % 4], 0f);
                Tree(_forge, V(-5.5f, 0f, 5.2f), 0.75f, style * 5 + 2, false);
                Tree(_forge, V(0.3f, 0f, 6.1f), 0.6f, style * 5 + 3, false);
            }
            if (level >= 3) ClockTower(V(4.7f, 0f, 7.6f));
            else Tree(_forge, V(5.2f, 0f, 7.9f), 1.05f, style * 5 + 4, true);

            _forge.Matrix = Matrix4x4.identity;
            Vector3 yard = V(4.25f, 0f, 4.9f);
            if (made.HasValue) Industry(yard, made.Value);
            else Fort(yard);

            _forge.Matrix = Matrix4x4.identity;
            _buildings = _forge.Build("Buildings", transform);
            if (made == Good.Grain) Sails(yard);
        }

        private void Station(Color roof)
        {
            _forge.Matrix = Matrix4x4.identity;
            _forge.Paint(Palette.StoneDark).Box(V(-2.4f, 0.15f, 4.45f), V(4.3f, 0.3f, 2.3f));
            _forge.Paint(Palette.Cream).Bevel(V(-2.4f, 1.35f, 4.45f), V(4f, 2.2f, 2f), 0.04f);
            _forge.Paint(Palette.WoodDark);
            foreach (float x in new[] { -4.36f, -0.44f }) _forge.Box(V(x, 1.35f, 3.48f), V(0.14f, 2.2f, 0.14f));
            _forge.Box(V(-2.4f, 0.6f, 3.44f), V(4f, 0.12f, 0.06f));
            Door(V(-2.4f, 0.95f, 3.43f), 0.7f, 1.3f);
            foreach (float x in new[] { -3.6f, -1.2f }) Window(V(x, 1.45f, 3.43f), 0.6f, 0.8f);

            _forge.At(V(-2.4f, 2.45f, 4.45f), 90f);
            _forge.Paint(roof).Gable(Vector3.zero, 2.7f, 1.15f, 4.6f);
            _forge.At(V(-2.4f, 2.45f, 3.7f), 0f);
            _forge.Paint(roof).Gable(Vector3.zero, 1.7f, 1f, 1.3f);
            _forge.Matrix = Matrix4x4.identity;
            _forge.Paint(Palette.Iron).Tube(V(-2.4f, 2.78f, 3.02f), V(-2.4f, 2.78f, 2.96f), 0.33f, 0.33f, 12);
            _forge.Paint(Palette.Hex(0xFFF3D0), Finish.Glow).Tube(V(-2.4f, 2.78f, 2.97f), V(-2.4f, 2.78f, 2.93f), 0.27f, 0.27f, 12);
            _forge.Paint(Palette.Iron).Box(V(-2.4f, 2.86f, 2.92f), V(0.05f, 0.2f, 0.02f));
            _forge.Box(V(-2.33f, 2.78f, 2.92f), V(0.15f, 0.05f, 0.02f));

            // Awning over the platform.
            _forge.Paint(roof).Box(V(-2.4f, 2.25f, 2.75f), V(4.4f, 0.1f, 1.45f), Quaternion.Euler(-9f, 0f, 0f));
            _forge.Paint(Palette.WoodDark);
            foreach (float x in new[] { -4.3f, -2.4f, -0.5f }) _forge.Post(V(x, 0.56f, 2.2f), 1.6f, 0.07f);
            _forge.Paint(Palette.Clay).Bevel(V(-3.7f, 3.5f, 5f), V(0.4f, 1.1f, 0.4f), 0.04f);
        }

        private void Door(Vector3 at, float w, float h)
        {
            _forge.Paint(Palette.WoodDark).Box(at, V(w + 0.14f, h + 0.1f, 0.06f));
            _forge.Paint(Palette.Teal).Box(at - V(0f, 0.02f, 0.03f), V(w, h, 0.05f));
        }

        private void Window(Vector3 at, float w, float h)
        {
            _forge.Paint(Palette.WoodDark).Box(at, V(w + 0.14f, h + 0.14f, 0.05f));
            _forge.Paint(Palette.Hex(0xFFD891), Finish.Glow).Box(at - V(0f, 0f, 0.02f), V(w, h, 0.05f));
            _forge.Paint(Palette.WoodDark).Box(at - V(0f, 0f, 0.05f), V(0.05f, h, 0.02f));
            _forge.Box(at - V(0f, 0f, 0.05f), V(w, 0.05f, 0.02f));
        }

        private void House(Vector3 at, float w, float h, float d, Color wall, Color roof, float ridge)
        {
            _forge.At(at);
            _forge.Paint(Palette.StoneDark).Box(V(0f, 0.1f, 0f), V(w + 0.12f, 0.2f, d + 0.12f));
            _forge.Paint(wall).Bevel(V(0f, h * 0.5f + 0.1f, 0f), V(w, h, d), 0.04f);
            float front = -d * 0.5f;
            Door(V(-w * 0.22f, 0.62f, front), 0.42f, 0.95f);
            Window(V(w * 0.24f, 0.95f, front), 0.42f, 0.46f);
            if (h > 2f)
            {
                Window(V(-w * 0.22f, h - 0.4f, front), 0.36f, 0.42f);
                Window(V(w * 0.24f, h - 0.4f, front), 0.36f, 0.42f);
            }
            _forge.At(at + V(0f, h + 0.08f, 0f), ridge);
            bool turned = ridge > 1f;
            _forge.Paint(roof).Gable(Vector3.zero, (turned ? d : w) + 0.4f, 0.85f, (turned ? w : d) + 0.4f);
            _forge.At(at);
            _forge.Paint(Palette.Clay).Bevel(V(w * 0.28f, h + 0.75f, d * 0.2f), V(0.28f, 0.8f, 0.28f), 0.03f);
            _forge.Matrix = Matrix4x4.identity;
        }

        private void ClockTower(Vector3 at)
        {
            _forge.At(at);
            _forge.Paint(Palette.Stone).Bevel(V(0f, 0.3f, 0f), V(1.7f, 0.6f, 1.7f), 0.06f);
            _forge.Paint(Palette.Adobe).Bevel(V(0f, 2.3f, 0f), V(1.2f, 3.6f, 1.2f), 0.05f);
            _forge.Paint(Palette.Rust).Box(V(0f, 3.2f, 0f), V(1.32f, 0.14f, 1.32f));
            _forge.Paint(Palette.Cream).Bevel(V(0f, 4.6f, 0f), V(1.4f, 1.2f, 1.4f), 0.05f);
            _forge.Paint(Palette.Hex(0xFFF3D0), Finish.Glow);
            _forge.Tube(V(0f, 4.6f, -0.7f), V(0f, 4.6f, -0.75f), 0.36f, 0.36f, 12);
            _forge.Tube(V(-0.7f, 4.6f, 0f), V(-0.75f, 4.6f, 0f), 0.36f, 0.36f, 12);
            _forge.Paint(Palette.Teal).Tube(V(0f, 5.2f, 0f), V(0f, 6.5f, 0f), 1.05f, 0f, 8);
            _forge.Paint(Palette.Brass, Finish.Metal).Tube(V(0f, 6.4f, 0f), V(0f, 6.9f, 0f), 0.06f, 0.02f, 5);
            _forge.Matrix = Matrix4x4.identity;
        }

        public static void Tree(MeshForge f, Vector3 foot, float scale, int seed, bool poplar)
        {
            f.Matrix = Matrix4x4.identity;
            float h = scale * (0.9f + 0.3f * MeshForge.Hash(seed, 1, 1));
            f.Paint(Palette.WoodDark).Tube(foot, foot + Vector3.up * 0.9f * h, 0.12f * h, 0.09f * h, 5);
            if (poplar)
            {
                f.Paint(Palette.LeafDark).Blob(foot + Vector3.up * 1.6f * h, V(0.55f, 1.1f, 0.55f) * h, 0.12f, seed, 4, 7);
                f.Paint(Palette.Leaf).Blob(foot + Vector3.up * 2.5f * h, V(0.42f, 1.15f, 0.42f) * h, 0.12f, seed + 1, 4, 7);
            }
            else
            {
                f.Paint(Palette.LeafDark).Blob(foot + Vector3.up * 1.2f * h, V(0.8f, 0.62f, 0.8f) * h, 0.18f, seed, 4, 7);
                f.Paint(Palette.Leaf).Blob(foot + V(0.15f, 1.65f, 0.1f) * h, V(0.55f, 0.48f, 0.55f) * h, 0.18f, seed + 1, 4, 7);
            }
        }

        private void Industry(Vector3 at, Good good)
        {
            Color c = Palette.GoodColor(good);
            Color shade = Color.Lerp(c, Color.black, 0.15f);
            _forge.At(at);
            switch (good)
            {
                case Good.Grain:
                    _forge.Paint(Palette.Cream).Tube(Vector3.zero, V(0f, 2.9f, 0f), 0.95f, 0.65f, 9);
                    _forge.Paint(Palette.Rust).Tube(V(0f, 2.9f, 0f), V(0f, 3.8f, 0f), 0.85f, 0f, 9);
                    for (int i = 0; i < 3; i++)
                        _forge.Paint(i == 1 ? shade : c).Tube(V(-1.5f + i * 0.05f, 0f, -0.7f + i * 0.75f), V(-1.5f + i * 0.05f, 0.75f, -0.7f + i * 0.75f), 0.38f, 0.06f, 7);
                    break;
                case Good.Coal:
                    _forge.Paint(Palette.WoodDark);
                    foreach (float x in new[] { -0.75f, 0.75f })
                        foreach (float z in new[] { -0.55f, 0.55f })
                            _forge.Tube(V(x, 0f, z), V(x * 0.35f, 3.6f, z * 0.35f), 0.1f, 0.08f, 5);
                    foreach (float y in new[] { 1.1f, 2.3f }) _forge.Box(V(0f, y, 0f), V(1.2f - y * 0.15f, 0.1f, 1f - y * 0.12f));
                    _forge.Paint(Palette.Iron, Finish.Metal).Tube(V(0f, 3.7f, -0.08f), V(0f, 3.7f, 0.08f), 0.5f, 0.5f, 12);
                    _forge.Paint(c).Blob(V(-1.35f, 0.15f, 0.3f), V(0.8f, 0.75f, 0.9f), 0.25f, 3);
                    _forge.Paint(shade).Blob(V(1.2f, 0.1f, -0.5f), V(0.55f, 0.5f, 0.6f), 0.25f, 4);
                    break;
                case Good.Cotton:
                    House(at + V(0.4f, 0f, 0.4f), 1.8f, 1.5f, 1.5f, Palette.Plank, Palette.WoodDark, 0f);
                    _forge.At(at);
                    for (int i = 0; i < 5; i++)
                        _forge.Paint(i % 2 == 0 ? c : shade).Bevel(V(-1.35f + (i % 3) * 0.72f, 0.3f + (i / 3) * 0.52f, -0.85f), V(0.66f, 0.5f, 0.6f), 0.12f);
                    break;
                case Good.Salt:
                    for (int i = 0; i < 4; i++)
                        _forge.Paint(i % 2 == 0 ? c : Color.Lerp(c, Color.white, 0.5f)).Tube(V(-1.1f + (i % 2) * 1.5f, 0f, -0.5f + (i / 2) * 1.3f), V(-1.1f + (i % 2) * 1.5f, 1.25f - 0.2f * (i % 3), -0.5f + (i / 2) * 1.3f), 0.8f, 0.05f, 8);
                    _forge.Paint(Palette.WoodDark).Post(V(1.4f, 0f, 0.9f), 2.2f, 0.08f);
                    _forge.Box(V(1.1f, 2.1f, 0.9f), V(1.2f, 0.1f, 0.1f));
                    break;
                case Good.Iron:
                    _forge.Paint(Palette.Clay).Tube(Vector3.zero, V(0f, 2.3f, 0f), 1.05f, 0.7f, 8);
                    _forge.Paint(Palette.Iron).Tube(V(0f, 2.3f, 0f), V(0f, 3.7f, 0f), 0.42f, 0.34f, 8);
                    _forge.Paint(Palette.Hex(0xFF8A3C), Finish.Glow).Bevel(V(0f, 0.55f, -0.92f), V(0.6f, 0.65f, 0.3f), 0.08f);
                    _forge.Tube(V(0f, 3.7f, 0f), V(0f, 3.75f, 0f), 0.28f, 0.28f, 8);
                    for (int i = 0; i < 4; i++) _forge.Paint(i % 2 == 0 ? c : shade, Finish.Metal).Box(V(-1.5f, 0.12f + i * 0.17f, 0.1f), V(0.5f, 0.15f, 1.5f));
                    break;
                default:
                    House(at + V(0.2f, 0f, 0.5f), 2.2f, 1.6f, 1.4f, Palette.Adobe, Palette.Navy, 90f);
                    _forge.At(at);
                    _forge.Paint(Palette.WoodDark);
                    _forge.Post(V(-1.5f, 0f, -0.85f), 1.7f, 0.06f);
                    _forge.Post(V(1.4f, 0f, -0.85f), 1.7f, 0.06f);
                    _forge.Box(V(-0.05f, 1.65f, -0.85f), V(3f, 0.07f, 0.07f));
                    Color[] rugs = { c, Palette.Teal, Palette.Brass };
                    for (int i = 0; i < 3; i++)
                    {
                        _forge.Paint(rugs[i]).Box(V(-1f + i * 0.95f, 1.05f, -0.87f), V(0.78f, 1.15f, 0.05f));
                        _forge.Paint(Palette.Cream).Box(V(-1f + i * 0.95f, 1.05f, -0.9f), V(0.5f, 0.8f, 0.03f));
                        _forge.Paint(rugs[(i + 1) % 3]).Box(V(-1f + i * 0.95f, 1.05f, -0.92f), V(0.3f, 0.3f, 0.03f), Quaternion.Euler(0f, 0f, 45f));
                    }
                    break;
            }
            _forge.Matrix = Matrix4x4.identity;
        }

        private void Sails(Vector3 yard)
        {
            for (int i = 0; i < 4; i++)
            {
                var q = Quaternion.Euler(0f, 0f, i * 90f);
                _forge.Paint(Palette.WoodDark).Box(q * V(0f, 0.95f, 0f), V(0.08f, 1.9f, 0.08f), q);
                _forge.Paint(Palette.Cream).Box(q * V(0.22f, 1.15f, 0f), V(0.4f, 1.4f, 0.04f), q);
            }
            _forge.Paint(Palette.Iron).Tube(V(0f, 0f, -0.12f), V(0f, 0f, 0.3f), 0.14f, 0.14f, 7);
            _spinner = _forge.Build("Sails", _buildings);
            _spinner.localPosition = yard + V(0f, 3f, -0.95f);
        }

        /// <summary>A trading fort for the town that makes nothing and buys everything.</summary>
        private void Fort(Vector3 at)
        {
            _forge.At(at);
            _forge.Paint(Palette.Hex(0xC9A173)).Bevel(V(0f, 1.1f, 0.2f), V(2.4f, 2.2f, 1.8f), 0.05f);
            foreach (float x in new[] { -1.15f, 1.15f })
            {
                _forge.Paint(Palette.Hex(0xB98D60)).Tube(V(x, 0f, -0.6f), V(x, 2.9f, -0.6f), 0.55f, 0.48f, 8);
                _forge.Paint(Palette.Rust).Tube(V(x, 2.9f, -0.6f), V(x, 3.6f, -0.6f), 0.66f, 0f, 8);
            }
            for (int i = 0; i < 4; i++) _forge.Paint(Palette.Hex(0xB98D60)).Box(V(-0.6f + i * 0.4f, 2.32f, -0.62f), V(0.22f, 0.28f, 0.2f));
            _forge.Paint(Palette.WoodDark).Box(V(0f, 0.65f, -0.72f), V(0.8f, 1.3f, 0.06f));
            _forge.Matrix = Matrix4x4.identity;
        }
    }
}
