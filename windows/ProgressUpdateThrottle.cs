using System.Diagnostics;

namespace SwiftShare;

/// <summary>
/// Limits progress callbacks to reduce UI dispatcher pressure on large transfers.
/// A completed transfer is always reported immediately.
/// </summary>
internal sealed class ProgressUpdateThrottle : IProgress<double>
{
    private readonly IProgress<double> _destination;
    private readonly long _minimumIntervalTicks;
    private long _lastReportedTimestamp;

    internal ProgressUpdateThrottle(
        IProgress<double> destination,
        TimeSpan? minimumInterval = null)
    {
        ArgumentNullException.ThrowIfNull(destination);
        var interval = minimumInterval ?? TimeSpan.FromMilliseconds(120);
        if (interval <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(minimumInterval));

        _destination = destination;
        _minimumIntervalTicks = Math.Max(
            1L,
            (long)(interval.TotalSeconds * Stopwatch.Frequency));
    }

    public void Report(double value)
    {
        var normalized = Math.Clamp(value, 0d, 1d);
        var now = Stopwatch.GetTimestamp();

        while (true)
        {
            var last = Volatile.Read(ref _lastReportedTimestamp);
            if (normalized < 1d && last != 0L && now - last < _minimumIntervalTicks)
                return;

            if (Interlocked.CompareExchange(ref _lastReportedTimestamp, now, last) == last)
                break;
        }

        _destination.Report(normalized);
    }
}
