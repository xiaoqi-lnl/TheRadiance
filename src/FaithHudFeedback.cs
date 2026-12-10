using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using HUD;
using UnityEngine;

namespace TheRadiance;

internal sealed class FaithHudFeedback : IDisposable
{
    private sealed class PlayerState
    {
        internal readonly FaithHudVisualState Visual;
        internal Room Room;
        internal double LastDarkness;
        internal bool HasDarkness;

        internal PlayerState(ulong identitySeed) => Visual = new FaithHudVisualState(identitySeed);
    }

    private readonly struct CircleSnapshot
    {
        private readonly HUDCircle circle;
        private readonly float fade, lastFade;

        internal CircleSnapshot(HUDCircle circle)
        {
            this.circle = circle;
            fade = circle.fade;
            lastFade = circle.lastFade;
        }

        internal void Restore()
        {
            circle.fade = fade;
            circle.lastFade = lastFade;
        }
    }

    private ConditionalWeakTable<AbstractCreature, PlayerState> states = new();
    private readonly ConfigEntry<bool> enabled, blinkEnabled, darknessEnabled;
    private readonly ConfigEntry<double> threshold, blinkMinHz, blinkMaxHz, blinkMinimumGain;
    private readonly ConfigEntry<double> darknessStart, darknessMinimumGain, bobPixels, bobHz, responseSeconds;
    private bool disposed;

    internal FaithHudFeedback(ConfigFile config)
    {
        enabled = config.Bind("FaithHudFeedback", "Enabled", true, "Enable low-faith and darkness visuals on Radiance food icons.");
        blinkEnabled = config.Bind("FaithHudFeedback", "BlinkEnabled", true, "Blink food icons below the low-faith threshold.");
        darknessEnabled = config.Bind("FaithHudFeedback", "DarknessEnabled", true, "Dim food icons in darkness; bob is driven by low faith.");
        threshold = Bind(config, "LowFaithThreshold", 20, 1, 100, "Faith value at or below which icon blinking begins.");
        blinkMinHz = Bind(config, "BlinkMinHz", .75, .1, 5, "Blink frequency at the threshold, in cycles per second.");
        blinkMaxHz = Bind(config, "BlinkMaxHz", 2.5, .1, 5, "Blink frequency near zero faith, in cycles per second.");
        blinkMinimumGain = Bind(config, "BlinkMinimumGain", .55, .2, 1, "Minimum icon brightness during a blink.");
        darknessStart = Bind(config, "DarknessStart", .15, 0, .95, "Environment darkness below which the HUD remains unchanged.");
        darknessMinimumGain = Bind(config, "DarknessMinimumGain", .45, .2, 1, "Icon brightness at full environmental darkness.");
        bobPixels = Bind(config, "DarknessBobPixels", 1.5, 0, 6, "Maximum one-sided low-faith bob in HUD pixels (legacy DarknessBobPixels key).");
        bobHz = Bind(config, "DarknessBobHz", 2.2, .1, 5, "Low-faith bob frequency, in cycles per second (legacy DarknessBobHz key).");
        responseSeconds = Bind(config, "DarknessResponseSeconds", .2, 0, 1, "Smoothing time for entering and leaving darkness.");
    }

    private static ConfigEntry<double> Bind(ConfigFile config, string key, double value, double min, double max, string help)
        => config.Bind("FaithHudFeedback", key, value,
            new ConfigDescription(help, new AcceptableValueRange<double>(min, max)));

    private FaithHudSettings Settings => new FaithHudSettings(enabled.Value, blinkEnabled.Value, darknessEnabled.Value,
        threshold.Value, blinkMinHz.Value, blinkMaxHz.Value, blinkMinimumGain.Value, darknessStart.Value,
        darknessMinimumGain.Value, bobPixels.Value, bobHz.Value, responseSeconds.Value).Normalize();

    private PlayerState For(AbstractCreature creature)
        => states.GetValue(creature, key => new PlayerState(unchecked((ulong)RuntimeHelpers.GetHashCode(key))));

    private static void SetRoom(PlayerState state, Room room)
    {
        if (ReferenceEquals(state.Room, room)) return;
        state.Room = room;
        state.LastDarkness = 0;
        state.HasDarkness = false;
        state.Visual.ResetDarkness();
    }

    private static bool IsSimulationPaused(Player player)
    {
        Room room = player?.room;
        return room == null || room.game == null || SwordMath.IsSimulationPaused(
            room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
    }

    internal void Tick(Player player, FaithState faith, double dt, bool active, DarknessSystem environment)
    {
        if (disposed || player?.abstractCreature == null) return;
        PlayerState state = For(player.abstractCreature);
        SetRoom(state, player.room);
        if (active && environment != null && environment.TrySampleEnvironment(player, out double sample))
        {
            state.LastDarkness = sample;
            state.HasDarkness = true;
        }
        state.Visual.Advance(dt, active && !player.dead, faith?.Remaining ?? 100,
            state.HasDarkness ? state.LastDarkness : 0, Settings);
    }

    internal void Draw(FoodMeter meter, Player player, FaithState faith, float timeStacker, Action drawNative)
    {
        if (drawNative == null) return;
        if (disposed || player?.abstractCreature == null || meter?.circles == null)
        {
            drawNative();
            return;
        }

        PlayerState state = For(player.abstractCreature);
        SetRoom(state, player.room);
        FaithHudSettings settings = Settings;
        float visualTimeStacker = IsSimulationPaused(player) ? 1f : timeStacker;
        var frames = new Dictionary<int, FaithHudFrame>();
        var snapshots = new List<CircleSnapshot>(meter.circles.Count * 3);
        var captured = new HashSet<HUDCircle>();

        void CaptureAndApply(HUDCircle circle, FaithHudFrame frame)
        {
            if (circle == null || !captured.Add(circle)) return;
            snapshots.Add(new CircleSnapshot(circle));
            circle.fade *= (float)frame.Gain;
            circle.lastFade *= (float)frame.Gain;
        }

        try
        {
        foreach (FoodMeter.MeterCircle icon in meter.circles)
        {
            if (icon == null) continue;
            FaithHudFrame frame = state.Visual.Sample(visualTimeStacker, faith?.Remaining ?? 100, icon.number, settings);
            frames[icon.number] = frame;
            if (icon.circles != null)
                foreach (HUDCircle circle in icon.circles) CaptureAndApply(circle, frame);
            CaptureAndApply(icon.backCircle, frame);
        }

            drawNative();
            foreach (FoodMeter.MeterCircle icon in meter.circles)
            {
                if (icon == null || !frames.TryGetValue(icon.number, out FaithHudFrame frame)) continue;
                float y = icon.DrawPos(timeStacker).y + (float)frame.OffsetY;
                if (icon.circles != null)
                    foreach (HUDCircle circle in icon.circles)
                        if (circle?.sprite != null && circle.sprite.isVisible) circle.sprite.y = y;
                if (icon.gradient != null) icon.gradient.y = y;
                if (icon.backCircle?.sprite != null && icon.backCircle.sprite.isVisible)
                    icon.backCircle.sprite.y = y;
            }

            int quarterIndex = meter.showCount;
            if (meter.quarterPipShower?.quarterPips != null && meter.quarterPipShower.quarterPips.isVisible
                && quarterIndex >= 0 && quarterIndex < meter.circles.Count)
            {
                FoodMeter.MeterCircle icon = meter.circles[quarterIndex];
                if (icon != null && frames.TryGetValue(icon.number, out FaithHudFrame frame))
                    meter.quarterPipShower.quarterPips.y = icon.DrawPos(timeStacker).y + (float)frame.OffsetY;
            }
        }
        finally
        {
            for (int i = snapshots.Count - 1; i >= 0; i--) snapshots[i].Restore();
        }
    }

    internal void Clear(FoodMeter meter)
    {
        // All native circle fields are restored in Draw's finally block.
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        states = new ConditionalWeakTable<AbstractCreature, PlayerState>();
    }
}
