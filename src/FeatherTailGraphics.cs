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

    private const int MeshSections = 8;
    private static readonly FeatherDynamics StraightCurve = new();
    private sealed class Animation
    {
        internal double Phase;
        internal Room Room;
        internal TailPoint[] Points;
        internal readonly FeatherDynamics[] Curves = new FeatherDynamics[FeatherLayout.Count];
        internal Animation() { for (int i = 0; i < Curves.Length; i++) Curves[i] = new FeatherDynamics(); }
    }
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
            var sprite = CreateMesh(element, FeatherLayout.Pose(i, 0).Mirror);
            sprite.isVisible = false;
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
    internal static TriangleMesh CreateMesh(FAtlasElement image, bool mirror)
    {
        var triangles = new TriangleMesh.Triangle[MeshSections * 2];
        for (int i = 0; i < MeshSections; i++)
        {
            int v = i * 2;
            triangles[i * 2] = new TriangleMesh.Triangle(v, v + 1, v + 2);
            triangles[i * 2 + 1] = new TriangleMesh.Triangle(v + 1, v + 3, v + 2);
        }
        var mesh = new TriangleMesh(image.name, triangles, false, false);
        for (int i = 0; i <= MeshSections; i++)
        {
            float t = i / (float)MeshSections;
            Vector2 bottom = Vector2.Lerp(image.uvBottomLeft, image.uvBottomRight, t);
            Vector2 top = Vector2.Lerp(image.uvTopLeft, image.uvTopRight, t);
            mesh.UVvertices[i * 2] = mirror ? top : bottom;
            mesh.UVvertices[i * 2 + 1] = mirror ? bottom : top;
        }
        return mesh;
    }
    private static FeatherDynamics CurveForDraw(Animation animation, Room room, int index) =>
        animation.Room == room ? animation.Curves[index] : StraightCurve;

    private static TailPoint Direction(TailPoint tangent, double angle)
    {
        angle *= Math.PI / 180;
        double cos = Math.Cos(angle), sin = Math.Sin(angle);
        return new TailPoint(tangent.X * cos - tangent.Y * sin, tangent.X * sin + tangent.Y * cos);
    }
    internal static void RenderFeather(TriangleMesh mesh, FeatherDynamics curve, TailPoint root,
        TailPoint direction, float length, float width, float stacker, Vector2 camPos)
    {
        for (int i = 0; i <= MeshSections; i++)
        {
            double along = i / (double)MeshSections;
            TailPoint p = curve.PointAt(root, direction, length, stacker, along);
            TailPoint a = curve.PointAt(root, direction, length, stacker, along - 0.001);
            TailPoint b = curve.PointAt(root, direction, length, stacker, along + 0.001);
            var tangent = new Vector2((float)(b.X - a.X), (float)(b.Y - a.Y)).normalized;
            Vector2 halfWidth = new Vector2(-tangent.y, tangent.x) * (width * 0.5f);
            Vector2 center = new Vector2((float)p.X, (float)p.Y) - camPos;
            mesh.MoveVertice(i * 2, center - halfWidth);
            mesh.MoveVertice(i * 2 + 1, center + halfWidth);
        }
        mesh.color = Color.white;
        mesh.alpha = 1f;
        mesh.isVisible = true;
    }
    private void Update(On.PlayerGraphics.orig_Update orig, PlayerGraphics self)
    {
        orig(self);
        Player player = self.owner as Player;
        if (!isRadiance(player) || player.room == null || self.tail == null || self.tail.Length == 0) return;
        RainWorldGame game = player.room.game;
        if (SwordMath.IsSimulationPaused(game.pauseMenu != null, game.pauseUpdate, game.GamePaused)) return;
        Animation animation = animations.GetValue(self, _ => new Animation());
        if (animation.Room != player.room || !enabled())
            foreach (FeatherDynamics curve in animation.Curves) curve.Reset();
        animation.Room = player.room;
        if (!enabled()) return;
        animation.Phase += 1d / 40d;
        int count = self.tail.Length + 1;
        if (animation.Points == null || animation.Points.Length != count) animation.Points = new TailPoint[count];
        animation.Points[0] = new TailPoint(player.bodyChunks[1].pos.x, player.bodyChunks[1].pos.y);
        for (int i = 0; i < self.tail.Length; i++)
            animation.Points[i + 1] = new TailPoint(self.tail[i].pos.x, self.tail[i].pos.y);
        double pathLength = FeatherLayout.PathLength(animation.Points);
        if (pathLength < 0.01) return;
        for (int i = 0; i < FeatherLayout.Count; i++)
        {
            FeatherPose pose = FeatherLayout.Pose(i, animation.Phase);
            TailPoint root = FeatherLayout.Sample(animation.Points, pose.Anchor, out TailPoint tangent);
            TailPoint direction = Direction(tangent, pose.AngleDegrees * spread() / 28);
            double length = Math.Max(24, pathLength * 0.85) * scale() * pose.LengthScale;
            animation.Curves[i].Step(root, direction, length, true);
        }
    }
    internal void ResetAfterTeleport(PlayerGraphics graphics)
    {
        if (animations.TryGetValue(graphics, out Animation animation))
            foreach (FeatherDynamics curve in animation.Curves) curve.Reset();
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
        Animation animation = animations.GetValue(self, _ => new Animation());
        double phase = animation.Phase;
        float aspect = element.sourceSize.y / element.sourceSize.x;
        for (int i = 0; i < FeatherLayout.Count; i++)
        {
            FeatherPose pose = FeatherLayout.Pose(i, phase);
            TailPoint point = FeatherLayout.Sample(lease.Points, pose.Anchor, out TailPoint tangent);
            TailPoint direction = Direction(tangent, pose.AngleDegrees * spread() / 28);
            float length = (float)Math.Max(24, pathLength * 0.85) * scale() * (float)pose.LengthScale;
            RenderFeather((TriangleMesh)lease.Feathers[i], CurveForDraw(animation, player.room, i), point, direction,
                length, length * aspect * widthScale(), timeStacker, camPos);
        }
        lease.HiddenTail = leaser.sprites[2];
        lease.TailVisible = lease.HiddenTail.isVisible;
        lease.HiddenTail.isVisible = false;
    }
}
