namespace SwiftShare;

internal static class SnowfallPhysics
{
    internal static double SurfaceY(double groundY, double snowDepth) =>
        Math.Max(0d, groundY - Math.Max(0d, snowDepth));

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

    internal static bool HasLanded(double particleCenterY, double particleRadius, double surfaceY) =>
        particleCenterY + Math.Max(0d, particleRadius) >= surfaceY;
}
