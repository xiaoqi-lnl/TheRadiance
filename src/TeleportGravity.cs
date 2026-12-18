using System;
using UnityEngine;

namespace TheRadiance;

internal sealed class TeleportGravityRamp
{
    internal const int RecoveryFrames = 20;
    private const int LastRampFrame = RecoveryFrames - 1;

    private Room room;
    private RainWorldGame game;
    private int elapsedFrames;
    private bool active;

    internal float ScaleFor(Player player)
    {
        if (!active) return 1f;
        if (!Matches(player))
        {
            Clear();
            return 1f;
        }
        return Mathf.Clamp01(elapsedFrames / (float)LastRampFrame);
    }

    internal void Begin(Player player)
    {
        Clear();
        if (player?.room == null || player.dead || player.inShortcut || player.enteringShortCut.HasValue) return;
        room = player.room;
        game = room.game;
        active = game != null;
    }

    internal void Advance(Player player)
    {
        if (!active) return;
        if (!Matches(player))
        {
            Clear();
            return;
        }
        if (game != null && SwordMath.IsSimulationPaused(game.pauseMenu != null, game.pauseUpdate, game.GamePaused)) return;
        if (elapsedFrames >= LastRampFrame)
        {
            Clear();
            return;
        }
        elapsedFrames++;
    }

    internal void Clear()
    {
        room = null;
        game = null;
        elapsedFrames = 0;
        active = false;
    }

    private bool Matches(Player player) => player != null && !player.dead && !player.inShortcut
        && !player.enteringShortCut.HasValue && room != null && player.room == room
        && player.room.game == game;
}

internal static class TeleportGravityPhysics
{
    internal static void RunWithScale(Player player, float scale, Action update)
    {
        if (scale >= 1f)
        {
            update();
            return;
        }

        float localGravity = player.GetLocalGravity();
        player.SetLocalGravity(localGravity * Mathf.Clamp01(scale));
        try
        {
            update();
        }
        finally
        {
            player.SetLocalGravity(localGravity);
        }
    }
}
