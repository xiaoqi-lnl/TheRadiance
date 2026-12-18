using System;

namespace TheRadiance;

internal static class SpecialMovementTuning
{
    internal enum Preset { Current, Rivulet }
    internal const float DefaultMultiplier = 1f;

    internal static float BackflipY(Preset preset, int chunk) => preset == Preset.Rivulet ? (chunk == 0 ? 12f / 9f : 10f / 7f) : 1f;
    internal static float BackflipBoost(Preset preset) => preset == Preset.Rivulet ? 9f / 5f : 1f;
    internal static float WhiplashX(Preset preset) => preset == Preset.Rivulet ? 11f / 7f : 1f;
    internal static float WhiplashY(Preset preset, int chunk) => preset == Preset.Rivulet ? (chunk == 0 ? 12f / 10f : 13f / 11f) : 1f;
    internal static float SlideTargetAmplitude(float nativeAmplitude, bool isLong, Preset preset, bool nativeSpecialSpecies) =>
        preset == Preset.Rivulet && !nativeSpecialSpecies ? (isLong ? 20f : 25f) : nativeAmplitude;
    internal static float SlideJumpX(Preset preset) => preset == Preset.Rivulet ? 2f : 1f;
    internal static float SlideJumpY(Preset preset) => preset == Preset.Rivulet ? 10f / 8.5f : 1f;
    internal static float ChargedJumpXBonus(Preset preset, float secondDeltaY) =>
        preset == Preset.Rivulet ? secondDeltaY * .75f : 0f;
    internal static float RollLaunchX(Preset preset) => preset == Preset.Rivulet ? 1.5f : 1f;

    internal static float SlideCorrection(float native, float target, float speed, float movement) =>
        target * speed * movement - native;

    // Vanilla turn flips carry half the previous X speed, unlike whiplash launches.
    internal static float TurnFlipX(float before, float launch, float movement) =>
        movement == 1f ? launch : before * .5f + (launch - before * .5f) * movement;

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
