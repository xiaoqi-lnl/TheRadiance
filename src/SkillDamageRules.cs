using System;

namespace TheRadiance;

internal static class SkillDamageRules
{
    internal const float TierTenBaseDamage = 10_000_000f;

    internal static float ConfiguredAttackBase(Player player, float configuredBaseDamage) =>
        CurrentTier(player) >= 10 ? TierTenBaseDamage : configuredBaseDamage;

    private static int CurrentTier(Player player) =>
        DivineProgression.TryGetTier(player, out int tier)
            ? Math.Max(1, Math.Min(DivineProgressionRules.MaximumKarma + 1, tier))
            : 1;
}
