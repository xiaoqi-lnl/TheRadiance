using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.ExceptionServices;
using BepInEx.Configuration;
using HUD;
using UnityEngine;

internal static class FaithHudFeedbackNativeCases
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    internal static void RunAll()
    {
        var previousAtlas = Futile.atlasManager;
        var atlas = new FAtlasManager();
        Futile.atlasManager = atlas;
        typeof(FAtlasManager).GetField("_allElementsByName", All).SetValue(atlas, Elements());
        try
        {
            NativeFoodMeterDrawUsesFadeAndKeepsPipLayersTogether();
        }
        finally
        {
            Futile.atlasManager = previousAtlas;
        }
    }

    private static Dictionary<string, FAtlasElement> Elements()
    {
        var names = new[] { "Futile_White", "FoodCircleA", "FoodCircleB", "QuarterPips1" };
        var result = new Dictionary<string, FAtlasElement>();
        foreach (string name in names)
            result.Add(name, new FAtlasElement
            {
                name = name, sourceSize = new Vector2(32, 32), sourcePixelSize = new Vector2(32, 32),
                sourceRect = new Rect(0, 0, 32, 32), uvRect = new Rect(0, 0, 1, 1),
                uvBottomLeft = Vector2.zero, uvBottomRight = new Vector2(1, 0),
                uvTopLeft = new Vector2(0, 1), uvTopRight = Vector2.one
            });
        return result;
    }

    private static void NativeFoodMeterDrawUsesFadeAndKeepsPipLayersTogether()
    {
        string configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "D1-faith-hud-native-test.cfg");
        var config = new ConfigFile(configPath, false) { SaveOnConfigSet = false };
        var diagnostic = config.Bind("DarknessWeakness", "TestDarkness", -1d, new ConfigDescription("Fixture."));
        diagnostic.Value = 1;
        Assembly pluginAssembly = typeof(TheRadiance.Plugin).Assembly;
        Type darknessType = pluginAssembly.GetType("TheRadiance.DarknessSystem", true);
        Type feedbackType = pluginAssembly.GetType("TheRadiance.FaithHudFeedback", true);
        Type faithType = pluginAssembly.GetType("TheRadiance.FaithState", true);
        object environment = Activator.CreateInstance(darknessType, All, null,
            new object[] { config, new Func<Player, bool>(_ => true) }, null);
        object feedback = Activator.CreateInstance(feedbackType, All, null, new object[] { config }, null);
        var player = Uninitialized<Player>();
        var creature = Uninitialized<AbstractCreature>();
        player.abstractPhysicalObject = creature;
        creature.realizedCreature = player;
        var room = Uninitialized<Room>();
        var game = Uninitialized<RainWorldGame>();
        Set(room, "game", game); Set(player, "room", room);
        Set(game, "pauseMenu", null); Set(game, "pauseUpdate", false);
        object faith = Activator.CreateInstance(faithType, All, null, new object[] { 10d, 0d }, null);

        var meter = Uninitialized<FoodMeter>();
        meter.pos = meter.lastPos = new Vector2(60, 100);
        meter.fade = meter.lastFade = 1;
        var first = Icon(meter, 0, 0, true);
        var second = Icon(meter, 1, 32, false);
        meter.circles = new List<FoodMeter.MeterCircle> { first, second };
        meter.showCount = 0;
        Set(meter, "pup", null);
        var shower = Uninitialized<FoodMeter.QuarterPipShower>();
        shower.owner = meter;
        shower.displayQuarterFood = 1;
        shower.quarterPips = new FSprite("Futile_White");
        meter.quarterPipShower = shower;

        // Establish the unmodified output with Rain World's actual MeterCircle.Draw and QuarterPipShower.Draw.
        first.Draw(.5f);
        second.Draw(.5f);
        shower.Draw(.5f);
        float baseY = first.DrawPos(.5f).y;
        float baseAlpha = first.circles[0].sprite.alpha;
        float baseVectorBlue = first.circles[1].sprite.color.b;
        float baseQuarterAlpha = shower.quarterPips.alpha;
        float baseScale = first.circles[1].sprite.scale;
        float originalFade = first.circles[0].fade;
        float originalLastFade = first.circles[0].lastFade;
        Vector2 originalPos = first.circles[0].pos, originalLastPos = first.circles[0].lastPos;

        for (int i = 0; i < 600; i++) Call(feedback, "Tick", player, faith, .025, true, environment);

        int drawCalls = 0;
        bool sawDimmingInNativeDraw = false;
        try
        {
            Call(feedback, "Draw", meter, player, faith, .5f, new Action(() =>
            {
                drawCalls++;
                sawDimmingInNativeDraw = first.circles[0].fade < originalFade && first.circles[1].fade < originalFade;
                first.Draw(.5f);
                second.Draw(.5f);
                shower.Draw(.5f);
            }));
        }
        catch (Exception ex) { throw new Exception("native meter draw unexpectedly failed", ex); }

        Equal(1, drawCalls, "native Draw must run once");
        True(sawDimmingInNativeDraw, "native Basic and Vector circles did not receive dimming through fade");
        Near(originalFade, first.circles[0].fade, "first fade was not restored");
        Near(originalLastFade, first.circles[0].lastFade, "first lastFade was not restored");
        Near(originalPos.x, first.circles[0].pos.x, "native pip position changed");
        Near(originalPos.y, first.circles[0].pos.y, "native pip position changed");
        Near(originalLastPos.y, first.circles[0].lastPos.y, "native last position changed");
        True(first.circles[0].sprite.alpha < baseAlpha, "Basic shader alpha did not dim");
        True(first.circles[1].sprite.color.b < baseVectorBlue, "Vector fade channel B did not dim");
        Near(0, first.circles[1].sprite.color.r, "Vector palette index channel R changed");
        Near(baseScale, first.circles[1].sprite.scale, "Vector radius changed");
        True(shower.quarterPips.alpha < baseQuarterAlpha, "quarter pip did not follow its native circle fade");

        float offset = first.circles[0].sprite.y - baseY;
        True(Math.Abs(offset) > .05f && Math.Abs(offset) <= 1.5f, "native circle did not receive a bounded bob");
        Near(first.circles[1].sprite.y, first.circles[0].sprite.y, "two circles in one pip separated");
        Near(first.gradient.y, first.circles[0].sprite.y, "gradient separated from its pip");
        Near(first.backCircle.sprite.y, first.circles[0].sprite.y, "background circle separated from its pip");
        Near(shower.quarterPips.y, first.circles[0].sprite.y, "quarter pip separated from the showCount pip");
        True(Math.Abs(second.circles[0].sprite.y - first.circles[0].sprite.y) > .05f,
            "independent pips shared one bob");

        float previousY = first.circles[0].sprite.y;
        float previousAlpha = first.circles[0].sprite.alpha;
        Call(feedback, "Draw", meter, player, faith, .5f, new Action(() =>
        {
            drawCalls++;
            first.Draw(.5f); second.Draw(.5f); shower.Draw(.5f);
        }));
        Equal(2, drawCalls, "repeated native Draw must run once per call");
        Near(previousY, first.circles[0].sprite.y, "repeated Draw accumulated pip movement");
        Near(previousAlpha, first.circles[0].sprite.alpha, "repeated Draw accumulated fade");

        float DrawAlphaFor(Player drawPlayer, object drawFaith, float stacker)
        {
            Call(feedback, "Draw", meter, drawPlayer, drawFaith, stacker, new Action(() =>
            {
                first.Draw(stacker); second.Draw(stacker); shower.Draw(stacker);
            }));
            return first.circles[0].sprite.alpha;
        }
        float DrawAlpha(float stacker) => DrawAlphaFor(player, faith, stacker);
        float liveStartAlpha = DrawAlpha(0), liveEndAlpha = DrawAlpha(1);
        True(Math.Abs(liveStartAlpha - liveEndAlpha) > .0001f, "active draw fixture did not exercise tick interpolation");
        Set(game, "pauseUpdate", true); // No Tick call occurs while the game's simulation is paused.
        float pausedAlpha = DrawAlpha(0);
        float pausedOffset = first.circles[0].sprite.y - first.DrawPos(0).y;
        foreach (float stacker in new[] { 0f, .5f, 1f })
        {
            Near(pausedAlpha, DrawAlpha(stacker), "game pause changed visual fade without a simulation tick");
            float pausedOffsetSample = first.circles[0].sprite.y - first.DrawPos(stacker).y;
            Near(pausedOffset, pausedOffsetSample, "game pause changed bob posture without a simulation tick");
        }

        var enabledEntry = config.Bind("FaithHudFeedback", "Enabled", true);
        enabledEntry.Value = false;
        bool effectDisabledAtNativeDraw = false;
        Call(feedback, "Draw", meter, player, faith, .5f, new Action(() =>
        {
            effectDisabledAtNativeDraw = first.circles[0].fade == originalFade && first.circles[0].lastFade == originalLastFade;
            first.Draw(.5f); second.Draw(.5f); shower.Draw(.5f);
        }));
        True(effectDisabledAtNativeDraw, "global setting did not restore the original fade");
        Near(baseY, first.circles[0].sprite.y, "global setting did not restore the original position");
        enabledEntry.Value = true;

        var highFaith = Activator.CreateInstance(faithType, All, null, new object[] { 100d, 0d }, null);
        Set(game, "pauseUpdate", false);
        diagnostic.Value = 1;
        for (int i = 0; i < 600; i++) Call(feedback, "Tick", player, highFaith, .025, true, environment);
        float darkFullFaithAlpha = DrawAlphaFor(player, highFaith, 1);
        Near(first.DrawPos(1).y, first.circles[0].sprite.y, "high faith bobbed in full darkness");
        var secondPlayer = Uninitialized<Player>();
        var secondCreature = Uninitialized<AbstractCreature>();
        secondPlayer.abstractPhysicalObject = secondCreature;
        secondCreature.realizedCreature = secondPlayer;
        Set(secondPlayer, "room", room);
        var secondFaith = Activator.CreateInstance(faithType, All, null, new object[] { 100d, 0d }, null);
        diagnostic.Value = 0;
        for (int i = 0; i < 600; i++) Call(feedback, "Tick", secondPlayer, secondFaith, .025, true, environment);
        float brightSecondPlayerAlpha = DrawAlphaFor(secondPlayer, secondFaith, 1);
        True(darkFullFaithAlpha < brightSecondPlayerAlpha, "players shared darkness HUD state");
        var brightLateFaith = Activator.CreateInstance(faithType, All, null, new object[] { 19.9d, 0d }, null);
        double lateFaithPeak = 0;
        for (int i = 0; i < 40; i++)
        {
            Call(feedback, "Tick", secondPlayer, brightLateFaith, .025, true, environment);
            DrawAlphaFor(secondPlayer, brightLateFaith, 1);
            lateFaithPeak = Math.Max(lateFaithPeak, Math.Abs(second.circles[0].sprite.y - second.DrawPos(1).y));
        }
        True(lateFaithPeak >= .95 && lateFaithPeak <= 1.5, "late-low-faith native pips lost visible minimum bob in a bright room: " + lateFaithPeak);

        float lowFaithAlphaBeforeRecovery = DrawAlphaFor(player, faith, 1);
        for (int i = 0; i < 4; i++) Call(feedback, "Tick", player, faith, .025, true, environment);
        float lowFaithAlertAlpha = DrawAlphaFor(player, faith, 1);
        float recoveredFaithAlpha = DrawAlphaFor(player, highFaith, 1);
        Near(first.DrawPos(1).y, first.circles[0].sprite.y, "faith recovery without a new tick did not clear bob immediately");
        True(lowFaithAlertAlpha < recoveredFaithAlpha, "current faith crossing the threshold did not change the icon immediately");
        True(lowFaithAlphaBeforeRecovery >= 0, "low-faith sample was invalid");

        Set(player, "room", Uninitialized<Room>());
        diagnostic.Value = -1;
        Call(feedback, "Tick", player, highFaith, .025, true, environment);
        float afterRoomChangeAlpha = DrawAlphaFor(player, highFaith, 1);
        Near(baseAlpha, afterRoomChangeAlpha, "room change retained a stale darkness sample");

        bool restoredOnThrow = false;
        try
        {
            Call(feedback, "Draw", meter, player, faith, .5f, new Action(() => throw new InvalidOperationException("fixture")));
        }
        catch (InvalidOperationException) { restoredOnThrow = true; }
        catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException) { restoredOnThrow = true; }
        True(restoredOnThrow, "native exception did not propagate");
        Near(originalFade, first.circles[0].fade, "fade was not restored after native Draw threw");
        Near(originalLastFade, first.circles[0].lastFade, "lastFade was not restored after native Draw threw");
        Near(originalPos.y, first.circles[0].pos.y, "position changed after native Draw threw");

        Call(feedback, "Clear", meter);
        Call(feedback, "Clear", meter);
        Call(feedback, "Dispose");
        Call(feedback, "Dispose");
        int afterDispose = 0;
        Call(feedback, "Draw", meter, player, faith, .5f, new Action(() => afterDispose++));
        Equal(1, afterDispose, "disposed helper should preserve one native Draw");
    }

    private static FoodMeter.MeterCircle Icon(FoodMeter meter, int number, float xAdd, bool withBackground)
    {
        var icon = Uninitialized<FoodMeter.MeterCircle>();
        icon.meter = meter;
        icon.number = number;
        icon.slowXAdd = icon.lastSlowXAdd = xAdd;
        icon.gradient = new FSprite("Futile_White");
        icon.backCircle = withBackground ? Circle(HUDCircle.SnapToGraphic.None, -1, 7, 2, .8f) : null;
        icon.circles = new[]
        {
            Circle(HUDCircle.SnapToGraphic.FoodCircleA, 11.5f, 11.5f, 2, .8f),
            Circle(HUDCircle.SnapToGraphic.FoodCircleB, 10, 10, 2, .8f)
        };
        return icon;
    }

    private static HUDCircle Circle(HUDCircle.SnapToGraphic graphic, float snapRad, float rad, float thickness, float fade)
    {
        var circle = Uninitialized<HUDCircle>();
        circle.sprite = new FSprite("Futile_White");
        circle.snapGraphic = graphic;
        circle.snapRad = snapRad;
        circle.snapThickness = graphic == HUDCircle.SnapToGraphic.FoodCircleA ? 2 : graphic == HUDCircle.SnapToGraphic.FoodCircleB ? -1 : -1;
        circle.rad = circle.lastRad = rad;
        circle.thickness = circle.lastThickness = thickness;
        circle.fade = circle.lastFade = fade;
        circle.color = 0;
        circle.visible = true;
        return circle;
    }

    private static T Uninitialized<T>() where T : class => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static object Call(object target, string name, params object[] args)
    {
        try { return target.GetType().GetMethod(name, All).Invoke(target, args); }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
    private static void Set(object target, string name, object value) => target.GetType().GetField(name, All).SetValue(target, value);
    private static void True(bool value, string message) { if (!value) throw new Exception(message); }
    private static void Equal<T>(T expected, T actual, string message) where T : IEquatable<T> { if (!expected.Equals(actual)) throw new Exception(message + $": expected {expected}, got {actual}"); }
    private static void Near(double expected, double actual, string message) { if (double.IsNaN(actual) || double.IsInfinity(actual) || Math.Abs(expected - actual) > .0001) throw new Exception(message + $": expected {expected}, got {actual}"); }
}
