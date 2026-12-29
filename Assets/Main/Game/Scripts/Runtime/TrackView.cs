using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>Rails drawn from the same curves the train rides: ballast, sleepers, two steel rails, and a trestle over water.</summary>
    public static class RailForge
    {
        public const float RailTop = 0.36f;
        private const float Gauge = 0.62f;

        /// <summary>Adds the model of one piece in grid space.</summary>
        public static void Add(MeshForge forge, TrackPiece piece, Cell cell, bool bridge)
        {
            if (piece.IsEmpty) return;
            forge.Matrix = Matrix4x4.identity;

            // Beds first, so that crossing runs share one ballast height.
            for (int pass = 0; pass < 2; pass++)
                for (int a = 0; a < 4; a++)
                    for (int b = a + 1; b < 4; b++)
                    {
                        if (!piece.CanLink((Side)a, (Side)b)) continue;
                        if (pass == 0) Bed(forge, cell, (Side)a, (Side)b, bridge, a * 4 + b);
                        else Rails(forge, cell, (Side)a, (Side)b);
                    }
        }

        private static void Sample(Cell cell, Side a, Side b, float t, out Vector3 p, out Vector3 right)
        {
            float length = TrackGeometry.Length(a, b, GameSession.CellSize);
            TrackGeometry.Sample(cell, a, b, GameSession.CellSize, t * length, out var pos, out var f);
            p = pos.ToUnity();
            right = Vector3.Cross(Vector3.up, f.ToUnity());
        }

        private static void Bed(MeshForge forge, Cell cell, Side a, Side b, bool bridge, int seed)
        {
            bool turn = TrackGeometry.IsTurn(a, b);
            int steps = turn ? 8 : 4;
            float lift = seed * 0.0015f;
            if (!bridge)
            {
                for (int i = 0; i < steps; i++)
                {
                    Sample(cell, a, b, (float)i / steps, out var p0, out var r0);
                    Sample(cell, a, b, (i + 1f) / steps, out var p1, out var r1);
                    Vector3 up = Vector3.up * (0.16f + lift);
                    Vector3 inside = (p0 + p1) * 0.5f - Vector3.up;
                    forge.Paint(i % 2 == 0 ? Palette.Stone : Palette.Hex(0x94867A));
                    forge.Quad(p0 - r0 * 1.0f + up, p0 + r0 * 1.0f + up, p1 + r1 * 1.0f + up, p1 - r1 * 1.0f + up, inside);
                    forge.Paint(Palette.StoneDark);
                    forge.Quad(p0 - r0 * 1.0f + up, p1 - r1 * 1.0f + up, p1 - r1 * 1.4f, p0 - r0 * 1.4f, inside);
                    forge.Quad(p0 + r0 * 1.0f + up, p1 + r1 * 1.0f + up, p1 + r1 * 1.4f, p0 + r0 * 1.4f, inside);
                }
            }
            else
            {
                for (int i = 0; i < steps; i++)
                {
                    Sample(cell, a, b, (i + 0.5f) / steps, out var p, out var r);
                    var rot = Quaternion.LookRotation(Vector3.Cross(r, Vector3.up), Vector3.up);
                    float len = TrackGeometry.Length(a, b, GameSession.CellSize) / steps + 0.12f;
                    forge.Paint(Palette.Wood).Box(p + r * 0.62f + Vector3.up * 0.02f, new Vector3(0.22f, 0.26f, len), rot);
                    forge.Box(p - r * 0.62f + Vector3.up * 0.02f, new Vector3(0.22f, 0.26f, len), rot);
                    if (i % 2 != 0) continue;
                    forge.Paint(Palette.WoodDark);
                    for (int s = -1; s <= 1; s += 2)
                        forge.Tube(p + r * (1.15f * s) - Vector3.up * 1.6f, p + r * (0.7f * s), 0.14f, 0.12f, 5);
                    forge.Box(p - Vector3.up * 0.5f, new Vector3(2.1f, 0.14f, 0.16f), rot);
                }
            }

            int ties = turn ? 7 : 9;
            for (int i = 0; i < ties; i++)
            {
                Sample(cell, a, b, (i + 0.5f) / ties, out var p, out var r);
                float wear = MeshForge.Hash(cell.X * 31 + cell.Y, i, seed);
                forge.Paint(wear > 0.6f ? Palette.WoodDark : wear > 0.25f ? Palette.Wood : Palette.Hex(0x694329));
                forge.Box(p + Vector3.up * (0.2f + lift), new Vector3(1.85f, 0.13f, 0.3f), Quaternion.LookRotation(Vector3.Cross(r, Vector3.up), Vector3.up));
            }
        }

        private static void Rails(MeshForge forge, Cell cell, Side a, Side b)
        {
            int steps = TrackGeometry.IsTurn(a, b) ? 10 : 1;
            forge.Paint(Palette.Steel, Finish.Metal);
            for (int s = -1; s <= 1; s += 2)
                for (int i = 0; i < steps; i++)
                {
                    Sample(cell, a, b, (float)i / steps, out var p0, out var r0);
                    Sample(cell, a, b, (i + 1f) / steps, out var p1, out var r1);
                    Vector3 c0 = p0 + r0 * (Gauge * s), c1 = p1 + r1 * (Gauge * s);
                    Vector3 h0 = r0 * 0.055f, h1 = r1 * 0.055f;
                    Vector3 top = Vector3.up * RailTop, low = Vector3.up * 0.24f;
                    Vector3 inside = (c0 + c1) * 0.5f + Vector3.up * 0.28f;
                    forge.Quad(c0 - h0 + top, c0 + h0 + top, c1 + h1 + top, c1 - h1 + top, inside);
                    forge.Quad(c0 - h0 + top, c1 - h1 + top, c1 - h1 + low, c0 - h0 + low, inside);
                    forge.Quad(c0 + h0 + top, c1 + h1 + top, c1 + h1 + low, c0 + h0 + low, inside);
                }
        }

        /// <summary>Flat arrow on the ground, pointing along local +z.</summary>
        public static void Arrow(MeshForge forge, Vector3 at, Vector3 forward, float size)
        {
            Vector3 f = forward.normalized * size;
            Vector3 r = Vector3.Cross(Vector3.up, f) * 0.75f;
            Vector3 below = at - Vector3.up;
            forge.Tri(at + f * 0.7f, at - f * 0.35f - r, at - f * 0.05f, below);
            forge.Tri(at + f * 0.7f, at - f * 0.05f, at - f * 0.35f + r, below);
        }
    }

    /// <summary>Keeps one model per rail cell in step with the grid. Junctions get a signal and an arrow showing where they lead.</summary>
    public sealed class TrackView : MonoBehaviour
    {
        private readonly MeshForge _forge = new MeshForge();
        private TrackGrid _grid;
        private Transform[] _cells;
        private WorldView _world;

        public void Bind(TrackGrid grid, WorldView world)
        {
            _grid = grid;
            _world = world;
            _cells = new Transform[grid.Width * grid.Height];
            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                    Refresh(new Cell(x, y));
            _grid.Changed += Refresh;
        }

        private void OnDestroy()
        {
            if (_grid != null) _grid.Changed -= Refresh;
        }

        private void Refresh(Cell cell)
        {
            int i = _grid.Index(cell);
            if (_cells[i] != null) Destroy(_cells[i].gameObject);
            _cells[i] = null;

            var piece = _grid[cell];
            bool station = _grid.UseOf(cell) == CellUse.Station;
            if (!station) _world.ShowDecor(cell, piece.IsEmpty);
            if (piece.IsEmpty) return;

            RailForge.Add(_forge, piece, cell, _grid.IsWater(cell));
            if (piece.IsJunction) Signal(cell, piece);
            else if (piece.Kind == PieceKind.Straight && !station && !_grid.IsWater(cell) && (cell.X + cell.Y) % 2 == 0) TelegraphPole(cell, piece);
            _cells[i] = _forge.Build($"Rail {cell}", transform);
        }

        private void TelegraphPole(Cell cell, TrackPiece piece)
        {
            Vector3 side = piece.HasSide(Side.North) ? Vector3.left : Vector3.forward;
            Vector3 foot = TrackGeometry.CellCenter(cell, GameSession.CellSize).ToUnity() + side * 2.5f;
            _forge.At(foot, piece.HasSide(Side.North) ? 0f : 90f);
            _forge.Paint(Palette.WoodDark).Tube(Vector3.zero, Vector3.up * 3.6f, 0.1f, 0.07f, 6);
            _forge.Box(new Vector3(0f, 3.2f, 0f), new Vector3(1.3f, 0.1f, 0.1f));
            _forge.Paint(Palette.Cream);
            for (int s = -1; s <= 1; s++) _forge.Post(new Vector3(0.5f * s, 3.25f, 0f), 0.16f, 0.05f, 5);
        }

        private void Signal(Cell cell, TrackPiece piece)
        {
            Vector3 center = TrackGeometry.CellCenter(cell, GameSession.CellSize).ToUnity();
            Side closed = piece.Kind == PieceKind.Switch ? Sides.Opposite(piece.Branch) : Side.West;
            Vector3 back = Sides.Normal(closed).ToUnity();
            Vector3 along = Vector3.Cross(Vector3.up, back);
            Vector3 foot = center + back * 2.3f + (piece.Kind == PieceKind.Cross ? along * 2.3f : Vector3.zero);
            Color lamp = piece.State == 0 ? Palette.Hex(0x7BE08A) : piece.State == 1 ? Palette.Hex(0xFFC24A) : Palette.Hex(0xFF7A55);

            _forge.At(foot);
            _forge.Paint(Palette.Iron, Finish.Metal).Tube(Vector3.zero, Vector3.up * 1.7f, 0.12f, 0.08f, 6);
            _forge.Bevel(Vector3.up * 1.95f, new Vector3(0.55f, 0.6f, 0.55f), 0.08f);
            _forge.Paint(lamp, Finish.Glow).Bevel(Vector3.up * 1.95f, new Vector3(0.62f, 0.32f, 0.62f), 0.06f);

            // Small arrows on the ballast trace the open way.
            _forge.Matrix = Matrix4x4.identity;
            _forge.Paint(lamp, Finish.Glow);
            for (int a = 0; a < 4; a++)
            {
                if (!piece.TryPartner((Side)a, out var b) || (int)b < a) continue;
                piece.TryPartner(b, out var mirror);
                if ((int)mirror != a) continue;
                float length = TrackGeometry.Length((Side)a, b, GameSession.CellSize);
                for (int i = 0; i < 3; i++)
                {
                    TrackGeometry.Sample(cell, (Side)a, b, GameSession.CellSize, length * (0.25f + i * 0.25f), out var p, out _);
                    _forge.Box(p.ToUnity() + Vector3.up * 0.3f, new Vector3(0.34f, 0.06f, 0.34f), Quaternion.Euler(0f, 45f, 0f));
                }
            }
        }
    }
}
