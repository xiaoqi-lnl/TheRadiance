using System;

namespace TheRadiance;

internal static class PlagueHealthPolicy
{
    internal const double DefaultEndurance = 1d;
    // Match HealthState's native float boundary, including exactly 0.60f.
    internal const float HeavyHealthFloor = 0.60f;

    internal static void RestoreHeavyHealthFloor(Creature creature)
    {
        if (creature != null && !creature.dead && creature.State.alive &&
            creature.State is HealthState health && !float.IsNaN(health.health) && !float.IsInfinity(health.health))
            health.health = Math.Max(health.health, HeavyHealthFloor);
    }
    private const double FullHealthMarker = 1d;

    // HealthState.health is a normalized current fraction, not cross-species HP.
    // The native CreatureTemplate.baseDamageResistance is the template's health/damage-endurance
    // stat; multiplying it by the full normalized marker (1) gives the stable standard-damage proxy.
    // Per-damage-type resistance matrices and species-specific armor/body-part rules are not included.
    internal static double CaptureStandardDamageEndurance(Creature creature)
    {
        if (creature?.abstractCreature?.state is not HealthState) return DefaultEndurance;

        CreatureTemplate template = creature.Template;
        double resistance = template == null ? 0d : template.baseDamageResistance;
        if (double.IsNaN(resistance) || double.IsInfinity(resistance) || resistance <= 0d)
            return DefaultEndurance;

        return FullHealthMarker * resistance;
    }

    // C may use this normalized current-health ratio for its own threshold window.
    // This is deliberately separate from CaptureStandardDamageEndurance.
    internal static bool TryGetHealthFraction(Creature creature, out double fraction)
    {
        if (creature?.abstractCreature?.state is HealthState health
            && !float.IsNaN(health.health) && !float.IsInfinity(health.health))
        {
            fraction = Math.Max(0d, Math.Min(1d, health.health));
            return true;
        }

        fraction = 0d;
        return false;
    }
}
