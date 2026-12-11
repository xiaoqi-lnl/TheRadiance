using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using BepInEx.Configuration;
using TheRadiance;

internal static class SelfGlowNativeCases
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    internal static void Run()
    {
        Type rules = typeof(Plugin).Assembly.GetType("TheRadiance.SelfGlowRules", true);
        MethodInfo radius = rules.GetMethod("RadiusForTier", All);
        float Radius(int tier, float a = 300f, float b = 375f, float c = 450f, float d = 600f) =>
            (float)radius.Invoke(null, new object[] { tier, a, b, c, d });
        Near(300f, Radius(1)); Near(300f, Radius(3)); Near(375f, Radius(4));
        Near(375f, Radius(6)); Near(450f, Radius(7)); Near(450f, Radius(9)); Near(600f, Radius(10));
        Near(300f, Radius(0)); Near(325f, Radius(2, 325f, 390f, 465f, 625f));
        Near(625f, Radius(10, 325f, 390f, 465f, 625f));

        MethodInfo effective = rules.GetMethod("EffectiveBorrowRadius", All);
        Near(300f, (float)effective.Invoke(null, new object[] { (float?)300f, 0f }));
        Near(300f, (float)effective.Invoke(null, new object[] { null, 300f }));
        MethodInfo maintain = rules.GetMethod("CanMaintain", All);
        True((bool)maintain.Invoke(null, new object[] { true, true, false, false, false, false, true }), "valid glow state was rejected");
        foreach (int invalidIndex in new[] { 0, 1, 2, 3, 4, 5, 6 })
        {
            object[] invalidState = { true, true, false, false, false, false, true };
            invalidState[invalidIndex] = invalidIndex switch { 0 or 1 or 6 => false, _ => true };
            True(!(bool)maintain.Invoke(null, invalidState), $"invalid lifecycle state {invalidIndex} was retained");
        }

        var owner = (Player)FormatterServices.GetUninitializedObject(typeof(Player));
        var game = (RainWorldGame)FormatterServices.GetUninitializedObject(typeof(RainWorldGame));
        var room = (Room)FormatterServices.GetUninitializedObject(typeof(Room));
        Set(room, "game", game);
        Set(owner, "room", room);
        Set(owner, "bodyChunks", new[] {
            (BodyChunk)FormatterServices.GetUninitializedObject(typeof(BodyChunk)),
            (BodyChunk)FormatterServices.GetUninitializedObject(typeof(BodyChunk))
        });
        var previous = (PlayerGraphics)FormatterServices.GetUninitializedObject(typeof(PlayerGraphics));
        var replacement = (PlayerGraphics)FormatterServices.GetUninitializedObject(typeof(PlayerGraphics));
        Set(previous, "owner", owner);
        Set(replacement, "owner", owner);
        Set(owner, "graphicsModule", previous);
        MethodInfo current = rules.GetMethod("IsCurrentGraphics", All);
        True((bool)current.Invoke(null, new object[] { owner, previous }), "current graphics rejected");
        True(!(bool)current.Invoke(null, new object[] { owner, replacement }), "replaced graphics was accepted");

        Type stateType = typeof(Plugin).Assembly.GetType("TheRadiance.SelfGlowState", true);
        object state = Activator.CreateInstance(stateType, All, null, new object[] { previous }, null);
        var native = (LightSource)FormatterServices.GetUninitializedObject(typeof(LightSource));
        Set(native, "room", room); Set(native, "setRad", (float?)300f); Set(native, "rad", 0f);
        Set(previous, "lightSource", native);
        MethodInfo update = stateType.GetMethod("Update", All);
        MethodInfo clear = stateType.GetMethod("Clear", All);
        object[] updateArgs = { previous, 1, true, false, 300f, 375f, 450f, 600f };
        update.Invoke(state, updateArgs);
        Near(300f, (float)native.setRad);
        updateArgs[1] = 10;
        update.Invoke(state, updateArgs);
        Near(600f, (float)native.setRad);
        clear.Invoke(state, null);
        Near(300f, (float)native.setRad);
        True(!native.slatedForDeletetion, "borrowed native LightSource was destroyed");
        Set(owner, "room", null);
        True((bool)stateType.GetMethod("BelongsTo", All).Invoke(state, new object[] { game }), "state lost its game after room detached");

        Set(owner, "room", room);
        updateArgs[1] = 4;
        update.Invoke(state, updateArgs);
        Near(375f, (float)native.setRad);
        var nextRoom = (Room)FormatterServices.GetUninitializedObject(typeof(Room));
        Set(nextRoom, "game", game); Set(owner, "room", nextRoom);
        updateArgs[3] = true; // frozen: a room transition must still release the previous native borrow
        update.Invoke(state, updateArgs);
        Near(300f, (float)native.setRad);
        True(!native.slatedForDeletetion, "room transition destroyed native light");

        var owned = (LightSource)FormatterServices.GetUninitializedObject(typeof(LightSource));
        Set(owned, "room", nextRoom);
        Set(state, "light", owned); Set(state, "ownsLight", true); Set(state, "boundRoom", nextRoom);
        clear.Invoke(state, null);
        True(owned.slatedForDeletetion, "C2-owned LightSource survived cleanup");

        var replacedOwned = (LightSource)FormatterServices.GetUninitializedObject(typeof(LightSource));
        var newlyNative = (LightSource)FormatterServices.GetUninitializedObject(typeof(LightSource));
        Set(replacedOwned, "room", room); Set(newlyNative, "room", room);
        Set(newlyNative, "setRad", (float?)300f); Set(newlyNative, "rad", 0f);
        Set(previous, "lightSource", newlyNative); Set(owner, "room", room);
        object replaceOwnershipState = Activator.CreateInstance(stateType, All, null, new object[] { previous }, null);
        Set(replaceOwnershipState, "light", replacedOwned);
        Set(replaceOwnershipState, "ownsLight", true);
        Set(replaceOwnershipState, "boundRoom", room);
        update.Invoke(replaceOwnershipState, new object[] { previous, 7, true, false, 300f, 375f, 450f, 600f });
        True(replacedOwned.slatedForDeletetion, "native light appearance left the prior C2-owned light alive");
        True(!newlyNative.slatedForDeletetion, "native light appearance destroyed the native resource");
        Near(450f, (float)newlyNative.setRad);

        Set(owner, "SlugCatClass", new SlugcatStats.Name("Radiance", false));
        Set(owner, "room", room);
        Set(owner, "graphicsModule", previous);
        Set(previous, "lightSource", native);
        Set(native, "room", room); Set(native, "setRad", (float?)300f); Set(native, "rad", 0f);
        InvokeProductionHookWithNativeLight(previous, owner, game, native);

        MethodInfo hook = typeof(Plugin).GetMethod("PlayerGraphicsUpdate", All);
        True(hook != null, "PlayerGraphics production hook is missing");
        References(hook, update, "PlayerGraphicsUpdate no longer drives self-glow state");
        References(hook, clear, "graphics replacement cleanup is missing from the production hook");
        References(hook, current, "production hook no longer rejects replaced graphics");
        References(typeof(Plugin).GetMethod("OnDisable", All), clear, "plugin disable cleanup is missing");
        References(typeof(Plugin).GetMethod("RainWorldGameShutDownProcess", All), clear, "game shutdown cleanup is missing");
    }

    private static void InvokeProductionHookWithNativeLight(PlayerGraphics graphics, Player owner, RainWorldGame game, LightSource native)
    {
        Room room = owner.room;
        var plugin = (Plugin)FormatterServices.GetUninitializedObject(typeof(Plugin));
        Type glowType = typeof(Plugin).Assembly.GetType("TheRadiance.SelfGlowState", true);
        Type typedTable = typeof(ConditionalWeakTable<,>).MakeGenericType(typeof(PlayerGraphics), glowType);
        Set(plugin, "selfGlows", Activator.CreateInstance(typedTable));
        Set(plugin, "activeSelfGlows", Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(glowType)));
        Set(plugin, "radianceDeaths", Activator.CreateInstance(typeof(ConditionalWeakTable<,>).MakeGenericType(typeof(Player), typeof(RadianceDeathFade))));
        Set(plugin, "activeRadianceDeaths", Activator.CreateInstance(typeof(HashSet<>).MakeGenericType(typeof(RadianceDeathFade))));
        string configPath = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "C2-self-glow-native.cfg");
        var config = new ConfigFile(configPath, false) { SaveOnConfigSet = false };
        Set(plugin, "selfGlowTier1To3Radius", config.Bind("SelfGlow", "Tier1To3Radius", 300f));
        Set(plugin, "selfGlowTier4To6Radius", config.Bind("SelfGlow", "Tier4To6Radius", 375f));
        Set(plugin, "selfGlowTier7To9Radius", config.Bind("SelfGlow", "Tier7To9Radius", 450f));
        Set(plugin, "selfGlowTier10Radius", config.Bind("SelfGlow", "Tier10Radius", 600f));
        Set(plugin, "darkness", null);
        Set(owner, "graphicsModule", graphics);
        Set(owner, "room", (Room)native.room);
        int originalCalls = 0;
        On.PlayerGraphics.orig_Update orig = _ => originalCalls++;
        MethodInfo hook = typeof(Plugin).GetMethod("PlayerGraphicsUpdate", All);
        hook.Invoke(plugin, new object[] { orig, graphics });
        Equal(1, originalCalls, "native graphics update was not called exactly once");
        Near(300f, (float)native.setRad);
        object active = typeof(Plugin).GetField("activeSelfGlows", All).GetValue(plugin);
        Equal(1, (int)active.GetType().GetProperty("Count").GetValue(active),
            "production hook did not register the owned glow state");
        True(!native.slatedForDeletetion, "production hook destroyed borrowed native light");

        var replacement = (PlayerGraphics)FormatterServices.GetUninitializedObject(typeof(PlayerGraphics));
        var replacementNative = (LightSource)FormatterServices.GetUninitializedObject(typeof(LightSource));
        Set(replacementNative, "room", room); Set(replacementNative, "setRad", (float?)300f); Set(replacementNative, "rad", 0f);
        Set(replacement, "owner", owner); Set(replacement, "lightSource", replacementNative);
        Set(owner, "graphicsModule", replacement);
        hook.Invoke(plugin, new object[] { orig, graphics });
        Equal(2, originalCalls, "old graphics cleanup did not reach the native update");
        active = typeof(Plugin).GetField("activeSelfGlows", All).GetValue(plugin);
        Equal(0, (int)active.GetType().GetProperty("Count").GetValue(active), "old graphics hook left active glow state");
        Near(300f, (float)native.setRad);
        hook.Invoke(plugin, new object[] { orig, replacement });
        Equal(3, originalCalls, "replacement graphics did not reach the native update");
        active = typeof(Plugin).GetField("activeSelfGlows", All).GetValue(plugin);
        Equal(1, (int)active.GetType().GetProperty("Count").GetValue(active), "graphics replacement did not register one glow state");
        object glowTable = typeof(Plugin).GetField("selfGlows", All).GetValue(plugin);
        True(!Contains(glowTable, graphics) && Contains(glowTable, replacement), "graphics replacement retained the old state or skipped the new state");
        Near(300f, (float)replacementNative.setRad);

        Set(owner, "room", null);
        hook.Invoke(plugin, new object[] { orig, replacement });
        Equal(4, originalCalls, "room detach did not continue through the native graphics update");
        active = typeof(Plugin).GetField("activeSelfGlows", All).GetValue(plugin);
        Equal(0, (int)active.GetType().GetProperty("Count").GetValue(active), "room detach retained active glow state");
        True(!Contains(glowTable, replacement), "room detach retained weak-table glow state");
        True(!native.slatedForDeletetion, "room detach destroyed borrowed native light");
    }

    private static bool Contains(object table, PlayerGraphics graphics)
    {
        object[] args = { graphics, null };
        return (bool)table.GetType().GetMethod("TryGetValue").Invoke(table, args);
    }

    private static void References(MethodInfo source, MethodInfo target, string message)
    {
        byte[] il = source?.GetMethodBody()?.GetILAsByteArray();
        byte[] token = BitConverter.GetBytes(target.MetadataToken);
        if (il == null) throw new Exception(message);
        for (int i = 0; i <= il.Length - token.Length; i++)
        {
            bool match = true;
            for (int j = 0; j < token.Length; j++) if (il[i + j] != token[j]) { match = false; break; }
            if (match) return;
        }
        throw new Exception(message);
    }

    private static void Set(object instance, string name, object value)
    {
        for (Type type = instance.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, All);
            if (field != null) { field.SetValue(instance, value); return; }
            PropertyInfo property = type.GetProperty(name, All);
            if (property?.GetSetMethod(true) != null) { property.SetValue(instance, value, null); return; }
        }
        throw new Exception("Could not initialize fixture member " + name);
    }

    private static void Near(float expected, float actual)
    {
        if (Math.Abs(expected - actual) > 0.001f) throw new Exception($"expected {expected}, got {actual}");
    }

    private static void Equal(int expected, int actual, string message) { if (expected != actual) throw new Exception(message); }
    private static void True(bool value, string message) { if (!value) throw new Exception(message); }
}
