using Game.Simulation;
using NUnit.Framework;

public class TrackGridTests
{
    private static TrackPiece Straight(int r) => new TrackPiece(PieceKind.Straight, r);
    private static TrackPiece Curve(int r) => new TrackPiece(PieceKind.Curve, r);

    [Test]
    public void Straight_JoinsOppositeSides()
    {
        Assert.That(Straight(0).TryPartner(Side.South, out var to), Is.True);
        Assert.That(to, Is.EqualTo(Side.North));
        Assert.That(Straight(1).HasSide(Side.North), Is.False);
        Assert.That(Straight(3).Rotation, Is.EqualTo(1), "Straight rotation folds to 0 or 1.");
    }

    [Test]
    public void Curve_RotationTurnsSidesClockwise()
    {
        Assert.That(Curve(0).TryPartner(Side.North, out var a), Is.True);
        Assert.That(a, Is.EqualTo(Side.East));
        Assert.That(Curve(2).TryPartner(Side.West, out var b), Is.True);
        Assert.That(b, Is.EqualTo(Side.South));
        Assert.That(Curve(1).HasSide(Side.North), Is.False);
    }

    [Test]
    public void Switch_StemFollowsState_BranchesReturnToStem()
    {
        var sw = new TrackPiece(PieceKind.Switch, 0);
        sw.TryPartner(Side.South, out var through);
        sw.Toggled().TryPartner(Side.South, out var branch);
        sw.TryPartner(Side.East, out var back);

        Assert.That(through, Is.EqualTo(Side.North));
        Assert.That(branch, Is.EqualTo(Side.East));
        Assert.That(back, Is.EqualTo(Side.South));
        Assert.That(sw.HasSide(Side.West), Is.False);
    }

    [Test]
    public void Flood_FollowsBothSwitchBranches()
    {
        var grid = new TrackGrid(5, 5);
        grid.Set(new Cell(1, 0), new TrackPiece(PieceKind.Switch, 0));
        grid.Set(new Cell(1, 1), Straight(0));
        grid.Set(new Cell(2, 0), Straight(1));
        grid.Set(new Cell(4, 4), Straight(0));

        var visited = new bool[grid.CellCount];
        int count = grid.Flood(new Cell(1, 0), visited);

        Assert.That(count, Is.EqualTo(3));
        Assert.That(grid.IsVisited(visited, new Cell(2, 0)), Is.True);
        Assert.That(grid.IsVisited(visited, new Cell(4, 4)), Is.False);
    }

    [Test]
    public void Walker_RunsStraightIntoCurve_AndStopsAtDeadEnd()
    {
        var grid = new TrackGrid(4, 4);
        grid.Set(new Cell(0, 0), Straight(1));
        grid.Set(new Cell(1, 0), new TrackPiece(PieceKind.Curve, 3));

        var walker = new TrackWalker(grid, 6f, new Cell(0, 0), Side.West, 0f);
        float moved = walker.Advance(100f);

        Assert.That(walker.Cell, Is.EqualTo(new Cell(1, 0)));
        Assert.That(walker.Exit, Is.EqualTo(Side.North));
        Assert.That(moved, Is.EqualTo(6f + System.MathF.PI * 1.5f).Within(0.001f));

        walker.Sample(out var pos, out var fwd);
        Assert.That(pos.X, Is.EqualTo(9f).Within(0.001f));
        Assert.That(pos.Z, Is.EqualTo(6f).Within(0.001f));
        Assert.That(fwd.Z, Is.EqualTo(1f).Within(0.001f));
    }

    [Test]
    public void Walker_BackwardsRetracesItsWay()
    {
        var grid = new TrackGrid(4, 1);
        for (int x = 0; x < 4; x++) grid.Set(new Cell(x, 0), Straight(1));

        var walker = new TrackWalker(grid, 6f, new Cell(3, 0), Side.West, 3f);
        float moved = walker.Advance(-12f);

        Assert.That(moved, Is.EqualTo(-12f).Within(0.001f));
        Assert.That(walker.Cell, Is.EqualTo(new Cell(1, 0)));
        Assert.That(walker.Progress, Is.EqualTo(3f).Within(0.001f));
    }
}

public class TrackEditorTests
{
    private static TrackEditor Make(int money, out TrackGrid grid)
    {
        grid = new TrackGrid(6, 6);
        return new TrackEditor(grid, new Wallet(money));
    }

    [Test]
    public void Place_ChargesAndUndoRefundsInFull()
    {
        var editor = Make(100, out var grid);
        var cell = new Cell(2, 2);

        Assert.That(editor.Place(cell, new TrackPiece(PieceKind.Curve, 1)), Is.EqualTo(EditResult.Ok));
        Assert.That(editor.Wallet.Money, Is.EqualTo(100 - TrackEditor.CurvePrice));

        Assert.That(editor.Undo(), Is.EqualTo(EditResult.Ok));
        Assert.That(grid[cell].IsEmpty, Is.True);
        Assert.That(editor.Wallet.Money, Is.EqualTo(100));

        Assert.That(editor.Redo(), Is.EqualTo(EditResult.Ok));
        Assert.That(grid[cell].Kind, Is.EqualTo(PieceKind.Curve));
        Assert.That(editor.Wallet.Money, Is.EqualTo(100 - TrackEditor.CurvePrice));
    }

    [Test]
    public void NewEdit_ClearsRedo()
    {
        var editor = Make(100, out _);
        editor.Place(new Cell(0, 0), new TrackPiece(PieceKind.Straight, 0));
        editor.Undo();
        editor.Place(new Cell(1, 0), new TrackPiece(PieceKind.Straight, 0));

        Assert.That(editor.RedoCount, Is.EqualTo(0));
        Assert.That(editor.Redo(), Is.EqualTo(EditResult.NothingToDo));
    }

    [Test]
    public void Remove_RefundsHalf_UndoTakesItBack()
    {
        var editor = Make(100, out _);
        var cell = new Cell(3, 3);
        editor.Place(cell, new TrackPiece(PieceKind.Switch, 0));
        int afterBuy = editor.Wallet.Money;

        editor.Remove(cell);
        Assert.That(editor.Wallet.Money, Is.EqualTo(afterBuy + TrackEditor.SwitchPrice / 2));

        editor.Undo();
        Assert.That(editor.Wallet.Money, Is.EqualTo(afterBuy));
    }

    [Test]
    public void Place_FailsWithoutMoney_AndOnStations()
    {
        var editor = Make(10, out var grid);
        Assert.That(editor.Place(new Cell(0, 0), new TrackPiece(PieceKind.Straight, 0)), Is.EqualTo(EditResult.NoMoney));

        grid.MarkStation(new Cell(1, 1), new TrackPiece(PieceKind.Straight, 0));
        Assert.That(editor.Remove(new Cell(1, 1)), Is.EqualTo(EditResult.NotBuildable));
        Assert.That(editor.UndoCount, Is.EqualTo(0));
    }

    [Test]
    public void Edits_RefusedUnderTrain()
    {
        var grid = new TrackGrid(3, 3);
        var editor = new TrackEditor(grid, new Wallet(100), c => c == new Cell(1, 1));
        Assert.That(editor.Place(new Cell(1, 1), new TrackPiece(PieceKind.Straight, 0)), Is.EqualTo(EditResult.UnderTrain));
        Assert.That(editor.Wallet.Money, Is.EqualTo(100));
    }
}
