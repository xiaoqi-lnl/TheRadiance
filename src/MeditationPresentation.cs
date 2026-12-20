using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TheRadiance;

// A real meditation edge, independent of the number of cameras and of the
// transient FaithState reset during inactive/paused Player.Update.
internal sealed class MeditationEdge
{
    private bool meditating;
    internal bool WantsPresentation { get; private set; }
    internal bool BeganMeditating { get; private set; }

    internal bool Observe(bool frozen, bool realMeditation, int tier)
    {
        BeganMeditating = false;
        if (frozen) return false;
        BeganMeditating = realMeditation && !meditating;
        bool allowScream = SkillLearningRules.AllowsMeditationScream(tier);
        bool start = realMeditation && !meditating && allowScream;
        meditating = realMeditation;
        WantsPresentation = meditating && allowScream;
        return start;
    }
}

// Simulation clock: smoothstep of linear progress permits reversal without
// a second layer or an alpha jump. Room identity is part of the lease.
internal sealed class MeditationViewport
{
    internal const int FeatherLimit = 24;
    internal const float MaxAlpha = 0.18f;
    internal float Progress { get; private set; }
    internal float Alpha => MaxAlpha * Progress * Progress * (3f - 2f * Progress);
    internal object Room { get; private set; }

    internal bool Step(object room, bool related, bool wanted, bool paused)
    {
        bool reset = !ReferenceEquals(Room, room) || room == null || !related;
        if (reset) Progress = 0f;
        Room = related ? room : null;
        if (Room == null || paused) return reset;
        Progress = wanted ? Math.Min(1f, Progress + 1f / 24f)
                          : Math.Max(0f, Progress - 1f / 32f);
        // Avoid an extra tick from float roundoff at either endpoint.
        if (Progress < 0.000001f) Progress = 0f;
        if (Progress > 0.999999f) Progress = 1f;
        return reset;
    }

    internal static bool Visible(bool sameRoom, bool alive, bool wanted,
        float x, float y, float width, float height) =>
        sameRoom && alive && wanted && x >= 0f && y >= 0f && x <= width && y <= height;
}

// Audio lifetime is deliberately independent of the meditation edge and camera layers.
// The key is the abstract player identity, which survives room changes/re-realization.
internal sealed class MeditationAudioOccupancy
{
    private readonly Dictionary<object, Tuple<Func<bool>, Action>> active = new();

    internal bool TryStart(object player, Func<Tuple<Func<bool>, Action>> start)
    {
        if (active.TryGetValue(player, out var previous) && previous.Item1()) return false;
        active.Remove(player);
        var playback = start();
        if (playback == null) return false;
        active[player] = playback;
        return true;
    }

    internal void Sweep()
    {
        foreach (var pair in active.ToArray())
            if (!pair.Value.Item1()) active.Remove(pair.Key);
    }

    internal void Clear()
    {
        foreach (var playback in active.Values)
            playback.Item2();
        active.Clear();
    }
}

internal sealed class MeditationPresentation
{
    internal const string FeatherPath = "illustrations/radiance-meditation-feather.png";
    private const string FeatherAtlas = "theradiance_meditation_feather_v1";
    private readonly Action<string> warn;
    private readonly Func<Room, Vector2, Tuple<Func<bool>, Action>> playStart;
    private readonly MeditationAudioOccupancy audio = new();
    private readonly Dictionary<Player, MeditationEdge> players = new();
    private readonly Dictionary<RoomCamera, Overlay> cameras = new();
    private RainWorldGame session;
    private FAtlasElement feather;
    private bool attemptedFeather, renderFailed;

    internal MeditationPresentation(Action<string> warn, Func<Room, Vector2, Tuple<Func<bool>, Action>> playStart = null)
    {
        this.warn = warn;
        this.playStart = playStart ?? SkillAudio.StartMeditation;
    }

    private void EnsureSession(RainWorldGame game)
    {
        if (ReferenceEquals(session, game)) return;
        Clear();
        session = game;
    }

    internal bool Observe(Player player, Room room, bool frozen, bool realMeditation, int tier)
    {
        if (room == null)
        {
            if (players.TryGetValue(player, out MeditationEdge old)) old.Observe(false, false, 0);
            return false;
        }
        if (room.game == null || !room.game.IsStorySession) return false;
        EnsureSession(room.game);
        if (!players.TryGetValue(player, out MeditationEdge edge))
            players.Add(player, edge = new MeditationEdge());
        bool entered = edge.Observe(frozen && !player.dead, realMeditation && !player.dead, tier);
        if (entered)
            audio.TryStart((object)player.abstractCreature ?? player, () => playStart(room, player.mainBodyChunk.pos));
        return entered;
    }

    internal void Update(RainWorldGame game)
    {
        if (!game.IsStorySession) { ClearSession(game); return; }
        EnsureSession(game);
        audio.Sweep(); // Native playback completion, not the simulation clock.
        var realized = new HashSet<Player>();
        if (game.Players != null)
            foreach (AbstractCreature abstractPlayer in game.Players)
                if (abstractPlayer?.realizedCreature is Player player) realized.Add(player);
        foreach (Player player in players.Keys.ToArray())
            if (!realized.Contains(player)) players.Remove(player);

        bool paused = SwordMath.IsSimulationPaused(game.pauseMenu != null, game.pauseUpdate, game.GamePaused);
        if (renderFailed) return;
        try
        {
            var current = new HashSet<RoomCamera>();
            if (game.cameras != null)
                foreach (RoomCamera camera in game.cameras)
                {
                    if (camera == null || !current.Add(camera)) continue;
                    UpdateCamera(camera, paused);
                }
            foreach (RoomCamera camera in cameras.Keys.ToArray())
                if (!current.Contains(camera)) Remove(camera);
        }
        catch (Exception error)
        {
            // A missing/incompatible presentation seam cannot interrupt gameplay.
            renderFailed = true;
            foreach (RoomCamera camera in cameras.Keys.ToArray()) Remove(camera);
            warn?.Invoke("Meditation screen presentation unavailable: " + error.Message);
        }
    }

    private void UpdateCamera(RoomCamera camera, bool paused)
    {
        Room room = camera.room;
        bool related = false, wanted = false;
        Vector2 size = camera.sSize;
        if (room != null)
            foreach (var item in players)
            {
                Player player = item.Key;
                if (!ReferenceEquals(player.room, room)) continue;
                related = true;
                if (player.dead || !item.Value.WantsPresentation || player.bodyChunks == null) continue;
                foreach (BodyChunk chunk in player.bodyChunks)
                {
                    if (chunk == null) continue;
                    Vector2 point = chunk.pos - camera.pos;
                    if (MeditationViewport.Visible(true, true, true, point.x, point.y, size.x, size.y))
                    { wanted = true; break; }
                }
                if (wanted) break;
            }

        if (cameras.TryGetValue(camera, out Overlay overlay) &&
            (!related || !ReferenceEquals(overlay.Room, room)))
        {
            Remove(camera);
            overlay = null;
        }
        if (room == null || !related || size.x <= 0f || size.y <= 0f) { Remove(camera); return; }
        if (overlay == null)
        {
            if (!wanted || paused) return;
            // The native HUD layer is a sibling of the world layers; insert our
            // private container immediately behind it, never inside a world shader.
            FContainer hud = camera.ReturnFContainer("HUD");
            if (hud?.container == null) return;
            overlay = new Overlay(room, GetFeather());
            cameras.Add(camera, overlay);
        }
        FContainer hudLayer = camera.ReturnFContainer("HUD");
        if (hudLayer?.container == null) { Remove(camera); return; }
        overlay.Place(hudLayer);
        overlay.Tick(size, wanted, paused);
        if (overlay.Opacity == 0f && !wanted) Remove(camera);
    }

    private FAtlasElement GetFeather()
    {
        if (attemptedFeather) return feather;
        attemptedFeather = true;
        Texture2D decoded = null;
        try
        {
            string path = AssetManager.ResolveFilePath(FeatherPath);
            if (!File.Exists(path)) throw new FileNotFoundException(FeatherPath);
            FAtlas atlas;
            if (Futile.atlasManager.DoesContainAtlas(FeatherAtlas))
                atlas = Futile.atlasManager.GetAtlasWithName(FeatherAtlas);
            else
            {
                decoded = new Texture2D(1, 1, TextureFormat.ARGB32, false);
                if (!ImageConversion.LoadImage(decoded, File.ReadAllBytes(path)) ||
                    !PlagueRingArt.HasVisiblePixels(decoded.GetPixels32()))
                    throw new InvalidDataException("Invalid or fully transparent feather PNG.");
                decoded.filterMode = FilterMode.Bilinear;
                decoded.wrapMode = TextureWrapMode.Clamp;
                atlas = Futile.atlasManager.LoadAtlasFromTexture(FeatherAtlas, decoded, false);
                decoded = null; // atlas owns the shared texture
            }
            if (atlas.elements.Count != 1 || atlas.elements[0].sourceSize.x <= 0 ||
                atlas.elements[0].sourceSize.y <= 0) throw new InvalidDataException("Invalid feather dimensions.");
            feather = atlas.elements[0];
        }
        catch (Exception error)
        {
            warn?.Invoke("Meditation feather unavailable; filter remains enabled. Waiting for user PNG: " + error.Message);
        }
        finally { if (!ReferenceEquals(decoded, null)) UnityEngine.Object.Destroy(decoded); }
        return feather;
    }

    private void Remove(RoomCamera camera)
    {
        if (!cameras.TryGetValue(camera, out Overlay overlay)) return;
        cameras.Remove(camera);
        overlay.Dispose();
    }

    internal void ClearSession(RainWorldGame game)
    { if (ReferenceEquals(session, game)) Clear(); }

    internal void Clear()
    {
        foreach (RoomCamera camera in cameras.Keys.ToArray()) Remove(camera);
        players.Clear();
        audio.Clear();
        session = null;
        renderFailed = false;
    }

    private sealed class Overlay
    {
        private sealed class Feather
        {
            internal FSprite Sprite;
            internal MeditationFeatherState Motion;
        }

        private readonly FContainer layer = new();
        private readonly TriangleMesh maskMesh;
        private readonly FAtlasElement art;
        private readonly MeditationViewport fade = new();
        private readonly List<Feather> feathers = new();
        private readonly System.Random random = new();
        private float spawnAccumulator, previousHeight, previousWidth, flowClock;
        private bool prewarmed;
        internal Room Room { get; }
        internal float Opacity => fade.Alpha;

        internal Overlay(Room room, FAtlasElement art)
        {
            Room = room;
            this.art = art;
            maskMesh = CreateFilterMesh();
            layer.AddChild(maskMesh);
        }

        internal void Place(FContainer hud)
        {
            if (layer.container != hud.container)
            {
                layer.RemoveFromContainer();
                hud.container.AddChild(layer);
            }
            // Match the camera's HUD transform (including viewport offsets) while
            // keeping our layer a sibling beneath native HUD nodes.
            layer.x = hud.x;
            layer.y = hud.y;
            layer.scaleX = hud.scaleX;
            layer.scaleY = hud.scaleY;
            layer.rotation = hud.rotation;
            // Reassert ordering if another mod/native code moved the HUD.
            if (layer.container.GetChildIndex(layer) != layer.container.GetChildIndex(hud) - 1)
                layer.MoveBehindOtherNode(hud);
        }

        internal void Tick(Vector2 size, bool wanted, bool paused)
        {
            fade.Step(Room, true, wanted, paused);
            if (!paused) flowClock += 1f / 40f;
            float maskOpacity = fade.Alpha / FuryFlowGeometry.MaxAlpha;
            FuryFlowGeometry.BuildPaths(size.x, size.y, flowClock,
                maskMesh.vertices, maskMesh.verticeColors);
            // TriangleMesh.alpha rewrites every custom vertex alpha; keep the
            // spatial soft edge by multiplying the freshly generated profile.
            FuryFlowGeometry.ScaleVertexAlpha(maskMesh.verticeColors, maskOpacity);
            maskMesh.isVisible = fade.Alpha > 0f;
            maskMesh.Refresh();
            if (art == null) return;

            if (previousHeight > 0f && (previousHeight != size.y || previousWidth != size.x))
                foreach (Feather item in feathers)
                { item.Motion.Y *= size.y / previousHeight; item.Motion.X *= size.x / previousWidth; }
            previousHeight = size.y;
            previousWidth = size.x;

            if (!paused)
            {
                if (wanted)
                {
                    if (!prewarmed)
                    {
                        prewarmed = true;
                        for (int i = 0; i < MeditationFeatherDynamics.PerLayerLimit; i++)
                        { Spawn(size, false, true); Spawn(size, true, true); }
                    }
                    spawnAccumulator += MeditationFeatherDynamics.RatePerLayer * 2f / 40f;
                    while (spawnAccumulator >= 1f && feathers.Count < MeditationViewport.FeatherLimit)
                    {
                        spawnAccumulator -= 1f;
                        bool background = CountLayer(true) < CountLayer(false);
                        Spawn(size, background, false);
                    }
                }
                else spawnAccumulator = 0f;
                for (int i = feathers.Count - 1; i >= 0; i--)
                {
                    Feather item = feathers[i];
                    const float dt = 1f / 40f;
                    float ppu = MeditationFeatherDynamics.PixelsPerWorldUnit(size.y);
                    if (!item.Motion.Step(dt, ppu, size.x))
                    { item.Sprite.RemoveFromContainer(); feathers.RemoveAt(i); }
                }
            }
            foreach (Feather item in feathers)
            {
                item.Sprite.x = item.Motion.X;
                item.Sprite.y = item.Motion.Y;
                item.Sprite.rotation = item.Motion.Rotation;
                item.Sprite.alpha = item.Motion.Opacity * (fade.Alpha / MeditationViewport.MaxAlpha);
            }
        }

        private int CountLayer(bool background)
        {
            int count = 0;
            foreach (Feather item in feathers) if (item.Motion.Background == background) count++;
            return count;
        }

        private static TriangleMesh CreateFilterMesh()
        {
            // Original 21-part Fury placement becomes 63 flowing, forked ribbons.
            // Per-vertex alpha feathers the cross-section and both ends.
            TriangleMesh.Triangle[] triangles = FuryFlowGeometry.CreateTriangles();
            var mesh = new TriangleMesh("Futile_White", triangles, true, false) { isVisible = false };
            int vertexCount = FuryFlowGeometry.PathCount * FuryFlowGeometry.VerticesPerPath;
            if (mesh.vertices == null || mesh.vertices.Length != vertexCount ||
                mesh.verticeColors == null || mesh.verticeColors.Length != vertexCount)
                throw new InvalidOperationException("TriangleMesh does not expose vertex colors for the Fury flow filter.");
            return mesh;
        }

        private void Spawn(Vector2 size, bool background, bool prewarm)
        {
            float maxDimension = Math.Max(art.sourceSize.x, art.sourceSize.y);
            MeditationFeatherState motion = MeditationFeatherDynamics.CreateState(random,
                size.x, size.y, maxDimension, background, prewarm);
            var sprite = new FSprite(art.name)
            {
                scale = motion.Scale,
                alpha = 0f
            };
            layer.AddChild(sprite);
            feathers.Add(new Feather { Sprite = sprite, Motion = motion });
        }

        internal void Dispose()
        {
            foreach (Feather item in feathers) item.Sprite.RemoveFromContainer();
            feathers.Clear();
            maskMesh.RemoveFromContainer();
            layer.RemoveFromContainer();
        }
    }
}
