#nullable disable
using System;
using System.Reflection;

internal static class PlagueSeverityCases
{
    private static readonly BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    internal static readonly (string Name, Action Test)[] Cases = {
        ("A new plague state is light and uses the base DOT rate", () => {
            object state = NewState();
            Same("Light", Read(state, "Severity").ToString());
            Near(1, Number(Read(state, "DamageMultiplier")));
        }),
        ("A skill upgrade promotes light once to double-DOT heavy", () => {
            object state = NewState();
            MethodInfo promote = state.GetType().GetMethod("TryUpgradeToHeavy", Instance);
            if (promote == null) throw new Exception("PlagueState.TryUpgradeToHeavy is missing");
            True((bool)promote.Invoke(state, null));
            Same("Heavy", Read(state, "Severity").ToString());
            Near(2, Number(Read(state, "DamageMultiplier")));
            False((bool)promote.Invoke(state, null));
            Near(2, Number(Read(state, "DamageMultiplier")));
        }),
    };

    private static object NewState() => Activator.CreateInstance(typeof(TheRadiance.PlagueState), true)!;
    private static object Read(object value, string name)
    {
        PropertyInfo property = value.GetType().GetProperty(name, Instance);
        if (property == null) throw new Exception("PlagueState is missing " + name);
        return property.GetValue(value);
    }
    private static double Number(object value) => Convert.ToDouble(value);
    private static void Same(string expected, string actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void True(bool actual) { if (!actual) throw new Exception("expected true"); }
    private static void False(bool actual) { if (actual) throw new Exception("expected false"); }
    private static void Near(double expected, double actual) { if (Math.Abs(expected - actual) > 0.00001) throw new Exception($"expected {expected}, got {actual}"); }
}
