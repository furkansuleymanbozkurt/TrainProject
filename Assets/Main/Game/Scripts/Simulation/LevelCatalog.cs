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
                id = "ilk-sefer", name = "İlk Sefer", seed = 11,
                intro = "Dedenden kalan lokomotif, yarım kalmış bir hat ve boş bir kasa. Kervanköy'ü yeniden dünyaya bağla.",
                startMoney = 260, targetMoney = 800, goldTime = 360f, silverTime = 600f,
                cities = new[]
                {
                    new CityEntry("Kervanköy", true, 9f, new[] { Good.Grain }, Good.Salt, Good.Coal),
                    new CityEntry("Tuzlu", true, 11f, new[] { Good.Salt }, Good.Grain, Good.Coal),
                    new CityEntry("Karadağ", false, 12f, new[] { Good.Coal }, Good.Grain, Good.Salt)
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
                id = "nehir", name = "Nehir Geçidi", seed = 22,
                intro = "Kızılsu iki yakayı ayırıyor. Köprü pahalıdır; nereden geçeceğini iyi seç.",
                startMoney = 340, targetMoney = 2000, goldTime = 420f, silverTime = 720f,
                cities = new[]
                {
                    new CityEntry("Kervanköy", true, 9f, new[] { Good.Grain }, Good.Salt),
                    new CityEntry("Pamukova", true, 11f, new[] { Good.Cotton }, Good.Grain, Good.Salt),
                    new CityEntry("Tuzlu", true, 12f, new[] { Good.Salt }, Good.Cotton, Good.Grain),
                    new CityEntry("Kumkale", true, 8f, None, Good.Cotton, Good.Salt, Good.Grain)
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
                id = "karadag", name = "Karadağ Geçidi", seed = 33,
                intro = "Dağın içinden tek bir geçit var. Demir iyi para eder ama yolu uzundur.",
                startMoney = 380, targetMoney = 3200, goldTime = 540f, silverTime = 900f,
                cities = new[]
                {
                    new CityEntry("Kervanköy", true, 9f, new[] { Good.Grain }, Good.Iron, Good.Salt),
                    new CityEntry("Karadağ", true, 11f, new[] { Good.Coal }, Good.Grain, Good.Salt),
                    new CityEntry("Tuzlu", true, 12f, new[] { Good.Salt }, Good.Grain, Good.Coal),
                    new CityEntry("Demirkapı", true, 10f, new[] { Good.Iron }, Good.Coal, Good.Salt)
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
                id = "bozkir", name = "Bozkır Hattı", seed = 1871,
                intro = "Beş şehir, tek hat. Bozkırın can damarını sen döşeyeceksin.",
                startMoney = 350, targetMoney = 4500, goldTime = 660f, silverTime = 1080f,
                cities = new[]
                {
                    new CityEntry("Kervanköy", true, 9f, new[] { Good.Grain }, Good.Salt),
                    new CityEntry("Tuzlu", true, 12f, new[] { Good.Salt }, Good.Grain, Good.Coal),
                    new CityEntry("Karadağ", false, 14f, new[] { Good.Coal }, Good.Cotton, Good.Grain),
                    new CityEntry("Pamukova", true, 11f, new[] { Good.Cotton }, Good.Coal, Good.Salt),
                    new CityEntry("Kumkale", false, 7f, None, Good.Cotton, Good.Salt, Good.Grain)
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
                id = "hali-yolu", name = "Halı Yolu", seed = 55,
                intro = "Yedi şehir, bir nehir, sarp kayalar. En değerli yük en uzakta: Halıcı'nın dokumaları.",
                startMoney = 480, targetMoney = 8000, goldTime = 960f, silverTime = 1560f,
                cities = new[]
                {
                    new CityEntry("Kervanköy", true, 9f, new[] { Good.Grain }, Good.Carpet, Good.Salt),
                    new CityEntry("Tuzlu", true, 12f, new[] { Good.Salt }, Good.Cotton, Good.Grain),
                    new CityEntry("Pamukova", false, 11f, new[] { Good.Cotton }, Good.Coal, Good.Grain),
                    new CityEntry("Karadağ", true, 13f, new[] { Good.Coal }, Good.Grain, Good.Iron),
                    new CityEntry("Demirkapı", true, 11f, new[] { Good.Iron }, Good.Coal, Good.Salt),
                    new CityEntry("Kumkale", true, 7f, None, Good.Carpet, Good.Grain, Good.Cotton),
                    new CityEntry("Halıcı", true, 12f, new[] { Good.Carpet }, Good.Cotton, Good.Iron)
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
                id = "serbest", name = "Serbest Mod", seed = 77, endless = true,
                intro = "Hedef yok, süre yok. Hayalindeki demiryolunu kur.",
                startMoney = 900, targetMoney = 0, goldTime = 0f, silverTime = 0f,
                cities = new[]
                {
                    new CityEntry("Kervanköy", true, 8f, new[] { Good.Grain }, Good.Carpet, Good.Salt),
                    new CityEntry("Tuzlu", false, 11f, new[] { Good.Salt }, Good.Cotton, Good.Grain),
                    new CityEntry("Pamukova", true, 10f, new[] { Good.Cotton }, Good.Coal, Good.Grain),
                    new CityEntry("Karadağ", true, 12f, new[] { Good.Coal }, Good.Grain, Good.Iron),
                    new CityEntry("Demirkapı", false, 11f, new[] { Good.Iron }, Good.Coal, Good.Salt),
                    new CityEntry("Kumkale", true, 7f, None, Good.Carpet, Good.Grain, Good.Cotton),
                    new CityEntry("Halıcı", true, 11f, new[] { Good.Carpet }, Good.Cotton, Good.Iron)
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
            id = "menu", name = "Menü", seed = 5, endless = true, startMoney = 1000,
            startWagons = new[] { WagonKind.Cargo, WagonKind.Passenger, WagonKind.Cargo },
            cities = new[]
            {
                new CityEntry("Kervanköy", true, 5f, new[] { Good.Grain, Good.Cotton }, Good.Salt),
                new CityEntry("Tuzlu", true, 5f, new[] { Good.Coal, Good.Salt }, Good.Grain)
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
