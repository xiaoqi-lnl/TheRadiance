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
    internal int MigrationVersion { get; }

    internal OrbConfigDefaults(double cooldownSeconds, float speedPerTick, int migrationVersion)
    {
        CooldownSeconds = cooldownSeconds;
        SpeedPerTick = speedPerTick;
        MigrationVersion = migrationVersion;
    }
}

internal static class OrbConfigMigration
{
    internal const int CurrentVersion = 1;

    internal static OrbConfigDefaults Migrate(int version, double cooldownSeconds, float speedPerTick)
    {
        if (version >= CurrentVersion) return new OrbConfigDefaults(cooldownSeconds, speedPerTick, version);
        if (cooldownSeconds == 1.5d) cooldownSeconds = 1d;
        if (speedPerTick == 12f) speedPerTick = 14.4f;
        return new OrbConfigDefaults(cooldownSeconds, speedPerTick, CurrentVersion);
    }
}
