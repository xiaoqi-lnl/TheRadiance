using System;

namespace TheRadiance;

internal static class DivineProgressionRules
{
    internal const int MaximumKarma = 9;
    internal static int TierFromKarma(int karma) => ClampKarma(karma) + 1;

    internal static int AfterSession(int karma, bool survived, bool successfulHibernation)
    {
        karma = ClampKarma(karma);
        return survived ? Math.Min(MaximumKarma, karma + (successfulHibernation ? 1 : 0)) : Math.Max(0, karma - 1);
    }

    // The old cap controls future growth only; migration never resets a valid saved rank.
    internal static int MigrateKarma(int karma, int oldCap) => ClampKarma(karma);
    internal static int PrepareSurvivalKarmaForVanillaIncrement(int karma, bool successfulHibernation)
    {
        karma = ClampKarma(karma);
        return successfulHibernation ? Math.Min(MaximumKarma - 1, karma) : karma - 1;
    }
    internal static int PrepareDeathKarmaForSerialization(int settledKarma, bool reinforcedKarma)
    {
        settledKarma = ClampKarma(settledKarma);
        return reinforcedKarma ? settledKarma : settledKarma + 1;
    }
internal static int PreserveKarmaAcrossStoryRestore(int currentKarma, int nativeRestoredKarma) => ClampKarma(currentKarma);
    internal static int ClampKarma(int karma) => Math.Max(0, Math.Min(MaximumKarma, karma));
    internal static int AdjustKarma(int currentKarma, int delta) => ClampKarma(ClampKarma(currentKarma) + delta);
}

internal sealed class ProgressionSessionGuard
{
    private bool hasBegun;
    internal bool TryBegin()
    {
        if (hasBegun) return false;
        hasBegun = true;
        return true;
    }
}

internal static class DivineProgressionSettlement
{
    internal static void ApplySessionEnd(ref int karma, ref int karmaCap, bool reinforcedKarma,
        bool survived, bool shelterClosed, bool malnourished, Action nativeSessionEnd)
    {
        int current = DivineProgressionRules.MigrateKarma(karma, karmaCap);
        karma = current;
        karmaCap = DivineProgressionRules.MaximumKarma;
        bool successfulHibernation = survived && shelterClosed && !malnourished;
        if (survived && !malnourished)
            karma = DivineProgressionRules.PrepareSurvivalKarmaForVanillaIncrement(current, successfulHibernation);
        try { nativeSessionEnd(); }
        finally
        {
            karma = DivineProgressionRules.ClampKarma(karma);
            karmaCap = DivineProgressionRules.MaximumKarma;
        }
    }
    internal static string SerializePreservedStoryRank(ref int karma, ref int karmaCap, int currentRank, Func<string> nativeSave)
    {
        int nativeValue = karma;
        karma = DivineProgressionRules.PreserveKarmaAcrossStoryRestore(currentRank, nativeValue);
        karmaCap = DivineProgressionRules.MaximumKarma;
        try { return nativeSave(); }
        finally { karma = nativeValue; }
    }
}
