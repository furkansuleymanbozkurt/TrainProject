using System;
using System.Numerics;

namespace Game.Simulation
{
    /// <summary>Edge of a grid cell. Clockwise order, so rotating a piece is adding to the value.</summary>
    public enum Side
    {
        North = 0,
        East = 1,
        South = 2,
        West = 3
    }

    public static class Sides
    {
        public static Side Opposite(Side side) => (Side)(((int)side + 2) & 3);

        public static Side Rotate(Side side, int steps) => (Side)((((int)side + steps) % 4 + 4) % 4);

        /// <summary>World direction of the edge: north is +Z, east is +X.</summary>
        public static Vector3 Normal(Side side)
        {
            switch (side)
            {
                case Side.North: return new Vector3(0f, 0f, 1f);
                case Side.East: return new Vector3(1f, 0f, 0f);
                case Side.South: return new Vector3(0f, 0f, -1f);
                default: return new Vector3(-1f, 0f, 0f);
            }
        }
    }

    public readonly struct Cell : IEquatable<Cell>
    {
        public readonly int X;
        public readonly int Y;

        public Cell(int x, int y)
        {
            X = x;
            Y = y;
        }

        public Cell Step(Side side)
        {
            switch (side)
            {
                case Side.North: return new Cell(X, Y + 1);
                case Side.East: return new Cell(X + 1, Y);
                case Side.South: return new Cell(X, Y - 1);
                default: return new Cell(X - 1, Y);
            }
        }

        public int ManhattanTo(Cell other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);

        public bool Equals(Cell other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is Cell other && Equals(other);
        public override int GetHashCode() => (X * 397) ^ Y;
        public static bool operator ==(Cell a, Cell b) => a.Equals(b);
        public static bool operator !=(Cell a, Cell b) => !a.Equals(b);
        public override string ToString() => $"({X},{Y})";
    }

    public enum PieceKind : byte
    {
        None = 0,
        Straight = 1,
        Curve = 2,
        Switch = 3,
        Cross = 4
    }

    /// <summary>
    /// One rail piece in a cell. Rotation r (0..3) turns the base shape clockwise:
    /// Straight joins r and r+2. Curve joins r and r+1.
    /// Switch has its stem on r+2, the through line on r and the branch on r+1; its state picks which two are joined.
    /// Cross has all four sides; its state picks how they pair up.
    /// </summary>
    public readonly struct TrackPiece : IEquatable<TrackPiece>
    {
        public readonly PieceKind Kind;
        public readonly byte Rotation;
        public readonly byte State;

        public static readonly TrackPiece Empty = default;

        public TrackPiece(PieceKind kind, int rotation, bool diverging = false) : this(kind, rotation, diverging ? 1 : 0) { }

        public TrackPiece(PieceKind kind, int rotation, int state)
        {
            Kind = kind;
            int r = ((rotation % 4) + 4) % 4;
            if (kind == PieceKind.Straight) r &= 1;
            if (kind == PieceKind.Cross) r = 0;
            Rotation = (byte)r;
            State = IsJunctionKind(kind) ? (byte)(((state % 3) + 3) % 3) : (byte)0;
        }

        public bool IsEmpty => Kind == PieceKind.None;
        public bool IsJunction => IsJunctionKind(Kind);
        public bool Diverging => Kind == PieceKind.Switch && State == 1;

        private static bool IsJunctionKind(PieceKind kind) => kind == PieceKind.Switch || kind == PieceKind.Cross;

        public Side Stem => Sides.Rotate(Side.South, Rotation);
        public Side Through => Sides.Rotate(Side.North, Rotation);
        public Side Branch => Sides.Rotate(Side.East, Rotation);

        public bool HasSide(Side side)
        {
            var s = (Side)(((int)side - Rotation + 4) & 3);
            switch (Kind)
            {
                case PieceKind.Straight: return s == Side.North || s == Side.South;
                case PieceKind.Curve: return s == Side.North || s == Side.East;
                case PieceKind.Switch: return s != Side.West;
                case PieceKind.Cross: return true;
                default: return false;
            }
        }

        /// <summary>The side a train leaves from when it comes in through <paramref name="from"/>.</summary>
        public bool TryPartner(Side from, out Side to)
        {
            to = from;
            if (!HasSide(from)) return false;

            switch (Kind)
            {
                case PieceKind.Straight:
                    to = Sides.Opposite(from);
                    return true;
                case PieceKind.Curve:
                    to = from == Sides.Rotate(Side.North, Rotation) ? Sides.Rotate(Side.East, Rotation) : Sides.Rotate(Side.North, Rotation);
                    return true;
                case PieceKind.Switch:
                    if (from == Stem) to = State == 1 ? Branch : Through;
                    else if (from == Through) to = State == 2 ? Branch : Stem;
                    else to = State == 2 ? Through : Stem;
                    return true;
                case PieceKind.Cross:
                    to = State == 0 ? Sides.Opposite(from) : State == 1 ? (Side)((int)from ^ 1) : (Side)(3 - (int)from);
                    return true;
                default:
                    return false;
            }
        }

        public TrackPiece WithState(int state) => new TrackPiece(Kind, Rotation, state);

        public TrackPiece Toggled() => IsJunction ? WithState(State + 1) : this;

        /// <summary>True when a train can run between the two sides in some state of the piece.</summary>
        public bool CanLink(Side a, Side b)
        {
            if (a == b || !HasSide(a) || !HasSide(b)) return false;
            return IsJunction || (TryPartner(a, out var partner) && partner == b);
        }

        /// <summary>The junction state that joins the two sides. Zero for plain rails.</summary>
        public int StateFor(Side a, Side b)
        {
            if (Kind == PieceKind.Switch)
            {
                if (a != Branch && b != Branch) return 0;
                return a == Stem || b == Stem ? 1 : 2;
            }
            if (Kind == PieceKind.Cross)
                return Sides.Opposite(a) == b ? 0 : ((int)a ^ 1) == (int)b ? 1 : 2;
            return 0;
        }

        public bool Equals(TrackPiece other) => Kind == other.Kind && Rotation == other.Rotation && State == other.State;
        public override bool Equals(object obj) => obj is TrackPiece other && Equals(other);
        public override int GetHashCode() => ((int)Kind << 4) | (Rotation << 2) | State;
        public override string ToString() => IsEmpty ? "Empty" : $"{Kind} r{Rotation} s{State}";
    }
}
