namespace SwiftShare;

internal readonly record struct SnowReturnVelocity(double X, double Y);

internal static class SnowfallPhysics
{
    internal const int ProfileSegments = 64;

    internal static double SurfaceY(double groundY, double snowDepth) =>
        Math.Max(0d, groundY - Math.Max(0d, snowDepth));

    internal static double RoundedGroundY(
        double groundY,
        double x,
        double left,
        double width,
        double cornerRadius)
    {
        if (width <= 0d || cornerRadius <= 0d)
            return groundY;

        var right = left + width;
        var radius = Math.Min(cornerRadius, width * 0.5d);
        var distanceFromLeft = Math.Clamp(x - left, 0d, radius);
        var distanceFromRight = Math.Clamp(right - x, 0d, radius);
        var leftOffset = radius - Math.Sqrt(Math.Max(
            0d,
            radius * radius - (radius - distanceFromLeft) * (radius - distanceFromLeft)));
        var rightOffset = radius - Math.Sqrt(Math.Max(
            0d,
            radius * radius - (radius - distanceFromRight) * (radius - distanceFromRight)));
        return groundY + Math.Max(leftOffset, rightOffset);
    }

    internal static double Accumulate(double currentDepth, double depositedSnow, double maximumDepth) =>
        Math.Clamp(
            Math.Max(0d, currentDepth) + Math.Max(0d, depositedSnow),
            0d,
            Math.Max(0d, maximumDepth));

    internal static double Erase(double currentDepth, double traveledDistance, double erasePerPixel) =>
        Math.Max(
            0d,
            Math.Max(0d, currentDepth) -
            Math.Max(0d, traveledDistance) * Math.Max(0d, erasePerPixel));

    internal static int? SegmentIndex(double x, double left, double width, int segmentCount = ProfileSegments)
    {
        if (segmentCount <= 0 || width <= 0d || x < left || x > left + width)
            return null;

        var normalized = Math.Clamp((x - left) / width, 0d, 0.999999d);
        return Math.Clamp((int)(normalized * segmentCount), 0, segmentCount - 1);
    }

    internal static double DepthAt(double[] profile, int index) =>
        index >= 0 && index < profile.Length ? Math.Max(0d, profile[index]) : 0d;

    internal static double DepthAtX(double[] profile, double x, double left, double width)
    {
        var index = SegmentIndex(x, left, width, profile.Length);
        return index.HasValue ? DepthAt(profile, index.Value) : 0d;
    }

    internal static double SurfaceYAt(double groundY, double[] profile, double x, double left, double width) =>
        SurfaceY(groundY, DepthAtX(profile, x, left, width));

    internal static void AccumulateAt(double[] profile, int index, double depositedSnow, double maximumDepth)
    {
        if (index < 0 || index >= profile.Length || depositedSnow <= 0d)
            return;

        for (var offset = -2; offset <= 2; offset++)
        {
            var target = index + offset;
            if (target < 0 || target >= profile.Length)
                continue;

            var distance = Math.Abs(offset);
            var spread = distance switch { 0 => 1d, 1 => 0.30d, _ => 0.10d };
            // Fade the mound over the rounded card corners instead of ending in a hard vertical edge.
            var edgeDistance = Math.Min(target, profile.Length - 1 - target);
            var edgeProgress = Math.Clamp(edgeDistance / 4d, 0d, 1d);
            var edgeTaper = edgeProgress * edgeProgress * (3d - 2d * edgeProgress);
            // Slight exposure differences form wind-swept patches and sheltered drifts.
            var exposure = Math.Clamp(0.72d + 0.28d * Math.Cos(target * 0.83d), 0.44d, 1d);
            profile[target] = Accumulate(
                profile[target], depositedSnow * spread * exposure * edgeTaper, maximumDepth);
        }
    }

    internal static void EraseAt(double[] profile, int index, double amount)
    {
        if (index < 0 || index >= profile.Length || amount <= 0d)
            return;

        for (var offset = -2; offset <= 2; offset++)
        {
            var target = index + offset;
            if (target < 0 || target >= profile.Length)
                continue;

            var distance = Math.Abs(offset);
            var spread = distance switch { 0 => 1d, 1 => 0.62d, _ => 0.24d };
            profile[target] = Math.Max(0d, profile[target] - amount * spread);
        }
    }

    internal static double ScoopAt(
        double[] profile,
        double centerX,
        double left,
        double width,
        double snowballRadius,
        double traveledDistance,
        double scoopRate = 0.20d)
    {
        if (profile.Length == 0 || width <= 0d || traveledDistance <= 0d || scoopRate <= 0d)
            return 0d;

        var segmentWidth = width / profile.Length;
        var footprintRadius = Math.Max(
            Math.Max(0d, snowballRadius) * 0.82d,
            segmentWidth * 0.75d);
        var removedWeighted = 0d;
        var totalWeight = 0d;

        for (var index = 0; index < profile.Length; index++)
        {
            var segmentCenter = left + (index + 0.5d) * segmentWidth;
            var normalizedDistance = Math.Abs(segmentCenter - centerX) / footprintRadius;
            if (normalizedDistance > 1d)
                continue;

            var weight = Math.Max(0d, 1d - normalizedDistance * normalizedDistance);
            if (weight <= 0d)
                continue;

            var available = Math.Max(0d, profile[index]);
            var requested = traveledDistance * scoopRate * weight;
            var removed = Math.Min(available, requested);
            profile[index] = Math.Max(0d, available - removed);
            removedWeighted += removed * weight;
            totalWeight += weight;
        }

        return totalWeight > 0d ? removedWeighted / totalWeight : 0d;
    }

    internal static double MaximumDepth(double[] profile) =>
        profile.Length == 0 ? 0d : Math.Max(0d, profile.Max());

    internal static bool HasExitedHorizontally(double centerX, double radius, double width) =>
        centerX + radius < 0d || centerX - radius > width;

    internal static double? CardTopImpactX(
        double previousX, double previousY, double nextX, double nextY,
        double radius, double cardLeft, double cardTop, double cardRight)
    {
        if (nextY <= previousY || cardRight - cardLeft <= radius * 2d)
            return null;
        var previousBottom = previousY + radius;
        var nextBottom = nextY + radius;
        if (previousBottom > cardTop || nextBottom < cardTop)
            return null;
        var fraction = Math.Clamp((cardTop - previousBottom) / (nextY - previousY), 0d, 1d);
        var impactX = previousX + (nextX - previousX) * fraction;
        return impactX >= cardLeft + radius && impactX <= cardRight - radius ? impactX : null;
    }

    internal static double UpwardExitVelocity(
        double centerY, double radius, double velocityY,
        double gravity = 1_600d, double maximumSpeed = 2_800d)
    {
        if (velocityY >= -280d) return velocityY;
        var distanceToExit = Math.Max(0d, centerY + radius + 12d);
        var requiredSpeed = Math.Sqrt(2d * Math.Max(1d, gravity) * distanceToExit);
        return -Math.Min(Math.Max(Math.Abs(velocityY), requiredSpeed), maximumSpeed);
    }

    internal static SnowReturnVelocity ReturnVelocityAtTop(
        double velocityX, double velocityY, double retention = 0.82d) =>
        new(
            -velocityX * Math.Clamp(retention, 0d, 1d),
            Math.Abs(velocityY) * Math.Clamp(retention, 0d, 1d));

    internal static bool HasLanded(double particleCenterY, double particleRadius, double surfaceY) =>
        particleCenterY + Math.Max(0d, particleRadius) >= surfaceY;

    internal static bool IsInsideSupport(double x, double left, double right) =>
        right > left && x >= left && x <= right;

    internal static double EdgeFadeAlpha(double y, double groundY, double fadeDistance)
    {
        if (fadeDistance <= 0d)
            return y < groundY ? 1d : 0d;

        return Math.Clamp((groundY - y) / fadeDistance, 0d, 1d);
    }
}
