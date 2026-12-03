using System;

namespace TheRadiance;

internal readonly struct OrbArtworkSize
{
    internal readonly float Width;
    internal readonly float Height;
    internal OrbArtworkSize(float width, float height) { Width = width; Height = height; }
}

/// <summary>Render-only sizing and active-simulation rotation for optional orb artwork.</summary>
internal static class OrbArtworkPresentation
{
    internal const float MaximumSide = 32f;
    internal const float DegreesPerSimulationSecond = 1080f;

    internal static OrbArtworkSize Fit(float sourceWidth, float sourceHeight, float maximumSide = MaximumSide)
    {
        if (sourceWidth <= 0f || sourceHeight <= 0f || maximumSide <= 0f) return new OrbArtworkSize(0f, 0f);
        float scale = maximumSide / Math.Max(sourceWidth, sourceHeight);
        return new OrbArtworkSize(sourceWidth * scale, sourceHeight * scale);
    }

    internal static float RotationDegrees(int ageTicks, float timeStacker, bool paused)
    {
        float ticks = ageTicks + (paused ? 0f : Math.Max(0f, Math.Min(1f, timeStacker)));
        return ticks * (DegreesPerSimulationSecond / 40f);
    }
}

/// <summary>Holds the last pose actually presented when simulation pauses between simulation ticks.</summary>
internal sealed class OrbArtworkClock
{
    private float lastPresentedDegrees;
    private bool hasPresented;

    internal float DrawDegrees(int ageTicks, float timeStacker, bool paused)
    {
        if (paused)
        {
            if (!hasPresented)
            {
                lastPresentedDegrees = OrbArtworkPresentation.RotationDegrees(ageTicks, 0f, true);
                hasPresented = true;
            }
            return lastPresentedDegrees;
        }

        float nextDegrees = OrbArtworkPresentation.RotationDegrees(ageTicks, timeStacker, false);
        // A pause can resume within the same tick at a lower timeStacker; keep the rendered phase monotonic.
        if (hasPresented && nextDegrees < lastPresentedDegrees)
            return lastPresentedDegrees;

        lastPresentedDegrees = nextDegrees;
        hasPresented = true;
        return lastPresentedDegrees;
    }
}
