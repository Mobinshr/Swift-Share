using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class SnowfallPhysicsTests
{
    [Fact]
    public void AccumulatedSnowRaisesTheCollisionSurface()
    {
        var depth = SnowfallPhysics.Accumulate(4d, 2d, 22d);

        Assert.Equal(6d, depth);
        Assert.Equal(94d, SnowfallPhysics.SurfaceY(100d, depth));
    }

    [Fact]
    public void MouseBrushingReducesSnowBasedOnTravelDistance()
    {
        Assert.Equal(8d, SnowfallPhysics.Erase(10d, 20d, 0.1d));
    }

    [Fact]
    public void MouseBrushingCannotMakeSnowDepthNegative()
    {
        Assert.Equal(0d, SnowfallPhysics.Erase(2d, 100d, 0.1d));
        Assert.Equal(5d, SnowfallPhysics.Erase(5d, -10d, 0.1d));
    }

    [Fact]
    public void AccumulationCannotExceedTheConfiguredMaximum()
    {
        Assert.Equal(22d, SnowfallPhysics.Accumulate(21.8d, 2d, 22d));
    }

    [Fact]
    public void NegativeDepositsDoNotRemoveExistingSnow()
    {
        Assert.Equal(5d, SnowfallPhysics.Accumulate(5d, -3d, 22d));
    }

    [Fact]
    public void ParticleOnlyLandsWhenItsLowerEdgeReachesTheSnowSurface()
    {
        Assert.False(SnowfallPhysics.HasLanded(80d, 4d, 85d));
        Assert.True(SnowfallPhysics.HasLanded(81d, 4d, 85d));
    }

    [Fact]
    public void SurfaceNeverMovesBelowTheTopOfTheCanvas()
    {
        Assert.Equal(0d, SnowfallPhysics.SurfaceY(10d, 50d));
    }
}
