using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheRadiance;

// A brief room-owned cosmetic emitted only after a committed teleport.
internal sealed class TeleportGoldParticles : CosmeticSprite
{
    internal const int ParticleCount = 30;
    internal const float RangeScale = 1.3f;
    private const int MaxLife = 22;
    private static readonly Color Gold = new(1f, 0.82f, 0.38f);
    private static readonly System.Random Random = new();
    private static readonly HashSet<TeleportGoldParticles> Active = new();
    private readonly Player owner;
    private readonly RainWorldGame game;
    private readonly Particle[] particles = new Particle[ParticleCount];
    private int age;

    private struct Particle
    {
        internal Vector2 Start, Travel;
        internal float Size, Rotation;
        internal int Life;
    }

    internal TeleportGoldParticles(Player owner, Vector2 origin)
    {
        this.owner = owner;
        game = owner?.room?.game;
        pos = lastPos = origin;
        for (int i = 0; i < particles.Length; i++)
        {
            float angle = (float)(Random.NextDouble() * Mathf.PI * 2f);
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
            Vector2 tangent = new(-direction.y, direction.x);
            float radius = 2f + (float)Random.NextDouble() * 6f;
            particles[i] = new Particle
            {
                Start = origin + direction * (radius * RangeScale),
                Travel = (direction * (12f + (float)Random.NextDouble() * 18f) + tangent * ((float)Random.NextDouble() * 8f - 4f)) * RangeScale,
                Size = 1.5f + (float)Random.NextDouble() * 2f,
                Rotation = (float)Random.NextDouble() * 90f,
                Life = 12 + Random.Next(11)
            };
        }
        Active.Add(this);
    }

    public override void Update(bool eu)
    {
        if (slatedForDeletetion) { Active.Remove(this); return; }
        if (owner == null || owner.dead || owner.room != room || owner.inShortcut || owner.enteringShortCut.HasValue)
        { Finish(); return; }
        if (room?.game == null || SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        if (++age >= MaxLife) Finish();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new FSprite[ParticleCount];
        for (int i = 0; i < ParticleCount; i++)
            leaser.sprites[i] = new FSprite("Futile_White") { color = Gold, anchorX = .5f, anchorY = .5f };
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
        => base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("GrabShaders"));

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        for (int i = 0; i < particles.Length; i++)
        {
            Particle particle = particles[i];
            FSprite sprite = leaser.sprites[i];
            float progress = Mathf.Clamp01(age / (float)particle.Life);
            float alpha = 1f - progress * progress;
            sprite.isVisible = age < particle.Life;
            sprite.SetPosition(particle.Start + particle.Travel * progress - camPos);
            sprite.width = sprite.height = particle.Size * (.6f + .4f * alpha);
            sprite.rotation = particle.Rotation;
            sprite.alpha = alpha;
        }
    }

    internal static void Clear(RainWorldGame game)
    {
        foreach (TeleportGoldParticles particle in new List<TeleportGoldParticles>(Active))
            if (game == null || particle.game == game) particle.Finish();
    }

    private void Finish()
    {
        Active.Remove(this);
        Destroy();
    }
}
