using System;

namespace TheRadiance;

internal readonly struct PlagueRewardSnapshot
{
    internal readonly PlagueState.InfectionSeverity Severity;
    internal readonly double Multiplier;

    internal PlagueRewardSnapshot(PlagueState.InfectionSeverity severity)
    {
        Severity = severity;
        Multiplier = severity == PlagueState.InfectionSeverity.Heavy ? 1.5d : 1d;
    }
}

internal static class PlagueRewardRules
{
    internal const double DefaultCoefficient = 5d;
    internal const double DefaultCap = 30d;
    internal const double StandardDamageUnit = 1d;

    internal static PlagueRewardSnapshot Snapshot(PlagueState.InfectionSeverity severity) =>
        new PlagueRewardSnapshot(severity);

    internal static double BaseDeathReward(double endurance, double coefficient, double cap)
    {
        double h = IsFinite(endurance) && endurance > 0d ? endurance : StandardDamageUnit;
        double scale = IsFinite(coefficient) && coefficient > 0d ? coefficient : DefaultCoefficient;
        double maximum = IsFinite(cap) && cap >= 1d ? cap : DefaultCap;
        double rounded = Math.Round(scale * Math.Log(1d + h / StandardDamageUnit, 2d),
            MidpointRounding.AwayFromZero);
        return Math.Max(1d, Math.Min(maximum, rounded));
    }

    // Apply exactly once, after base rounding/capping. Heavy results intentionally may exceed the base cap.
    internal static double Apply(double amount, PlagueRewardSnapshot snapshot) => amount * snapshot.Multiplier;

    private static bool IsFinite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
}
