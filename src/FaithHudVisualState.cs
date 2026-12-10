using System;

namespace TheRadiance;

internal readonly struct FaithHudSettings
{
    internal readonly bool Enabled, BlinkEnabled, DarknessEnabled;
    internal readonly double LowFaithThreshold, BlinkMinHz, BlinkMaxHz, BlinkMinimumGain;
    internal readonly double DarknessStart, DarknessMinimumGain, DarknessBobPixels, DarknessBobHz, DarknessResponseSeconds;

    internal FaithHudSettings(bool enabled = true, bool blinkEnabled = true, bool darknessEnabled = true,
        double lowFaithThreshold = 20, double blinkMinHz = .75, double blinkMaxHz = 2.5, double blinkMinimumGain = .55,
        double darknessStart = .15, double darknessMinimumGain = .45, double darknessBobPixels = 1.5,
        double darknessBobHz = 2.2, double darknessResponseSeconds = .2)
    {
        Enabled = enabled;
        BlinkEnabled = blinkEnabled;
        DarknessEnabled = darknessEnabled;
        LowFaithThreshold = lowFaithThreshold;
        BlinkMinHz = blinkMinHz;
        BlinkMaxHz = blinkMaxHz;
        BlinkMinimumGain = blinkMinimumGain;
        DarknessStart = darknessStart;
        DarknessMinimumGain = darknessMinimumGain;
        DarknessBobPixels = darknessBobPixels;
        DarknessBobHz = darknessBobHz;
        DarknessResponseSeconds = darknessResponseSeconds;
    }

    internal static FaithHudSettings Defaults => new FaithHudSettings(true, true, true,
        20, .75, 2.5, .55, .15, .45, 1.5, 2.2, .2);

    internal FaithHudSettings Normalize()
    {
        var min = Finite(BlinkMinHz, .75, .1, 5);
        var max = Finite(BlinkMaxHz, 2.5, .1, 5);
        return new FaithHudSettings(Enabled, BlinkEnabled, DarknessEnabled,
            Finite(LowFaithThreshold, 20, 1, 100),
            Math.Min(min, max), Math.Max(min, max),
            Finite(BlinkMinimumGain, .55, .2, 1),
            Finite(DarknessStart, .15, 0, .95),
            Finite(DarknessMinimumGain, .45, .2, 1),
            Finite(DarknessBobPixels, 1.5, 0, 6),
            Finite(DarknessBobHz, 2.2, .1, 5),
            Finite(DarknessResponseSeconds, .2, 0, 1));
    }

    private static double Finite(double value, double fallback, double min, double max)
        => double.IsNaN(value) || double.IsInfinity(value) ? fallback : Math.Max(min, Math.Min(max, value));
}

internal readonly struct FaithHudFrame
{
    internal readonly double Gain, DarknessGain, OffsetX, OffsetY;

    internal FaithHudFrame(double gain, double darknessGain, double offsetY)
    {
        Gain = gain;
        DarknessGain = darknessGain;
        OffsetX = 0;
        OffsetY = offsetY;
    }
}

internal sealed class FaithHudVisualState
{
    private readonly ulong identitySeed;
    private double blinkAngle, previousBlinkAngle, elapsed, previousElapsed;
    private double darkness, previousDarkness;

    internal FaithHudVisualState(ulong identitySeed)
    {
        this.identitySeed = identitySeed;
    }

    internal void ResetDarkness()
    {
        previousDarkness = darkness = 0;
    }

    internal static double BlinkFrequency(double faith, FaithHudSettings rawSettings)
    {
        var settings = rawSettings.Normalize();
        if (!settings.Enabled || !settings.BlinkEnabled) return 0;
        var u = LowFaithFraction(faith, settings.LowFaithThreshold);
        if (u <= 0) return 0;
        return settings.BlinkMinHz + (settings.BlinkMaxHz - settings.BlinkMinHz) * u;
    }

    internal void Advance(double dt, bool active, double faith, double sampledDarkness, FaithHudSettings rawSettings)
    {
        var settings = rawSettings.Normalize();
        if (!settings.Enabled)
        {
            previousBlinkAngle = blinkAngle;
            previousElapsed = elapsed;
            previousDarkness = darkness = 0;
            return;
        }

        if (!settings.DarknessEnabled)
        {
            previousDarkness = darkness = 0;
        }

        if (!active || !IsPositiveFinite(dt))
        {
            previousBlinkAngle = blinkAngle;
            previousElapsed = elapsed;
            previousDarkness = darkness;
            return;
        }

        previousBlinkAngle = blinkAngle;
        previousElapsed = elapsed;
        elapsed += dt;
        double hz = BlinkFrequency(faith, settings);
        if (hz > 0) blinkAngle += Math.PI * 2 * hz * dt;

        if (settings.DarknessEnabled)
        {
            double target = double.IsNaN(sampledDarkness) || double.IsInfinity(sampledDarkness)
                ? darkness : DarkFraction(sampledDarkness, settings.DarknessStart);
            previousDarkness = darkness;
            if (settings.DarknessResponseSeconds <= 0) darkness = target;
            else
            {
                double blend = 1 - Math.Exp(-dt / settings.DarknessResponseSeconds);
                darkness += (target - darkness) * blend;
            }
        }
    }

    internal FaithHudFrame Sample(float timeStacker, double currentFaith, int iconIndex, FaithHudSettings rawSettings)
    {
        var settings = rawSettings.Normalize();
        if (!settings.Enabled) return new FaithHudFrame(1, 1, 0);

        double t = Clamp01(float.IsNaN(timeStacker) || float.IsInfinity(timeStacker) ? 1 : timeStacker);
        double d = settings.DarknessEnabled ? previousDarkness + (darkness - previousDarkness) * t : 0;
        double phase = previousBlinkAngle + (blinkAngle - previousBlinkAngle) * t;
        double lowFaith = LowFaithFraction(currentFaith, settings.LowFaithThreshold);
        double u = settings.BlinkEnabled ? lowFaith : 0;
        double blinkGain = u <= 0 ? 1 : 1 - u * (1 - settings.BlinkMinimumGain) * (1 - Math.Cos(phase)) * .5;
        double darknessGain = 1 - (1 - settings.DarknessMinimumGain) * d;
        double elapsedAtDraw = previousElapsed + (elapsed - previousElapsed) * t;
        double iconPhase = UnitHash(identitySeed, (uint)iconIndex, 0x9e3779b9u) * Math.PI * 2;
        double rate = .9 + UnitHash(identitySeed, (uint)iconIndex, 0x85ebca6bu) * .2;
        double bobFraction = lowFaith > 0 ? Math.Max(2d / 3d, lowFaith) : 0;
        double offsetY = bobFraction * settings.DarknessBobPixels * Math.Sin(Math.PI * 2 * settings.DarknessBobHz * rate * elapsedAtDraw + iconPhase);
        return new FaithHudFrame(blinkGain * darknessGain, darknessGain, offsetY);
    }

    private static double LowFaithFraction(double faith, double threshold)
    {
        if (double.IsNaN(faith) || double.IsInfinity(faith)) return 0;
        return Clamp01((threshold - Math.Max(0, faith)) / threshold);
    }

    private static double DarkFraction(double darkness, double start)
        => Clamp01((darkness - start) / (1 - start));

    private static bool IsPositiveFinite(double value) => value > 0 && !double.IsNaN(value) && !double.IsInfinity(value);
    private static double Clamp01(double value) => Math.Max(0, Math.Min(1, value));

    private static double UnitHash(ulong seed, uint index, uint salt)
    {
        unchecked
        {
            ulong value = seed ^ ((ulong)index << 32) ^ salt;
            value += 0x9e3779b97f4a7c15UL;
            value = (value ^ (value >> 30)) * 0xbf58476d1ce4e5b9UL;
            value = (value ^ (value >> 27)) * 0x94d049bb133111ebUL;
            value ^= value >> 31;
            return (value >> 11) * (1.0 / 9007199254740992.0);
        }
    }
}
