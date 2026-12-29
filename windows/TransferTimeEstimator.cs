namespace SwiftShare;

internal static class TransferTimeEstimator
{
    internal static long? EstimateRemainingSeconds(double progress, TimeSpan elapsed)
    {
        if (!double.IsFinite(progress) ||
            progress < 0.01d ||
            progress >= 0.999d ||
            !double.IsFinite(elapsed.TotalSeconds) ||
            elapsed.TotalSeconds < 1d)
        {
            return null;
        }

        var seconds = elapsed.TotalSeconds * (1d - progress) / progress;
        if (!double.IsFinite(seconds) || seconds <= 0d)
            return null;

        return Math.Max(1L, (long)Math.Ceiling(seconds));
    }
}
