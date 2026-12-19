using System;
namespace TheRadiance;

internal sealed class PlagueState
{
    internal enum InfectionSeverity { Light, Heavy }
    internal InfectionSeverity Severity { get; private set; } = InfectionSeverity.Light;
    internal float DamageMultiplier => Severity == InfectionSeverity.Heavy ? 2f : 1f;
    internal bool TryUpgradeToHeavy()
    {
        if (Severity == InfectionSeverity.Heavy) return false;
        Severity = InfectionSeverity.Heavy;
        return true;
    }

    internal decimal HeavyWindowRemaining { get; private set; }
    private bool heavyWindowStarted;

    // Severity registration may precede a skill's native hit; recovery begins only once it survives.
    internal bool TryStartHeavyWindow()
    {
        if (Severity != InfectionSeverity.Heavy || heavyWindowStarted || deathHandled) return false;
        heavyWindowStarted = true;
        HeavyWindowRemaining = 8m;
        elapsed = 0m;
        return true;
    }

    private decimal elapsed;
    private bool deathHandled;
    private double statelessDamage;

    internal int Advance(double seconds, bool active, bool realized) =>
        Advance(seconds, active, realized, out _);

    internal int Advance(double seconds, bool active, bool realized, out int protectedFaithTicks)
    {
        protectedFaithTicks = 0;
        if (!active || !realized || deathHandled) return 0;
        if (HeavyWindowRemaining > 0m)
        {
            // Pay at 7, 6, ... 0 seconds remaining, including the last protected frame.
            decimal before = HeavyWindowRemaining;
            HeavyWindowRemaining = Math.Max(0m, before - (decimal)seconds);
            protectedFaithTicks = (int)(Math.Ceiling(before) - Math.Ceiling(HeavyWindowRemaining));
            elapsed = 0m;
            return 0; // The entire expiration step is protected; no partial/catch-up pulse.
        }
        elapsed += (decimal)seconds;
        int pulses = (int)Math.Floor(elapsed);
        elapsed -= pulses;
        return pulses;
    }

    internal bool TryHandleDeath()
    {
        if (deathHandled) return false;
        deathHandled = true;
        return true;
    }

    internal double AccumulateStatelessDamage(double damage) => statelessDamage += damage;
}

internal static class PlagueRules
{
    internal static bool CanSettleDeath(bool realized, bool activeRoom) => realized && activeRoom;
    internal static bool ShowMotes(bool livingSource, bool sameRoom) => livingSource && sameRoom;
    internal static bool CanInfect(bool player, bool dead) => !player && !dead;
    internal static bool RageTarget(bool radiance, bool sameCreature, bool dead) => !radiance && !sameCreature && !dead;
    internal static bool RageTarget(bool radiance, bool protectedFamiliar, bool sameCreature, bool dead) =>
        !radiance && !protectedFamiliar && !sameCreature && !dead;
}
