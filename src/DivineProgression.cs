using System;
using System.Runtime.CompilerServices;
using System.Reflection;

namespace TheRadiance;

internal static class DivineProgression
{
    private sealed class PendingHibernation { }
    private sealed class DeathContext { internal int TerminalKarma; }
    private sealed class RadianceOwnership { }
    private static ConditionalWeakTable<SaveState, PendingHibernation> pendingHibernation = new();
    private static ConditionalWeakTable<RainWorldGame, ProgressionSessionGuard> settledSessions = new();
    private static ConditionalWeakTable<DeathPersistentSaveData, DeathContext> deathContexts = new();
    private static ConditionalWeakTable<DeathPersistentSaveData, RadianceOwnership> radianceOwned = new();
    private static SaveState storyRestoreSave;
    private static int storyRestoreKarma;
    private static readonly FieldInfo spinningTopEndingField = typeof(SaveState).GetField("sessionEndingFromSpinningTopEncounter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    private static readonly FieldInfo shelterCloseSpeedField = typeof(ShelterDoor).GetField("closeSpeed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    internal static void Attach()
    {
        On.ShelterDoor.Close += ShelterClose;
        On.SaveState.SessionEnded += SessionEnded;
        On.StoryGameSession.ctor += StorySessionCtor;
        On.SaveState.ApplyCustomEndGame += ApplyCustomEndGame;
        On.SaveState.GhostEncounter += GhostEncounter;
        On.SaveState.IncreaseKarmaCapOneStep += IncreaseKarmaCapOneStep;
        On.SaveState.SaveToString += SaveToString;
        On.DeathPersistentSaveData.ctor += DeathPersistentDataCtor;
        On.DeathPersistentSaveData.SaveToString += DeathPersistentDataToString;
    }

    internal static void Detach()
    {
        On.ShelterDoor.Close -= ShelterClose;
        On.SaveState.SessionEnded -= SessionEnded;
        On.StoryGameSession.ctor -= StorySessionCtor;
        On.SaveState.ApplyCustomEndGame -= ApplyCustomEndGame;
        On.SaveState.GhostEncounter -= GhostEncounter;
        On.SaveState.IncreaseKarmaCapOneStep -= IncreaseKarmaCapOneStep;
        On.SaveState.SaveToString -= SaveToString;
        On.DeathPersistentSaveData.ctor -= DeathPersistentDataCtor;
        On.DeathPersistentSaveData.SaveToString -= DeathPersistentDataToString;
        pendingHibernation = new ConditionalWeakTable<SaveState, PendingHibernation>();
        settledSessions = new ConditionalWeakTable<RainWorldGame, ProgressionSessionGuard>();
        deathContexts = new ConditionalWeakTable<DeathPersistentSaveData, DeathContext>();
        radianceOwned = new ConditionalWeakTable<DeathPersistentSaveData, RadianceOwnership>();
        FaithCarryover.Reset();
        storyRestoreSave = null;
        storyRestoreKarma = 0;
    }

    internal static bool TryGetTier(Player player, out int tier)
    {
        tier = 0;
        if (player == null || player.room == null || player.room.game == null || !IsRadianceStory(player.room.game)) return false;
        SaveState save = player.room.game.GetStorySession.saveState;
        if (save?.deathPersistentSaveData == null) return false;
        int karma = deathContexts.TryGetValue(save.deathPersistentSaveData, out DeathContext context) ? context.TerminalKarma : save.deathPersistentSaveData.karma;
        tier = DivineProgressionRules.TierFromKarma(karma);
        return true;
    }

    internal static int? DiagnosticDeathTerminalKarma(DeathPersistentSaveData data) =>
        deathContexts.TryGetValue(data, out DeathContext context) ? context.TerminalKarma : (int?)null;

    private static bool IsRadianceSave(SaveState save) => save != null && save.saveStateNumber != null
        && save.saveStateNumber.value == "Radiance";

    private static bool IsRadianceStory(RainWorldGame game) => game != null && game.IsStorySession
        && game.StoryCharacter != null && game.StoryCharacter.value == "Radiance";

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
        float before = self == null || shelterCloseSpeedField == null ? 0f : (float)shelterCloseSpeedField.GetValue(self);
        orig(self);
        if (self?.room?.game == null || !IsRadianceStory(self.room.game)) return;
        float after = shelterCloseSpeedField == null ? before : (float)shelterCloseSpeedField.GetValue(self);
        if (after <= before) return;
        SaveState save = self.room.game.GetStorySession.saveState;
        if (save != null) pendingHibernation.GetValue(save, _ => new PendingHibernation());
    }

    private static void StorySessionCtor(On.StoryGameSession.orig_ctor orig, StoryGameSession self,
        SlugcatStats.Name saveStateNumber, RainWorldGame game)
    {
        orig(self, saveStateNumber, game);
        if (self?.saveState?.deathPersistentSaveData == null || !IsRadianceSave(self.saveState)) return;
        FaithCarryover.BeginStorySession(game, self.saveState);
        DeathPersistentSaveData data = self.saveState.deathPersistentSaveData;
        radianceOwned.GetValue(data, _ => new RadianceOwnership());
        data.karma = DivineProgressionRules.MigrateKarma(data.karma, data.karmaCap);
        data.karmaCap = DivineProgressionRules.MaximumKarma;
        if (deathContexts.TryGetValue(data, out DeathContext context))
        {
            data.karma = context.TerminalKarma;
            deathContexts.Remove(data);
            pendingHibernation.Remove(self.saveState);
        }
        SkillLearning.MigrateOrObserve(data, DivineProgressionRules.TierFromKarma(data.karma));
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
        if (survived && shelterClosed && !newMalnourished)
        {
            MothFamiliarSystem.CommitHibernation(game, self);
            FaithCarryover.CommitSuccessfulHibernation(game, self);
        }
        DeathPersistentSaveData data = self.deathPersistentSaveData;
        int current = DivineProgressionRules.MigrateKarma(data.karma, data.karmaCap);
        if (!survived || newMalnourished)
        {
            int terminal = survived ? current : Math.Max(0, current - 1);
            deathContexts.Remove(data);
            deathContexts.Add(data, new DeathContext { TerminalKarma = terminal });
        }
        DivineProgressionSettlement.ApplySessionEnd(ref data.karma, ref data.karmaCap,
            data.reinforcedKarma, survived, shelterClosed, newMalnourished,
            () => { if (!survived) data.reinforcedKarma = false; orig(self, game, survived, newMalnourished); });
        if (newMalnourished) data.karma = current;
        int stableKarma = deathContexts.TryGetValue(data, out DeathContext settledDeath) ? settledDeath.TerminalKarma : data.karma;
        SkillLearning.MigrateOrObserve(data, DivineProgressionRules.TierFromKarma(stableKarma));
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

    private static void DeathPersistentDataCtor(On.DeathPersistentSaveData.orig_ctor orig,
        DeathPersistentSaveData self, SlugcatStats.Name slugcat)
    {
        orig(self, slugcat);
        if (slugcat == null || slugcat.value != "Radiance") return;
        radianceOwned.GetValue(self, _ => new RadianceOwnership());
        self.karmaCap = DivineProgressionRules.MaximumKarma;
    }
    private static string SaveToString(On.SaveState.orig_SaveToString orig, SaveState self)
    {
        if (!IsRadianceSave(self)) return orig(self);
        DeathPersistentSaveData data = self.deathPersistentSaveData;
        radianceOwned.GetValue(data, _ => new RadianceOwnership());
        data.karma = DivineProgressionRules.MigrateKarma(data.karma, data.karmaCap);
        data.karmaCap = DivineProgressionRules.MaximumKarma;
        int stableKarma = ReferenceEquals(self, storyRestoreSave) ? storyRestoreKarma : data.karma;
        SkillLearning.MigrateOrObserve(data, DivineProgressionRules.TierFromKarma(stableKarma));
        if (!ReferenceEquals(self, storyRestoreSave)) return orig(self);
        return DivineProgressionSettlement.SerializePreservedStoryRank(
            ref data.karma, ref data.karmaCap, storyRestoreKarma, () => orig(self));
    }

    private static string DeathPersistentDataToString(On.DeathPersistentSaveData.orig_SaveToString orig,
        DeathPersistentSaveData self, bool saveAsIfPlayerDied, bool saveAsIfPlayerQuit)
    {
        if (radianceOwned.TryGetValue(self, out _))
        {
            int stableKarma = deathContexts.TryGetValue(self, out DeathContext stableDeath) ? stableDeath.TerminalKarma
                : storyRestoreSave != null && ReferenceEquals(self, storyRestoreSave.deathPersistentSaveData) ? storyRestoreKarma
                : saveAsIfPlayerDied ? Math.Max(0, DivineProgressionRules.ClampKarma(self.karma) - 1)
                : DivineProgressionRules.ClampKarma(self.karma);
            SkillLearning.MigrateOrObserve(self, DivineProgressionRules.TierFromKarma(stableKarma));
        }
        if (deathContexts.TryGetValue(self, out DeathContext context))
            return SerializeRadianceOutcome(orig, self, context.TerminalKarma, saveAsIfPlayerDied, saveAsIfPlayerQuit);
        if (storyRestoreSave != null && ReferenceEquals(self, storyRestoreSave.deathPersistentSaveData))
            return DivineProgressionSettlement.SerializePreservedStoryRank(
                ref self.karma, ref self.karmaCap, storyRestoreKarma,
                () => orig(self, saveAsIfPlayerDied, saveAsIfPlayerQuit));
        if (radianceOwned.TryGetValue(self, out _))
        {
            int terminal = saveAsIfPlayerDied
                ? Math.Max(0, DivineProgressionRules.ClampKarma(self.karma) - 1)
                : DivineProgressionRules.ClampKarma(self.karma);
            return SerializeRadianceOutcome(orig, self, terminal, saveAsIfPlayerDied, saveAsIfPlayerQuit);
        }
        return orig(self, saveAsIfPlayerDied, saveAsIfPlayerQuit);
    }

    private static string SerializeRadianceOutcome(On.DeathPersistentSaveData.orig_SaveToString orig,
        DeathPersistentSaveData self, int terminalKarma, bool saveAsIfPlayerDied, bool saveAsIfPlayerQuit)
    {
        int nativeKarma = self.karma;
        bool nativeReinforced = self.reinforcedKarma;
        int nativeCap = self.karmaCap;
        self.karma = saveAsIfPlayerDied ? terminalKarma + 1 : terminalKarma;
        if (saveAsIfPlayerDied) self.reinforcedKarma = false;
        self.karmaCap = DivineProgressionRules.MaximumKarma;
        try { return orig(self, saveAsIfPlayerDied, saveAsIfPlayerQuit); }
        finally { self.karma = nativeKarma; self.reinforcedKarma = nativeReinforced; self.karmaCap = nativeCap; }
    }
}
