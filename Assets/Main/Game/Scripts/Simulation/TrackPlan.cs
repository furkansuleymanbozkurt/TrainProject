using System;

namespace Game.Simulation
{
    /// <summary>
    /// Works out the pieces for a run of rails the player drags across the map. Straights, curves and
    /// junctions follow from which sides of each cell the run and the existing rails touch.
    /// Reused between frames, so previewing does not allocate.
    /// </summary>
    public sealed class TrackPlan
    {
        private const int MaxCells = 256;

        private readonly Cell[] _cells = new Cell[MaxCells];
        private readonly TrackPiece[] _pieces = new TrackPiece[MaxCells];
        private readonly bool[] _changes = new bool[MaxCells];
        private readonly bool[] _bad = new bool[MaxCells];

        public int Count { get; private set; }
        public int ChangeCount { get; private set; }
        /// <summary>Net cost in coins; replaced rails are already taken off.</summary>
        public int Cost { get; private set; }
        public EditResult Result { get; private set; } = EditResult.NothingToDo;

        public Cell CellAt(int i) => _cells[i];
        public TrackPiece PieceAt(int i) => _pieces[i];
        public bool Changes(int i) => _changes[i];
        public bool IsBad(int i) => _bad[i];

        public void Clear()
        {
            Count = 0;
            ChangeCount = 0;
            Cost = 0;
            Result = EditResult.NothingToDo;
        }

        /// <summary>
        /// Extends the dragged run to <paramref name="to"/>. Jumps are filled in with an L walk and
        /// going back over the run shortens it again.
        /// </summary>
        public void Extend(Cell to)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_cells[i] != to) continue;
                Count = i + 1;
                return;
            }

            if (Count == 0)
            {
                _cells[Count++] = to;
                return;
            }

            while (_cells[Count - 1] != to && Count < MaxCells)
            {
                var last = _cells[Count - 1];
                int dx = to.X - last.X;
                int dy = to.Y - last.Y;
                Side side = Math.Abs(dx) >= Math.Abs(dy) ? (dx > 0 ? Side.East : Side.West) : (dy > 0 ? Side.North : Side.South);
                var next = last.Step(side);

                // Crossing its own tail cuts the loop off instead of tangling.
                int seen = IndexOf(next);
                if (seen >= 0) Count = seen + 1;
                else _cells[Count++] = next;
            }
        }

        public void Evaluate(TrackEditor editor, Func<Cell, bool> isUnderTrain, int looseRotation)
        {
            var grid = editor.Grid;
            Cost = 0;
            ChangeCount = 0;
            Result = Count == 0 ? EditResult.NothingToDo : EditResult.Ok;

            for (int i = 0; i < Count; i++)
            {
                var cell = _cells[i];
                var before = grid[cell];
                int run = 0;
                if (i > 0) run |= Toward(cell, _cells[i - 1]);
                if (i < Count - 1) run |= Toward(cell, _cells[i + 1]);

                _bad[i] = false;
                _changes[i] = false;
                _pieces[i] = before;

                if (grid.UseOf(cell) == CellUse.Station)
                {
                    // Trains pass a platform lengthwise only.
                    for (int s = 0; s < 4; s++)
                        if ((run & (1 << s)) != 0 && !before.HasSide((Side)s)) Fail(i, EditResult.NotBuildable);
                    continue;
                }

                if (!grid.InBounds(cell)) { Fail(i, EditResult.OutOfBounds); continue; }
                if (!grid.IsBuildable(cell)) { Fail(i, EditResult.NotBuildable); continue; }

                int mask = run | grid.JoinedSides(cell);
                if (Count == 1 && !before.IsEmpty) mask |= SidesOf(before);
                bool end = i == 0 || i == Count - 1;
                if (end && before.IsEmpty) mask |= FacingNeighbours(grid, cell);

                var piece = PieceFor(mask, looseRotation);
                if (piece.Kind == before.Kind && piece.Rotation == before.Rotation) continue;

                _pieces[i] = piece;
                _changes[i] = true;
                ChangeCount++;
                Cost -= editor.DeltaFor(cell, before.Kind, piece.Kind);
                if (isUnderTrain != null && isUnderTrain(cell)) Fail(i, EditResult.UnderTrain);
            }

            if (Result != EditResult.Ok) return;
            if (ChangeCount == 0) Result = EditResult.NoChange;
            else if (!editor.Wallet.CanPay(Cost)) Result = EditResult.NoMoney;
        }

        /// <summary>The piece that joins the given sides (bit n is side n).</summary>
        public static TrackPiece PieceFor(int mask, int looseRotation)
        {
            int n = 0, first = -1, missing = -1;
            for (int s = 0; s < 4; s++)
            {
                if ((mask & (1 << s)) == 0) { missing = s; continue; }
                n++;
                if (first < 0) first = s;
            }

            switch (n)
            {
                case 0: return new TrackPiece(PieceKind.Straight, looseRotation);
                case 1: return new TrackPiece(PieceKind.Straight, first);
                case 2:
                    if (mask == 0b0101 || mask == 0b1010) return new TrackPiece(PieceKind.Straight, first);
                    return new TrackPiece(PieceKind.Curve, mask == 0b1001 ? 3 : first);
                case 3: return new TrackPiece(PieceKind.Switch, missing - (int)Side.West);
                default: return new TrackPiece(PieceKind.Cross, 0);
            }
        }

        private void Fail(int i, EditResult why)
        {
            _bad[i] = true;
            if (Result == EditResult.Ok) Result = why;
        }

        private int IndexOf(Cell cell)
        {
            for (int i = 0; i < Count; i++)
                if (_cells[i] == cell) return i;
            return -1;
        }

        private static int SidesOf(TrackPiece piece)
        {
            int mask = 0;
            for (int s = 0; s < 4; s++)
                if (piece.HasSide((Side)s)) mask |= 1 << s;
            return mask;
        }

        private static int FacingNeighbours(TrackGrid grid, Cell cell)
        {
            int mask = 0;
            for (int s = 0; s < 4; s++)
                if (grid.TryNext(cell, (Side)s, out _, out _)) mask |= 1 << s;
            return mask;
        }

        private static int Toward(Cell from, Cell to)
        {
            for (int s = 0; s < 4; s++)
                if (from.Step((Side)s) == to) return 1 << s;
            return 0;
        }
    }
}
