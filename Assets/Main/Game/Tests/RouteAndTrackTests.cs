using Game.Simulation;
using NUnit.Framework;

public class TrackPlanTests
{
    private static TrackPlan Drag(TrackEditor editor, params Cell[] cells)
    {
        var plan = new TrackPlan();
        foreach (var c in cells) plan.Extend(c);
        plan.Evaluate(editor, null, 0);
        return plan;
    }

    private static TrackEditor Make(int money, out TrackGrid grid)
    {
        grid = new TrackGrid(8, 8);
        return new TrackEditor(grid, new Wallet(money));
    }

    [Test]
    public void Drag_MakesStraightsAndCurves_AsOneUndoStep()
    {
        var editor = Make(500, out var grid);
        var plan = Drag(editor, new Cell(1, 1), new Cell(3, 1), new Cell(3, 3));
        Assert.That(plan.Count, Is.EqualTo(5));
        Assert.That(editor.Place(plan), Is.EqualTo(EditResult.Ok));

        Assert.That(grid[new Cell(2, 1)].Kind, Is.EqualTo(PieceKind.Straight));
        Assert.That(grid[new Cell(3, 1)].Kind, Is.EqualTo(PieceKind.Curve));
        Assert.That(grid[new Cell(3, 1)].CanLink(Side.West, Side.North), Is.True);
        Assert.That(editor.Wallet.Money, Is.EqualTo(500 - 4 * TrackEditor.StraightPrice - TrackEditor.CurvePrice));

        Assert.That(editor.Undo(), Is.EqualTo(EditResult.Ok));
        Assert.That(grid[new Cell(3, 1)].IsEmpty, Is.True);
        Assert.That(editor.Wallet.Money, Is.EqualTo(500));
        Assert.That(editor.UndoCount, Is.EqualTo(0));
        Assert.That(editor.Redo(), Is.EqualTo(EditResult.Ok));
        Assert.That(grid[new Cell(3, 3)].IsEmpty, Is.False);
    }

    [Test]
    public void Drag_OutOfALine_MakesJunction_AndAcross_MakesCrossing()
    {
        var editor = Make(2000, out var grid);
        editor.Place(Drag(editor, new Cell(0, 3), new Cell(6, 3)));
        editor.Place(Drag(editor, new Cell(2, 3), new Cell(2, 6)));
        var sw = grid[new Cell(2, 3)];
        Assert.That(sw.Kind, Is.EqualTo(PieceKind.Switch));
        Assert.That(sw.HasSide(Side.South), Is.False);

        editor.Place(Drag(editor, new Cell(4, 1), new Cell(4, 6)));
        Assert.That(grid[new Cell(4, 3)].Kind, Is.EqualTo(PieceKind.Cross));
    }

    [Test]
    public void Drag_WithoutMoney_ChangesNothing()
    {
        var editor = Make(40, out var grid);
        var plan = Drag(editor, new Cell(0, 0), new Cell(5, 0));
        Assert.That(plan.Result, Is.EqualTo(EditResult.NoMoney));
        Assert.That(editor.Place(plan), Is.EqualTo(EditResult.NoMoney));
        Assert.That(grid[new Cell(0, 0)].IsEmpty, Is.True);
        Assert.That(editor.Wallet.Money, Is.EqualTo(40));
    }

    [Test]
    public void Bridge_CostsExtra()
    {
        var editor = Make(500, out var grid);
        grid.MarkWater(new Cell(2, 0));
        Assert.That(Drag(editor, new Cell(1, 0), new Cell(3, 0)).Cost, Is.EqualTo(3 * TrackEditor.StraightPrice + TrackEditor.BridgePrice));
    }

    [Test]
    public void JunctionStates_AlwaysPairUpBothWays()
    {
        foreach (var kind in new[] { PieceKind.Switch, PieceKind.Cross })
            for (int r = 0; r < 4; r++)
                for (int a = 0; a < 4; a++)
                    for (int b = 0; b < 4; b++)
                    {
                        var piece = new TrackPiece(kind, r);
                        if (!piece.CanLink((Side)a, (Side)b)) continue;
                        piece = piece.WithState(piece.StateFor((Side)a, (Side)b));
                        piece.TryPartner((Side)a, out var x);
                        piece.TryPartner((Side)b, out var y);
                        Assert.That((int)x, Is.EqualTo(b), $"{kind} r{r} {a}->{b}");
                        Assert.That((int)y, Is.EqualTo(a), $"{kind} r{r} {b}->{a}");
                    }
    }
}

public class RouteTests
{
    private static GameSession Linked(out GameSession game)
    {
        var level = LevelCatalog.Find("first-trip").Parse();
        level.TargetMoney = int.MaxValue;
        game = new GameSession(level);
        game.Wallet.Add(5000);
        Assert.That(TestBot.Connect(game, 1), Is.True);
        Assert.That(TestBot.Connect(game, 2), Is.True);
        game.Tick(0.01f, 0f);
        Assert.That(game.ConnectedCount, Is.EqualTo(3));
        return game;
    }

    [Test]
    public void HoldingW_StopsAtTheChosenTown_ThroughJunctions()
    {
        Linked(out var game);
        foreach (int town in new[] { 2, 1, 0, 1, 2, 0 })
        {
            Assert.That(game.SetDestination(town), Is.True);
            game.Tick(0.02f, 0f);
            for (int i = 0; i < 4000 && (game.DockedCity == null || game.DockedCity.Index != town); i++) game.Tick(0.02f, game.Route.Direction);
            Assert.That(game.DockedCity?.Index, Is.EqualTo(town));
            Assert.That(game.Route, Is.Null);

            // Still holding W: the train waits for the key to be let go.
            game.Tick(0.02f, 1f);
            Assert.That(game.Train.Speed, Is.EqualTo(0f));
            AssertCoupled(game);
        }
    }

    [Test]
    public void ReversingAcrossAJunction_KeepsTheTrainTogether()
    {
        Linked(out var game);
        game.SetDestination(2);
        for (int step = 0; step < 60; step++)
        {
            for (int i = 0; i < 40; i++) { game.Tick(0.02f, 1f); AssertCoupled(game); }
            for (int i = 0; i < 25; i++) { game.Tick(0.02f, 0f); AssertCoupled(game); }
            for (int i = 0; i < 60; i++) { game.Tick(0.02f, -1f); AssertCoupled(game); }
        }
    }

    [Test]
    public void SaveAndLoad_RestoresTheRun()
    {
        Linked(out var game);
        game.BuyGood(Good.Grain);
        game.BuyWagon(WagonKind.Cargo);
        game.BuyUpgrade(UpgradeKind.Hopper);
        game.SetDestination(1);
        for (int i = 0; i < 100; i++) game.Tick(0.02f, 1f);

        var copy = GameSession.Load(LevelCatalog.Find("first-trip").Parse(), game.Save());
        Assert.That(copy, Is.Not.Null);
        Assert.That(copy.Wallet.Money, Is.EqualTo(game.Wallet.Money));
        Assert.That(copy.Train.Wagons.Count, Is.EqualTo(3));
        Assert.That(copy.Train.CargoOf(Good.Grain), Is.EqualTo(game.Train.CargoOf(Good.Grain)));
        Assert.That(copy.Train.Head.Cell, Is.EqualTo(game.Train.Head.Cell));
        Assert.That(copy.ConnectedCount, Is.EqualTo(3));
        Assert.That(copy.Train.UpgradeLevel(UpgradeKind.Hopper), Is.EqualTo(1));
    }

    [Test]
    public void TurnAround_SwapsEnds_AndReversesWagons()
    {
        var game = new GameSession(LevelDefinition.Steppe());
        var first = game.Train.Wagons.Head.Value.Kind;
        var tail = game.Train.Rear.Cell;
        Assert.That(game.TurnAround(), Is.True);
        Assert.That(game.Train.Head.Cell, Is.EqualTo(tail));
        Assert.That(game.Train.Wagons.Tail.Value.Kind, Is.EqualTo(first));
        AssertCoupled(game);
    }

    /// <summary>No car may drift away from the one ahead by more than the rail between them.</summary>
    private static void AssertCoupled(GameSession game)
    {
        var ahead = game.Train.Head;
        float gap = Train.LocoSpacing;
        foreach (var w in game.Train.Wagons)
        {
            ahead.Sample(out var a, out _);
            w.Walker.Sample(out var b, out _);
            float d = System.Numerics.Vector3.Distance(a, b);
            Assert.That(d, Is.LessThan(gap + 0.05f).And.GreaterThan(gap * 0.6f));
            ahead = w.Walker;
            gap = Train.Spacing;
        }
    }
}
