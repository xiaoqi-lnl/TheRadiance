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
    private readonly Particle[] particles = new Particle[ParticleCount];
    private int age;

    internal RadianceDeathParticles(Player owner, FAtlasElement artwork)
    {
        this.owner = owner;
        this.artwork = artwork;
        game = owner?.room?.game;
        pos = lastPos = owner?.mainBodyChunk?.pos ?? Vector2.zero;
        for (int i = 0; i < particles.Length; i++)
        {
            float angle = (float)(Random.NextDouble() * Mathf.PI * 2f);
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 tangent = new(-direction.y, direction.x);
            particles[i] = new Particle
            {
                Start = direction * (2f + (float)Random.NextDouble() * 7f),
                Travel = direction * (10f + (float)Random.NextDouble() * 25f) + tangent * ((float)Random.NextDouble() * 8f - 4f),
                Size = 2f + (float)Random.NextDouble() * 3f,
                Rotation = (float)Random.NextDouble() * 360f,
                Life = 34 + Random.Next(19)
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
        leaser.sprites = new FSprite[ParticleCount];
        for (int i = 0; i < ParticleCount; i++)
            leaser.sprites[i] = new FSprite(artwork?.name ?? "Futile_White")
            { color = artwork == null ? Gold : Color.white, anchorX = .5f, anchorY = .5f };
        AddToContainer(leaser, camera, artwork == null ? null : camera.ReturnFContainer("GrabShaders"));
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
            float progress = Mathf.Clamp01(age / (float)particle.Life);
            float alpha = 1f - progress;
            sprite.isVisible = age < particle.Life;
            sprite.SetPosition(center + particle.Start + particle.Travel * progress);
            sprite.width = sprite.height = particle.Size * (.5f + .5f * alpha);
            sprite.rotation = particle.Rotation;
            sprite.alpha = alpha;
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
