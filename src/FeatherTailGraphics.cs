using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace TheRadiance;

// Owns appended cosmetic sprites only. Native/DMS tail segments remain the animation skeleton.
internal sealed class FeatherTailGraphics
{
    private const string AtlasName = "theradiance_feather_render_v1";
    private readonly Func<Player, bool> isRadiance;
    private readonly Func<bool> enabled;
    private readonly Func<float> scale, widthScale, spread;
    private readonly Action<string> log;
    private readonly Dictionary<RoomCamera.SpriteLeaser, Lease> leases = new();
    private readonly ConditionalWeakTable<PlayerGraphics, Animation> animations = new();
    private FAtlasElement element;
    private bool triedAsset;

    private sealed class Animation { internal double Phase; }
    private sealed class Lease
    {
        internal readonly FSprite[] Feathers = new FSprite[FeatherLayout.Count];
        internal TailPoint[] Points;
        internal FSprite HiddenTail;
        internal bool TailVisible;
    }

    internal FeatherTailGraphics(Func<Player, bool> isRadiance, Func<bool> enabled,
        Func<float> scale, Func<float> widthScale, Func<float> spread, Action<string> log)
    {
        this.isRadiance = isRadiance; this.enabled = enabled;
        this.scale = scale; this.widthScale = widthScale; this.spread = spread; this.log = log;
    }
    internal void Attach()
    {
        On.PlayerGraphics.InitiateSprites += InitiateSprites;
        On.PlayerGraphics.DrawSprites += DrawSprites;
        On.PlayerGraphics.AddToContainer += AddToContainer;
        On.PlayerGraphics.Update += Update;
        On.RoomCamera.SpriteLeaser.CleanSpritesAndRemove += CleanSprites;
    }
    internal void Detach()
    {
        On.PlayerGraphics.InitiateSprites -= InitiateSprites;
        On.PlayerGraphics.DrawSprites -= DrawSprites;
        On.PlayerGraphics.AddToContainer -= AddToContainer;
        On.PlayerGraphics.Update -= Update;
        On.RoomCamera.SpriteLeaser.CleanSpritesAndRemove -= CleanSprites;
        foreach (Lease lease in leases.Values) Release(lease);
        leases.Clear();
    }
    private bool LoadAsset()
    {
        if (triedAsset) return element != null;
        triedAsset = true;
        string path = AssetManager.ResolveFilePath("illustrations/radiance_feather.png");
        if (!File.Exists(path))
        {
            log("Feather tail: missing illustrations/radiance_feather.png; keeping original tail. Add the artwork and restart.");
            return false;
        }
        Texture2D decoded = null;
        try
        {
            FAtlas atlas;
            if (Futile.atlasManager.DoesContainAtlas(AtlasName))
                atlas = Futile.atlasManager.GetAtlasWithName(AtlasName);
            else
            {
                // Native SafeWWWLoadTexture ignores LoadImage's bool and accepts a placeholder.
                decoded = new Texture2D(1, 1, TextureFormat.ARGB32, false);
                if (!ImageConversion.LoadImage(decoded, File.ReadAllBytes(path)))
                    throw new InvalidDataException("PNG decoding failed.");
                decoded.filterMode = FilterMode.Point;
                decoded.wrapMode = TextureWrapMode.Clamp;
                atlas = Futile.atlasManager.LoadAtlasFromTexture(AtlasName, decoded, false);
                decoded = null; // Atlas now owns the successfully decoded texture.
            }
            if (atlas.elements.Count != 1 || atlas.elements[0].sourceSize.x <= 0 || atlas.elements[0].sourceSize.y <= 0)
                throw new InvalidDataException("Expected one non-empty feather image.");
            element = atlas.elements[0];
            return true;
        }
        catch (Exception ex)
        {
            log("Feather tail: could not load PNG; keeping original tail. " + ex.Message);
            return false;
        }
        finally
        {
            if (decoded != null) UnityEngine.Object.Destroy(decoded);
        }
    }
    private void InitiateSprites(On.PlayerGraphics.orig_InitiateSprites orig, PlayerGraphics self,
        RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        if (leases.TryGetValue(leaser, out Lease previous)) { Release(previous); leases.Remove(leaser); }
        orig(self, leaser, camera);
        if (!isRadiance(self.owner as Player) || !LoadAsset()) return;
        var lease = new Lease();
        int start = leaser.sprites.Length;
        Array.Resize(ref leaser.sprites, start + FeatherLayout.Count);
        for (int i = 0; i < FeatherLayout.Count; i++)
        {
            var sprite = new FSprite(element) { anchorX = 0f, anchorY = 0.5f, isVisible = false };
            leaser.sprites[start + i] = lease.Feathers[i] = sprite;
        }
        leases.Add(leaser, lease);
        Place(leaser, lease);
    }
    private static void RestoreTail(Lease lease)
    {
        if (lease.HiddenTail != null) lease.HiddenTail.isVisible = lease.TailVisible;
        lease.HiddenTail = null;
    }
    private static void Release(Lease lease)
    {
        RestoreTail(lease);
        foreach (FSprite sprite in lease.Feathers) { sprite.isVisible = false; sprite.RemoveFromContainer(); }
    }
    private void CleanSprites(On.RoomCamera.SpriteLeaser.orig_CleanSpritesAndRemove orig, RoomCamera.SpriteLeaser self)
    {
        if (leases.TryGetValue(self, out Lease lease)) { Release(lease); leases.Remove(self); }
        orig(self);
    }
    private void AddToContainer(On.PlayerGraphics.orig_AddToContainer orig, PlayerGraphics self,
        RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
    {
        orig(self, leaser, camera, container);
        if (leases.TryGetValue(leaser, out Lease lease)) Place(leaser, lease);
    }
    private static bool Place(RoomCamera.SpriteLeaser leaser, Lease lease)
    {
        if (leaser.sprites.Length <= 2 || leaser.sprites[2].container == null) return false;
        FSprite tail = leaser.sprites[2];
        // Native tail can be in front of hips; DMS reorders it. Use the backmost native anchor.
        FSprite anchor = tail;
        for (int i = 0; i < 2; i++)
            if (leaser.sprites[i].container == tail.container
                && tail.container.GetChildIndex(leaser.sprites[i]) < tail.container.GetChildIndex(anchor))
                anchor = leaser.sprites[i];
        foreach (FSprite sprite in lease.Feathers)
        {
            if (sprite.container != tail.container) { sprite.RemoveFromContainer(); tail.container.AddChild(sprite); }
            sprite.MoveBehindOtherNode(anchor);
        }
        return true;
    }
    private void Update(On.PlayerGraphics.orig_Update orig, PlayerGraphics self)
    {
        orig(self);
        Player player = self.owner as Player;
        if (!isRadiance(player) || player.room == null) return;
        RainWorldGame game = player.room.game;
        if (!SwordMath.IsSimulationPaused(game.pauseMenu != null, game.pauseUpdate, game.GamePaused))
            animations.GetValue(self, _ => new Animation()).Phase += 1d / 40d;
    }
    private void DrawSprites(On.PlayerGraphics.orig_DrawSprites orig, PlayerGraphics self,
        RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        if (leases.TryGetValue(leaser, out Lease before)) RestoreTail(before);
        orig(self, leaser, camera, timeStacker, camPos);
        // Native draw may clean the leaser on room changes. Never keep using that disposed lease.
        if (!leases.TryGetValue(leaser, out Lease lease)) return;
        Player player = self.owner as Player;
        foreach (FSprite sprite in lease.Feathers) sprite.isVisible = false;
        if (!enabled() || !isRadiance(player) || self.tail == null || self.tail.Length == 0
            || leaser.sprites.Length <= 2 || !leaser.sprites[2].isVisible || !Place(leaser, lease)) return;
        int count = self.tail.Length + 1;
        if (lease.Points == null || lease.Points.Length != count) lease.Points = new TailPoint[count];
        Vector2 hip = Vector2.Lerp(player.bodyChunks[1].lastPos, player.bodyChunks[1].pos, timeStacker);
        lease.Points[0] = new TailPoint(hip.x, hip.y);
        for (int i = 0; i < self.tail.Length; i++)
        {
            Vector2 point = Vector2.Lerp(self.tail[i].lastPos, self.tail[i].pos, timeStacker);
            lease.Points[i + 1] = new TailPoint(point.x, point.y);
        }
        double pathLength = FeatherLayout.PathLength(lease.Points);
        if (pathLength < 0.01) return;
        double phase = animations.GetValue(self, _ => new Animation()).Phase;
        float aspect = element.sourceSize.y / element.sourceSize.x;
        for (int i = 0; i < FeatherLayout.Count; i++)
        {
            FeatherPose pose = FeatherLayout.Pose(i, phase);
            TailPoint point = FeatherLayout.Sample(lease.Points, pose.Anchor, out TailPoint tangent);
            FSprite sprite = lease.Feathers[i];
            sprite.x = (float)point.X - camPos.x;
            sprite.y = (float)point.Y - camPos.y;
            sprite.rotation = -(float)(Math.Atan2(tangent.Y, tangent.X) * 180 / Math.PI
                + pose.AngleDegrees * spread() / 28f);
            sprite.width = (float)Math.Max(24, pathLength * 0.85) * scale() * (float)pose.LengthScale;
            sprite.height = sprite.width * aspect * widthScale();
            if (pose.Mirror) sprite.scaleY = -sprite.scaleY;
            sprite.color = Color.white;
            sprite.alpha = 1f;
            sprite.isVisible = true;
        }
        lease.HiddenTail = leaser.sprites[2];
        lease.TailVisible = lease.HiddenTail.isVisible;
        lease.HiddenTail.isVisible = false;
    }
}
