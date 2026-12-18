using System;
using System.Collections.Generic;
using System.Reflection;
using System.IO;
using UnityEngine;
using MoreSlugcats;
namespace TheRadiance;

public sealed partial class Plugin
{
    private static List<string> Entries(Player p) => p.room.game.GetStorySession.saveState.miscWorldSaveData.unrecognizedSaveStrings;
    private Journey journey;
    private static readonly FieldInfo Loader = typeof(OverWorld).GetField("worldLoader", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo Destination = typeof(WorldLoader).GetField("world", BindingFlags.Instance | BindingFlags.NonPublic);
    private static Vector2 Anchor(DreamPoint d) => new(d.X, d.Y);
    private static void Land(Player p, DreamPoint d)
    {
        for (int i = 0; i < p.bodyChunks.Length; i++)
        {
            p.bodyChunks[i].HardSetPosition(Anchor(d) + Vector2.up * (i == 0 ? 12f : 0f));
            p.bodyChunks[i].vel = Vector2.zero;
        }
        p.jumpBoost = 0; p.wantToJump = 0; p.enteringShortCut = null; p.shortcutDelay = 30;
    }
    private void Gate(Player p, FaithState faith, DreamAction action)
    {
        var room = p.room; var game = room.game; var ow = game.overWorld;
        if (!game.IsStorySession || room.world.singleRoomWorld || room.abstractRoom.gate || room.abstractRoom.shelter ||
           room.regionGate != null || room.lockedShortcuts.Count > 0 || game.cameras[0].AboutToSwitchRoom ||
           ow.specialWarpCallback != null || ow.warpWorldLoader != null || Loader == null || Destination == null || Loader.GetValue(ow) != null)
        { DreamNotice("这里无法使用梦门"); return; }
        bool set = action == DreamAction.Set;
        int cost = set ? 5 : 10;
        if (faith.Remaining <= cost) { DreamNotice("信仰不足 · 需保留生命"); return; }
        if (set)
        {
            Vector2 pos = p.bodyChunks[1].pos;
            int cam = room.CameraViewingPoint(pos);
            if (!IsGrounded(p) || cam < 0 || p.Submersion > .5f || room.GetTile(pos).Solid ||
                room.GetTile(pos + Vector2.up * 16).Solid || room.GetTile(pos).shortCut != 0)
            { DreamNotice("请在平坦的地面设置梦门"); return; }
            var d = new DreamPoint
            {
                Region = room.world.name,
                Room = room.abstractRoom.name,
                X = Mathf.RoundToInt(pos.x),
                Y = Mathf.RoundToInt(pos.y),
                Camera = cam
            };
            if (!faith.TrySpend(cost)) return;
            d.Store(Entries(p)); point = d;
            DreamNotice("梦门已设置  ·  " + d.Room + "  −5"); return;
        }
        if (point == null) { DreamNotice("还没有设置梦门"); return; }
        if (point.Room == room.abstractRoom.name)
        {
            if (point.X >= room.PixelWidth || point.Y >= room.PixelHeight || point.Camera >= room.cameraPositions.Length || room.GetTile(Anchor(point)).Solid) { DreamNotice("落点已失效"); return; }
            if (!faith.TrySpend(cost)) return;
            Land(p, point);
            if (game.cameras[0].currentCameraPosition != point.Camera) game.cameras[0].MoveCamera(point.Camera);
            DreamNotice("已返回梦门  −10"); return;
        }
        bool local = room.world.name == point.Region;
        if (!Array.Exists(ow.regions, r => r.name == point.Region) ||
            (local && room.world.GetAbstractRoom(point.Room) == null) ||
            !File.Exists(WorldLoader.FindRoomFile(point.Room, false, ".txt", false)))
        { DreamNotice("梦门所在房间不可用"); return; }
        var data = new Watcher.WarpPoint.WarpPointData(null)
        {
            RegionString = point.Region,
            destRoom = point.Room,
            destCam = point.Camera,
            destPos = Anchor(point),
            destTimeline = game.TimelinePoint
        };
        journey = new Journey(this, p, point, faith);
        try
        {
            ow.InitiateSpecialWarp_WarpPoint(journey, data, true);
            if (local) ow.readyForWarp = true;
            DreamNotice("正在前往  " + point.Room);
        }
        catch (Exception ex) { AbortJourney(ow); Logger.LogError(ex); }
    }
    private void AbortJourney(OverWorld ow)
    {
        if (journey != null && ow.specialWarpCallback == journey)
        {
            ow.specialWarpCallback = null; ow.readyForWarp = false; ow.currentSpecialWarp = null;
            Loader.SetValue(ow, null);
        }
        journey = null; DreamNotice("梦门传送取消，未扣费");
    }
    private void DreamWorldLoaded(On.OverWorld.orig_WorldLoaded orig, OverWorld ow, bool warp)
    {
        var j = journey;
        if (j == null || ow.specialWarpCallback != j) { orig(ow, warp); return; }
        var loader = Loader.GetValue(ow);
        var target = loader == null ? ow.activeWorld : Destination.GetValue(loader) as World;
        var dest = target?.GetAbstractRoom(j.d.Room);
        if (target?.name != j.d.Region || dest == null || dest.gate || dest.shelter || dest.offScreenDen ||
            j.p.room != j.source || j.p.dead || !j.p.Consious || j.p.grabbedBy.Count != 0 || j.p.inShortcut || j.p.enteringShortCut.HasValue ||
            j.faith.Remaining <= 10 || j.d.X >= dest.size.x * 20 || j.d.Y >= dest.size.y * 20 ||
            !File.Exists(WorldLoader.FindRoomFile(dest.FileName, false, "_" + (j.d.Camera + 1) + ".png", false)))
        { AbortJourney(ow); return; }
        ow.game.cameras[0].WarpMoveCameraPrecast(dest.FileName, j.d.Camera);
        orig(ow, true);
    }
    private sealed class Journey : ISpecialWarp
    {
        internal readonly Player p; internal readonly Room source; internal readonly DreamPoint d;
        internal readonly FaithState faith; private readonly Plugin owner;
        internal Journey(Plugin plugin, Player player, DreamPoint goal, FaithState state)
        { owner = plugin; p = player; source = p.room; d = goal; faith = state; }
        public Room getSourceRoom() => source;
        public void NewWorldLoaded() => NewWorldLoaded(p.room);
        public void NewWorldLoaded(Room room)
        {
            if (owner.journey != this) return;
            owner.journey = null;
            if (room == null || p.room != room || room.abstractRoom.name != d.Room) return;
            Land(p, d); faith.TrySpend(10); MirrorFood(p, faith);
            owner.Logger.LogInfo("[Dream] landed " + d.Room);
        }
    }
}

