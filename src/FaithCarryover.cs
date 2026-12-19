using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace TheRadiance;

internal static class FaithCarryover
{
    private const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private sealed class Session
    {
        internal readonly SaveState Save;
        internal readonly Dictionary<int, FaithState> States = new();
        internal readonly HashSet<int> CommittedSlots = new();

        internal Session(SaveState save) => Save = save;
    }

    private static ConditionalWeakTable<RainWorldGame, Session> sessions = new();
    private static ConditionalWeakTable<SaveState, object> storageWarnings = new();

    internal static void BeginStorySession(RainWorldGame game, SaveState save)
    {
        if (game == null || save == null) return;
        sessions.Remove(game);
        sessions.Add(game, new Session(save));
    }

    internal static FaithState GetState(RainWorldGame game, SaveState save, int slot, double decayPerSecond)
    {
        if (game == null || save == null || slot < 0)
            return FaithState.FromExact(FaithCarryoverRules.FirstCycleFaith, decayPerSecond);

        Session session = sessions.GetValue(game, _ => new Session(save));
        if (!ReferenceEquals(session.Save, save))
        {
            sessions.Remove(game);
            session = new Session(save);
            sessions.Add(game, session);
        }

        if (session.States.TryGetValue(slot, out FaithState existing))
            return existing;

        decimal initial = FaithCarryoverRules.FirstCycleFaith;
        if (TryGetNormalSaveEntries(save, out IList<string> entries))
            FaithCarryoverRules.TryReadSlot(entries, slot, out initial);

        FaithState state = FaithState.FromExact(initial, decayPerSecond);
        session.States.Add(slot, state);
        return state;
    }

    internal static bool TryGetState(RainWorldGame game, SaveState save, int slot, out FaithState state)
    {
        state = null;
        if (game == null || save == null || slot < 0) return false;
        if (!sessions.TryGetValue(game, out Session session) || !ReferenceEquals(session.Save, save))
            return false;
        return session.States.TryGetValue(slot, out state) && state != null;
    }

    // Called only from the production SessionEnded boundary after a marked,
    // non-malnourished shelter close. The normal story save owns this record;
    // DeathPersistentSaveData and its permanent skill-learning strings are untouched.
    internal static bool CommitSuccessfulHibernation(RainWorldGame game, SaveState save)
    {
        if (game == null || save == null || !game.IsStorySession
            || game.StoryCharacter == null || game.StoryCharacter.value != "Radiance"
            || save.saveStateNumber == null || save.saveStateNumber.value != "Radiance"
            || !sessions.TryGetValue(game, out Session session)
            || !ReferenceEquals(session.Save, save)
            || !TryGetNormalSaveEntries(save, out IList<string> entries)
            || game.Players == null)
            return false;

        bool committed = false;
        var seenSlots = new HashSet<int>();
        foreach (AbstractCreature abstractPlayer in game.Players)
        {
            if (abstractPlayer?.realizedCreature is not Player player
                || player.dead
                || player.SlugCatClass == null
                || player.SlugCatClass.value != "Radiance"
                || player.playerState == null)
                continue;

            int slot = player.playerState.playerNumber;
            if (slot < 0 || !seenSlots.Add(slot) || session.CommittedSlots.Contains(slot))
                continue;
            if (!session.States.TryGetValue(slot, out FaithState state) || state == null || !state.CanHibernate)
                continue;
            if (!FaithCarryoverRules.TryCalculateNextFaith(state.ExactRemaining, out decimal nextFaith))
                continue;

            FaithCarryoverRules.WriteSlot(entries, slot, nextFaith);
            session.CommittedSlots.Add(slot);
            committed = true;
        }
        return committed;
    }

    internal static bool TryGetNormalSaveEntries(SaveState save, out IList<string> entries)
    {
        entries = null;
        if (save == null) return false;

        // MiscWorldSaveData is part of SaveState's normal story serialization.
        // Do not use DeathPersistentSaveData: it is also serialized on death.
        object miscWorldData = ReadMember(save, "miscWorldSaveData") ?? CreateNormalSaveData(save);
        if (miscWorldData == null)
        {
            WarnStorageUnavailable(save);
            return false;
        }

        object rawEntries = ReadMember(miscWorldData, "unrecognizedSaveStrings");
        if (rawEntries == null && WriteMember(miscWorldData, "unrecognizedSaveStrings", new List<string>()))
            rawEntries = ReadMember(miscWorldData, "unrecognizedSaveStrings");
        entries = rawEntries as IList<string>;
        if (entries != null) return true;
        WarnStorageUnavailable(save);
        return false;
    }

    internal static RainWorldGame GameFromWorld(object world)
    {
        for (Type type = world?.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField("game", InstanceMembers);
            if (field != null && field.GetValue(world) is RainWorldGame fieldGame)
                return fieldGame;

            PropertyInfo property = type.GetProperty("game", InstanceMembers);
            if (property?.GetGetMethod(true) != null && property.GetValue(world, null) is RainWorldGame propertyGame)
                return propertyGame;
        }
        return null;
    }

    internal static void Reset()
    {
        sessions = new ConditionalWeakTable<RainWorldGame, Session>();
        storageWarnings = new ConditionalWeakTable<SaveState, object>();
    }

    private static void WarnStorageUnavailable(SaveState save)
    {
        storageWarnings.GetValue(save, _ =>
        {
            UnityEngine.Debug.LogError("[TheRadiance] Faith carryover could not access SaveState.miscWorldSaveData.unrecognizedSaveStrings; story faith will start at 10 and hibernation carryover will not be committed.");
            return new object();
        });
    }

    private static object CreateNormalSaveData(SaveState save)
    {
        if (save.saveStateNumber == null) return null;
        for (Type type = typeof(SaveState); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField("miscWorldSaveData", InstanceMembers);
            PropertyInfo property = type.GetProperty("miscWorldSaveData", InstanceMembers);
            Type dataType = field?.FieldType ?? property?.PropertyType;
            if (dataType == null) continue;

            ConstructorInfo constructor = dataType.GetConstructor(InstanceMembers, null,
                new[] { typeof(SlugcatStats.Name) }, null);
            if (constructor == null) return null;
            object data = constructor.Invoke(new object[] { save.saveStateNumber });
            if (field != null) field.SetValue(save, data);
            else if (property?.GetSetMethod(true) != null) property.SetValue(save, data, null);
            else return null;
            return data;
        }
        return null;
    }

    private static object ReadMember(object target, string name)
    {
        if (target == null) return null;
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, InstanceMembers);
            if (field != null) return field.GetValue(target);

            PropertyInfo property = type.GetProperty(name, InstanceMembers);
            if (property?.GetGetMethod(true) != null) return property.GetValue(target, null);
        }
        return null;
    }

    private static bool WriteMember(object target, string name, object value)
    {
        if (target == null) return false;
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, InstanceMembers);
            if (field != null) { field.SetValue(target, value); return true; }

            PropertyInfo property = type.GetProperty(name, InstanceMembers);
            if (property?.GetSetMethod(true) != null) { property.SetValue(target, value, null); return true; }
        }
        return false;
    }
}
