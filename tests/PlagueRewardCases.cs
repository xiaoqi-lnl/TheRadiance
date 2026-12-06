using System;
using TheRadiance;

internal static class PlagueRewardCases
{
    internal static readonly (string Name, Action Test)[] Cases = {
        ("Logarithmic death reward matches the six specified endurance examples", () => {
            Near(2, PlagueRewardRules.BaseDeathReward(0.25, 5, 30));
            Near(5, PlagueRewardRules.BaseDeathReward(1, 5, 30));
            Near(8, PlagueRewardRules.BaseDeathReward(2, 5, 30));
            Near(13, PlagueRewardRules.BaseDeathReward(5, 5, 30));
            Near(17, PlagueRewardRules.BaseDeathReward(10, 5, 30));
            Near(30, PlagueRewardRules.BaseDeathReward(100, 5, 30));
        }),
        ("Death reward uses configurable coefficient and cap with a minimum of one", () => {
            Near(10, PlagueRewardRules.BaseDeathReward(1, 10, 30));
            Near(12, PlagueRewardRules.BaseDeathReward(100, 5, 12));
            Near(1, PlagueRewardRules.BaseDeathReward(0.0001, 5, 30));
        }),
        ("Heavy multiplier is applied once after base rounding and cap", () => {
            var light = PlagueRewardRules.Snapshot(PlagueState.InfectionSeverity.Light);
            var heavy = PlagueRewardRules.Snapshot(PlagueState.InfectionSeverity.Heavy);
            Near(1, PlagueRewardRules.Apply(1, light));
            Near(1.5, PlagueRewardRules.Apply(1, heavy));
            Near(7.5, PlagueRewardRules.Apply(PlagueRewardRules.BaseDeathReward(1, 5, 30), heavy));
            Near(45, PlagueRewardRules.Apply(PlagueRewardRules.BaseDeathReward(100, 5, 30), heavy));
        }),
        ("Full faith does not bank overflow and depleted faith cannot recover", () => {
            var full = new FaithState(100, 0);
            Near(0, full.Recover(45));
            var empty = new FaithState(0, 0);
            Near(0, empty.Recover(5));
        })
    };

    private static void Near(double expected, double actual)
    {
        if (Math.Abs(expected - actual) > 0.00001)
            throw new Exception($"expected {expected}, got {actual}");
    }
}
