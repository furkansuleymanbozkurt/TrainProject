using System;
using System.Collections.Generic;

namespace Game.Simulation
{
    public sealed class CitySpec
    {
        public string Name;
        public Cell Platform;
        public bool EastWest;
        public float PassengerInterval;
        public Good[] Produces;
        public Good[] Wants;
    }

    public readonly struct PlacedPiece
    {
        public readonly Cell Cell;
        public readonly TrackPiece Piece;

        public PlacedPiece(Cell cell, TrackPiece piece)
        {
            Cell = cell;
            Piece = piece;
        }
    }

    /// <summary>A level ready to play. Written by hand in tests, or read from a <see cref="LevelSource"/> map.</summary>
    public sealed class LevelDefinition
    {
        public string Id = "";
        public string Name;
        public string Intro = "";
        public int Width;
        public int Height;
        public int StartMoney;
        public int TargetMoney;
        public int StartCity;
        public int Seed;
        public bool Endless;
        /// <summary>Finishing within these seconds gives three or two stars.</summary>
        public float GoldTime;
        public float SilverTime;
        public CitySpec[] Cities;
        public PlacedPiece[] StarterRails;
        public Cell[] Obstacles;
        public Cell[] Trees = new Cell[0];
        public Cell[] Water = new Cell[0];
        public WagonKind[] StartWagons;

        public int StarsFor(float seconds) => seconds <= GoldTime ? 3 : seconds <= SilverTime ? 2 : 1;

        public static LevelDefinition Steppe() => LevelCatalog.Find("steppe").Parse();
    }

    [Serializable]
    public sealed class CityEntry
    {
        public string name;
        public bool eastWest = true;
        public float passengerInterval = 10f;
        public Good[] produces;
        public Good[] wants;

        public CityEntry() { }

        public CityEntry(string name, bool eastWest, float interval, Good[] produces, params Good[] wants)
        {
            this.name = name;
            this.eastWest = eastWest;
            passengerInterval = interval;
            this.produces = produces;
            this.wants = wants;
        }
    }

    /// <summary>
    /// A level as designers write it: numbers plus a text map, top row first.
    /// '.' free, '#' rock, 'T' trees, '~' river, 'r' rail laid at the start, 'b' the same over the river, digit = first platform cell of that town.
    /// </summary>
    [Serializable]
    public sealed class LevelSource
    {
        public string id;
        public string name;
        public string intro;
        public int startMoney = 300;
        public int targetMoney = 1000;
        public float goldTime = 300f;
        public float silverTime = 480f;
        public int seed = 1;
        public bool endless;
        public WagonKind[] startWagons = { WagonKind.Cargo, WagonKind.Passenger };
        public CityEntry[] cities;
        public string[] map;

        public LevelDefinition Parse()
        {
            int height = map.Length;
            int width = map[0].Length;
            var specs = new CitySpec[cities.Length];
            var rocks = new List<Cell>();
            var trees = new List<Cell>();
            var water = new List<Cell>();
            var rails = new List<Cell>();

            for (int row = 0; row < height; row++)
            {
                if (map[row].Length != width) throw new FormatException($"{id}: map row {row} is {map[row].Length} wide, expected {width}.");
                for (int x = 0; x < width; x++)
                {
                    var cell = new Cell(x, height - 1 - row);
                    char c = map[row][x];
                    switch (c)
                    {
                        case '.': break;
                        case '#': rocks.Add(cell); break;
                        case 'T': trees.Add(cell); break;
                        case '~': water.Add(cell); break;
                        case 'r': rails.Add(cell); break;
                        case 'b': rails.Add(cell); water.Add(cell); break;
                        default:
                            int i = c - '0';
                            if (i < 0 || i >= cities.Length || specs[i] != null) throw new FormatException($"{id}: unexpected '{c}' at {cell}.");
                            var e = cities[i];
                            specs[i] = new CitySpec { Name = e.name, Platform = cell, EastWest = e.eastWest, PassengerInterval = e.passengerInterval, Produces = e.produces, Wants = e.wants };
                            break;
                    }
                }
            }

            for (int i = 0; i < specs.Length; i++)
                if (specs[i] == null) throw new FormatException($"{id}: town {i} is not on the map.");

            var placed = new PlacedPiece[rails.Count];
            for (int i = 0; i < placed.Length; i++)
            {
                int mask = 0;
                for (int s = 0; s < 4; s++)
                    if (Joins(rails[i], (Side)s, rails, specs)) mask |= 1 << s;
                placed[i] = new PlacedPiece(rails[i], TrackPlan.PieceFor(mask, 1));
            }

            return new LevelDefinition
            {
                Id = id, Name = name, Intro = intro, Width = width, Height = height,
                StartMoney = startMoney, TargetMoney = targetMoney, GoldTime = goldTime, SilverTime = silverTime,
                Seed = seed, Endless = endless, StartWagons = startWagons, Cities = specs, StarterRails = placed,
                Obstacles = rocks.ToArray(), Trees = trees.ToArray(), Water = water.ToArray()
            };
        }

        private static bool Joins(Cell cell, Side side, List<Cell> rails, CitySpec[] specs)
        {
            var next = cell.Step(side);
            if (rails.Contains(next)) return true;
            bool alongX = side == Side.East || side == Side.West;
            foreach (var s in specs)
            {
                if (s.EastWest != alongX) continue;
                if (next == s.Platform || next == s.Platform.Step(s.EastWest ? Side.East : Side.North)) return true;
            }
            return false;
        }
    }
}
