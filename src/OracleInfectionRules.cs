using System;
using System.Collections.Generic;
using System.Globalization;

namespace TheRadiance;

internal static class OracleInfectionSave
{
    private const string Prefix = "THERADIANCE_ORACLE_INFECTED_V1_";
    private const string Separator = "<mwB>";

    internal static string EntryPrefixFor(string speaker) =>
        string.IsNullOrEmpty(speaker) ? string.Empty : Prefix + speaker + Separator;

    internal static bool TryReadInfectedCycle(IList<string> entries, string speaker, out int infectedCycle)
    {
        infectedCycle = 0;
        if (entries == null || string.IsNullOrWhiteSpace(speaker)) return false;
        string prefix = EntryPrefixFor(speaker);
        for (int i = 0; i < entries.Count; i++)
        {
            string entry = entries[i];
            if (entry == null || !entry.StartsWith(prefix, StringComparison.Ordinal)) continue;
            string rawCycle = entry.Substring(prefix.Length);
            if (int.TryParse(rawCycle, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                infectedCycle = parsed;
                return true;
            }
        }
        return false;
    }

    internal static bool IsInfected(IList<string> entries, string speaker) =>
        TryReadInfectedCycle(entries, speaker, out _);

    internal static bool HasRoomOvergrowth(IList<string> entries, string speaker, int currentCycle) =>
        TryReadInfectedCycle(entries, speaker, out int infectedCycle) && currentCycle > infectedCycle;

    internal static bool MarkInfected(IList<string> entries, string speaker, int cycleNumber)
    {
        if (entries == null || string.IsNullOrWhiteSpace(speaker)) return false;
        if (IsInfected(entries, speaker)) return false;
        entries.Add(EntryPrefixFor(speaker) + cycleNumber.ToString(CultureInfo.InvariantCulture));
        return true;
    }
}

internal readonly struct OracleInfectionStepResult
{
    internal readonly int EnteredStage;
    internal readonly int HealedStage;
    internal readonly bool HealedNow;
    internal readonly bool CompletedNow;

    internal OracleInfectionStepResult(int enteredStage, int healedStage, bool healedNow, bool completedNow)
    {
        EnteredStage = enteredStage;
        HealedStage = healedStage;
        HealedNow = healedNow;
        CompletedNow = completedNow;
    }
}

internal sealed class OracleInfectionProgress
{
    internal const int MaxStages = 3;
    private double stageProgress;
    private double healProgress;

    internal int StageCount { get; private set; }
    internal float StageProgress => (float)stageProgress;
    internal float HealProgress => (float)healProgress;
    internal bool IsComplete => StageCount >= MaxStages;

    internal OracleInfectionStepResult Step(float dt, bool frozen, bool eligible, bool meditatingInRange,
        float stageSeconds, float healSeconds)
    {
        if (frozen || dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt))
            return default;

        if (StageCount >= MaxStages)
            return default;

        if (!eligible && StageCount == 0 && stageProgress <= 0d)
            return default;

        if (eligible && meditatingInRange)
        {
            healProgress = 0d;
            double step = dt / (double)Math.Max(0.1f, stageSeconds);
            stageProgress += step;
            if (stageProgress >= 1d - 1e-9d)
            {
                StageCount++;
                stageProgress = 0d;
                bool completedNow = StageCount >= MaxStages;
                if (completedNow) StageCount = MaxStages;
                return new OracleInfectionStepResult(StageCount, 0, false, completedNow);
            }
            return default;
        }

        if (stageProgress > 0d)
        {
            double regress = dt / (double)Math.Max(0.1f, healSeconds);
            stageProgress = Math.Max(0d, stageProgress - regress);
            if (stageProgress <= 1e-12d) stageProgress = 0d;
            return default;
        }

        if (StageCount > 0)
        {
            healProgress += dt / (double)Math.Max(0.1f, healSeconds);
            if (healProgress >= 1d - 1e-9d)
            {
                StageCount--;
                healProgress = 0d;
                return new OracleInfectionStepResult(0, StageCount, true, false);
            }
        }

        return default;
    }
}

internal static class OracleInfectionRules
{
    internal static double PassiveFaithDelta(float dt, bool active, bool infectedRoom, float ratePerSecond)
    {
        if (!active || !infectedRoom || dt <= 0f || ratePerSecond <= 0f) return 0d;
        if (float.IsNaN(dt) || float.IsInfinity(dt) || float.IsNaN(ratePerSecond) || float.IsInfinity(ratePerSecond))
            return 0d;
        return (double)ratePerSecond * dt;
    }
}
