using System;
using System.Globalization;
using System.Runtime.CompilerServices;
using BepInEx.Logging;

namespace TheRadiance;

[Flags]
internal enum DamageDiagnosticEvent { Spawn = 1, Laser = 2, Sword = 4 }

// Temporary, read-only snapshots: one initial state and first successful attacks per player/game.
internal static class DamageDiagnostics
{
    private sealed class Seen { internal DamageDiagnosticEvent Events; }
    private static ConditionalWeakTable<RainWorldGame, ConditionalWeakTable<Player, Seen>> sessions = new();

    internal static void Clear() => sessions = new();

    internal static void Record(Player player, DamageDiagnosticEvent kind, ManualLogSource log,
        float? configured = null, float? selectedBase = null, double? darknessMultiplier = null,
        float? inputDamage = null, float? finalDamage = null)
    {
        if (log == null || player?.SlugCatClass?.value != "Radiance" ||
            !DivineProgression.TryGetTier(player, out int tier)) return;
        RainWorldGame game = player.room.game;
        Seen seen = sessions.GetValue(game, _ => new ConditionalWeakTable<Player, Seen>()).GetValue(player, _ => new Seen());
        if ((seen.Events & kind) != 0) return;
        DeathPersistentSaveData data = game.GetStorySession.saveState.deathPersistentSaveData;
        string hudRaw = "unknown";
        if (game.cameras != null)
            foreach (RoomCamera camera in game.cameras)
                if (ReferenceEquals(camera?.hud?.owner, player) && camera.hud.karmaMeter != null)
                { hudRaw = camera.hud.karmaMeter.displayKarma.x.ToString(CultureInfo.InvariantCulture); break; }
        int? terminal = DivineProgression.DiagnosticDeathTerminalKarma(data);
        seen.Events |= kind;
        log.LogInfo(FormattableString.Invariant($"[DamageDiag] event={kind.ToString().ToLowerInvariant()} game={RuntimeHelpers.GetHashCode(game)} player={RuntimeHelpers.GetHashCode(player)} rawKarma={data.karma} cap={data.karmaCap} deathTerminal={(terminal.HasValue ? terminal.Value.ToString(CultureInfo.InvariantCulture) : "none")} tier={tier} learnedStage={SkillLearning.Stage(data)} hudRaw={hudRaw} configured={Number(configured)} selectedBase={Number(selectedBase)} darknessMultiplier={Number(darknessMultiplier)} inputDamage={Number(inputDamage)} finalDamage={Number(finalDamage)}"));
    }

    private static string Number(double? value) => value.HasValue ? value.Value.ToString("R", CultureInfo.InvariantCulture) : "NA";
}
