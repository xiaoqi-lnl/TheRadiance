using System;
using System.Reflection;
using UnityEngine;

internal static partial class Program
{
    private static void TeleportGravityNative()
    {
        var failed = new Fixture(); OpenRoom(failed.Room); Pair(failed.Owner);
        object system = NewTeleportSystem(), faith = NewFaith(20);
        False(CastTeleport(failed.Owner, faith, NewTeleportState(), new Vector2(400, 100), 120, 5, 1));
        Near(1, TeleportGravityScale(system, failed.Owner));

        CastUp(system, failed.Owner, faith);
        Near(0, TeleportGravityScale(system, failed.Owner));
        for (int frame = 0; frame < 20; frame++)
        {
            Near(frame / 19f, TeleportGravityScale(system, failed.Owner));
            AdvanceTeleportGravity(system, failed.Owner);
        }
        Near(1, TeleportGravityScale(system, failed.Owner));

        for (int i = 0; i < 40; i++) TeleportTick(system, failed.Owner, faith, true, true, false, Vector2.zero);
        CastUp(system, failed.Owner, faith);
        for (int i = 0; i < 4; i++) AdvanceTeleportGravity(system, failed.Owner);
        float beforeFailedRetry = TeleportGravityScale(system, failed.Owner);
        False(CastTeleport(failed.Owner, NewFaith(20), NewTeleportState(), new Vector2(500, 500), 120, 5, 1));
        Near(beforeFailedRetry, TeleportGravityScale(system, failed.Owner));

        failed.Room.game.pauseUpdate = true;
        for (int i = 0; i < 5; i++) AdvanceTeleportGravity(system, failed.Owner);
        Near(beforeFailedRetry, TeleportGravityScale(system, failed.Owner));
        failed.Room.game.pauseUpdate = false;

        var other = new Fixture(); OpenRoom(other.Room); Pair(other.Owner);
        Near(1, TeleportGravityScale(system, other.Owner));
        CastUp(system, other.Owner, NewFaith(20));
        Near(0, TeleportGravityScale(system, other.Owner));
        for (int i = 0; i < 3; i++) AdvanceTeleportGravity(system, failed.Owner);
        Near(0, TeleportGravityScale(system, other.Owner));

        for (int i = 0; i < 40; i++) TeleportTick(system, failed.Owner, faith, true, true, false, Vector2.zero);
        CastUp(system, failed.Owner, faith);
        Near(0, TeleportGravityScale(system, failed.Owner));

        var moved = new Fixture(); OpenRoom(moved.Room); Pair(moved.Owner);
        object movedSystem = NewTeleportSystem(); CastUp(movedSystem, moved.Owner, NewFaith(20));
        moved.Owner.room = NewRoom();
        AdvanceTeleportGravity(movedSystem, moved.Owner);
        Near(1, TeleportGravityScale(movedSystem, moved.Owner));

        var dead = new Fixture(); OpenRoom(dead.Room); Pair(dead.Owner);
        object deadSystem = NewTeleportSystem(); CastUp(deadSystem, dead.Owner, NewFaith(20));
        Set(dead.Owner, "dead", true);
        AdvanceTeleportGravity(deadSystem, dead.Owner);
        Near(1, TeleportGravityScale(deadSystem, dead.Owner));

        var shortcut = new Fixture(); OpenRoom(shortcut.Room); Pair(shortcut.Owner);
        object shortcutSystem = NewTeleportSystem(); CastUp(shortcutSystem, shortcut.Owner, NewFaith(20));
        Set(shortcut.Owner, "inShortcut", true);
        AdvanceTeleportGravity(shortcutSystem, shortcut.Owner);
        Near(1, TeleportGravityScale(shortcutSystem, shortcut.Owner));

        var cleared = new Fixture(); OpenRoom(cleared.Room); Pair(cleared.Owner);
        object clearedSystem = NewTeleportSystem(); CastUp(clearedSystem, cleared.Owner, NewFaith(20));
        clearedSystem.GetType().GetMethod("Clear", Hidden).Invoke(clearedSystem, new object[] { cleared.Room.game });
        Near(1, TeleportGravityScale(clearedSystem, cleared.Owner));

        TeleportGravityNativePhysics();
    }

    private static void TeleportGravityNativePhysics()
    {
        var f = new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
        f.Room.gravity = 1f;
        Set(f.Owner, "gravity", 1f); Set(f.Owner, "airFriction", 1f);
        BodyChunk chunk = f.Owner.bodyChunks[0];
        chunk.vel = Vector2.zero;
        RunTeleportGravity(f.Owner, 0f, () => chunk.vel.y -= f.Owner.gravity);
        Near(0, chunk.vel.y); Near(1, f.Owner.gravity);

        chunk.vel = Vector2.zero;
        RunTeleportGravity(f.Owner, 0.5f, () => chunk.vel.y -= f.Owner.gravity);
        Near(-0.5f, chunk.vel.y); Near(1, f.Owner.gravity);

        chunk.vel = Vector2.zero;
        RunTeleportGravity(f.Owner, 0f, () => {
            ApplyNativeFlightGravity(f.Owner, chunk, 0.22f);
            chunk.vel.y -= f.Owner.gravity;
        });
        Near(0, chunk.vel.y);
        chunk.vel = Vector2.zero;
        RunTeleportGravity(f.Owner, 0.5f, () => {
            ApplyNativeFlightGravity(f.Owner, chunk, 0.22f);
            chunk.vel.y -= f.Owner.gravity;
        });
        Near(-0.11f, chunk.vel.y);
        Near(1, f.Owner.gravity);

        var swimmer = CreateSwimmer(Player.AnimationIndex.None, 1f);
        swimmer.Player.bodyChunks[0].vel = Vector2.zero;
        Set(swimmer.Player, "waterFriction", 1f);
        float nativeBuoyancy = swimmer.Player.buoyancy * swimmer.Player.EffectiveRoomGravity * swimmer.Player.bodyChunks[0].submersion;
        RunTeleportGravity(swimmer.Player, 0f, () => {
            swimmer.Player.bodyChunks[0].vel.y -= swimmer.Player.gravity;
            swimmer.Player.bodyChunks[0].vel.y += swimmer.Player.buoyancy * swimmer.Player.EffectiveRoomGravity * swimmer.Player.bodyChunks[0].submersion;
        });
        Near(nativeBuoyancy, swimmer.Player.bodyChunks[0].vel.y);

        bool threw = false;
        try { RunTeleportGravity(f.Owner, 0.25f, () => throw new InvalidOperationException("test")); }
        catch (TargetInvocationException error) when (error.InnerException is InvalidOperationException) { threw = true; }
        True(threw); Near(1, f.Owner.gravity);
    }

    private static void CastUp(object system, Player player, object faith)
    {
        TeleportTick(system, player, faith, true, true, true, Vector2.up);
        CosmeticSprite marker = TeleportMarker(player.room);
        True(marker != null, "upward teleport preview missing");
        DrawMarker(marker, player.room);
        TeleportTick(system, player, faith, true, true, false, Vector2.up);
        True(TeleportGravityScale(system, player) < 1f, "successful upward teleport did not start gravity recovery");
    }

    private static float TeleportGravityScale(object system, Player player) =>
        (float)system.GetType().GetMethod("GravityScaleFor", Hidden).Invoke(system, new object[] { player });

    private static void AdvanceTeleportGravity(object system, Player player) =>
        system.GetType().GetMethod("AdvanceGravityRamp", Hidden).Invoke(system, new object[] { player });

    private static void RunTeleportGravity(Player player, float scale, Action update) =>
        typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.TeleportGravityPhysics", true)
            .GetMethod("RunWithScale", Hidden).Invoke(null, new object[] { player, scale, update });

    private static void ApplyNativeFlightGravity(Player player, BodyChunk chunk, float gravityScale)
    {
        object[] args = { player.gravity, gravityScale, 0f, 0f, 6f, 0.22f, 1f, chunk.vel.x, chunk.vel.y };
        Plugin.GetType("TheRadiance.FlightMath", true).GetMethod("Apply", Hidden).Invoke(null, args);
        chunk.vel = new Vector2((float)args[7], (float)args[8]);
    }
}
