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

    private decimal elapsed;
    private bool deathHandled;
    private double statelessDamage;

    internal int Advance(double seconds, bool active, bool realized)
    {
        if (!active || !realized || deathHandled) return 0;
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
}
