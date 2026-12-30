namespace Game.Simulation
{
    /// <summary>The campaign as shipped. The editor menu copies it into an asset where numbers and maps can be tuned.</summary>
    public static class LevelCatalog
    {
        private static readonly Good[] None = new Good[0];

        public static LevelSource Find(string id)
        {
            foreach (var l in All())
                if (l.id == id) return l;
            return null;
        }

        public static LevelSource[] All() => new[]
        {
            new LevelSource
            {
                id = "first-trip", name = "First Trip", seed = 11,
                intro = "Your grandfather's engine, a half-finished line and an empty purse. Connect Wheatfield to the world again.",
                startMoney = 260, targetMoney = 800, goldTime = 360f, silverTime = 600f,
                cities = new[]
                {
                    new CityEntry("Wheatfield", true, 9f, new[] { Good.Grain }, Good.Salt, Good.Coal),
                    new CityEntry("Saltburn", true, 11f, new[] { Good.Salt }, Good.Grain, Good.Coal),
                    new CityEntry("Blackhill", false, 12f, new[] { Good.Coal }, Good.Grain, Good.Salt)
                },
                map = new[]
                {
                    "..T.......#...",
                    ".....T........",
                    "...#.......2..",
                    "T.....T.......",
                    "..............",
                    ".0.rr..r1....T",
                    "......#.......",
                    "..T.......#...",
                    ".......T....#."
                }
            },
            new LevelSource
            {
                id = "river", name = "River Crossing", seed = 22,
                intro = "A river splits the land in two. Bridges are expensive, so choose well where to cross.",
                startMoney = 340, targetMoney = 2000, goldTime = 420f, silverTime = 720f,
                cities = new[]
                {
                    new CityEntry("Wheatfield", true, 9f, new[] { Good.Grain }, Good.Salt),
                    new CityEntry("Cottondale", true, 11f, new[] { Good.Cotton }, Good.Grain, Good.Salt),
                    new CityEntry("Saltburn", true, 12f, new[] { Good.Salt }, Good.Cotton, Good.Grain),
                    new CityEntry("Sandfort", true, 8f, None, Good.Cotton, Good.Salt, Good.Grain)
                },
                map = new[]
                {
                    ".......~~.......",
                    "..1....~~...3...",
                    ".......~........",
                    "....T..~..#.....",
                    "......~~........",
                    "..#...~....T....",
                    "......~.........",
                    ".0.rr.~~....2...",
                    ".......~........",
                    "...T...~...#....",
                    ".......~........"
                }
            },
            new LevelSource
            {
                id = "blackhill", name = "Blackhill Pass", seed = 33,
                intro = "There is only one pass through the mountain. Iron pays well, but the way is long.",
                startMoney = 380, targetMoney = 3200, goldTime = 540f, silverTime = 900f,
                cities = new[]
                {
                    new CityEntry("Wheatfield", true, 9f, new[] { Good.Grain }, Good.Iron, Good.Salt),
                    new CityEntry("Blackhill", true, 11f, new[] { Good.Coal }, Good.Grain, Good.Salt),
                    new CityEntry("Saltburn", true, 12f, new[] { Good.Salt }, Good.Grain, Good.Coal),
                    new CityEntry("Irongate", true, 10f, new[] { Good.Iron }, Good.Coal, Good.Salt)
                },
                map = new[]
                {
                    "........##........",
                    ".2......##....3...",
                    "........##........",
                    "...T....#....T....",
                    "......###.........",
                    "......#...........",
                    ".........#....#...",
                    "...#....##........",
                    ".0.rr...##...1....",
                    "........##........",
                    "..T.....#.....T...",
                    "........#........."
                }
            },
            new LevelSource
            {
                id = "steppe", name = "Steppe Line", seed = 1871,
                intro = "Five towns, one line. You will build the railway that keeps the steppe alive.",
                startMoney = 350, targetMoney = 4500, goldTime = 660f, silverTime = 1080f,
                cities = new[]
                {
                    new CityEntry("Wheatfield", true, 9f, new[] { Good.Grain }, Good.Salt),
                    new CityEntry("Saltburn", true, 12f, new[] { Good.Salt }, Good.Grain, Good.Coal),
                    new CityEntry("Blackhill", false, 14f, new[] { Good.Coal }, Good.Cotton, Good.Grain),
                    new CityEntry("Cottondale", true, 11f, new[] { Good.Cotton }, Good.Coal, Good.Salt),
                    new CityEntry("Sandfort", false, 7f, None, Good.Cotton, Good.Salt, Good.Grain)
                },
                map = new[]
                {
                    "....................",
                    "..T.......T.....T...",
                    "....................",
                    "....3........4......",
                    "..................T.",
                    ".T......##..........",
                    "........##..........",
                    "......T.............",
                    "...............2....",
                    "...........#........",
                    "..0.rrrr1..##.......",
                    "...........#.....T..",
                    "...........#........",
                    "...........#........"
                }
            },
            new LevelSource
            {
                id = "carpet-road", name = "Carpet Road", seed = 55,
                intro = "Seven towns, a river and steep rocks. The best cargo is the farthest: carpets from Weaverton.",
                startMoney = 480, targetMoney = 8000, goldTime = 960f, silverTime = 1560f,
                cities = new[]
                {
                    new CityEntry("Wheatfield", true, 9f, new[] { Good.Grain }, Good.Carpet, Good.Salt),
                    new CityEntry("Saltburn", true, 12f, new[] { Good.Salt }, Good.Cotton, Good.Grain),
                    new CityEntry("Cottondale", false, 11f, new[] { Good.Cotton }, Good.Coal, Good.Grain),
                    new CityEntry("Blackhill", true, 13f, new[] { Good.Coal }, Good.Grain, Good.Iron),
                    new CityEntry("Irongate", true, 11f, new[] { Good.Iron }, Good.Coal, Good.Salt),
                    new CityEntry("Sandfort", true, 7f, None, Good.Carpet, Good.Grain, Good.Cotton),
                    new CityEntry("Weaverton", true, 12f, new[] { Good.Carpet }, Good.Cotton, Good.Iron)
                },
                map = new[]
                {
                    "..........~~............",
                    ".3........~.......4.....",
                    "..........~.............",
                    ".....##..~~.....##......",
                    ".....##..~......##......",
                    "T........~..............",
                    ".........~~..........T..",
                    "....2.....~.......5.....",
                    "..........~.............",
                    "..##......~....#........",
                    "..##.....~~...###.......",
                    ".........~.....#........",
                    ".0.rr....~..........6...",
                    ".........~~.............",
                    "...T......~...1......T..",
                    "..........~............."
                }
            },
            new LevelSource
            {
                id = "free", name = "Free Mode", seed = 77, endless = true,
                intro = "No goal, no time limit. Build the railway of your dreams.",
                startMoney = 900, targetMoney = 0, goldTime = 0f, silverTime = 0f,
                cities = new[]
                {
                    new CityEntry("Wheatfield", true, 8f, new[] { Good.Grain }, Good.Carpet, Good.Salt),
                    new CityEntry("Saltburn", false, 11f, new[] { Good.Salt }, Good.Cotton, Good.Grain),
                    new CityEntry("Cottondale", true, 10f, new[] { Good.Cotton }, Good.Coal, Good.Grain),
                    new CityEntry("Blackhill", true, 12f, new[] { Good.Coal }, Good.Grain, Good.Iron),
                    new CityEntry("Irongate", false, 11f, new[] { Good.Iron }, Good.Coal, Good.Salt),
                    new CityEntry("Sandfort", true, 7f, None, Good.Carpet, Good.Grain, Good.Cotton),
                    new CityEntry("Weaverton", true, 11f, new[] { Good.Carpet }, Good.Cotton, Good.Iron)
                },
                map = new[]
                {
                    "..........................",
                    "..2......T........~~..5...",
                    "..................~.......",
                    ".......##........~~.......",
                    "T......###.......~........",
                    "........#........~....T...",
                    "................~~........",
                    ".............1..~.........",
                    "................~.........",
                    "...##...........~~........",
                    "...#.............~....4...",
                    "..........T......~........",
                    ".................~........",
                    "..0.rr.......#...~~.......",
                    "............###...~....T..",
                    "..T......3...#....~.6.....",
                    "..................~......."
                }
            }
        };

        /// <summary>The loop behind the main menu.</summary>
        public static LevelSource Menu() => new LevelSource
        {
            id = "menu", name = "Menu", seed = 5, endless = true, startMoney = 1000,
            startWagons = new[] { WagonKind.Cargo, WagonKind.Passenger, WagonKind.Cargo },
            cities = new[]
            {
                new CityEntry("Wheatfield", true, 5f, new[] { Good.Grain, Good.Cotton }, Good.Salt),
                new CityEntry("Saltburn", true, 5f, new[] { Good.Coal, Good.Salt }, Good.Grain)
            },
            map = new[]
            {
                "..T....~......",
                "#......~.....T",
                "..rrrrrbrr1.r.",
                "..r....~....r.",
                "T.r.#..~....r.",
                "..r....~~.T.r.",
                "..r0.rrrbrrrr.",
                "........~.....",
                ".T..#...~...#."
            }
        };
    }
}
