using System;
using HUD;
using UnityEngine;

namespace TheRadiance;

/// <summary>Optional in-game hotkey control to step or max Radiance's divine tier (1-10).</summary>
internal sealed class DebugTierControl
{
    private const string CharacterId = "Radiance";
    private readonly Func<bool> enabled;
    private readonly Func<KeyCode> decreaseKey;
    private readonly Func<KeyCode> increaseKey;
    private readonly Func<KeyCode> maxTierKey;
    private readonly Func<Player, bool> isRadiance;
    private readonly Action<string> log;
    private int lastHandledFrame = -1;
    private int lastMaxFaithFrame = -1;

    internal DebugTierControl(
        Func<bool> enabled,
        Func<KeyCode> decreaseKey,
        Func<KeyCode> increaseKey,
        Func<KeyCode> maxTierKey,
        Func<Player, bool> isRadiance,
        Action<string> log)
    {
        this.enabled = enabled ?? throw new ArgumentNullException(nameof(enabled));
        this.decreaseKey = decreaseKey ?? throw new ArgumentNullException(nameof(decreaseKey));
        this.increaseKey = increaseKey ?? throw new ArgumentNullException(nameof(increaseKey));
        this.maxTierKey = maxTierKey ?? throw new ArgumentNullException(nameof(maxTierKey));
        this.isRadiance = isRadiance ?? throw new ArgumentNullException(nameof(isRadiance));
        this.log = log;
    }

    internal bool TryUpdate(RainWorldGame game, out int newTier)
    {
        newTier = 0;
        if (!enabled() || game == null || !game.IsStorySession || game.StoryCharacter?.value != CharacterId)
            return false;
        if (SwordMath.IsSimulationPaused(game.pauseMenu != null, game.pauseUpdate, game.GamePaused))
            return false;

        int frame = Time.frameCount;
        if (lastHandledFrame == frame) return false;

        DeathPersistentSaveData data = game.GetStorySession?.saveState?.deathPersistentSaveData;
        int? targetKarma = ReadTargetKarma(data);
        if (!targetKarma.HasValue) return false;
        if (!HasLivingRadiancePlayer(game)) return false;

        int newKarma = targetKarma.Value;
        lastHandledFrame = frame;
        newTier = DivineProgressionRules.TierFromKarma(newKarma);

        data.karma = newKarma;
        data.karmaCap = DivineProgressionRules.MaximumKarma;
        SkillLearning.MigrateOrObserve(data, newTier);
        RefreshKarmaMeters(game, newKarma, data.karmaCap);
        log?.Invoke($"[DebugTier] Set Radiance tier to {newTier} (karma={newKarma}).");
        return true;
    }

    internal bool TryFillMaxFaith(
        RainWorldGame game,
        KeyCode maxFaithKey,
        Func<Player, FaithState> stateFor,
        Action<Player, FaithState> syncBonus,
        Action<Player, FaithState> mirrorFood,
        out FaithState primaryFaith)
    {
        primaryFaith = null;
        if (!enabled() || game == null || !game.IsStorySession || game.StoryCharacter?.value != CharacterId)
            return false;
        if (SwordMath.IsSimulationPaused(game.pauseMenu != null, game.pauseUpdate, game.GamePaused))
            return false;
        if (!IsPressed(maxFaithKey) || stateFor == null)
            return false;

        int frame = Time.frameCount;
        if (lastMaxFaithFrame == frame) return false;
        if (game.Players == null) return false;

        var livingPlayers = new System.Collections.Generic.List<Player>();
        foreach (AbstractCreature abstractPlayer in game.Players)
        {
            if (abstractPlayer?.realizedCreature is Player player && isRadiance(player)
                && !player.dead && abstractPlayer.state?.dead != true)
                livingPlayers.Add(player);
        }
        if (livingPlayers.Count == 0) return false;

        lastMaxFaithFrame = frame;

        foreach (Player player in livingPlayers)
        {
            FaithState faith = stateFor(player);
            if (faith == null) continue;
            syncBonus?.Invoke(player, faith);
            faith.FillToMaximum();
            syncBonus?.Invoke(player, faith);
            mirrorFood?.Invoke(player, faith);
            primaryFaith ??= faith;
        }
        if (primaryFaith == null) return false;

        RefreshFoodMeters(game);
        log?.Invoke($"[DebugTier] Filled Radiance faith to {primaryFaith.Remaining:F0} / {primaryFaith.EffectiveMaximum:0}.");
        return true;
    }

    private static void RefreshFoodMeters(RainWorldGame game)
    {
        if (game.cameras == null) return;
        foreach (RoomCamera camera in game.cameras)
        {
            FoodMeter foodMeter = camera?.hud?.foodMeter;
            if (foodMeter != null)
                foodMeter.visibleCounter = Math.Max(foodMeter.visibleCounter, 120);
        }
    }

    private int? ReadTargetKarma(DeathPersistentSaveData data)
    {
        if (data == null) return null;
        if (IsPressed(maxTierKey())) return DivineProgressionRules.MaximumKarma;
        if (IsPressed(increaseKey())) return DivineProgressionRules.AdjustKarma(data.karma, 1);
        if (IsPressed(decreaseKey())) return DivineProgressionRules.AdjustKarma(data.karma, -1);
        return null;
    }

    private static bool IsPressed(KeyCode key) => key != KeyCode.None && Input.GetKeyDown(key);

    private bool HasLivingRadiancePlayer(RainWorldGame game)
    {
        if (game.Players == null) return false;
        foreach (AbstractCreature abstractPlayer in game.Players)
        {
            if (abstractPlayer?.realizedCreature is Player player && isRadiance(player)
                && !player.dead && abstractPlayer.state?.dead != true)
                return true;
        }
        return false;
    }

    private static void RefreshKarmaMeters(RainWorldGame game, int newKarma, int karmaCap)
    {
        if (game.cameras == null) return;
        foreach (RoomCamera camera in game.cameras)
        {
            KarmaMeter meter = camera?.hud?.karmaMeter;
            if (meter == null) continue;
            meter.displayKarma = new RWCustom.IntVector2(newKarma, karmaCap);
            meter.UpdateGraphic();
            meter.forceVisibleCounter = 120;
        }
    }
}
