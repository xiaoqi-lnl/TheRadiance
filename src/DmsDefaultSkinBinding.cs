using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace TheRadiance;

internal static class DmsDefaultSkinBinding
{
    private const string SkinId = "local.theradiance.skin";
    private const string SlugcatName = "Radiance";
    private static readonly string[] SpriteSlots = { "HEAD", "FACE", "BODY", "ARMS", "HIPS", "LEGS", "TAIL", "PIXEL" };
    private static readonly List<object> ownedRecords = new List<object>();
    private static IList ownedDefaults;

    internal static bool TryRegister(Assembly dmsAssembly)
    {
        if (dmsAssembly == null)
        {
            RemoveOwned();
            return false;
        }

        Type pluginType = dmsAssembly.GetType("DressMySlugcat.Plugin", false);
        Type definitionsType = dmsAssembly.GetType("DressMySlugcat.SpriteDefinitions", false);
        Type customizationType = dmsAssembly.GetType("DressMySlugcat.Customization", false);
        Type spriteType = dmsAssembly.GetType("DressMySlugcat.CustomSprite", false);
        if (pluginType == null || definitionsType == null || customizationType == null || spriteType == null)
        {
            RemoveOwned();
            return false;
        }

        IList sheets = pluginType.GetField("SpriteSheets", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as IList;
        IList defaults = definitionsType.GetField("SlugcatDefaults", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as IList;
        if (sheets == null || defaults == null)
        {
            RemoveOwned(defaults);
            return false;
        }

        object skin = null;
        foreach (object candidate in sheets)
            if (string.Equals(ReadString(candidate, "ID"), SkinId, StringComparison.Ordinal)) { skin = candidate; break; }
        if (skin == null)
        {
            RemoveOwned(defaults);
            return false;
        }

        IEnumerable available = skin.GetType().GetField("AvailableSpriteNames", BindingFlags.Public | BindingFlags.Instance)?.GetValue(skin) as IEnumerable;
        if (available == null)
        {
            RemoveOwned(defaults);
            return false;
        }
        var availableNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (object name in available) if (name is string text) availableNames.Add(text);
        var slots = new List<string>();
        foreach (string slot in SpriteSlots) if (availableNames.Contains(slot)) slots.Add(slot);
        if (slots.Count == 0)
        {
            RemoveOwned(defaults);
            return false;
        }

        if (OwnedRecordsAreValid(defaults, slots)) return true;
        RemoveOwned(defaults);

        var records = new List<object>();
        for (int playerNumber = 0; playerNumber <= 3; playerNumber++)
        {
            object customization = Activator.CreateInstance(customizationType);
            SetField(customization, "Slugcat", SlugcatName);
            SetField(customization, "PlayerNumber", playerNumber);
            IList customSprites = customizationType.GetField("CustomSprites", BindingFlags.Public | BindingFlags.Instance)?.GetValue(customization) as IList;
            if (customSprites == null) return false;
            foreach (string slot in slots)
            {
                object sprite = Activator.CreateInstance(spriteType);
                SetField(sprite, "Sprite", slot);
                SetField(sprite, "SpriteSheetID", SkinId);
                SetField(sprite, "Enforce", true);
                customSprites.Add(sprite);
            }
            records.Add(customization);
        }

        MethodInfo addDefault = definitionsType.GetMethod("AddSlugcatDefault", BindingFlags.Public | BindingFlags.Static, null, new[] { customizationType }, null);
        if (addDefault == null) return false;
        ownedRecords.AddRange(records);
        ownedDefaults = defaults;
        try
        {
            foreach (object record in records) addDefault.Invoke(null, new[] { record });
        }
        catch
        {
            RemoveOwned(defaults);
            throw;
        }
        return true;
    }

    internal static void Remove(Assembly dmsAssembly) => RemoveOwned();

    private static void RemoveOwned(IList currentDefaults = null)
    {
        RemoveRecordsFrom(ownedDefaults);
        if (currentDefaults != null && !ReferenceEquals(currentDefaults, ownedDefaults))
            RemoveRecordsFrom(currentDefaults);
        ownedRecords.Clear();
        ownedDefaults = null;
    }

    private static void RemoveRecordsFrom(IList defaults)
    {
        if (defaults == null) return;
        for (int i = defaults.Count - 1; i >= 0; i--)
            foreach (object record in ownedRecords)
                if (ReferenceEquals(defaults[i], record))
                {
                    defaults.RemoveAt(i);
                    break;
                }
    }

    private static bool OwnedRecordsAreValid(IList defaults, IList<string> slots)
    {
        if (ownedRecords.Count != 4) return false;
        for (int playerNumber = 0; playerNumber <= 3; playerNumber++)
        {
            object record = null;
            foreach (object candidate in ownedRecords)
                if (Equals(GetField(candidate, "PlayerNumber"), playerNumber))
                {
                    record = candidate;
                    break;
                }
            if (record == null || !ContainsReference(defaults, record)
                || !Equals(GetField(record, "Slugcat"), SlugcatName)) return false;

            var presentSlots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IList sprites = GetField(record, "CustomSprites") as IList;
            if (sprites == null || sprites.Count != slots.Count) return false;
            foreach (object sprite in sprites)
                if (Equals(ReadString(sprite, "SpriteSheetID"), SkinId))
                    presentSlots.Add(ReadString(sprite, "Sprite"));
            if (presentSlots.Count != slots.Count) return false;
            foreach (string slot in slots) if (!presentSlots.Contains(slot)) return false;
        }
        return true;
    }

    private static object GetField(object instance, string fieldName) =>
        instance?.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance)?.GetValue(instance);

    private static string ReadString(object instance, string fieldName) => GetField(instance, fieldName) as string;

    private static void SetField(object instance, string fieldName, object value)
    {
        FieldInfo field = instance.GetType().GetField(fieldName, BindingFlags.Public | BindingFlags.Instance);
        if (field == null) throw new MissingFieldException(instance.GetType().FullName, fieldName);
        field.SetValue(instance, value);
    }

    private static bool ContainsReference(IList list, object value)
    {
        if (value == null) return false;
        foreach (object item in list) if (ReferenceEquals(item, value)) return true;
        return false;
    }
}
