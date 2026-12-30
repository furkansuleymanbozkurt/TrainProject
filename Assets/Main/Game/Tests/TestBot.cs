using System.Collections.Generic;
using Game.Simulation;
using NUnit.Framework;

/// <summary>Plays levels the way a careful beginner would: follow the hints, lay the cheapest line when there is money to spare.</summary>
public static class TestBot
{
    /// <summary>Cheapest run of free cells from the network to a town, laid with one drag.</summary>
    public static bool Connect(GameSession game, int town, int keep = 0)
    {
        var plan = PlanLine(game, town);
        if (plan == null || game.Wallet.Money - plan.Cost < keep) return false;
        return game.Editor.Place(plan) == EditResult.Ok;
    }

    public static TrackPlan PlanLine(GameSession game, int town)
    {
        var grid = game.Grid;
        var city = game.Cities[town];
        var reach = new bool[grid.CellCount];
        grid.Flood(game.Cities[game.Level.StartCity].Platform, reach);

        var cost = new Dictionary<Cell, int>();
        var from = new Dictionary<Cell, Cell>();
        var open = new List<Cell>();
        var out1 = city.EastWest ? Side.West : Side.South;
        foreach (var (end, side) in new[] { (city.Platform, out1), (city.PlatformEnd, Sides.Opposite(out1)) })
        {
            var c = end.Step(side);
            if (!grid.IsBuildable(c)) continue;
            cost[c] = grid.IsWater(c) ? 45 : 15;
            from[c] = end;
            open.Add(c);
        }

        while (open.Count > 0)
        {
            int best = 0;
            for (int i = 1; i < open.Count; i++) if (cost[open[i]] < cost[open[best]]) best = i;
            var cell = open[best];
            open.RemoveAt(best);

            for (int s = 0; s < 4; s++)
            {
                var side = (Side)s;
                var next = cell.Step(side);
                if (!grid.InBounds(next) || from[cell] == next) continue;
                bool station = grid.UseOf(next) == CellUse.Station;
                if (grid.IsVisited(reach, next) || grid.IsVisited(reach, cell))
                {
                    if (!grid.IsVisited(reach, cell) && station && !grid[next].HasSide(Sides.Opposite(side))) continue;
                    return Finish(game, from, cell, grid.IsVisited(reach, cell) ? cell : next);
                }
                if (station || !grid.IsBuildable(next)) continue;
                int c = cost[cell] + (grid.IsWater(next) ? 45 : 15);
                if (cost.TryGetValue(next, out int old) && old <= c) continue;
                cost[next] = c;
                from[next] = cell;
                open.Add(next);
            }
        }
        return null;
    }

    private static TrackPlan Finish(GameSession game, Dictionary<Cell, Cell> from, Cell cell, Cell joint)
    {
        var path = new List<Cell>();
        if (joint != cell) path.Add(joint);
        path.Add(cell);
        while (from.TryGetValue(cell, out var prev)) { path.Add(prev); cell = prev; }
        var plan = new TrackPlan();
        foreach (var c in path) plan.Extend(c);
        plan.Evaluate(game.Editor, game.IsUnderTrain, 0);
        return plan;
    }

    /// <summary>Plays until the level is won; returns false after the time limit. Thinks for a few seconds at every stop.</summary>
    public static bool Play(GameSession game, float limit)
    {
        const float dt = 0.05f;
        const float think = 6f;
        int turn = 0;

        while (game.Elapsed < limit && game.State == SessionState.Playing)
        {
            for (float t = 0; t < think; t += dt) game.Tick(dt, 0f);
            if (game.State != SessionState.Playing) break;

            game.SellWanted();
            if (game.State != SessionState.Playing) break;

            int cheapest = -1, price = int.MaxValue;
            for (int i = 0; i < game.Cities.Length; i++)
            {
                if (game.IsConnected(i)) continue;
                var plan = PlanLine(game, i);
                if (plan == null || plan.Cost >= price) continue;
                price = plan.Cost;
                cheapest = i;
            }
            if (cheapest >= 0)
            {
                Connect(game, cheapest, game.ConnectedCount < 2 ? 0 : 90);
                game.Tick(dt, 0f);
            }
            if (cheapest < 0 || game.Wallet.Money > price + 250)
            {
                if (game.Train.Wagons.Count < 5 && game.Wallet.Money > 300) game.BuyWagon(game.Train.Wagons.Count % 2 == 0 ? WagonKind.Cargo : WagonKind.Passenger);
            }

            int target = -1;
            if (game.DockedCity != null)
            {
                var rows = game.Market(out int count);
                for (int i = 0; i < count; i++)
                {
                    var row = rows[i];
                    if (row.Buy > 0 && row.BestCity >= 0 && row.Profit > 2 && game.Wallet.Money > row.Buy * 5)
                    {
                        while (game.Train.RoomFor(row.Good) > 0 && game.Wallet.Money > 40 && game.BuyGood(row.Good) > 0) { }
                        target = row.BestCity;
                        break;
                    }
                }
            }
            for (int i = 0; i < game.Cities.Length && target < 0; i++)
            {
                int c = (turn + i) % game.Cities.Length;
                if (game.IsConnected(c) && game.DockedCity != game.Cities[c]) target = c;
            }
            turn = target + 1;
            if (target < 0 || !game.SetDestination(target)) continue;

            for (int i = 0; i < 6000 && game.Route != null && game.State == SessionState.Playing; i++) game.Tick(dt, game.Route.Direction);
        }
        return game.State == SessionState.Won;
    }
}

public class CampaignTests
{
    [TestCase("first-trip"), TestCase("river"), TestCase("blackhill"), TestCase("steppe"), TestCase("carpet-road")]
    public void Level_CanBeWon_InTimeForTwoStars(string id)
    {
        var level = LevelCatalog.Find(id).Parse();
        var game = new GameSession(level);
        bool won = TestBot.Play(game, 3600f);
        TestContext.WriteLine($"{id}: won={won} t={game.Elapsed:0} money={game.Wallet.Money}/{level.TargetMoney} towns={game.ConnectedCount}/{game.Cities.Length} orders={game.ContractsDone} riders={game.Delivered}");
        Assert.That(won, Is.True);
        Assert.That(level.StarsFor(game.Elapsed), Is.GreaterThanOrEqualTo(2));
    }

    [Test]
    public void FreeMode_AndMenu_RunWithoutEnding()
    {
        foreach (var source in new[] { LevelCatalog.Find("free"), LevelCatalog.Menu() })
        {
            var game = new GameSession(source.Parse());
            for (int i = 0; i < 4000; i++) game.Tick(0.05f, 0.5f);
            Assert.That(game.State, Is.EqualTo(SessionState.Playing));
        }
        var menu = new GameSession(LevelCatalog.Menu().Parse());
        for (int i = 0; i < 2000; i++) menu.Tick(0.05f, 0.5f);
        Assert.That(menu.Train.Speed, Is.GreaterThan(1f), "The menu train must circle without a dead end.");
    }
}
