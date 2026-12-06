using System;
using System.Collections.Generic;
using System.Globalization;

namespace TheRadiance;

internal static class FaithCarryoverRules
{
    internal const decimal FirstCycleFaith = 10m;
    internal const decimal MinimumCarryover = 10m;
    internal const decimal MaximumCarryover = 40m;
    internal const decimal HibernationCost = 60m;
    private const decimal LegacyMinimumCarryover = 1m;

    private const string EntryPrefix = "THERADIANCE_FAITH_CARRYOVER_V1_SLOT_";
    private const string ValueSeparator = "<dpB>";

    internal static bool TryCalculateNextFaith(decimal exactFaith, out decimal nextFaith)
    {
        nextFaith = FirstCycleFaith;
        if (exactFaith < HibernationCost || exactFaith > 100m) return false;
        nextFaith = Math.Max(MinimumCarryover, exactFaith - HibernationCost);
        return true;
    }

    internal static string FormatEntry(int slot, decimal faith)
    {
        if (slot < 0) throw new ArgumentOutOfRangeException(nameof(slot));
        if (faith < MinimumCarryover || faith > MaximumCarryover)
            throw new ArgumentOutOfRangeException(nameof(faith));
        return EntryPrefix + slot.ToString(CultureInfo.InvariantCulture)
            + ValueSeparator + faith.ToString(CultureInfo.InvariantCulture);
    }

    internal static bool TryParseEntry(string entry, out int slot, out decimal faith)
    {
        slot = -1;
        faith = FirstCycleFaith;
        if (string.IsNullOrEmpty(entry) || !entry.StartsWith(EntryPrefix, StringComparison.Ordinal))
            return false;

        int separator = entry.IndexOf(ValueSeparator, EntryPrefix.Length, StringComparison.Ordinal);
        if (separator < 0 || entry.IndexOf(ValueSeparator, separator + ValueSeparator.Length, StringComparison.Ordinal) >= 0)
            return false;

        string slotText = entry.Substring(EntryPrefix.Length, separator - EntryPrefix.Length);
        string faithText = entry.Substring(separator + ValueSeparator.Length);
        if (!int.TryParse(slotText, NumberStyles.None, CultureInfo.InvariantCulture, out int parsedSlot)
            || parsedSlot < 0
            || !decimal.TryParse(faithText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal parsedFaith)
            || parsedFaith < LegacyMinimumCarryover
            || parsedFaith > MaximumCarryover)
            return false;

        slot = parsedSlot;
        faith = parsedFaith;
        return true;
    }

    internal static bool TryReadSlot(IEnumerable<string> entries, int requestedSlot, out decimal faith)
    {
        faith = FirstCycleFaith;
        if (entries == null || requestedSlot < 0) return false;

        bool found = false;
        foreach (string entry in entries)
        {
            if (!TryParseEntry(entry, out int slot, out decimal parsedFaith) || slot != requestedSlot)
                continue;
            faith = Math.Max(MinimumCarryover, parsedFaith);
            found = true;
        }
        return found;
    }

    internal static void WriteSlot(IList<string> entries, int slot, decimal faith)
    {
        if (entries == null) throw new ArgumentNullException(nameof(entries));
        string serialized = FormatEntry(slot, faith);
        string keyPrefix = EntryPrefix + slot.ToString(CultureInfo.InvariantCulture) + ValueSeparator;
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            string entry = entries[i];
            if (entry != null && entry.StartsWith(keyPrefix, StringComparison.Ordinal))
                entries.RemoveAt(i);
            else if (TryParseEntry(entry, out int existingSlot, out _) && existingSlot == slot)
                entries.RemoveAt(i);
        }
        entries.Add(serialized);
    }
}
