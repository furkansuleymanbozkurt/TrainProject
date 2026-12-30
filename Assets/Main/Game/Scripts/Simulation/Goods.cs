namespace Game.Simulation
{
    public enum Good
    {
        Coal = 0,
        Grain = 1,
        Cotton = 2,
        Salt = 3,
        Iron = 4,
        Carpet = 5
    }

    public static class Goods
    {
        public const int Count = 6;

        private static readonly string[] Names = { "Coal", "Grain", "Cotton", "Salt", "Iron", "Carpet" };
        private static readonly int[] BasePrices = { 12, 10, 16, 14, 20, 30 };

        public static string Name(Good good) => Names[(int)good];
        public static int BasePrice(Good good) => BasePrices[(int)good];
    }

    public enum Demand
    {
        Produces,
        Neutral,
        Wants
    }
}
