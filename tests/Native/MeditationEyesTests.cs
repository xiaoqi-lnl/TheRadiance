using System;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;

internal static class MeditationEyesTests
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static Type PluginType => typeof(TheRadiance.Plugin);

    internal static void Run()
    {
        var plugin = (TheRadiance.Plugin)FormatterServices.GetUninitializedObject(PluginType);
        var player = (Player)FormatterServices.GetUninitializedObject(typeof(Player));
        var graphics = (PlayerGraphics)FormatterServices.GetUninitializedObject(typeof(PlayerGraphics));
        var abstractCreature = (AbstractCreature)FormatterServices.GetUninitializedObject(typeof(AbstractCreature));
        Set(player, "abstractPhysicalObject", abstractCreature);
        Set(player, "SlugCatClass", new SlugcatStats.Name("Radiance"));
        Set(player, "dead", false);
        Set(player, "eyesClosedTime", 0);
        Set(graphics, "player", player);
        Set(graphics, "owner", player);
        Set(graphics, "lastBodyColor", new Color(0.2f, 0.3f, 0.4f, 1f));
        Set(graphics, "faceSpriteIndex", 9);
        var inputs = new Player.InputPackage[2];
        inputs[0].mp = true;
        inputs[0].thrw = true;
        Set(player, "input", inputs);
        var mapInput = default(Player.InputPackage);
        mapInput.mp = true;
        Set(player, "mapInput", mapInput);
        var statesField = PluginType.GetField("states", All);
        var states = Activator.CreateInstance(statesField.FieldType);
        Type faithType = PluginType.Assembly.GetType("TheRadiance.FaithState", true);
        object faith = Activator.CreateInstance(faithType, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { 50d, 0.4d }, null);
        statesField.FieldType.GetMethod("Add").Invoke(states, new object[] { abstractCreature, faith });
        statesField.SetValue(plugin, states);
        MethodInfo draw = PluginType.GetMethod("PlayerGraphicsDrawSprites", All);
        if (draw == null) throw new Exception("Missing production PlayerGraphicsDrawSprites hook.");

        Tick(faith, true, true);
        int expectedEyes = 2;
        int originalEyesClosedTime = player.eyesClosedTime;
        int draws = 0;
        On.PlayerGraphics.orig_DrawSprites next = (self, leaser, camera, time, cameraPosition) => {
            Same(graphics, self);
            Equal(new Color(0.2f, 0.3f, 0.4f, 1f), graphics.lastBodyColor);
            Equal(9, graphics.faceSpriteIndex);
            if (!player.input[0].mp || !player.input[0].thrw || !player.MapInput.mp) throw new Exception("map or player input was modified");
            Equal(expectedEyes, player.eyesClosedTime);
            draws++;
        };
        Invoke(draw, plugin, next, graphics, null, null, 0f, Vector2.zero);
        Equal(1, draws);
        Equal(originalEyesClosedTime, player.eyesClosedTime);
        Near(50.06, (double)faithType.GetProperty("Remaining", All).GetValue(faith));

        // A stopped meditation and an unqualified key hold do not change the native expression.
        expectedEyes = 0;
        Tick(faith, true, false);
        draws = 0;
        Invoke(draw, plugin, next, graphics, null, null, 0f, Vector2.zero);
        Equal(1, draws);
        Equal(0, player.eyesClosedTime);
        Tick(faith, false, true);
        Invoke(draw, plugin, next, graphics, null, null, 0f, Vector2.zero);
        Equal(2, draws);
        Equal(0, player.eyesClosedTime);

        // Character identity and life state remain hard gates even if stale state says meditating.
        Tick(faith, true, true);
        Set(player, "SlugCatClass", new SlugcatStats.Name("White"));
        Invoke(draw, plugin, next, graphics, null, null, 0f, Vector2.zero);
        Equal(3, draws);
        Set(player, "SlugCatClass", new SlugcatStats.Name("Radiance"));
        Set(player, "dead", true);
        Invoke(draw, plugin, next, graphics, null, null, 0f, Vector2.zero);
        Equal(4, draws);
        Equal(0, player.eyesClosedTime);

        // Repeated cameras each get the same transient selection; old blink state and exceptions restore.
        expectedEyes = 2;
        Set(player, "dead", false);
        draws = 0;
        Invoke(draw, plugin, next, graphics, null, null, 0f, Vector2.zero);
        Invoke(draw, plugin, next, graphics, null, null, 0f, Vector2.zero);
        Equal(2, draws);
        Equal(0, player.eyesClosedTime);
        player.eyesClosedTime = 7;
        expectedEyes = 7;
        Invoke(draw, plugin, next, graphics, null, null, 0f, Vector2.zero);
        Equal(7, player.eyesClosedTime);
        On.PlayerGraphics.orig_DrawSprites throwing = (self, leaser, camera, time, cameraPosition) => throw new InvalidOperationException("fixture");
        try { Invoke(draw, plugin, throwing, graphics, null, null, 0f, Vector2.zero); throw new Exception("expected fixture exception"); }
        catch (InvalidOperationException e) when (e.Message == "fixture") { }
        Equal(7, player.eyesClosedTime);
        player.eyesClosedTime = 0;
        MethodInfo cacheNames = typeof(PlayerGraphics).GetMethod("InitCachedSpriteNames", All);
        cacheNames.Invoke(graphics, null);
        MethodInfo nativeSelector = typeof(PlayerGraphics).GetMethod("DefaultFaceSprite", All, null, new[] { typeof(float), typeof(int) }, null);
        player.eyesClosedTime = 2;
        Equal("FaceB0", nativeSelector.Invoke(graphics, new object[] { 1f, 0 }));
        player.eyesClosedTime = 0;
        Equal("FaceA0", nativeSelector.Invoke(graphics, new object[] { 1f, 0 }));
    }

    private static void Tick(object faith, bool active, bool meditating) => faith.GetType().GetMethod("Tick", All).Invoke(faith, new object[] { 1d / 40, active, meditating, 2.8d });
    private static void Invoke(MethodInfo method, object plugin, Delegate orig, PlayerGraphics graphics, RoomCamera.SpriteLeaser leaser, RoomCamera camera, float time, Vector2 pos)
    {
        try { method.Invoke(plugin, new object[] { orig, graphics, leaser, camera, time, pos }); }
        catch (TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
    }
    private static void Set(object instance, string name, object value)
    {
        for (Type type = instance.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, All);
            if (field != null) { field.SetValue(instance, value); return; }
            PropertyInfo property = type.GetProperty(name, All);
            if (property?.GetSetMethod(true) != null) { property.SetValue(instance, value, null); return; }
            field = type.GetField("<" + name + ">k__BackingField", All);
            if (field != null) { field.SetValue(instance, value); return; }
        }
        throw new Exception("Could not initialize fixture member " + name);
    }
    private static void Equal(object expected, object actual) { if (!object.Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Equal(int expected, int actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Near(double expected, double actual) { if (Math.Abs(expected - actual) > 0.00001) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Same(object expected, object actual) { if (!ReferenceEquals(expected, actual)) throw new Exception("wrong graphics object"); }
}
