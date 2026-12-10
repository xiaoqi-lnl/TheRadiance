namespace TheRadiance;

internal static class OrbWallWindowRules
{
    internal const int SimulationTicksPerSecond = 40;

    internal static int TicksForTier(int tier) => tier >= 10 ? 6 * SimulationTicksPerSecond
        : tier >= 7 ? 4 * SimulationTicksPerSecond
        : 2 * SimulationTicksPerSecond;
}

internal readonly struct OrbConfigDefaults
{
    internal double CooldownSeconds { get; }
    internal float SpeedPerTick { get; }
    internal double LifetimeSeconds { get; }
    internal int MigrationVersion { get; }

    internal OrbConfigDefaults(double cooldownSeconds, float speedPerTick, double lifetimeSeconds, int migrationVersion)
    {
        CooldownSeconds = cooldownSeconds;
        SpeedPerTick = speedPerTick;
        LifetimeSeconds = lifetimeSeconds;
        MigrationVersion = migrationVersion;
    }
}

internal static class OrbConfigMigration
{
    internal const int CurrentVersion = 2;
    internal const double DefaultLifetimeSeconds = 8d;

    internal static OrbConfigDefaults Migrate(int version, double cooldownSeconds, float speedPerTick, double lifetimeSeconds)
    {
        if (version < 1)
        {
            if (cooldownSeconds == 1.5d) cooldownSeconds = 1d;
            if (speedPerTick == 12f) speedPerTick = 14.4f;
            version = 1;
        }
        if (version < 2)
        {
            if (lifetimeSeconds == 4d) lifetimeSeconds = DefaultLifetimeSeconds;
            version = 2;
        }
        return new OrbConfigDefaults(cooldownSeconds, speedPerTick, lifetimeSeconds, version);
    }
}
