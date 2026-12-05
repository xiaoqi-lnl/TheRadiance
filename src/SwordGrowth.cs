using System;

namespace TheRadiance;

internal readonly struct SwordGrowthProfile
{
    internal int ProjectileCount { get; }
    internal float Damage { get; }
    internal float Speed { get; }
    internal double CooldownSeconds { get; }
    internal float FanAngleRadians { get; }

    internal SwordGrowthProfile(int projectileCount, float damage, float speed, double cooldownSeconds, float fanAngleRadians)
    {
        ProjectileCount = projectileCount;
        Damage = damage;
        Speed = speed;
        CooldownSeconds = cooldownSeconds;
        FanAngleRadians = fanAngleRadians;
    }
}

internal static class SwordGrowth
{
    internal static SwordGrowthProfile ForTier(int tier, float baseDamage, float baseSpeed, double baseCooldown)
    {
        tier = Math.Max(1, Math.Min(DivineProgressionRules.MaximumKarma + 1, tier));
        double progress = (tier - 1) / (double)DivineProgressionRules.MaximumKarma;
        int count = tier >= 10 ? 3 : tier >= 5 ? 2 : 1;
        return new SwordGrowthProfile(count,
            tier >= 10 ? baseDamage : baseDamage * (1f + (tier - 1) / (float)DivineProgressionRules.MaximumKarma),
            baseSpeed + 10f * (float)progress,
            baseCooldown * (1d - 0.5d * progress),
            count == 1 ? 0f : 0.12f);
    }
}
