using System;
using Game.Simulation;
using UnityEngine;

namespace Game.Runtime
{
    /// <summary>The rail models and how they sit: a flat is 3 long, a turn is a quarter circle of radius 3, so one 6x6 cell takes two flats or one turn.</summary>
    [Serializable]
    public sealed class RailKit
    {
        public GameObject flatPrefab;
        public GameObject turnPrefab;
        public Vector3 flatCenter = new Vector3(0.022f, 0f, 0f);
        public Vector3 turnArcCenter = new Vector3(1.382f, 0f, 1.7f);
        public float pieceHeight;

        /// <summary>Builds the model of one piece under <paramref name="parent"/>, in world space of the grid.</summary>
        public GameObject Build(TrackPiece piece, Cell cell, Transform parent, string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            if (piece.IsEmpty) return root.gameObject;

            Vector3 center = TrackGeometry.CellCenter(cell, GameSession.CellSize).ToUnity();
            switch (piece.Kind)
            {
                case PieceKind.Straight:
                    AddStraight(root, center, piece.Rotation);
                    break;
                case PieceKind.Curve:
                    AddCurve(root, cell, piece.Rotation);
                    break;
                case PieceKind.Switch:
                    AddStraight(root, center, piece.Rotation);
                    AddCurve(root, cell, piece.Rotation + 1);
                    break;
            }
            return root.gameObject;
        }

        private void AddStraight(Transform root, Vector3 center, int rotation)
        {
            bool eastWest = (rotation & 1) == 1;
            float yaw = eastWest ? 90f : 0f;
            Vector3 along = eastWest ? Vector3.right : Vector3.forward;
            float half = GameSession.CellSize * 0.25f;

            if (flatPrefab != null)
            {
                Place(root, flatPrefab, flatCenter, center - along * half, yaw);
                Place(root, flatPrefab, flatCenter, center + along * half, yaw);
                return;
            }

            // Fallback when the rail models are missing: ballast, sleepers and two rails from cubes.
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            Palette.Prim(PrimitiveType.Cube, root, center + Vector3.up * 0.05f, Vector3.one, Palette.Stone, "Ballast", rot).transform.localScale = new Vector3(2.2f, 0.1f, 6f);
            for (int i = 0; i < 6; i++)
            {
                Vector3 p = center + along * (-2.5f + i) + Vector3.up * 0.13f;
                Palette.Prim(PrimitiveType.Cube, root, p, new Vector3(1.9f, 0.08f, 0.35f), Palette.Wood, null, rot);
            }
            Vector3 side = Vector3.Cross(Vector3.up, along) * 0.55f;
            Palette.Prim(PrimitiveType.Cube, root, center + side + Vector3.up * 0.22f, new Vector3(0.12f, 0.12f, 6f), Palette.Iron, null, rot);
            Palette.Prim(PrimitiveType.Cube, root, center - side + Vector3.up * 0.22f, new Vector3(0.12f, 0.12f, 6f), Palette.Iron, null, rot);
        }

        private void AddCurve(Transform root, Cell cell, int rotation)
        {
            int r = ((rotation % 4) + 4) % 4;
            Side a = (Side)r;
            Side b = Sides.Rotate(a, 1);

            if (turnPrefab != null)
            {
                Vector3 corner = TrackGeometry.CellCenter(cell, GameSession.CellSize).ToUnity()
                    + (Sides.Normal(a) + Sides.Normal(b)).ToUnity() * (GameSession.CellSize * 0.5f);
                Place(root, turnPrefab, turnArcCenter, corner, 90f * r);
                return;
            }

            const int steps = 6;
            float len = TrackGeometry.Length(a, b, GameSession.CellSize);
            for (int i = 0; i < steps; i++)
            {
                TrackGeometry.Sample(cell, a, b, GameSession.CellSize, (i + 0.5f) * len / steps, out var p, out var f);
                var rot = Quaternion.LookRotation(f.ToUnity(), Vector3.up);
                Palette.Prim(PrimitiveType.Cube, root, p.ToUnity() + Vector3.up * 0.1f, new Vector3(2f, 0.15f, len / steps + 0.05f), Palette.Stone, null, rot);
                Palette.Prim(PrimitiveType.Cube, root, p.ToUnity() + Vector3.up * 0.22f, new Vector3(1.2f, 0.1f, 0.2f), Palette.Iron, null, rot);
            }
        }

        private void Place(Transform root, GameObject prefab, Vector3 pivot, Vector3 target, float yaw)
        {
            Quaternion rotation = Quaternion.Euler(0f, yaw, 0f);
            var flatPivot = new Vector3(pivot.x, 0f, pivot.z);
            var piece = UnityEngine.Object.Instantiate(prefab, root);
            piece.transform.localRotation = rotation;
            piece.transform.localPosition = target - rotation * flatPivot + Vector3.up * pieceHeight;
        }
    }

    /// <summary>Keeps one model per filled cell in step with the grid; switches get a lamp on the line they are set to.</summary>
    public sealed class TrackView : MonoBehaviour
    {
        private RailKit _kit;
        private TrackGrid _grid;
        private GameObject[] _cells;

        public void Bind(TrackGrid grid, RailKit kit)
        {
            Unbind();
            _grid = grid;
            _kit = kit;
            _cells = new GameObject[grid.Width * grid.Height];

            for (int y = 0; y < grid.Height; y++)
                for (int x = 0; x < grid.Width; x++)
                    Refresh(new Cell(x, y));

            _grid.Changed += Refresh;
        }

        private void OnDestroy() => Unbind();

        private void Unbind()
        {
            if (_grid != null) _grid.Changed -= Refresh;
            if (_cells != null)
                foreach (var go in _cells)
                    if (go != null) Destroy(go);
            _grid = null;
            _cells = null;
        }

        private void Refresh(Cell cell)
        {
            int i = cell.Y * _grid.Width + cell.X;
            if (_cells[i] != null) Destroy(_cells[i]);
            _cells[i] = null;

            var piece = _grid[cell];
            if (piece.IsEmpty) return;

            var go = _kit.Build(piece, cell, transform, $"Rail {cell}");
            if (piece.Kind == PieceKind.Switch) AddLamp(go.transform, cell, piece);
            _cells[i] = go;
        }

        private static void AddLamp(Transform root, Cell cell, TrackPiece piece)
        {
            float size = GameSession.CellSize;
            Vector3 center = TrackGeometry.CellCenter(cell, size).ToUnity();
            Vector3 stem = Sides.Normal(piece.Stem).ToUnity();
            Vector3 aim = Sides.Normal(piece.Diverging ? piece.Branch : piece.Through).ToUnity();

            Vector3 post = center + stem * (size * 0.38f) + Vector3.Cross(Vector3.up, stem) * (size * 0.38f);
            Palette.Prim(PrimitiveType.Cylinder, root, post + Vector3.up * 0.6f, new Vector3(0.15f, 0.6f, 0.15f), Palette.Iron, "Lever");
            var lamp = Palette.Prim(PrimitiveType.Cube, root, post + Vector3.up * 1.3f + aim * 0.25f, new Vector3(0.5f, 0.3f, 0.5f),
                piece.Diverging ? Palette.Rust : Palette.Brass, "Lamp");
            lamp.transform.rotation = Quaternion.LookRotation(aim, Vector3.up);

            // A painted arrow on the ballast shows where a train coming from the stem will go.
            Vector3 arrowAt = center + aim * (size * 0.18f) + Vector3.up * 0.32f;
            Palette.Prim(PrimitiveType.Cube, root, arrowAt, new Vector3(0.35f, 0.05f, 1.3f), piece.Diverging ? Palette.Rust : Palette.Brass, "Arrow",
                Quaternion.LookRotation(aim, Vector3.up));
        }
    }
}
