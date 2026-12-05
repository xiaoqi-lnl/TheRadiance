using System;
using UnityEngine;

namespace TheRadiance;

internal sealed class MeditationFeatherState
{
    internal float X, Y, VelocityX, VelocityY, AccelerationX, AccelerationY;
    internal float Scale, Age, Lifetime, Rotation, Spin;
    internal bool Background;
    internal float Opacity => .75f * MeditationFeatherDynamics.LifeOpacity(Age, Lifetime);

    // The emitter's 180-degree local Z rotation has already been applied to velocity.
    internal bool Step(float dt, float pixelsPerWorldUnit, float screenWidth)
    {
        X += VelocityX * dt;
        Y += VelocityY * dt;
        VelocityX += AccelerationX * pixelsPerWorldUnit * dt;
        VelocityY += (-MeditationFeatherDynamics.Gravity + AccelerationY) * pixelsPerWorldUnit * dt;
        Age += dt;
        Rotation += Spin * dt;
        return Age < Lifetime && Y >= -45f && X >= -45f && X <= screenWidth + 45f;
    }
}

// Space conversion for GG_Radiance's camera-following feather emitters.
// Rain World draws HUD sprites in pixels; these values originate in Unity world units.
internal static class MeditationFeatherDynamics
{
    internal const float ReferenceViewHeight = 17.4213276f;
    internal const float ForegroundEmitterY = 9.84f;
    internal const float BackgroundEmitterY = 9.92f;
    internal const float ForegroundEmitterWidth = 22.054508f;
    internal const float BackgroundEmitterWidth = 11.99603f;
    internal const float ReferenceViewWidth = 30.97125f;
    internal const float EmitterLoopDuration = 5f;
    internal const float Gravity = 0.981f; // 0.1 * 9.81 world units/s^2
    internal const float RatePerLayer = 100f;
    internal const int TotalLimit = 24;
    internal const int PerLayerLimit = TotalLimit / 2;
    internal const float ForegroundLifeMin = 3.82f;
    internal const float ForegroundLifeMax = 9.57f;
    internal const float BackgroundLifeMin = 5f;
    internal const float BackgroundLifeMax = 12f;
    internal const float ForegroundSizeMin = .5f;
    internal const float ForegroundSizeMax = .8f;
    internal const float BackgroundSize = 1f;

    internal static float PixelsPerWorldUnit(float screenHeight) => screenHeight / ReferenceViewHeight;
    internal static float EmitterOffsetPixels(float screenHeight, bool background) =>
        ((background ? BackgroundEmitterY : ForegroundEmitterY) - ReferenceViewHeight * .5f) * PixelsPerWorldUnit(screenHeight);

    internal static float EmitterWidthPixels(float screenWidth, bool background) =>
        screenWidth * (background ? BackgroundEmitterWidth : ForegroundEmitterWidth) / ReferenceViewWidth;

    internal static MeditationFeatherState CreateState(System.Random random, float screenWidth,
        float screenHeight, float textureMaxDimension, bool background, bool prewarm)
    {
        float ppu = PixelsPerWorldUnit(screenHeight);
        float life = background ? Range(random, BackgroundLifeMin, BackgroundLifeMax)
            : Range(random, ForegroundLifeMin, ForegroundLifeMax);
        float worldSize = background ? BackgroundSize : Range(random, ForegroundSizeMin, ForegroundSizeMax);
        float age = prewarm ? Range(random, 0f, Math.Min(life, EmitterLoopDuration)) : 0f;
        float emissionWidth = EmitterWidthPixels(screenWidth, background);
        return new MeditationFeatherState {
            X = prewarm ? Range(random, 0f, screenWidth) : screenWidth * .5f + Range(random, -emissionWidth * .5f, emissionWidth * .5f),
            Y = prewarm ? Range(random, 0f, screenHeight) : screenHeight + EmitterOffsetPixels(screenHeight, background),
            VelocityX = Range(random, -1.48f, 1.17f) * ppu,
            VelocityY = -Range(random, .31f, .69f) * ppu,
            AccelerationX = Range(random, -.01f, .01f),
            AccelerationY = Range(random, -.01f, .01f),
            Scale = worldSize * ppu / textureMaxDimension,
            Age = age, Lifetime = life, Rotation = Range(random, 0f, 360f),
            Spin = Range(random, -60f, 120f), Background = background
        };
    }

    private static float Range(System.Random random, float min, float max) =>
        min + (max - min) * (float)random.NextDouble();

    internal static float LifeOpacity(float age, float lifetime)
    {
        if (lifetime <= 0f) return 0f;
        float t = Mathf.Clamp01(age / lifetime);
        const float fadeInEnd = .10882734f, fadeOutStart = .87940795f;
        if (t < fadeInEnd) return t / fadeInEnd;
        if (t <= fadeOutStart) return 1f;
        return (1f - t) / (1f - fadeOutStart);
    }
}
