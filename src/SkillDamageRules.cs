using System;

namespace TheRadiance;

internal static class SkillDamageRules
{
    internal const float TierTenBaseDamage = 10_000_000f;

    internal static float ConfiguredAttackBase(Player player, float configuredBaseDamage) =>
        CurrentTier(player) >= 10 ? TierTenBaseDamage : configuredBaseDamage;

    internal static float FlyingSwordDamage(int tier, float configuredBaseDamage)
    {
        tier = Math.Max(1, Math.Min(DivineProgressionRules.MaximumKarma + 1, tier));
        if (tier >= 10) return configuredBaseDamage;
        float progress = (tier - 1) / (float)DivineProgressionRules.MaximumKarma;
        return configuredBaseDamage * (1f + progress);
    }

    private static int CurrentTier(Player player) =>
        DivineProgression.TryGetTier(player, out int tier)
            ? Math.Max(1, Math.Min(DivineProgressionRules.MaximumKarma + 1, tier))
            : 1;
}
