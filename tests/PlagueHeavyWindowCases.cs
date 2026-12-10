using System;
using System.Reflection;
using TheRadiance;

internal static class PlagueHeavyWindowCases
{
    internal static readonly (string Name, Action Test)[] Cases = {
        ("C plague state clock: one transition, 320 valid steps, frozen time and fresh pulse phase", () => {
            var s = new PlagueState();
            s.Advance(0.975, true, true);
            if (!s.TryUpgradeToHeavy()) throw new Exception("first promotion rejected");
            MethodInfo start = typeof(PlagueState).GetMethod("TryStartHeavyWindow", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new Exception("missing one-time heavy window");
            if (!(bool)start.Invoke(s, null)!) throw new Exception("first window rejected");
            if ((bool)start.Invoke(s, null)!) throw new Exception("window refreshed");
            for (int i = 0; i < 319; i++) {
                if (s.Advance(0.025, true, true) != 0) throw new Exception("DOT inside window");
            }
            for (int i = 0; i < 3; i++) {
                s.Advance(100, false, true); s.Advance(100, true, false);
            }
            if (s.Advance(0.025, true, true) != 0) throw new Exception("DOT on expiration step");
            for (int i = 0; i < 39; i++)
                if (s.Advance(0.025, true, true) != 0) throw new Exception("pulse phase was not reset");
            if (s.Advance(0.025, true, true) != 1) throw new Exception("missing first heavy pulse");
            if (s.TryUpgradeToHeavy() || (bool)start.Invoke(s, null)!) throw new Exception("second transition");
            s.TryHandleDeath();
            if (s.Advance(10, true, true) != 0) throw new Exception("dead state advanced");
        }),
    };
}
