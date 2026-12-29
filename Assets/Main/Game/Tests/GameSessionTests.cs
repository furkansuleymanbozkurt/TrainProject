using Game.Simulation;
using NUnit.Framework;

public class GameSessionTests
{
    private static GameSession NewGame() => new GameSession(LevelDefinition.Steppe());

    [Test]
    public void Start_DockedAtHome_WithStarterLineToSecondTown()
    {
        var game = NewGame();

        Assert.That(game.DockedCity, Is.SameAs(game.Cities[0]));
        Assert.That(game.ConnectedCount, Is.EqualTo(2));
        Assert.That(game.Train.Wagons.Count, Is.EqualTo(2));
        Assert.That(game.State, Is.EqualTo(SessionState.Playing));
    }

    [Test]
    public void BuyAtProducer_SellAtBuyer_MakesProfit()
    {
        var game = NewGame();
        int start = game.Wallet.Money;

        int units = game.BuyGood(Good.Grain);
        Assert.That(units, Is.EqualTo(Wagon.CargoCapacity));
        int afterBuy = game.Wallet.Money;

        DriveTo(game, game.Cities[1]);
        Assert.That(game.DockedCity, Is.SameAs(game.Cities[1]));

        int revenue = game.SellGood(Good.Grain);
        Assert.That(revenue, Is.GreaterThan(start - afterBuy));
        Assert.That(game.Train.CargoOf(Good.Grain), Is.EqualTo(0));
    }

    [Test]
    public void Selling_FloodsTheMarket()
    {
        var city = new City(0, "A", new Cell(0, 0), true, 0f, null, new[] { Good.Salt });
        int before = city.SellPrice(Good.Salt);
        city.NoteSold(Good.Salt, 30);
        Assert.That(city.SellPrice(Good.Salt), Is.LessThan(before));

        city.Tick(1000f, null, null);
        Assert.That(city.SellPrice(Good.Salt), Is.EqualTo(before));
    }

    [Test]
    public void Passengers_BoardInArrivalOrder_SkippingUnreachable()
    {
        var city = new City(0, "A", new Cell(0, 0), true, 0f, null, null);
        city.AddWaiting(new Passenger(0, 1, 10));
        city.AddWaiting(new Passenger(0, 2, 20));
        city.AddWaiting(new Passenger(0, 3, 30));

        var seated = new System.Collections.Generic.List<int>();
        int n = city.Board(p => p.To != 2, p => { seated.Add(p.To); return true; });

        Assert.That(n, Is.EqualTo(2));
        Assert.That(seated, Is.EqualTo(new[] { 1, 3 }));
        Assert.That(city.WaitingCount, Is.EqualTo(1));
    }

    [Test]
    public void Passenger_PaysFareAtDestination()
    {
        var game = NewGame();
        game.Cities[0].AddWaiting(new Passenger(0, 1, 40));
        game.Tick(0.01f, 0f);
        Assert.That(game.Train.Riders, Is.EqualTo(1));

        int before = game.Wallet.Money;
        DriveTo(game, game.Cities[1]);

        Assert.That(game.Train.Riders, Is.EqualTo(0));
        Assert.That(game.Wallet.Money, Is.GreaterThan(before + 30));
        Assert.That(game.Delivered, Is.EqualTo(1));
    }

    [Test]
    public void Train_StopsAtDeadEnd_AndCanReverse()
    {
        var game = NewGame();
        for (int i = 0; i < 600; i++) game.Tick(0.05f, 1f);

        Assert.That(game.Train.Speed, Is.EqualTo(0f));
        Assert.That(game.Train.Head.Cell, Is.EqualTo(game.Cities[1].PlatformEnd));

        for (int i = 0; i < 20; i++) game.Tick(0.05f, -1f);
        Assert.That(game.Train.Speed, Is.LessThan(0f));
    }

    [Test]
    public void TrackUnderTrain_CannotBeRemoved()
    {
        var game = NewGame();
        game.Tick(0.01f, 0f);
        for (int i = 0; i < 40; i++) game.Tick(0.05f, 1f);
        var cell = game.Train.Head.Cell;
        Assert.That(game.Editor.Remove(cell), Is.EqualTo(EditResult.UnderTrain));
    }

    [Test]
    public void BankruptWithEmptyTrain_Loses()
    {
        var game = NewGame();
        game.Wallet.Add(-game.Wallet.Money);
        for (int i = 0; i < 40; i++) game.Tick(0.05f, 1f);
        Assert.That(game.State, Is.EqualTo(SessionState.Playing), "There is time to undo.");
        for (int i = 0; i < 20 * GameSession.BrokeSeconds; i++) game.Tick(0.05f, 0f);
        Assert.That(game.State, Is.EqualTo(SessionState.Lost));
    }

    [Test]
    public void AllTownsLinked_AndTargetMoney_Wins()
    {
        var level = TwoTownLevel();
        var game = new GameSession(level);
        game.Tick(0.01f, 0f);
        Assert.That(game.State, Is.EqualTo(SessionState.Playing), "Not rich enough yet.");

        game.Wallet.Add(level.TargetMoney);
        game.Tick(0.01f, 0f);
        Assert.That(game.State, Is.EqualTo(SessionState.Won));
    }

    [Test]
    public void UnlinkedTown_BlocksWin()
    {
        var level = TwoTownLevel();
        level.StarterRails = new PlacedPiece[0];
        var game = new GameSession(level);
        game.Wallet.Add(level.TargetMoney);
        game.Tick(0.01f, 0f);

        Assert.That(game.ConnectedCount, Is.EqualTo(1));
        Assert.That(game.State, Is.EqualTo(SessionState.Playing));

        var ew = new TrackPiece(PieceKind.Straight, 1);
        for (int x = 2; x <= 5; x++) Assert.That(game.Editor.Place(new Cell(x, 1), ew), Is.EqualTo(EditResult.Ok));
        game.Tick(0.01f, 0f);
        Assert.That(game.State, Is.EqualTo(SessionState.Won));
    }

    private static LevelDefinition TwoTownLevel()
    {
        var ew = new TrackPiece(PieceKind.Straight, 1);
        return new LevelDefinition
        {
            Width = 10, Height = 4, StartMoney = 100, TargetMoney = 500, StartCity = 0, Seed = 1,
            StartWagons = new WagonKind[0],
            Obstacles = new Cell[0],
            Cities = new[]
            {
                new CitySpec { Name = "A", Platform = new Cell(0, 1), EastWest = true, Produces = new[] { Good.Coal } },
                new CitySpec { Name = "B", Platform = new Cell(6, 1), EastWest = true, Wants = new[] { Good.Coal } }
            },
            StarterRails = new[] { new PlacedPiece(new Cell(2, 1), ew), new PlacedPiece(new Cell(3, 1), ew), new PlacedPiece(new Cell(4, 1), ew), new PlacedPiece(new Cell(5, 1), ew) }
        };
    }

    private static void DriveTo(GameSession game, City city)
    {
        for (int i = 0; i < 2000 && !city.IsPlatform(game.Train.Head.Cell); i++) game.Tick(0.05f, 1f);
        for (int i = 0; i < 400 && game.DockedCity != city; i++) game.Tick(0.05f, -1f * System.Math.Sign(game.Train.Speed));
    }

}
