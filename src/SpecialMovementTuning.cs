using System;

namespace TheRadiance;

internal static class SpecialMovementTuning
{
    internal const float DefaultMultiplier = 1f;

    internal static float SlidePropulsionDelta(float baseImpulse, float multiplier) =>
        multiplier == 1f ? 0f : baseImpulse * (multiplier - 1f);
    internal static float SlideFriction(float nativeFriction, float distanceMultiplier) =>
        distanceMultiplier == 1f ? nativeFriction
            : (float)Math.Pow(nativeFriction, 1d / distanceMultiplier);

    internal static void ScaleAxes(ref float x, ref float y, float horizontal, float vertical)
    {
        x *= horizontal;
        y *= vertical;
    }

    internal static void ScaleDelta(float beforeX, float beforeY, ref float afterX, ref float afterY,
        float horizontal, float vertical)
    {
        afterX = beforeX + (afterX - beforeX) * horizontal;
        afterY = beforeY + (afterY - beforeY) * vertical;
    }
}
