using System;
using System.Runtime.CompilerServices;
using System.Reflection;

namespace TheRadiance;

internal static class DivineProgression
{
    private sealed class PendingHibernation { }
    private static ConditionalWeakTable<SaveState, PendingHibernation> pendingHibernation = new();
    private static ConditionalWeakTable<RainWorldGame, ProgressionSessionGuard> settledSessions = new();
    private static SaveState storyRestoreSave;
    private static int storyRestoreKarma;
    private static readonly FieldInfo spinningTopEndingField = typeof(SaveState).GetField("sessionEndingFromSpinningTopEncounter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    internal static void Attach()
    {
        On.ShelterDoor.Close += ShelterClose;
        On.SaveState.SessionEnded += SessionEnded;
        On.SaveState.ApplyCustomEndGame += ApplyCustomEndGame;
        On.SaveState.GhostEncounter += GhostEncounter;
        On.SaveState.IncreaseKarmaCapOneStep += IncreaseKarmaCapOneStep;
        On.SaveState.SaveToString += SaveToString;
        On.DeathPersistentSaveData.SaveToString += DeathPersistentDataToString;
    }

    internal static void Detach()
    {
        On.ShelterDoor.Close -= ShelterClose;
        On.SaveState.SessionEnded -= SessionEnded;
        On.SaveState.ApplyCustomEndGame -= ApplyCustomEndGame;
        On.SaveState.GhostEncounter -= GhostEncounter;
        On.SaveState.IncreaseKarmaCapOneStep -= IncreaseKarmaCapOneStep;
        On.SaveState.SaveToString -= SaveToString;
        On.DeathPersistentSaveData.SaveToString -= DeathPersistentDataToString;
        pendingHibernation = new ConditionalWeakTable<SaveState, PendingHibernation>();
        settledSessions = new ConditionalWeakTable<RainWorldGame, ProgressionSessionGuard>();
        storyRestoreSave = null;
        storyRestoreKarma = 0;
    }

    internal static bool TryGetTier(Player player, out int tier)
    {
        tier = 0;
        if (player == null || player.room == null || player.room.game == null || !IsRadianceStory(player.room.game)) return false;
        SaveState save = player.room.game.GetStorySession.saveState;
        if (save?.deathPersistentSaveData == null) return false;
        tier = DivineProgressionRules.TierFromKarma(save.deathPersistentSaveData.karma);
        return true;
    }

    private static bool IsRadianceSave(SaveState save) => save != null && save.saveStateNumber != null
        && save.saveStateNumber.value == "Radiance";

    private static bool IsRadianceStory(RainWorldGame game) => game != null && game.IsStorySession
        && game.StoryCharacter.value == "Radiance";

    private static bool IsSpinningTopEnding(SaveState save) =>
        spinningTopEndingField == null || (bool)spinningTopEndingField.GetValue(save);

    private static void PreserveRankDuringNativeRestore(SaveState save, Action nativeRestore)
    {
        DeathPersistentSaveData data = save.deathPersistentSaveData;
        int currentRank = DivineProgressionRules.ClampKarma(data.karma);
        SaveState previousSave = storyRestoreSave;
        int previousKarma = storyRestoreKarma;
        data.karmaCap = DivineProgressionRules.MaximumKarma;
        storyRestoreSave = save;
        storyRestoreKarma = currentRank;
        try { nativeRestore(); }
        finally
        {
            data.karma = currentRank;
            data.karmaCap = DivineProgressionRules.MaximumKarma;
            storyRestoreSave = previousSave;
            storyRestoreKarma = previousKarma;
        }
    }

    private static void ShelterClose(On.ShelterDoor.orig_Close orig, ShelterDoor self)
    {
        orig(self);
        if (self?.room?.game == null || !IsRadianceStory(self.room.game)) return;
        SaveState save = self.room.game.GetStorySession.saveState;
        if (save != null) pendingHibernation.GetValue(save, _ => new PendingHibernation());
    }

    private static void SessionEnded(On.SaveState.orig_SessionEnded orig, SaveState self,
        RainWorldGame game, bool survived, bool newMalnourished)
    {
        if (self == null || !IsRadianceStory(game))
        {
            orig(self, game, survived, newMalnourished);
            return;
        }
        if (!settledSessions.GetValue(game, _ => new ProgressionSessionGuard()).TryBegin()) return;

        bool shelterClosed = pendingHibernation.TryGetValue(self, out _) && !IsSpinningTopEnding(self);
        pendingHibernation.Remove(self);
        DeathPersistentSaveData data = self.deathPersistentSaveData;
        DivineProgressionSettlement.ApplySessionEnd(ref data.karma, ref data.karmaCap,
            data.reinforcedKarma, survived, shelterClosed, newMalnourished,
            () => orig(self, game, survived, newMalnourished));
    }

    private static void ApplyCustomEndGame(On.SaveState.orig_ApplyCustomEndGame orig, SaveState self,
        RainWorldGame game, bool addFiveCycles)
    {
        if (self == null || !IsRadianceStory(game))
        {
            orig(self, game, addFiveCycles);
            return;
        }
        PreserveRankDuringNativeRestore(self, () => orig(self, game, addFiveCycles));
    }

    private static void GhostEncounter(On.SaveState.orig_GhostEncounter orig, SaveState self,
        GhostWorldPresence.GhostID ghost, RainWorld rainWorld)
    {
        if (!IsRadianceSave(self))
        {
            orig(self, ghost, rainWorld);
            return;
        }
        PreserveRankDuringNativeRestore(self, () => orig(self, ghost, rainWorld));
    }

    private static void IncreaseKarmaCapOneStep(On.SaveState.orig_IncreaseKarmaCapOneStep orig, SaveState self)
    {
        if (!IsRadianceSave(self))
        {
            orig(self);
            return;
        }
        PreserveRankDuringNativeRestore(self, () => orig(self));
    }

    private static string SaveToString(On.SaveState.orig_SaveToString orig, SaveState self)
    {
        if (!IsRadianceSave(self)) return orig(self);
        DeathPersistentSaveData data = self.deathPersistentSaveData;
        data.karma = DivineProgressionRules.MigrateKarma(data.karma, data.karmaCap);
        data.karmaCap = DivineProgressionRules.MaximumKarma;
        if (!ReferenceEquals(self, storyRestoreSave)) return orig(self);
        return DivineProgressionSettlement.SerializePreservedStoryRank(
            ref data.karma, ref data.karmaCap, storyRestoreKarma, () => orig(self));
    }

    private static string DeathPersistentDataToString(On.DeathPersistentSaveData.orig_SaveToString orig,
        DeathPersistentSaveData self, bool saveAsIfPlayerDied, bool saveAsIfPlayerQuit)
    {
        if (storyRestoreSave == null || !ReferenceEquals(self, storyRestoreSave.deathPersistentSaveData))
            return orig(self, saveAsIfPlayerDied, saveAsIfPlayerQuit);
        return DivineProgressionSettlement.SerializePreservedStoryRank(
            ref self.karma, ref self.karmaCap, storyRestoreKarma,
            () => orig(self, saveAsIfPlayerDied, saveAsIfPlayerQuit));
    }
}
