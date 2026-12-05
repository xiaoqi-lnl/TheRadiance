using System;
using System.Globalization;
using System.Linq;

namespace TheRadiance;

internal static class SkillLearning
{
    private const string Marker = "THERADIANCE_SKILL_LEARNING_V1";
    private const string Separator = "<dpB>";

    internal static int Stage(DeathPersistentSaveData data)
    {
        if (data?.unrecognizedSaveStrings == null) return 0;
        string prefix = Marker + Separator;
        string value = data.unrecognizedSaveStrings.FirstOrDefault(item => item != null && item.StartsWith(prefix, StringComparison.Ordinal));
        return value != null && int.TryParse(value.Substring(prefix.Length), NumberStyles.Integer,
            CultureInfo.InvariantCulture, out int parsed) ? SkillLearningRules.NormalizeStage(parsed) : 0;
    }

    internal static int MigrateOrObserve(DeathPersistentSaveData data, int currentTier)
    {
        if (data?.unrecognizedSaveStrings == null) return 0;
        string prefix = Marker + Separator;
        bool hadMarker = data.unrecognizedSaveStrings.Any(item => item != null && item.StartsWith(prefix, StringComparison.Ordinal));
        int prior = hadMarker ? Stage(data) : 0;
        int stage = SkillLearningRules.ObserveTier(prior, currentTier);
        data.unrecognizedSaveStrings.RemoveAll(item => item != null && item.StartsWith(Marker, StringComparison.Ordinal));
        data.unrecognizedSaveStrings.Add(prefix + stage.ToString(CultureInfo.InvariantCulture));
        return stage;
    }

    internal static bool IsLearned(DeathPersistentSaveData data, RadianceSkill skill) =>
        SkillLearningRules.IsLearned(Stage(data), skill);

    internal static bool IsLearned(Player player, RadianceSkill skill)
    {
        SaveState save = player?.room?.game?.GetStorySession?.saveState;
        return DivineProgression.TryGetTier(player, out _) && save?.deathPersistentSaveData is DeathPersistentSaveData data
            && IsLearned(data, skill);
    }

    internal static string RequiredFeedback(Player player, RadianceSkill skill)
    {
        int required = SkillLearningRules.RequiredTier(skill);
        if (required <= 1) return null;
        if (IsLearned(player, skill)) return null;
        return $"SKILL: 神力{required}级领悟";
    }
}
