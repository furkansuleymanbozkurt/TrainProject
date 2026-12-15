using System;
using Game.Collections;

namespace Game.Simulation
{
    public sealed class Wallet
    {
        public int Money { get; private set; }

        public event Action<int> Changed;

        public Wallet(int money)
        {
            Money = money;
        }

        public bool CanPay(int amount) => amount <= 0 || Money >= amount;

        public bool TrySpend(int amount)
        {
            if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
            if (Money < amount) return false;
            Add(-amount);
            return true;
        }

        /// <summary>Unchecked change; running costs may push the balance below zero.</summary>
        public void Add(int amount)
        {
            if (amount == 0) return;
            Money += amount;
            Changed?.Invoke(Money);
        }
    }

    public enum EditResult
    {
        Ok,
        OutOfBounds,
        NotBuildable,
        UnderTrain,
        NoMoney,
        NoChange,
        NothingToDo
    }

    public interface ITrackCommand
    {
        EditResult Apply(TrackEditor editor);
        EditResult Revert(TrackEditor editor);
    }

    /// <summary>Puts one piece in one cell (empty means removal) and carries the money that moved with it.</summary>
    public sealed class SetPieceCommand : ITrackCommand
    {
        public Cell Cell { get; }
        public TrackPiece Before { get; }
        public TrackPiece After { get; }
        /// <summary>Money change when applied: negative is a cost, positive a refund.</summary>
        public int MoneyDelta { get; }

        public SetPieceCommand(Cell cell, TrackPiece before, TrackPiece after, int moneyDelta)
        {
            Cell = cell;
            Before = before;
            After = after;
            MoneyDelta = moneyDelta;
        }

        public EditResult Apply(TrackEditor editor) => editor.Swap(Cell, Before, After, MoneyDelta);
        public EditResult Revert(TrackEditor editor) => editor.Swap(Cell, After, Before, -MoneyDelta);
    }

    /// <summary>Rail building with Ctrl+Z / Ctrl+Y history, backed by two stacks.</summary>
    public sealed class TrackEditor
    {
        public const int StraightPrice = 15;
        public const int CurvePrice = 20;
        public const int SwitchPrice = 50;

        private readonly ArrayStack<ITrackCommand> _undo = new ArrayStack<ITrackCommand>();
        private readonly ArrayStack<ITrackCommand> _redo = new ArrayStack<ITrackCommand>();
        private readonly Func<Cell, bool> _isUnderTrain;

        public TrackGrid Grid { get; }
        public Wallet Wallet { get; }
        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;

        public TrackEditor(TrackGrid grid, Wallet wallet, Func<Cell, bool> isUnderTrain = null)
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _isUnderTrain = isUnderTrain;
        }

        public static int Price(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.Straight: return StraightPrice;
                case PieceKind.Curve: return CurvePrice;
                case PieceKind.Switch: return SwitchPrice;
                default: return 0;
            }
        }

        public static int Refund(PieceKind kind) => Price(kind) / 2;

        public EditResult Place(Cell cell, TrackPiece piece)
        {
            if (piece.IsEmpty) return Remove(cell);

            var before = Grid[cell];
            if (before.Kind == piece.Kind && before.Rotation == piece.Rotation) return EditResult.NoChange;
            return Run(new SetPieceCommand(cell, before, piece, Refund(before.Kind) - Price(piece.Kind)));
        }

        public EditResult Remove(Cell cell)
        {
            var before = Grid[cell];
            if (!Grid.InBounds(cell)) return EditResult.OutOfBounds;
            if (before.IsEmpty) return EditResult.NothingToDo;
            return Run(new SetPieceCommand(cell, before, TrackPiece.Empty, Refund(before.Kind)));
        }

        public EditResult Undo()
        {
            if (_undo.Count == 0) return EditResult.NothingToDo;
            var command = _undo.Peek();
            var result = command.Revert(this);
            if (result != EditResult.Ok) return result;
            _undo.Pop();
            _redo.Push(command);
            return EditResult.Ok;
        }

        public EditResult Redo()
        {
            if (_redo.Count == 0) return EditResult.NothingToDo;
            var command = _redo.Peek();
            var result = command.Apply(this);
            if (result != EditResult.Ok) return result;
            _redo.Pop();
            _undo.Push(command);
            return EditResult.Ok;
        }

        public void ClearHistory()
        {
            _undo.Clear();
            _redo.Clear();
        }

        /// <summary>Flips a switch. Not part of the history: it is driving, not building.</summary>
        public EditResult ToggleSwitch(Cell cell)
        {
            var piece = Grid[cell];
            if (piece.Kind != PieceKind.Switch) return EditResult.NothingToDo;
            if (_isUnderTrain != null && _isUnderTrain(cell)) return EditResult.UnderTrain;
            Grid.Set(cell, piece.Toggled());
            return EditResult.Ok;
        }

        internal EditResult Swap(Cell cell, TrackPiece expected, TrackPiece next, int moneyDelta)
        {
            if (!Grid.InBounds(cell)) return EditResult.OutOfBounds;
            if (!Grid.IsBuildable(cell)) return EditResult.NotBuildable;

            var current = Grid[cell];
            if (current.Kind != expected.Kind || current.Rotation != expected.Rotation) return EditResult.NoChange;
            if (_isUnderTrain != null && _isUnderTrain(cell)) return EditResult.UnderTrain;
            if (moneyDelta < 0 && !Wallet.CanPay(-moneyDelta)) return EditResult.NoMoney;

            Wallet.Add(moneyDelta);
            Grid.Set(cell, next);
            return EditResult.Ok;
        }

        private EditResult Run(ITrackCommand command)
        {
            var result = command.Apply(this);
            if (result != EditResult.Ok) return result;
            _undo.Push(command);
            _redo.Clear();
            return EditResult.Ok;
        }
    }
}
