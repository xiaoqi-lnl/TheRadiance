using System;
using System.Reflection;

internal static class SwordGrowthCases
{
    private static readonly BindingFlags StaticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly BindingFlags InstancePublic = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Type? GrowthType = typeof(SwordGrowthCases).Assembly.GetType("TheRadiance.SwordGrowth", false);

    internal static readonly (string Name, Action Test)[] Cases = {
        ("Tier one sword growth preserves configured base", () => Check(1, 12f, 20f, 0.4, 1, 12f, 20f, 0.4)),
        ("Tier five sword growth restores configured damage growth", () => Check(5, 12f, 20f, 0.4, 2, 12f * (1f + 4f / 9f), 20f + 40f / 9f, 0.4 * 7f / 9f)),
        ("Tier nine sword damage reaches the original pre-tier-ten growth", () => Check(9, 13f, 20f, 0.4, 2, 13f * (1f + 8f / 9f), 20f + 80f / 9f, 0.4 * 5f / 9f)),
        ("Tier ten sword growth preserves the tier-ten damage override", () => Check(10, 12f, 20f, 0.4, 3, 12f, 30f, 0.2)),
        ("Sword growth clamps invalid tiers without overwriting user bases", () => {
            Check(0, 15f, 20f, 0.7, 1, 15f, 20f, 0.7);
            Check(99, 15f, 20f, 0.7, 3, 15f, 30f, 0.35);
        }),
    };

    private static void Check(int tier, float baseDamage, float baseSpeed, double baseCooldown,
        int count, double damage, double speed, double cooldown)
    {
        if (GrowthType == null) throw new Exception("SwordGrowth type is missing");
        MethodInfo? factory = GrowthType.GetMethod("ForTier", StaticPrivate);
        if (factory == null) throw new Exception("SwordGrowth.ForTier is missing");
        object profile = factory.Invoke(null, new object[] { tier, baseDamage, baseSpeed, baseCooldown })
            ?? throw new Exception("SwordGrowth.ForTier returned null");
        Equal(count, Convert.ToInt32(Number(profile, "ProjectileCount")));
        Near(damage, Number(profile, "Damage"));
        Near(speed, Number(profile, "Speed"));
        Near(cooldown, Number(profile, "CooldownSeconds"));
        if (count > 1 && Number(profile, "FanAngleRadians") <= 0) throw new Exception("multi-sword fan is not separated");
    }

    private static double Number(object value, string property)
    {
        PropertyInfo? info = value.GetType().GetProperty(property, InstancePublic);
        if (info == null) throw new Exception("Sword growth profile is missing " + property);
        return Convert.ToDouble(info.GetValue(value));
    }

    private static void Equal(int expected, int actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Near(double expected, double actual) { if (Math.Abs(expected - actual) > 0.00001) throw new Exception($"expected {expected}, got {actual}"); }
}
