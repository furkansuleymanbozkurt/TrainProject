using System;
using Game.Collections;

namespace Game.Simulation
{
    public sealed class Wallet
    {
        public int Money { get; private set; }

        public event Action<int> Changed;

        // Starts with some money
        public Wallet(int money)
        {
            Money = money;
        }

        // Do we have enough money?
        public bool CanPay(int amount) => amount <= 0 || Money >= amount;

        // Pays if we have enough, returns false if not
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

    /// <summary>Several cells changed by one drag. Checks the whole bill first and rolls back if any cell refuses.</summary>
    public sealed class BatchCommand : ITrackCommand
    {
        private readonly SetPieceCommand[] _parts;
        private readonly int _total;

        // Many rails from one drag, saved as one action
        public BatchCommand(SetPieceCommand[] parts)
        {
            _parts = parts;
            foreach (var p in parts) _total += p.MoneyDelta;
        }

        public EditResult Apply(TrackEditor editor) => Walk(editor, true);
        public EditResult Revert(TrackEditor editor) => Walk(editor, false);

        // Does or undoes all parts, all or nothing
        private EditResult Walk(TrackEditor editor, bool forward)
        {
            int total = forward ? _total : -_total;
            if (total < 0 && !editor.Wallet.CanPay(-total)) return EditResult.NoMoney;

            for (int i = 0; i < _parts.Length; i++)
            {
                var result = Step(editor, i, forward);
                if (result == EditResult.Ok) continue;
                while (--i >= 0) Step(editor, i, !forward);
                return result;
            }

            editor.Wallet.Add(total);
            return EditResult.Ok;
        }

        private EditResult Step(TrackEditor editor, int i, bool forward)
        {
            var p = _parts[i];
            return forward ? editor.Swap(p.Cell, p.Before, p.After, 0) : editor.Swap(p.Cell, p.After, p.Before, 0);
        }
    }

    /// <summary>Rail building with Ctrl+Z / Ctrl+Y history, backed by two stacks.</summary>
    public sealed class TrackEditor
    {
        public const int StraightPrice = 15;
        public const int CurvePrice = 20;
        public const int SwitchPrice = 50;
        public const int CrossPrice = 80;
        public const int BridgePrice = 30;

        private readonly ArrayStack<ITrackCommand> _undo = new ArrayStack<ITrackCommand>();
        private readonly ArrayStack<ITrackCommand> _redo = new ArrayStack<ITrackCommand>();
        private readonly Func<Cell, bool> _isUnderTrain;

        public TrackGrid Grid { get; }
        public Wallet Wallet { get; }
        public int UndoCount => _undo.Count;
        public int RedoCount => _redo.Count;

        // Edits the rails on this map
        public TrackEditor(TrackGrid grid, Wallet wallet, Func<Cell, bool> isUnderTrain = null)
        {
            Grid = grid ?? throw new ArgumentNullException(nameof(grid));
            Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            _isUnderTrain = isUnderTrain;
        }

        // Price of a rail piece
        public static int Price(PieceKind kind)
        {
            switch (kind)
            {
                case PieceKind.Straight: return StraightPrice;
                case PieceKind.Curve: return CurvePrice;
                case PieceKind.Switch: return SwitchPrice;
                case PieceKind.Cross: return CrossPrice;
                default: return 0;
            }
        }

        // Money back when a rail is removed (half)
        public static int Refund(PieceKind kind) => Price(kind) / 2;

        /// <summary>Price on this ground: river cells add a bridge.</summary>
        public int PriceAt(Cell cell, PieceKind kind) => kind == PieceKind.None ? 0 : Price(kind) + (Grid.IsWater(cell) ? BridgePrice : 0);

        public int RefundAt(Cell cell, PieceKind kind) => PriceAt(cell, kind) / 2;

        /// <summary>Money change of swapping one piece for another: negative is a cost.</summary>
        public int DeltaFor(Cell cell, PieceKind before, PieceKind after)
        {
            // A bridge that is already there is kept, not sold and bought again.
            if (before != PieceKind.None && after != PieceKind.None) return Refund(before) - Price(after);
            return RefundAt(cell, before) - PriceAt(cell, after);
        }

        // Puts one rail on a cell
        public EditResult Place(Cell cell, TrackPiece piece)
        {
            if (piece.IsEmpty) return Remove(cell);

            var before = Grid[cell];
            if (before.Kind == piece.Kind && before.Rotation == piece.Rotation) return EditResult.NoChange;
            return Run(new SetPieceCommand(cell, before, piece, DeltaFor(cell, before.Kind, piece.Kind)));
        }

        // Removes the rail from a cell
        public EditResult Remove(Cell cell)
        {
            var before = Grid[cell];
            if (!Grid.InBounds(cell)) return EditResult.OutOfBounds;
            if (before.IsEmpty) return EditResult.NothingToDo;
            return Run(new SetPieceCommand(cell, before, TrackPiece.Empty, DeltaFor(cell, before.Kind, PieceKind.None)));
        }

        /// <summary>Lays a planned run of rails as one step of the history: all of it or nothing.</summary>
        public EditResult Place(TrackPlan plan)
        {
            if (plan.Result != EditResult.Ok) return plan.Result;
            var parts = new SetPieceCommand[plan.ChangeCount];
            int n = 0;
            for (int i = 0; i < plan.Count; i++)
            {
                if (!plan.Changes(i)) continue;
                var cell = plan.CellAt(i);
                var before = Grid[cell];
                var after = plan.PieceAt(i);
                parts[n++] = new SetPieceCommand(cell, before, after, DeltaFor(cell, before.Kind, after.Kind));
            }
            return Run(new BatchCommand(parts));
        }

        // Takes back the last action (Ctrl+Z)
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

        // Does the undone action again (Ctrl+Y)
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

        // Forgets all undo and redo actions
        public void ClearHistory()
        {
            _undo.Clear();
            _redo.Clear();
        }

        /// <summary>Flips a switch. Not part of the history: it is driving, not building.</summary>
        public EditResult ToggleSwitch(Cell cell)
        {
            var piece = Grid[cell];
            if (!piece.IsJunction) return EditResult.NothingToDo;
            if (_isUnderTrain != null && _isUnderTrain(cell)) return EditResult.UnderTrain;
            Grid.Set(cell, piece.Toggled());
            return EditResult.Ok;
        }

        // Changes the rail on a cell and moves the money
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

        // Does a new action, saves it for undo and clears redo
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
