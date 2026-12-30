using System;
using Game.Collections;

namespace Game.Simulation
{
    /// <summary>One cell of a planned trip and the sides the train uses there.</summary>
    public readonly struct RouteStep
    {
        public readonly Cell Cell;
        public readonly Side Entry;
        public readonly Side Exit;

        // One cell of the path: where we enter and leave
        public RouteStep(Cell cell, Side entry, Side exit)
        {
            Cell = cell;
            Entry = entry;
            Exit = exit;
        }
    }

    /// <summary>A trip along the rails. Direction +1 is driven with W, -1 with S.</summary>
    public sealed class Route
    {
        public RouteStep[] Steps;
        public int Count;
        public float Length;
        public int Direction;
        public int City;
        /// <summary>Step the leading car is on.</summary>
        public int At;
    }

    /// <summary>
    /// Shortest way over the rails: Dijkstra on (cell, entry side), because a train cannot turn on the spot.
    /// O(E log V) with the project's own MinHeap.
    /// </summary>
    public sealed class RoutePlanner
    {
        private readonly TrackGrid _grid;
        private readonly float _cellSize;
        private readonly float[] _cost;
        private readonly int[] _from;
        private readonly MinHeap<int> _open = new MinHeap<int>(64);

        // Prepares the arrays once, so every search reuses them
        public RoutePlanner(TrackGrid grid, float cellSize)
        {
            _grid = grid;
            _cellSize = cellSize;
            _cost = new float[grid.CellCount * 4];
            _from = new int[grid.CellCount * 4];
        }

        // Dijkstra: finds the shortest path to a town
        public Route Find(Cell start, Side entry, Side exit, City city)
        {
            Array.Fill(_cost, float.MaxValue);
            _open.Clear();

            int origin = Key(start, entry);
            _cost[origin] = 0f;
            _from[origin] = -1;

            int goal = -1;
            if (city.IsPlatform(start)) goal = origin;
            else if (_grid.TryNext(start, exit, out var first, out var firstEntry)) Reach(Key(first, firstEntry), origin, 0f);

            while (goal < 0 && _open.TryPop(out int key, out float cost))
            {
                if (cost > _cost[key]) continue;
                var cell = CellOf(key);
                if (city.IsPlatform(cell)) { goal = key; break; }

                var side = (Side)(key & 3);
                var piece = _grid[cell];
                for (int s = 0; s < 4; s++)
                {
                    var leave = (Side)s;
                    if (!piece.CanLink(side, leave) || !_grid.TryNext(cell, leave, out var next, out var nextEntry)) continue;
                    Reach(Key(next, nextEntry), key, cost + TrackGeometry.Length(side, leave, _cellSize));
                }
            }

            return goal < 0 ? null : Build(goal, exit, city);
        }

        // Saves a place if the new way to it is shorter
        private void Reach(int key, int from, float cost)
        {
            if (cost >= _cost[key]) return;
            _cost[key] = cost;
            _from[key] = from;
            _open.Push(key, cost);
        }

        // Walks back from the goal to make the path
        private Route Build(int goal, Side firstExit, City city)
        {
            int count = 0;
            for (int k = goal; k >= 0; k = _from[k]) count++;

            // Run on to the far platform cell so the wagons stop at the platform too.
            var last = CellOf(goal);
            var lastEntry = (Side)(goal & 3);
            bool single = count == 1;
            Side lastExit = single ? firstExit : Sides.Opposite(lastEntry);
            bool more = _grid.TryNext(last, lastExit, out var beyond, out var beyondEntry) && city.IsPlatform(beyond);

            var steps = new RouteStep[count + (more ? 1 : 0)];
            int i = count - 1;
            Side exit = lastExit;
            for (int k = goal; k >= 0; k = _from[k])
            {
                var entry = (Side)(k & 3);
                if (i == 0) exit = firstExit;
                steps[i--] = new RouteStep(CellOf(k), entry, exit);
                exit = Sides.Opposite(entry);
            }
            if (more) steps[count] = new RouteStep(beyond, beyondEntry, Sides.Opposite(beyondEntry));

            float length = 0f;
            foreach (var s in steps) length += TrackGeometry.Length(s.Entry, s.Exit, _cellSize);
            return new Route { Steps = steps, Count = steps.Length, Length = length, City = city.Index };
        }

        // Turns a cell and its entry side into one number
        private int Key(Cell cell, Side entry) => _grid.Index(cell) * 4 + (int)entry;

        // Turns that number back into a cell
        private Cell CellOf(int key) => new Cell((key / 4) % _grid.Width, (key / 4) / _grid.Width);
    }
}
