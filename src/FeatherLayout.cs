using System;

namespace TheRadiance;
internal readonly struct TailPoint
{
    internal readonly double X, Y;
    internal TailPoint(double x, double y) { X = x; Y = y; }
}
internal readonly struct FeatherPose
{
    internal readonly double Anchor, AngleDegrees, LengthScale;
    internal readonly bool Mirror;
    internal FeatherPose(double anchor, double angle, double length, bool mirror)
    { Anchor = anchor; AngleDegrees = angle; LengthScale = length; Mirror = mirror; }
}
internal static class FeatherLayout
{
    internal const int Count = 7;
    internal static FeatherPose Pose(int index, double phase)
    {
        if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
        int layer = index / 2;
        double wave = Math.Sin(phase * 2.1 + index * 0.8) * (index == 6 ? 2 : 3);
        if (index == 6) return new FeatherPose(0.5, wave, 1.1, false);
        double angle = 28 - layer * 9;
        return new FeatherPose(0.1 + layer * 0.15, (index % 2 == 0 ? -angle : angle) + wave,
            0.8 + layer * 0.1, index % 2 == 0);
    }
    internal static double PathLength(TailPoint[] points)
    {
        double length = 0;
        for (int i = 1; i < points.Length; i++) length += Distance(points[i - 1], points[i]);
        return length;
    }
    internal static TailPoint Sample(TailPoint[] points, double fraction, out TailPoint tangent)
    {
        tangent = new TailPoint(1, 0);
        if (points.Length == 0) return new TailPoint(0, 0);
        double distance = Math.Max(0, Math.Min(1, fraction)) * PathLength(points);
        for (int i = 1; i < points.Length; i++)
        {
            double length = Distance(points[i - 1], points[i]);
            if (length <= 1e-9) continue;
            tangent = new TailPoint((points[i].X - points[i - 1].X) / length,
                (points[i].Y - points[i - 1].Y) / length);
            if (distance <= length)
                return new TailPoint(points[i - 1].X + tangent.X * distance,
                    points[i - 1].Y + tangent.Y * distance);
            distance -= length;
        }
        return points[points.Length - 1];
    }
    private static double Distance(TailPoint a, TailPoint b) =>
        Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
}
