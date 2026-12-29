using Xunit;
using SwiftShare;

namespace SwiftShare.Tests;

public sealed class TransferTimeEstimatorTests
{
    [Theory]
    [InlineData(0.5d, 10d, 10L)]
    [InlineData(0.25d, 20d, 60L)]
    [InlineData(0.8d, 10d, 3L)]
    public void EstimatesRemainingSecondsFromObservedProgress(
        double progress,
        double elapsedSeconds,
        long expectedSeconds)
    {
        var remaining = TransferTimeEstimator.EstimateRemainingSeconds(
            progress, TimeSpan.FromSeconds(elapsedSeconds));

        Assert.Equal(expectedSeconds, remaining);
    }

    [Theory]
    [InlineData(0d, 10d)]
    [InlineData(0.005d, 30d)]
    [InlineData(0.999d, 30d)]
    [InlineData(0.5d, 0.5d)]
    [InlineData(double.NaN, 10d)]
    [InlineData(double.PositiveInfinity, 10d)]
    public void HidesUnreliableEstimates(double progress, double elapsedSeconds)
    {
        var remaining = TransferTimeEstimator.EstimateRemainingSeconds(
            progress, TimeSpan.FromSeconds(elapsedSeconds));

        Assert.Null(remaining);
    }
}
