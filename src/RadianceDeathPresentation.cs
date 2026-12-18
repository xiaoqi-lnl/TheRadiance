using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheRadiance;

internal sealed class RadianceDeathFade
{
    private sealed class SpriteState
    {
        internal FSprite Sprite;
        internal float Alpha;
        internal bool Visible;
        internal Color[] VertexColors;
    }

    private sealed class LeaserState
    {
        internal readonly List<SpriteState> Sprites = new();
    }

    internal const int FadeTicks = 40;
    private readonly Dictionary<RoomCamera.SpriteLeaser, LeaserState> leasers = new();
    internal Player Owner { get; }
    private readonly RainWorldGame ownerGame;
    internal Room Room { get; private set; }
    internal int Age { get; private set; }
    internal bool Finished => Age >= FadeTicks;

    internal RadianceDeathFade(Player owner)
    {
        Owner = owner;
        Room = owner?.room;
        ownerGame = owner?.room?.game ?? FaithCarryover.GameFromWorld(owner?.abstractCreature?.world);
    }

    internal void BeforeDraw(RoomCamera.SpriteLeaser leaser)
    {
        if (leaser == null || !leasers.TryGetValue(leaser, out LeaserState state)) return;
        foreach (SpriteState sprite in state.Sprites)
        {
            if (sprite.Sprite == null) continue;
            if (sprite.VertexColors != null) RestoreVertexColors(sprite);
            else sprite.Sprite.alpha = sprite.Alpha;
            sprite.Sprite.isVisible = sprite.Visible;
        }
    }

    internal void Forget(RoomCamera.SpriteLeaser leaser)
    {
        if (leaser != null) leasers.Remove(leaser);
    }

    internal void AfterDraw(RoomCamera.SpriteLeaser leaser)
    {
        if (leaser?.sprites == null) return;
        if (!leasers.TryGetValue(leaser, out LeaserState state))
            leasers.Add(leaser, state = new LeaserState());
        state.Sprites.Clear();
        float factor = AlphaFactor(Age, FadeTicks);
        foreach (FSprite sprite in leaser.sprites)
        {
            if (sprite == null) continue;
            float alpha = sprite.alpha;
            bool visible = sprite.isVisible;
            Color[] vertexColors = null;
            if (sprite is TriangleMesh mesh && mesh.customColor && mesh.verticeColors != null)
            {
                vertexColors = (Color[])mesh.verticeColors.Clone();
                for (int i = 0; i < mesh.verticeColors.Length; i++)
                {
                    Color color = mesh.verticeColors[i];
                    color.a *= factor;
                    mesh.verticeColors[i] = color;
                }
            }
            state.Sprites.Add(new SpriteState { Sprite = sprite, Alpha = alpha, Visible = visible, VertexColors = vertexColors });
            if (vertexColors == null) sprite.alpha = alpha * factor;
        }
    }

    internal void Advance(bool paused)
    {
        if (!paused && Age < FadeTicks) Age++;
    }

    internal void ObserveRoom(Room room)
    {
        if (ReferenceEquals(Room, room)) return;
        Restore();
        Room = room;
    }

    internal void Restore()
    {
        foreach (LeaserState state in leasers.Values)
            foreach (SpriteState sprite in state.Sprites)
                if (sprite.Sprite != null)
                {
                    if (sprite.VertexColors == null) sprite.Sprite.alpha = sprite.Alpha;
                    sprite.Sprite.isVisible = sprite.Visible;
                    if (sprite.VertexColors != null) RestoreVertexColors(sprite);
                }
        leasers.Clear();
    }

    internal bool BelongsTo(RainWorldGame game) => ownerGame == game;

    private static void RestoreVertexColors(SpriteState state)
    {
        if (state.VertexColors != null && state.Sprite is TriangleMesh mesh && mesh.verticeColors != null)
            Array.Copy(state.VertexColors, mesh.verticeColors, Math.Min(state.VertexColors.Length, mesh.verticeColors.Length));
    }

    internal static float AlphaFactor(int age, int duration)
    {
        if (duration <= 0) return 0f;
        return 1f - Mathf.Clamp01(age / (float)duration);
    }
}

internal sealed class RadianceDeathArtwork
{
    internal const string DefaultPath = "illustrations/radiance_death_particle.png";
    private readonly string path;
    private readonly Action<string> log;
    private readonly Func<string, string> resolve;
    private readonly Func<string, string, FAtlasElement> loadElement;
    private bool attempted;
    private FAtlasElement element;

    internal RadianceDeathArtwork(string path, Action<string> log,
        Func<string, string> resolve = null, Func<string, string, FAtlasElement> loadElement = null)
    {
        this.path = path;
        this.log = log;
        this.resolve = resolve ?? AssetManager.ResolveFilePath;
        this.loadElement = loadElement ?? LoadElement;
    }

    internal FAtlasElement Get()
    {
        if (!attempted)
        {
            attempted = true;
            if (!string.IsNullOrWhiteSpace(path))
            {
                try
                {
                    string resolved = resolve(path);
                    if (!System.IO.File.Exists(resolved))
                        log?.Invoke("Optional Radiance death particle PNG missing; using gold points: " + path);
                    else
                    {
                        element = loadElement(resolved, "theradiance_death_particle_art_v1");
                        if (element == null || element.sourceSize.x <= 0 || element.sourceSize.y <= 0)
                            throw new System.IO.InvalidDataException("PNG did not produce a nonempty image.");
                    }
                }
                catch (Exception error)
                {
                    element = null;
                    log?.Invoke("Optional Radiance death particle PNG unavailable; using gold points: " + error.Message);
                }
            }
        }
        return element;
    }

    internal static FAtlasElement[] Frames(FAtlasElement sheet)
    {
        if (sheet == null || sheet.sourcePixelSize.x != 80 || sheet.sourcePixelSize.y != 479) return null;
        // Six 80px cells share the one atlas texture. The last cell starts at row 399;
        // all frames retain their transparent 80x80 canvas for stable sizing/alignment.
        int[] topRows = { 0, 80, 160, 240, 320, 399 };
        var result = new FAtlasElement[topRows.Length];
        for (int i = 0; i < topRows.Length; i++)
        {
            float bottom = (479f - topRows[i] - 80f) / 479f;
            float height = 80f / 479f;
            Rect uv = new Rect(sheet.uvRect.x, sheet.uvRect.y + sheet.uvRect.height * bottom,
                sheet.uvRect.width, sheet.uvRect.height * height);
            result[i] = new FAtlasElement
            {
                name = sheet.name + "_frame_" + (i + 1), atlas = sheet.atlas,
                sourceSize = new Vector2(80f, 80f), sourcePixelSize = new Vector2(80f, 80f),
                sourceRect = new Rect(0f, 0f, 80f, 80f), uvRect = uv,
                uvTopLeft = new Vector2(uv.x, uv.yMax), uvTopRight = new Vector2(uv.xMax, uv.yMax),
                uvBottomRight = new Vector2(uv.xMax, uv.yMin), uvBottomLeft = new Vector2(uv.x, uv.yMin)
            };
        }
        return result;
    }

    private static FAtlasElement LoadElement(string file, string atlasName) => SkillArtwork.LoadElement(file, atlasName);
}

internal sealed class RadianceDeathParticles : CosmeticSprite
{
    internal const int ParticleCount = 24;
    internal const int LifeTicks = 52;
    private struct Particle
    {
        internal Vector2 Start, Travel;
        internal float Size, Rotation;
        internal int Life;
    }

    private static readonly System.Random Random = new();
    private static readonly HashSet<RadianceDeathParticles> Active = new();
    private static readonly Color Gold = new(1f, .82f, .38f);
    private readonly Player owner;
    private readonly RainWorldGame game;
    private readonly FAtlasElement artwork;
    private readonly FAtlasElement[] artworkFrames;
    private readonly Particle[] particles = new Particle[ParticleCount];
    private int age;

    internal static int AnimationFrame(int elapsed, int stagger)
    {
        if (elapsed < stagger) return -1;
        return Mathf.Min(5, (elapsed - stagger) / 4);
    }

    internal static Vector2 TravelFor(int index, Vector2 direction, Vector2 tangent, float sample)
    {
        float distance = index % 3 == 0 ? 8f + Mathf.Clamp01(sample) * 10f : 55f + Mathf.Clamp01(sample) * 45f;
        return direction * distance + tangent * (Mathf.Clamp01(sample) * 12f - 6f);
    }

    internal static float EaseOut(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    internal static float FadeAlpha(int age, int life) => Mathf.Clamp01((life - age) / 20f);


    internal RadianceDeathParticles(Player owner, FAtlasElement artwork)
    {
        this.owner = owner;
        this.artwork = artwork;
        artworkFrames = RadianceDeathArtwork.Frames(artwork);
        game = owner?.room?.game;
        pos = lastPos = owner?.mainBodyChunk?.pos ?? Vector2.zero;
        for (int i = 0; i < particles.Length; i++)
        {
            float angle = (float)(Random.NextDouble() * Mathf.PI * 2f);
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 tangent = new(-direction.y, direction.x);
            float startSample = (float)Random.NextDouble();
            float travelSample = (float)Random.NextDouble();
            float tangentSample = (float)Random.NextDouble();
            float sizeSample = (float)Random.NextDouble();
            float rotation = (float)Random.NextDouble() * 360f;
            int life = artworkFrames == null ? 34 + Random.Next(19) : 42 + Random.Next(11);
            Vector2 start = artworkFrames == null
                ? direction * (2f + startSample * 7f)
                : direction * (startSample * 16f);
            Vector2 travel = artworkFrames == null
                ? direction * (10f + travelSample * 25f) + tangent * (tangentSample * 8f - 4f)
                : TravelFor(i, direction, tangent, travelSample);
            particles[i] = new Particle
            {
                Start = start,
                Travel = travel,
                Size = artworkFrames == null ? 2f + sizeSample * 3f : 22f + sizeSample * 18f,
                Rotation = rotation,
                Life = life
            };
        }
        Active.Add(this);
    }

    public override void Update(bool eu)
    {
        if (slatedForDeletetion) { Active.Remove(this); return; }
        if (owner == null || owner.room != room || !owner.dead) { Finish(); return; }
        if (room?.game == null || SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        lastPos = pos;
        pos = owner.mainBodyChunk?.pos ?? pos;
        if (++age >= LifeTicks) Finish();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new FSprite[ParticleCount * (artworkFrames == null ? 1 : 2)];
        for (int i = 0; i < ParticleCount; i++)
        {
            if (artworkFrames == null)
                leaser.sprites[i] = artwork == null
                    ? new FSprite("Futile_White") { shader = camera.game.rainWorld.Shaders["FlatLight"], color = Gold, anchorX = .5f, anchorY = .5f }
                    : new FSprite(artwork.name) { color = Color.white, anchorX = .5f, anchorY = .5f };
            else
            {
                leaser.sprites[i] = new FSprite("Futile_White")
                    { shader = camera.game.rainWorld.Shaders["FlatLight"], color = Gold, anchorX = .5f, anchorY = .5f };
            }
        }
        if (artworkFrames != null)
            for (int i = 0; i < ParticleCount; i++)
                leaser.sprites[ParticleCount + i] = new FSprite(artworkFrames[0])
                    { color = Color.white, anchorX = .5f, anchorY = .5f };
        AddToContainer(leaser, camera, artworkFrames == null
            ? (artwork == null ? null : camera.ReturnFContainer("GrabShaders"))
            : camera.ReturnFContainer("Foreground"));
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        Vector2 center = Vector2.Lerp(lastPos, pos, timeStacker) - camPos;
        for (int i = 0; i < particles.Length; i++)
        {
            Particle particle = particles[i];
            FSprite sprite = leaser.sprites[i];
            int stagger = i % 6;
            int frame = AnimationFrame(age, stagger);
            if (artworkFrames != null && artworkFrames.Length == 6)
            {
                if (frame >= 0) leaser.sprites[ParticleCount + i].element = artworkFrames[frame];
            }
            float rawProgress = Mathf.Clamp01(age / (float)particle.Life);
            float progress = artworkFrames == null ? rawProgress : EaseOut(rawProgress);
            float alpha = artworkFrames == null ? 1f - rawProgress : FadeAlpha(age, particle.Life);
            if (artworkFrames == null)
            {
                sprite.isVisible = age < particle.Life;
                sprite.SetPosition(center + particle.Start + particle.Travel * progress);
                sprite.width = sprite.height = particle.Size * (.5f + .5f * alpha);
                sprite.rotation = particle.Rotation;
                sprite.alpha = alpha;
            }
            else
            {
                FSprite glow = leaser.sprites[i];
                FSprite image = leaser.sprites[ParticleCount + i];
                bool visible = frame >= 0 && age < particle.Life;
                Vector2 p = center + particle.Start + particle.Travel * progress;
                float size = particle.Size * (.72f + .28f * alpha);
                glow.isVisible = visible;
                image.isVisible = visible;
                glow.SetPosition(p); image.SetPosition(p);
                glow.width = glow.height = size * 1.5f;
                image.width = image.height = size;
                image.rotation = glow.rotation = particle.Rotation;
                glow.alpha = alpha * .10f;
                image.alpha = alpha * .85f;
            }
        }
    }

    internal static void Clear(RainWorldGame target)
    {
        foreach (RadianceDeathParticles particle in new List<RadianceDeathParticles>(Active))
            if (target == null || particle.game == target) particle.Finish();
    }

    internal static void ClearOwner(Player owner, Room exceptRoom = null)
    {
        foreach (RadianceDeathParticles particle in new List<RadianceDeathParticles>(Active))
            if (ReferenceEquals(particle.owner, owner) && !ReferenceEquals(particle.room, exceptRoom)) particle.Finish();
    }

    private void Finish()
    {
        Active.Remove(this);
        Destroy();
    }
}
