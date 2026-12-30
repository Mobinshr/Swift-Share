namespace SwiftShare;

internal readonly record struct SnowReturnVelocity(double X, double Y);

internal readonly record struct SnowScoopResult(double RemovedDepth, double RemovedMass);

internal readonly record struct SnowballTextureSpot(double X, double Y, double Size, double Opacity);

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
        if (profile.Length == 0 || width <= 0d || x < left || x > left + width)
            return 0d;
        if (profile.Length == 1)
            return DepthAt(profile, 0);
        var position = Math.Clamp((x - left) / width * (profile.Length - 1), 0d, profile.Length - 1d);
        var lower = Math.Clamp((int)position, 0, profile.Length - 1);
        var upper = Math.Min(lower + 1, profile.Length - 1);
        var fraction = position - lower;
        return DepthAt(profile, lower) * (1d - fraction) + DepthAt(profile, upper) * fraction;
    }

    internal static double SurfaceYAt(double groundY, double[] profile, double x, double left, double width) =>
        SurfaceY(groundY, DepthAtX(profile, x, left, width));

    internal static void AccumulateAt(double[] profile, int index, double depositedSnow, double maximumDepth)
    {
        if (index < 0 || index >= profile.Length || depositedSnow <= 0d)
            return;

        var weights = new double[9];
        var totalWeight = 0d;
        for (var offset = -4; offset <= 4; offset++)
        {
            var target = index + offset;
            if (target < 0 || target >= profile.Length)
                continue;
            var distance = offset / 1.5d;
            var gaussian = Math.Exp(-0.5d * distance * distance);
            var edgeDistance = Math.Min(target, profile.Length - 1 - target);
            var edgeProgress = Math.Clamp(edgeDistance / 4d, 0d, 1d);
            var edgeTaper = edgeProgress * edgeProgress * (3d - 2d * edgeProgress);
            var exposure = Math.Clamp(0.94d + 0.06d * Math.Cos(target * 0.53d), 0.86d, 1d);
            var weight = gaussian * exposure * edgeTaper;
            weights[offset + 4] = weight;
            totalWeight += weight;
        }

        if (totalWeight <= 0d)
            return;
        for (var offset = -4; offset <= 4; offset++)
        {
            var target = index + offset;
            if (target < 0 || target >= profile.Length)
                continue;
            profile[target] = Accumulate(
                profile[target], depositedSnow * weights[offset + 4] / totalWeight, maximumDepth);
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
        double scoopRate = 0.20d) =>
        ScoopAtDetailed(profile, centerX, left, width, snowballRadius, traveledDistance, scoopRate).RemovedDepth;

    internal static SnowScoopResult ScoopAtDetailed(
        double[] profile,
        double centerX,
        double left,
        double width,
        double snowballRadius,
        double traveledDistance,
        double scoopRate = 0.20d)
    {
        if (profile.Length == 0 || width <= 0d || traveledDistance <= 0d || scoopRate <= 0d)
            return new SnowScoopResult(0d, 0d);

        var segmentWidth = width / profile.Length;
        var footprintRadius = Math.Max(
            Math.Max(0d, snowballRadius) * 0.82d,
            segmentWidth * 0.75d);
        var removedWeighted = 0d;
        var totalWeight = 0d;
        var removedMass = 0d;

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
            removedMass += removed;
            totalWeight += weight;
        }

        var removedDepth = totalWeight > 0d ? removedWeighted / totalWeight : 0d;
        return new SnowScoopResult(removedDepth, removedMass);
    }

    internal static void DepositSnowMassAt(
        double[] profile,
        double x,
        double left,
        double width,
        double snowMass,
        double maximumDepth,
        double snowballRadius)
    {
        if (profile.Length == 0 || width <= 0d || snowMass <= 0d)
            return;
        var center = SegmentIndex(x, left, width, profile.Length);
        if (!center.HasValue)
            return;

        var segmentWidth = width / profile.Length;
        var sigma = Math.Clamp(
            Math.Max(1d, snowballRadius) / Math.Max(0.5d, segmentWidth) * 0.55d,
            0.9d,
            3.2d);
        var reach = Math.Clamp((int)Math.Ceiling(sigma * 3d), 2, 10);
        var weights = new double[profile.Length];
        var totalWeight = 0d;
        for (var index = Math.Max(0, center.Value - reach);
             index <= Math.Min(profile.Length - 1, center.Value + reach);
             index++)
        {
            var distance = (index - center.Value) / sigma;
            var gaussian = Math.Exp(-0.5d * distance * distance);
            var edgeDistance = Math.Min(index, profile.Length - 1 - index);
            var edgeProgress = Math.Clamp(edgeDistance / 4d, 0d, 1d);
            var edgeTaper = 0.78d + 0.22d * edgeProgress * edgeProgress * (3d - 2d * edgeProgress);
            weights[index] = gaussian * edgeTaper;
            totalWeight += weights[index];
        }

        if (totalWeight <= 0d)
            return;
        var remainingMass = snowMass;
        for (var pass = 0; pass < profile.Length && remainingMass > 0.0001d; pass++)
        {
            var availableWeight = 0d;
            for (var index = 0; index < weights.Length; index++)
            {
                if (weights[index] > 0d && profile[index] < maximumDepth)
                    availableWeight += weights[index];
            }
            if (availableWeight <= 0d)
                break;

            var distributed = 0d;
            for (var index = 0; index < weights.Length; index++)
            {
                if (weights[index] <= 0d || profile[index] >= maximumDepth)
                    continue;
                var requested = remainingMass * weights[index] / availableWeight;
                var added = Math.Min(requested, Math.Max(0d, maximumDepth - profile[index]));
                profile[index] += added;
                distributed += added;
            }
            if (distributed <= 0.0001d)
                break;
            remainingMass -= distributed;
        }
    }

    internal static double? LandingFraction(
        double previousCenterY,
        double nextCenterY,
        double particleRadius,
        double surfaceY)
    {
        if (nextCenterY <= previousCenterY)
            return null;
        var previousBottom = previousCenterY + Math.Max(0d, particleRadius);
        var nextBottom = nextCenterY + Math.Max(0d, particleRadius);
        if (previousBottom > surfaceY || nextBottom < surfaceY)
            return null;
        var travel = nextBottom - previousBottom;
        return travel > 0d ? Math.Clamp((surfaceY - previousBottom) / travel, 0d, 1d) : null;
    }

    internal static double StaggeredSnowflakeSpawnY(int index, int count, double viewportHeight)
    {
        if (count <= 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        if (index < 0 || index >= count)
            throw new ArgumentOutOfRangeException(nameof(index));

        return -Math.Max(0d, viewportHeight) * index / count;
    }

    internal static SnowballTextureSpot SnowballTextureSpotAt(int index, int count = 20)
    {
        if (count <= 0)
            throw new ArgumentOutOfRangeException(nameof(count));
        if (index < 0 || index >= count)
            throw new ArgumentOutOfRangeException(nameof(index));

        var angle = index * 2.399963229728653d + Math.Sin(index * 1.71d) * 0.14d;
        var radialJitter = 0.93d + 0.07d * Math.Cos(index * 2.17d);
        var radial = Math.Sqrt((index + 0.5d) / count) * 0.78d * radialJitter;
        return new SnowballTextureSpot(
            Math.Cos(angle) * radial,
            Math.Sin(angle) * radial,
            0.018d + (index * 7 % 6) * 0.004d,
            0.20d + (index * 5 % 7) * 0.025d);
    }

    internal static double? RetainedSnowballRadius(
        double currentRadius, double collectedSnowMass, double minimumVisibleRadius)
    {
        var safeRadius = Math.Max(0d, currentRadius);
        var minimumRadius = Math.Max(0d, minimumVisibleRadius);
        if (safeRadius < minimumRadius && collectedSnowMass <= 0.0001d)
            return null;
        return Math.Max(safeRadius, minimumRadius);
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
