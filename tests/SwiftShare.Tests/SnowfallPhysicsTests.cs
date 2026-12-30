using SwiftShare;
using Xunit;

namespace SwiftShare.Tests;

public sealed class SnowfallPhysicsTests
{
    [Fact]
    public void SnowGroundFollowsTheRoundedTopCornersOfTheConnectionCard()
    {
        Assert.Equal(124d, SnowfallPhysics.RoundedGroundY(100d, 0d, 0d, 200d, 24d));
        Assert.Equal(100d, SnowfallPhysics.RoundedGroundY(100d, 24d, 0d, 200d, 24d));
        Assert.Equal(100d, SnowfallPhysics.RoundedGroundY(100d, 100d, 0d, 200d, 24d));
        Assert.Equal(124d, SnowfallPhysics.RoundedGroundY(100d, 200d, 0d, 200d, 24d));
    }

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
    public void SnowfallSupportIsLimitedToTheConnectionCardWidth()
    {
        Assert.False(SnowfallPhysics.IsInsideSupport(9d, 10d, 90d));
        Assert.True(SnowfallPhysics.IsInsideSupport(50d, 10d, 90d));
        Assert.False(SnowfallPhysics.IsInsideSupport(91d, 10d, 90d));
    }

    [Fact]
    public void UnsupportedFlakesFadeBeforeReachingTheCardTopEdge()
    {
        Assert.Equal(1d, SnowfallPhysics.EdgeFadeAlpha(20d, 100d, 40d));
        Assert.Equal(0.5d, SnowfallPhysics.EdgeFadeAlpha(80d, 100d, 40d));
        Assert.Equal(0d, SnowfallPhysics.EdgeFadeAlpha(100d, 100d, 40d));
    }

    [Fact]
    public void SurfaceNeverMovesBelowTheTopOfTheCanvas()
    {
        Assert.Equal(0d, SnowfallPhysics.SurfaceY(10d, 50d));
    }

    [Fact]
    public void SnowOnlyAccumulatesInsideTheMeasuredSupport()
    {
        Assert.Null(SnowfallPhysics.SegmentIndex(9d, 10d, 80d));
        Assert.Equal(0, SnowfallPhysics.SegmentIndex(10d, 10d, 80d));
        Assert.Equal(63, SnowfallPhysics.SegmentIndex(90d, 10d, 80d));
    }

    [Fact]
    public void AFlakeBuildsALocalDriftInsteadOfAUniformBlanket()
    {
        var profile = new double[SnowfallPhysics.ProfileSegments];
        SnowfallPhysics.AccumulateAt(profile, 15, 2d, 22d);

        Assert.True(profile[15] > profile[14]);
        Assert.True(profile[15] > profile[20]);
    }

    [Fact]
    public void SnowAccumulationTapersSmoothlyAtBothRoundedCardEdges()
    {
        var leftEdge = new double[SnowfallPhysics.ProfileSegments];
        var rightEdge = new double[SnowfallPhysics.ProfileSegments];

        SnowfallPhysics.AccumulateAt(leftEdge, 2, 10d, 42d);
        SnowfallPhysics.AccumulateAt(rightEdge, SnowfallPhysics.ProfileSegments - 3, 10d, 42d);

        Assert.Equal(0d, leftEdge[0]);
        Assert.True(leftEdge[1] < leftEdge[2]);
        Assert.Equal(0d, rightEdge[^1]);
        Assert.True(rightEdge[^2] < rightEdge[^3]);
    }

    [Fact]
    public void RollingSnowballScoopsOnlyItsRoundedTrack()
    {
        var profile = new double[SnowfallPhysics.ProfileSegments];
        Array.Fill(profile, 8d);
        var centerIndex = SnowfallPhysics.SegmentIndex(50d, 0d, 100d)!.Value;

        var removedDepth = SnowfallPhysics.ScoopAt(profile, 50d, 0d, 100d, 12d, 10d);

        Assert.True(removedDepth > 0d);
        Assert.True(profile[centerIndex] < 8d);
        Assert.Equal(8d, profile[0]);
    }

    [Fact]
    public void RollingOnBareSurfaceCannotCreateSnow()
    {
        var profile = new double[SnowfallPhysics.ProfileSegments];

        var removedDepth = SnowfallPhysics.ScoopAt(profile, 50d, 0d, 100d, 12d, 20d);

        Assert.Equal(0d, removedDepth);
        Assert.All(profile, depth => Assert.Equal(0d, depth));
    }

    [Fact]
    public void FallingSnowballHitsTheConnectionCardTopAtTheInterpolatedImpactPoint()
    {
        var impactX = SnowfallPhysics.CardTopImpactX(50d, 50d, 70d, 90d, 10d, 20d, 80d, 100d);
        Assert.Equal(60d, impactX!.Value, 0.0001d);
    }

    [Fact]
    public void SnowballDoesNotHitCardWhenMovingUpOrOutsideItsRoundedTopSpan()
    {
        Assert.Null(SnowfallPhysics.CardTopImpactX(50d, 90d, 50d, 50d, 10d, 20d, 80d, 100d));
        Assert.Null(SnowfallPhysics.CardTopImpactX(5d, 50d, 5d, 90d, 10d, 20d, 80d, 100d));
    }

    [Fact]
    public void HorizontalSnowballThrowsExitInsteadOfBouncingAtTheScreenEdges()
    {
        Assert.True(SnowfallPhysics.HasExitedHorizontally(-12d, 10d, 300d));
        Assert.True(SnowfallPhysics.HasExitedHorizontally(312d, 10d, 300d));
        Assert.False(SnowfallPhysics.HasExitedHorizontally(150d, 10d, 300d));
    }

    [Fact]
    public void UpwardThrowHasEnoughSpeedToLeaveTheTopAndReturnsWithReversedHorizontalMotion()
    {
        var launchY = SnowfallPhysics.UpwardExitVelocity(420d, 16d, -500d);
        var returnVelocity = SnowfallPhysics.ReturnVelocityAtTop(700d, -1_400d);
        Assert.True(launchY < -1_000d);
        Assert.Equal(-574d, returnVelocity.X, 0.0001d);
        Assert.Equal(1_148d, returnVelocity.Y, 0.0001d);
    }

    [Fact]
    public void DepthAtXInterpolatesBetweenAdjacentSnowSegments()
    {
        var profile = new double[SnowfallPhysics.ProfileSegments];
        profile[10] = 2d;
        profile[11] = 6d;
        Assert.Equal(4d, SnowfallPhysics.DepthAtX(profile, 10.5d, 0d, 63d), 0.0001d);
    }

    [Fact]
    public void LandingFractionPlacesAFlakeExactlyOnTheSurface()
    {
        Assert.Equal(0.25d, SnowfallPhysics.LandingFraction(70d, 90d, 10d, 85d)!.Value, 0.0001d);
        Assert.Null(SnowfallPhysics.LandingFraction(90d, 100d, 10d, 85d));
    }

    [Fact]
    public void CollectedSnowMassCanBeDepositedBackAtTheImpactPoint()
    {
        var profile = new double[SnowfallPhysics.ProfileSegments];
        SnowfallPhysics.DepositSnowMassAt(profile, 31.5d, 0d, 63d, 12d, 42d, 10d);
        Assert.Equal(12d, profile.Sum(), 0.001d);
        Assert.True(profile[31] > profile[24]);
        Assert.True(profile[31] > profile[40]);
    }

    [Fact]
    public void SnowflakesEnterFromAboveTheViewportInAStaggeredStream()
    {
        Assert.Equal(0d, SnowfallPhysics.StaggeredSnowflakeSpawnY(0, 4, 800d));
        Assert.Equal(-200d, SnowfallPhysics.StaggeredSnowflakeSpawnY(1, 4, 800d));
        Assert.Equal(-600d, SnowfallPhysics.StaggeredSnowflakeSpawnY(3, 4, 800d));
        Assert.Equal(0d, SnowfallPhysics.StaggeredSnowflakeSpawnY(2, 4, -10d));
    }

    [Fact]
    public void SnowballTextureSpotsAreIrregularAndStayInsideTheSphere()
    {
        var spots = Enumerable.Range(0, 20)
            .Select(index => SnowfallPhysics.SnowballTextureSpotAt(index))
            .ToArray();

        Assert.All(spots, spot => Assert.True(Math.Sqrt(spot.X * spot.X + spot.Y * spot.Y) <= 0.8d));
        Assert.True(spots.Select(spot => spot.Size).Distinct().Count() > 1);
        Assert.Equal(20, spots.Select(spot => (spot.X, spot.Y)).Distinct().Count());
    }

    [Fact]
    public void APartiallyBuiltSnowballIsKeptAtTheMinimumVisibleSizeWhenSnowWasCollected()
    {
        Assert.Equal(6d, SnowfallPhysics.RetainedSnowballRadius(2d, 0.4d, 6d));
        Assert.Equal(12d, SnowfallPhysics.RetainedSnowballRadius(12d, 0d, 6d));
        Assert.Null(SnowfallPhysics.RetainedSnowballRadius(2d, 0d, 6d));
    }

    [Fact]
    public void SnowballImpactRedistributesMassWhenTheCenterIsAlreadyPacked()
    {
        var profile = new double[SnowfallPhysics.ProfileSegments];
        for (var index = 27; index <= 36; index++) profile[index] = 42d;
        var before = profile.Sum();
        SnowfallPhysics.DepositSnowMassAt(profile, 31.5d, 0d, 63d, 12d, 42d, 10d);
        Assert.Equal(12d, profile.Sum() - before, 0.001d);
    }

    [Fact]
    public void BrushingRemovesSnowOnlyNearThePointer()
    {
        var profile = new double[SnowfallPhysics.ProfileSegments];
        SnowfallPhysics.AccumulateAt(profile, 15, 3d, 22d);
        var untouched = profile[2];

        SnowfallPhysics.EraseAt(profile, 15, 2d);

        Assert.True(profile[15] < 3d);
        Assert.Equal(untouched, profile[2]);
    }
}
