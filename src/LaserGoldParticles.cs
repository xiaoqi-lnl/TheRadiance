using UnityEngine;

namespace TheRadiance;

// One room-owned cosmetic per successful laser. No physics objects or lights.
// All particle seeds are generated in Fire's simulation path; DrawSprites only reads state.
internal sealed class LaserGoldParticles : CosmeticSprite
{
    internal const int ParticleCount = 32;
    private const int MaxLife = 22; // 40 simulation ticks/second
    private static readonly Color Gold = new(1f, 211f / 255f, 106f / 255f);
    private static readonly System.Random random = new();
    private readonly Player owner;
    private readonly Particle[] particles = new Particle[ParticleCount];
    private int age;

    private struct Particle
    {
        internal Vector2 Start, Travel;
        internal float Size, Angle;
        internal int Life;
    }

    internal LaserGoldParticles(Player owner, Vector2 origin, Vector2 direction, float visibleLength)
    {
        this.owner = owner;
        pos = lastPos = origin;
        Vector2 side = new(-direction.y, direction.x);
        for (int i = 0; i < particles.Length; i++)
        {
            // Stratify along the actual in-room ray so even an empty shot has far-end sparks.
            float along = visibleLength * (i + .15f + Next() * .7f) / ParticleCount;
            float sign = (i & 1) == 0 ? -1f : 1f;
            float offset = 3f + Next() * 6f;
            particles[i] = new Particle
            {
                Start = origin + direction * along + side * (sign * offset),
                Travel = side * (sign * (12f - offset)) + direction * (Next() * 6f - 3f),
                Size = 1.5f + Next() * 1.5f,
                Angle = Next() * 90f,
                Life = 10 + random.Next(13)
            };
        }
    }

    private static float Next() => (float)random.NextDouble();

    public override void Update(bool eu)
    {
        if (owner == null || owner.dead || owner.room != room || owner.inShortcut || owner.enteringShortCut.HasValue)
        { Destroy(); return; }
        if (room?.game == null || SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        if (++age >= MaxLife) Destroy();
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
            // Use the integer simulation age, not camera interpolation: pause and multi-camera draws
            // cannot advance or rewind the particle pose.
            float progress = Mathf.Clamp01(age / (float)particle.Life);
            float alpha = 1f - progress * progress;
            sprite.isVisible = age < particle.Life;
            sprite.SetPosition(particle.Start + particle.Travel * progress - camPos);
            sprite.width = sprite.height = particle.Size * (.6f + .4f * alpha);
            sprite.rotation = particle.Angle;
            sprite.alpha = alpha;
        }
    }
}
