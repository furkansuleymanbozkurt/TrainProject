using System;
using System.Numerics;
using Game.Simulation;
using NUnit.Framework;

public class TrackPathTests
{
    private static TrackPath Square()
    {
        var points = new[]
        {
            new Vector3(0, 0, 0),
            new Vector3(10, 0, 0),
            new Vector3(10, 0, 10),
            new Vector3(0, 0, 10)
        };
        return new TrackPath(points, true);
    }

    [Test]
    public void Loop_Length_IncludesClosingSegment()
    {
        Assert.That(Square().Length, Is.EqualTo(40f).Within(0.001f));
    }

    [Test]
    public void Open_Length_SkipsClosingSegment()
    {
        var path = new TrackPath(new[] { new Vector3(0, 0, 0), new Vector3(5, 0, 0) }, false);
        Assert.That(path.Length, Is.EqualTo(5f).Within(0.001f));
    }

    [Test]
    public void Sample_Midway_ReturnsInterpolatedPoint()
    {
        Square().Sample(15f, out var position, out var forward);

        Assert.That(position.X, Is.EqualTo(10f).Within(0.001f));
        Assert.That(position.Z, Is.EqualTo(5f).Within(0.001f));
        Assert.That(forward.Z, Is.EqualTo(1f).Within(0.001f));
    }

    [Test]
    public void Wrap_Loop_HandlesOverflowAndNegative()
    {
        var path = Square();
        Assert.That(path.Wrap(45f), Is.EqualTo(5f).Within(0.001f));
        Assert.That(path.Wrap(-5f), Is.EqualTo(35f).Within(0.001f));
    }

    [Test]
    public void Wrap_Open_Clamps()
    {
        var path = new TrackPath(new[] { new Vector3(0, 0, 0), new Vector3(5, 0, 0) }, false);
        Assert.That(path.Wrap(9f), Is.EqualTo(5f).Within(0.001f));
        Assert.That(path.Wrap(-1f), Is.EqualTo(0f).Within(0.001f));
    }

    [Test]
    public void Constructor_SinglePoint_Throws()
    {
        Assert.Throws<ArgumentException>(() => new TrackPath(new[] { Vector3.Zero }, true));
    }

    [Test]
    public void RoundedRectangle_IsClosedAndShorterThanSharpCorners()
    {
        var points = TrackShapes.RoundedRectangle(3, 3, 4f, 8);
        var path = new TrackPath(points, true);

        Assert.That(path.Length, Is.LessThan(32f));
        Assert.That(path.Length, Is.GreaterThan(28f));
    }

    [Test]
    public void RoundedLoop_LengthMatchesStraightsPlusCircle()
    {
        var path = new TrackPath(TrackShapes.RoundedLoop(12f, 6f, 3f, 32), true);
        float expected = 2f * (12f + 6f) + 2f * MathF.PI * 3f;

        Assert.That(path.Length, Is.EqualTo(expected).Within(0.1f));
    }
}
