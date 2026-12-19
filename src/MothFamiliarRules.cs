using System;
using System.Collections.Generic;
using System.Globalization;

namespace TheRadiance;

internal sealed class MothFamiliarData
{
    internal List<int> LivingAges { get; } = new();
    internal int LivingCount
    {
        get => LivingAges.Count;
        set
        {
            int target = Math.Max(0, Math.Min(MothFamiliarRules.MaxTotalFamiliars, value));
            while (LivingAges.Count < target) LivingAges.Add(0);
            while (LivingAges.Count > target) LivingAges.RemoveAt(LivingAges.Count - 1);
        }
    }
    internal List<int> EggCycles { get; } = new();
    internal decimal InvestedFaith { get; set; }
    internal int TotalCount => LivingCount + EggCycles.Count;

    internal int ReadyEggCount
    {
        get
        {
            int ready = 0;
            for (int i = 0; i < EggCycles.Count; i++)
                if (EggCycles[i] >= MothFamiliarRules.RequiredIncubationCycles)
                    ready++;
            return ready;
        }
    }

    internal MothFamiliarData Clone()
    {
        var copy = new MothFamiliarData { InvestedFaith = InvestedFaith };
        for (int i = 0; i < LivingAges.Count; i++)
            copy.LivingAges.Add(LivingAges[i]);
        for (int i = 0; i < EggCycles.Count; i++)
            copy.EggCycles.Add(EggCycles[i]);
        return copy;
    }
}

internal readonly struct MothHibernationResult
{
    internal readonly int HatchedCount;
    internal readonly decimal PostHatchFaithForCarryover;
    internal readonly int LivingCount;
    internal readonly int RemainingEggCount;

    internal MothHibernationResult(int hatchedCount, decimal postHatchFaithForCarryover, int livingCount, int remainingEggCount)
    {
        HatchedCount = hatchedCount;
        PostHatchFaithForCarryover = postHatchFaithForCarryover;
        LivingCount = livingCount;
        RemainingEggCount = remainingEggCount;
    }
}

internal static class MothFamiliarRules
{
    internal const int MaxTotalFamiliars = 5;
    internal const int RequiredIncubationCycles = 3;
    internal const int RequiredGrowthCycles = 5;
    internal const float BabyHealth = 2.0f;
    internal const float AdultHealth = 6.0f;
    internal const decimal DefaultEggFaithSegment = 25m;
    internal const float DefaultSpawnChance = 0.02f;
    internal const float DefaultAlertRadius = 360f;
    internal const float DefaultFollowLeashRadius = 300f;
    internal const float DefaultFollowReleaseRadius = 200f;
    internal const int TeleportRoomDistanceThreshold = 2;
    internal const float DefaultSummonMeditationSeconds = 1.0f;
    internal const float SummonSkipDistance = 110f;

    internal static float ComputeBabyness(int ageCycles)
    {
        float progress = ageCycles <= 0 ? 0f : Math.Min(1f, ageCycles / (float)RequiredGrowthCycles);
        return 1f - progress;
    }

    internal static float ComputeGrowthScale(int ageCycles) =>
        1f - ComputeBabyness(ageCycles) * 0.6f;

    internal static float ComputeFamiliarHealth(int ageCycles)
    {
        float progress = ageCycles <= 0 ? 0f : Math.Min(1f, ageCycles / (float)RequiredGrowthCycles);
        return BabyHealth + (AdultHealth - BabyHealth) * progress;
    }

    internal static bool IsAdultFamiliar(int ageCycles) => ageCycles >= RequiredGrowthCycles;

    internal static bool IsAllowedRegion(string regionName)
    {
        if (string.IsNullOrWhiteSpace(regionName)) return false;
        string trimmed = regionName.Trim();
        return string.Equals(trimmed, "SI", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "CC", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "UW", StringComparison.OrdinalIgnoreCase);
    }

    internal static float DeterministicRoll(int cycleNumber, string roomName)
    {
        const uint offsetBasis = 2166136261u;
        const uint prime = 16777619u;
        uint hash = offsetBasis;
        string normalized = (roomName ?? string.Empty).ToUpperInvariant();
        for (int i = 0; i < normalized.Length; i++)
        {
            char c = normalized[i];
            hash ^= (byte)(c & 0xFF);
            hash *= prime;
            hash ^= (byte)(c >> 8);
            hash *= prime;
        }
        hash ^= (byte)':';
        hash *= prime;
        unchecked
        {
            uint cyc = (uint)cycleNumber;
            hash ^= cyc & 0xFFu;
            hash *= prime;
            hash ^= (cyc >> 8) & 0xFFu;
            hash *= prime;
            hash ^= (cyc >> 16) & 0xFFu;
            hash *= prime;
            hash ^= (cyc >> 24) & 0xFFu;
            hash *= prime;
        }
        hash ^= hash >> 16;
        hash *= 0x85ebca6bu;
        hash ^= hash >> 13;
        hash *= 0xc2b2ae35u;
        hash ^= hash >> 16;
        return (hash >> 8) / 16777216f;
    }

    internal static bool ShouldSpawnEggInRoom(string regionName, string roomName, bool isShelter, bool isGate,
        int cycleNumber, float spawnChance, int livingCount, int eggCount, bool alreadyCollectedThisCycle)
        => ShouldSpawnEggInRoom(regionName, roomName, isShelter, isGate, false,
            cycleNumber, spawnChance, livingCount, eggCount, alreadyCollectedThisCycle);

    internal static bool ShouldSpawnEggInRoom(string regionName, string roomName, bool isShelter, bool isGate,
        bool isOffScreenDen, int cycleNumber, float spawnChance, int livingCount, int eggCount,
        bool alreadyCollectedThisCycle)
    {
        if (!IsAllowedRegion(regionName)) return false;
        if (string.IsNullOrWhiteSpace(roomName)) return false;
        if (isShelter || isGate || isOffScreenDen) return false;
        if (roomName.IndexOf("OFFSCREEN", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        if (alreadyCollectedThisCycle) return false;
        if (livingCount < 0) livingCount = 0;
        if (eggCount < 0) eggCount = 0;
        if (livingCount + eggCount >= MaxTotalFamiliars) return false;
        if (float.IsNaN(spawnChance) || spawnChance <= 0f) return false;
        if (spawnChance >= 1f) return true;
        return DeterministicRoll(cycleNumber, roomName) < spawnChance;
    }

    internal static MothHibernationResult SettleHibernation(MothFamiliarData data, decimal preCarryoverFaith,
        decimal eggFaithCost = DefaultEggFaithSegment)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        decimal cost = eggFaithCost < 0m ? 0m : eggFaithCost;
        decimal remainingFaith = preCarryoverFaith < 0m ? 0m : preCarryoverFaith;

        while (data.LivingAges.Count > MaxTotalFamiliars)
            data.LivingAges.RemoveAt(data.LivingAges.Count - 1);
        for (int i = 0; i < data.LivingAges.Count; i++)
            data.LivingAges[i] = Math.Max(0, data.LivingAges[i]) + 1;

        decimal totalRequired = data.EggCycles.Count * cost;
        if (data.InvestedFaith < 0m) data.InvestedFaith = 0m;
        if (data.InvestedFaith > totalRequired) data.InvestedFaith = totalRequired;

        if (remainingFaith > 100m)
        {
            decimal extra = Math.Min(remainingFaith - 100m, Math.Max(0m, totalRequired - data.InvestedFaith));
            data.InvestedFaith += extra;
            remainingFaith -= extra;
        }

        for (int i = 0; i < data.EggCycles.Count; i++)
            data.EggCycles[i] = Math.Max(0, data.EggCycles[i]) + 1;

        int hatchedCount = 0;
        int index = 0;
        while (index < data.EggCycles.Count)
        {
            int cycles = data.EggCycles[index];
            if (cycles >= RequiredIncubationCycles
                && data.LivingAges.Count < MaxTotalFamiliars
                && data.InvestedFaith >= cost)
            {
                data.EggCycles.RemoveAt(index);
                data.LivingAges.Add(0);
                data.InvestedFaith -= cost;
                hatchedCount++;
            }
            else
            {
                index++;
            }
        }

        decimal remainingRequired = data.EggCycles.Count * cost;
        if (data.InvestedFaith < 0m || data.EggCycles.Count == 0)
            data.InvestedFaith = 0m;
        else if (data.InvestedFaith > remainingRequired)
            data.InvestedFaith = remainingRequired;

        decimal carryoverFaith = Math.Min(100m, remainingFaith);
        return new MothHibernationResult(hatchedCount, carryoverFaith, data.LivingCount, data.EggCycles.Count);
    }

    internal static bool ShouldSkipFriendlyCollision(
        bool firstIsRadiance,
        bool firstIsFamiliar,
        bool secondIsRadiance,
        bool secondIsFamiliar)
    {
        if (firstIsFamiliar && secondIsFamiliar) return true;
        if (firstIsFamiliar && secondIsRadiance) return true;
        if (secondIsFamiliar && firstIsRadiance) return true;
        return false;
    }

    internal static bool ShouldReturnToOwner(
        bool currentlyReturning,
        float distanceToOwner,
        float leashRadius = DefaultFollowLeashRadius,
        float releaseRadius = DefaultFollowReleaseRadius)
    {
        if (float.IsNaN(distanceToOwner) || distanceToOwner < 0f) return false;
        float leash = Math.Max(40f, leashRadius);
        float release = Math.Max(0f, Math.Min(releaseRadius, leash));
        if (currentlyReturning) return distanceToOwner > release;
        return distanceToOwner > leash;
    }

    internal static int ComputeRoomDistance(
        int fromRoom,
        int toRoom,
        Func<int, int[]> getConnections,
        int maxDepth = TeleportRoomDistanceThreshold)
    {
        if (fromRoom == toRoom) return 0;
        if (getConnections == null || maxDepth <= 0) return int.MaxValue;

        var visited = new HashSet<int> { fromRoom };
        var queue = new Queue<(int Room, int Depth)>();
        queue.Enqueue((fromRoom, 0));

        while (queue.Count > 0)
        {
            (int room, int depth) = queue.Dequeue();
            if (depth >= maxDepth) continue;

            int[] connections = getConnections(room);
            if (connections == null) continue;

            int nextDepth = depth + 1;
            for (int i = 0; i < connections.Length; i++)
            {
                int next = connections[i];
                if (next < 0) continue;
                if (next == toRoom) return nextDepth;
                if (visited.Add(next))
                    queue.Enqueue((next, nextDepth));
            }
        }

        return int.MaxValue;
    }

    internal static bool ShouldTeleportAcrossRooms(
        bool sameWorld,
        int roomDistance,
        int threshold = TeleportRoomDistanceThreshold)
    {
        if (!sameWorld) return true;
        int minHops = Math.Max(1, threshold);
        return roomDistance >= minHops;
    }

    internal static bool AdvanceMeditationSummon(
        ref float holdSeconds,
        ref bool summonedThisHold,
        bool isMeditating,
        float dtSeconds,
        float requiredSeconds = DefaultSummonMeditationSeconds)
    {
        if (!isMeditating)
        {
            holdSeconds = 0f;
            summonedThisHold = false;
            return false;
        }
        if (summonedThisHold || dtSeconds <= 0f || float.IsNaN(dtSeconds))
            return false;
        float threshold = Math.Max(0.1f, requiredSeconds);
        holdSeconds += dtSeconds;
        if (holdSeconds + 1e-5f >= threshold)
        {
            summonedThisHold = true;
            return true;
        }
        return false;
    }
}

internal static class MothFamiliarSave
{
    internal const string EntryPrefix = "THERADIANCE_MOTH_FAMILIARS_V1<mwB>";

    internal static bool CanAddEgg(MothFamiliarData data) =>
        data != null && Math.Max(0, data.LivingCount) + data.EggCycles.Count < MothFamiliarRules.MaxTotalFamiliars;

    internal static string FormatEntry(MothFamiliarData data)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        int living = Math.Max(0, Math.Min(MothFamiliarRules.MaxTotalFamiliars, data.LivingCount));
        int capacity = Math.Max(0, MothFamiliarRules.MaxTotalFamiliars - living);
        int eggCount = Math.Min(capacity, data.EggCycles.Count);
        decimal invested = data.InvestedFaith < 0m
            ? 0m
            : Math.Round(data.InvestedFaith, 2, MidpointRounding.AwayFromZero);
        if (eggCount == 0) invested = 0m;

        string eggsPart;
        if (eggCount == 0)
        {
            eggsPart = string.Empty;
        }
        else
        {
            var parts = new string[eggCount];
            for (int i = 0; i < eggCount; i++)
                parts[i] = Math.Max(0, data.EggCycles[i]).ToString(CultureInfo.InvariantCulture);
            eggsPart = string.Join(",", parts);
        }

        string baseEntry = EntryPrefix + living.ToString(CultureInfo.InvariantCulture) + "|" + eggsPart;

        bool hasPositiveAge = false;
        for (int i = 0; i < living; i++)
        {
            if (data.LivingAges[i] > 0)
            {
                hasPositiveAge = true;
                break;
            }
        }

        if (hasPositiveAge)
        {
            string investedText = invested <= 0m ? "0" : invested.ToString("0.##", CultureInfo.InvariantCulture);
            var ageParts = new string[living];
            for (int i = 0; i < living; i++)
                ageParts[i] = Math.Max(0, data.LivingAges[i]).ToString(CultureInfo.InvariantCulture);
            return baseEntry + "|" + investedText + "|" + string.Join(",", ageParts);
        }

        if (invested <= 0m) return baseEntry;
        return baseEntry + "|" + invested.ToString("0.##", CultureInfo.InvariantCulture);
    }

    internal static bool TryParseEntry(string entry, out MothFamiliarData data)
    {
        data = null;
        if (string.IsNullOrEmpty(entry) || !entry.StartsWith(EntryPrefix, StringComparison.Ordinal))
            return false;

        string payload = entry.Substring(EntryPrefix.Length);
        string[] segments = payload.Split('|');
        if (segments.Length < 2 || segments.Length > 4)
            return false;

        if (!int.TryParse(segments[0], NumberStyles.None, CultureInfo.InvariantCulture, out int living)
            || living < 0 || living > MothFamiliarRules.MaxTotalFamiliars)
            return false;

        var parsed = new MothFamiliarData();
        string eggsText = segments[1];
        if (eggsText.Length > 0)
        {
            string[] tokens = eggsText.Split(',');
            int maxEggs = MothFamiliarRules.MaxTotalFamiliars - living;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!int.TryParse(tokens[i], NumberStyles.None, CultureInfo.InvariantCulture, out int cycles) || cycles < 0)
                    return false;
                if (parsed.EggCycles.Count < maxEggs)
                    parsed.EggCycles.Add(cycles);
            }
        }

        if (segments.Length >= 3)
        {
            if (segments[2].Length == 0
                || !decimal.TryParse(segments[2], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal invested)
                || invested < 0m)
                return false;
            parsed.InvestedFaith = parsed.EggCycles.Count == 0 ? 0m : invested;
        }

        if (segments.Length == 4)
        {
            if (living == 0)
            {
                if (segments[3].Length != 0)
                    return false;
            }
            else
            {
                if (segments[3].Length == 0)
                    return false;
                string[] ageTokens = segments[3].Split(',');
                if (ageTokens.Length != living)
                    return false;
                for (int i = 0; i < ageTokens.Length; i++)
                {
                    if (!int.TryParse(ageTokens[i], NumberStyles.None, CultureInfo.InvariantCulture, out int age) || age < 0)
                        return false;
                    parsed.LivingAges.Add(age);
                }
            }
        }
        else
        {
            parsed.LivingCount = living;
        }

        data = parsed;
        return true;
    }

    internal static MothFamiliarData Read(IList<string> entries)
    {
        MothFamiliarData result = null;
        if (entries != null)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                if (TryParseEntry(entries[i], out MothFamiliarData parsed))
                    result = parsed;
            }
        }
        return result ?? new MothFamiliarData();
    }

    internal static bool HasEntry(IList<string> entries)
    {
        if (entries == null) return false;
        for (int i = 0; i < entries.Count; i++)
            if (entries[i] != null && entries[i].StartsWith(EntryPrefix, StringComparison.Ordinal))
                return true;
        return false;
    }

    internal static void Write(IList<string> entries, MothFamiliarData data)
    {
        if (entries == null) throw new ArgumentNullException(nameof(entries));
        if (data == null) throw new ArgumentNullException(nameof(data));
        string serialized = FormatEntry(data);
        for (int i = entries.Count - 1; i >= 0; i--)
        {
            string entry = entries[i];
            if (entry != null && entry.StartsWith(EntryPrefix, StringComparison.Ordinal))
                entries.RemoveAt(i);
        }
        entries.Add(serialized);
    }
}
