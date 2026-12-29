using System;
using System.Numerics;

namespace Game.Simulation
{
    /// <summary>Shape of one rail run through a cell: a straight line between two edge midpoints, or a quarter circle around a corner.</summary>
    public static class TrackGeometry
    {
        public static Vector3 CellCenter(Cell cell, float cellSize) =>
            new Vector3((cell.X + 0.5f) * cellSize, 0f, (cell.Y + 0.5f) * cellSize);

        public static Vector3 EdgeMid(Cell cell, Side side, float cellSize) =>
            CellCenter(cell, cellSize) + Sides.Normal(side) * (cellSize * 0.5f);

        public static bool IsTurn(Side entry, Side exit) => exit != Sides.Opposite(entry);

        public static float Length(Side entry, Side exit, float cellSize) =>
            IsTurn(entry, exit) ? MathF.PI * cellSize * 0.25f : cellSize;

        public static Cell CellAt(float x, float z, float cellSize) =>
            new Cell((int)MathF.Floor(x / cellSize), (int)MathF.Floor(z / cellSize));

        public static void Sample(Cell cell, Side entry, Side exit, float cellSize, float distance, out Vector3 position, out Vector3 forward)
        {
            Vector3 start = EdgeMid(cell, entry, cellSize);
            Vector3 end = EdgeMid(cell, exit, cellSize);

            if (!IsTurn(entry, exit))
            {
                float t = Math.Clamp(distance / cellSize, 0f, 1f);
                position = Vector3.Lerp(start, end, t);
                forward = Vector3.Normalize(end - start);
                return;
            }

            float radius = cellSize * 0.5f;
            Vector3 corner = CellCenter(cell, cellSize) + (Sides.Normal(entry) + Sides.Normal(exit)) * radius;
            Vector3 a = start - corner;
            Vector3 b = end - corner;
            float angle = Math.Clamp(distance / radius, 0f, MathF.PI * 0.5f);
            float cos = MathF.Cos(angle);
            float sin = MathF.Sin(angle);

            position = corner + a * cos + b * sin;
            forward = Vector3.Normalize(b * cos - a * sin);
        }
    }

    /// <summary>
    /// A point riding the rails. Entry and Exit are fixed while it is inside a cell, so a switch
    /// is read once, on the way in. Moving backwards walks the same rules in reverse.
    /// </summary>
    public sealed class TrackWalker
    {
        private readonly TrackGrid _grid;
        private readonly float _cellSize;

        public Cell Cell { get; private set; }
        public Side Entry { get; private set; }
        public Side Exit { get; private set; }
        public float Progress { get; private set; }

        public float PieceLength => TrackGeometry.Length(Entry, Exit, _cellSize);

        public TrackWalker(TrackGrid grid, float cellSize, Cell cell, Side entry, float progress)
        {
            _grid = grid ?? throw new ArgumentNullException(nameof(grid));
            if (cellSize <= 0f) throw new ArgumentOutOfRangeException(nameof(cellSize));
            if (!grid[cell].TryPartner(entry, out var exit)) throw new ArgumentException($"No rail enters {cell} from {entry}.");

            _cellSize = cellSize;
            Cell = cell;
            Entry = entry;
            Exit = exit;
            Progress = Math.Clamp(progress, 0f, PieceLength);
        }

        private TrackWalker(TrackWalker source)
        {
            _grid = source._grid;
            _cellSize = source._cellSize;
            Cell = source.Cell;
            Entry = source.Entry;
            Exit = source.Exit;
            Progress = source.Progress;
        }

        /// <summary>Takes over the place of another walker on the same grid without allocating.</summary>
        public void CopyFrom(TrackWalker source)
        {
            Cell = source.Cell;
            Entry = source.Entry;
            Exit = source.Exit;
            Progress = source.Progress;
        }

        /// <summary>The same spot, facing the other way.</summary>
        public TrackWalker Reversed()
        {
            var copy = new TrackWalker(this) { Entry = Exit, Exit = Entry };
            copy.Progress = PieceLength - Progress;
            return copy;
        }

        public TrackWalker Clone() => new TrackWalker(this);

        /// <summary>Moves along the rails. Negative distance moves backwards. Returns the signed distance really travelled.</summary>
        public float Advance(float distance)
        {
            float moved = 0f;
            for (int guard = 0; guard < 256; guard++)
            {
                float length = PieceLength;
                float target = Progress + distance;

                if (target >= 0f && target <= length)
                {
                    Progress = target;
                    return moved + distance;
                }

                if (target > length)
                {
                    float step = length - Progress;
                    moved += step;
                    if (!TryEnterAhead())
                    {
                        Progress = length;
                        return moved;
                    }
                    distance -= step;
                    Progress = 0f;
                }
                else
                {
                    float step = -Progress;
                    moved += step;
                    if (!TryEnterBehind())
                    {
                        Progress = 0f;
                        return moved;
                    }
                    distance -= step;
                    Progress = PieceLength;
                }
            }

            return moved;
        }

        public void Sample(out Vector3 position, out Vector3 forward) =>
            TrackGeometry.Sample(Cell, Entry, Exit, _cellSize, Progress, out position, out forward);

        /// <summary>Running into a junction from the side it is not set for pushes it over, so a train never splits across it.</summary>
        private void AlignJunction()
        {
            var piece = _grid[Cell];
            if (!piece.IsJunction) return;
            int state = piece.StateFor(Entry, Exit);
            if (state != piece.State) _grid.Set(Cell, piece.WithState(state));
        }

        internal void Steer(Side exit)
        {
            float t = Progress / PieceLength;
            Exit = exit;
            Progress = t * PieceLength;
            AlignJunction();
        }

        private bool TryEnterAhead()
        {
            if (!_grid.TryNext(Cell, Exit, out var next, out var entry)) return false;
            if (!_grid[next].TryPartner(entry, out var exit)) return false;

            Cell = next;
            Entry = entry;
            Exit = exit;
            AlignJunction();
            return true;
        }

        private bool TryEnterBehind()
        {
            if (!_grid.TryNext(Cell, Entry, out var next, out var exit)) return false;
            if (!_grid[next].TryPartner(exit, out var entry)) return false;

            Cell = next;
            Entry = entry;
            Exit = exit;
            AlignJunction();
            return true;
        }
    }
}
