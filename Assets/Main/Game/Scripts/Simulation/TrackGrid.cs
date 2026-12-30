using System;
using Game.Collections;

namespace Game.Simulation
{
    public enum CellUse : byte
    {
        Free = 0,
        Station = 1,
        Blocked = 2,
        /// <summary>River: buildable, but every piece needs a bridge.</summary>
        Water = 3
    }

    /// <summary>Rectangular map of rail pieces. Station cells keep a fixed straight piece, blocked cells take none.</summary>
    public sealed class TrackGrid
    {
        private readonly TrackPiece[] _pieces;
        private readonly CellUse[] _use;

        public int Width { get; }
        public int Height { get; }

        public event Action<Cell> Changed;

        // Creates an empty map
        public TrackGrid(int width, int height)
        {
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

            Width = width;
            Height = height;
            _pieces = new TrackPiece[width * height];
            _use = new CellUse[width * height];
        }

        // Is this cell inside the map?
        public bool InBounds(Cell cell) => cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height;

        public TrackPiece this[Cell cell] => InBounds(cell) ? _pieces[Index(cell)] : TrackPiece.Empty;

        // What is on this cell?
        public CellUse UseOf(Cell cell) => InBounds(cell) ? _use[Index(cell)] : CellUse.Blocked;

        // Can we lay rails here?
        public bool IsBuildable(Cell cell) => InBounds(cell) && (_use[Index(cell)] == CellUse.Free || _use[Index(cell)] == CellUse.Water);

        // Is this cell a river?
        public bool IsWater(Cell cell) => InBounds(cell) && _use[Index(cell)] == CellUse.Water;

        // Puts a rail piece on a cell
        public void Set(Cell cell, TrackPiece piece)
        {
            if (!InBounds(cell)) throw new ArgumentOutOfRangeException(nameof(cell));

            int i = Index(cell);
            if (_pieces[i].Equals(piece)) return;
            _pieces[i] = piece;
            Changed?.Invoke(cell);
        }

        // Marks a cell as a station
        public void MarkStation(Cell cell, TrackPiece piece)
        {
            Set(cell, piece);
            _use[Index(cell)] = CellUse.Station;
        }

        // Marks a cell as blocked (rock, tree, house)
        public void MarkBlocked(Cell cell)
        {
            if (!InBounds(cell)) return;
            Set(cell, TrackPiece.Empty);
            _use[Index(cell)] = CellUse.Blocked;
        }

        // Marks a cell as river
        public void MarkWater(Cell cell)
        {
            if (InBounds(cell) && _use[Index(cell)] == CellUse.Free) _use[Index(cell)] = CellUse.Water;
        }

        /// <summary>The sides of a cell whose rail really continues into a neighbour.</summary>
        public int JoinedSides(Cell cell)
        {
            var piece = this[cell];
            int mask = 0;
            for (int s = 0; s < 4; s++)
                if (piece.HasSide((Side)s) && TryNext(cell, (Side)s, out _, out _)) mask |= 1 << s;
            return mask;
        }

        /// <summary>Next cell when leaving <paramref name="cell"/> through <paramref name="exit"/>, if a piece there accepts it.</summary>
        public bool TryNext(Cell cell, Side exit, out Cell next, out Side entry)
        {
            next = cell.Step(exit);
            entry = Sides.Opposite(exit);
            return InBounds(next) && this[next].HasSide(entry);
        }

        // BFS: starts from one cell and finds all connected rails
        public int Flood(Cell start, bool[] visited)
        {
            if (visited == null || visited.Length != _pieces.Length) throw new ArgumentException("Need one flag per cell.", nameof(visited));
            Array.Clear(visited, 0, visited.Length);
            if (this[start].IsEmpty) return 0;

            var open = new RingQueue<Cell>(32);
            open.Enqueue(start);
            visited[Index(start)] = true;
            int count = 1;

            while (open.TryDequeue(out var cell))
            {
                var piece = this[cell];
                for (int s = 0; s < 4; s++)
                {
                    var side = (Side)s;
                    if (!piece.HasSide(side) || !TryNext(cell, side, out var next, out _)) continue;

                    int n = Index(next);
                    if (visited[n]) continue;
                    visited[n] = true;
                    count++;
                    open.Enqueue(next);
                }
            }

            return count;
        }

        // Did the BFS reach this cell?
        public bool IsVisited(bool[] visited, Cell cell) => InBounds(cell) && visited[Index(cell)];

        public int CellCount => _pieces.Length;

        // Turns x and y into one array index
        public int Index(Cell cell) => cell.Y * Width + cell.X;
    }
}
