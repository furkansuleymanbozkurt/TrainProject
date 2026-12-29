using System;

namespace Game.Simulation
{
    [Serializable]
    public struct RiderSave
    {
        public int from, to, fare;

        public RiderSave(Passenger p)
        {
            from = p.From;
            to = p.To;
            fare = p.Fare;
        }

        public Passenger ToPassenger() => new Passenger(from, to, fare);
    }

    [Serializable]
    public sealed class CitySave
    {
        public int growth;
        public float[] glut;
        public float[] shortage;
        public RiderSave[] waiting;
    }

    [Serializable]
    public sealed class WagonSave
    {
        public int kind, good, amount;
        public RiderSave[] riders;
    }

    [Serializable]
    public struct ContractSave
    {
        public int good, units, city, delivered, reward;
        public float timeLeft, duration;
    }

    /// <summary>Everything needed to carry on a run later. Plain public fields, so any JSON writer can handle it.</summary>
    [Serializable]
    public sealed class SessionSave
    {
        public const int CurrentVersion = 1;

        public int version;
        public string level;
        public int money, earned, delivered, contractsDone;
        public float elapsed;
        public int[] pieces;
        public int headX, headY, headEntry;
        public float headProgress;
        public int[] upgrades;
        public WagonSave[] wagons;
        public CitySave[] cities;
        public ContractSave[] contracts;
    }
}
