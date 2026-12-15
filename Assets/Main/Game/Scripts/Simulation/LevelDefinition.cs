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

    public sealed class LevelDefinition
    {
        public string Name;
        public int Width;
        public int Height;
        public int StartMoney;
        public int TargetMoney;
        public int StartCity;
        public int Seed;
        public CitySpec[] Cities;
        public PlacedPiece[] StarterRails;
        public Cell[] Obstacles;
        public WagonKind[] StartWagons;

        /// <summary>The one GDD level: five steppe towns, a short line to start with, a ridge to route around.</summary>
        public static LevelDefinition Steppe()
        {
            var ew = new TrackPiece(PieceKind.Straight, 1);
            return new LevelDefinition
            {
                Name = "Bozkır Hattı",
                Width = 20,
                Height = 14,
                StartMoney = 350,
                TargetMoney = 3000,
                StartCity = 0,
                Seed = 1871,
                StartWagons = new[] { WagonKind.Cargo, WagonKind.Passenger },
                Cities = new[]
                {
                    new CitySpec { Name = "Kervanköy", Platform = new Cell(2, 3), EastWest = true, PassengerInterval = 9f, Produces = new[] { Good.Grain }, Wants = new[] { Good.Salt } },
                    new CitySpec { Name = "Tuzlu", Platform = new Cell(8, 3), EastWest = true, PassengerInterval = 12f, Produces = new[] { Good.Salt }, Wants = new[] { Good.Grain, Good.Coal } },
                    new CitySpec { Name = "Karadağ", Platform = new Cell(15, 5), EastWest = false, PassengerInterval = 14f, Produces = new[] { Good.Coal }, Wants = new[] { Good.Cotton, Good.Grain } },
                    new CitySpec { Name = "Pamukova", Platform = new Cell(4, 10), EastWest = true, PassengerInterval = 11f, Produces = new[] { Good.Cotton }, Wants = new[] { Good.Coal, Good.Salt } },
                    new CitySpec { Name = "Kumkale", Platform = new Cell(13, 10), EastWest = false, PassengerInterval = 7f, Produces = new Good[0], Wants = new[] { Good.Cotton, Good.Salt, Good.Grain } }
                },
                StarterRails = new[]
                {
                    new PlacedPiece(new Cell(4, 3), ew),
                    new PlacedPiece(new Cell(5, 3), ew),
                    new PlacedPiece(new Cell(6, 3), ew),
                    new PlacedPiece(new Cell(7, 3), ew)
                },
                Obstacles = new[]
                {
                    new Cell(11, 0), new Cell(11, 1), new Cell(11, 2), new Cell(11, 3), new Cell(11, 4), new Cell(12, 3),
                    new Cell(8, 7), new Cell(9, 7), new Cell(8, 8), new Cell(9, 8),
                    new Cell(1, 8), new Cell(17, 2), new Cell(18, 9), new Cell(6, 6), new Cell(16, 12), new Cell(10, 12), new Cell(2, 12)
                }
            };
        }
    }
}
