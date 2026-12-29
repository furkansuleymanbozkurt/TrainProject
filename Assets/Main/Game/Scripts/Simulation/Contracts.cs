namespace Game.Simulation
{
    /// <summary>A telegraph order: bring some units of a good to a town before the time runs out.</summary>
    public sealed class Contract
    {
        public Good Good { get; }
        public int Units { get; }
        public int City { get; }
        public int Reward { get; }
        public float Duration { get; }
        public float TimeLeft { get; internal set; }
        public int Delivered { get; internal set; }

        public int Missing => Units - Delivered;

        public Contract(Good good, int units, int city, int reward, float duration)
        {
            Good = good;
            Units = units;
            City = city;
            Reward = reward;
            Duration = duration;
            TimeLeft = duration;
        }
    }

    /// <summary>One line of the market table for the town the train is in.</summary>
    public struct MarketRow
    {
        public Good Good;
        /// <summary>Price to buy one unit here, 0 when it is not made here.</summary>
        public int Buy;
        public int SellHere;
        /// <summary>Linked town that pays most, -1 when none is linked.</summary>
        public int BestCity;
        public int BestPrice;
        public int Onboard;

        /// <summary>What a unit earns: buying here and selling there, or carrying on instead of selling here.</summary>
        public int Profit => Buy > 0 ? BestPrice - Buy : BestPrice - SellHere;
        public int Rank => (Buy > 0 ? 1000 : 0) + (Onboard > 0 ? 500 : 0) + Profit;
    }

    public enum AdviceKind
    {
        None,
        Sell,
        Load,
        PickTown,
        Drive,
        Reverse,
        Connect,
        SaveUp
    }

    /// <summary>The next sensible move, shown as a one-line hint.</summary>
    public struct Advice
    {
        public AdviceKind Kind;
        public Good Good;
        public int City;
    }
}
