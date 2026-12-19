using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal sealed class PlagueEyes : CosmeticSprite
{
    internal static readonly Color Orange = new(1f, 0.38f, 0.05f);
    internal bool Heavy { get; set; }
    private readonly Creature creature;
    private int age;

    internal PlagueEyes(Creature creature) { this.creature = creature; pos = lastPos = creature.VisionPoint; }

    public override void Update(bool eu)
    {
        if (creature.dead || creature.slatedForDeletetion || creature.room != room) { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        lastPos = pos;
        pos = creature.VisionPoint;
        if (++age % (Heavy ? 5 : 10) == 0)
        {
            int count = Heavy ? 4 : 1;
            for (int i = 0; i < count; i++)
            {
                BodyChunk chunk = creature.bodyChunks[(age / 5 + i) % creature.bodyChunks.Length];
                float angle = age / 5 * 2.39996f + i * (2f * Mathf.PI / count);
                Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
                Vector2 origin = chunk.pos + direction * chunk.rad * 0.8f;
                room.AddObject(new PlagueParticle(creature, origin,
                    chunk.vel * 0.15f + direction * 0.8f + Vector2.up * 0.8f,
                    Heavy ? 8f : 4f, Heavy ? 30 : 24, Heavy));
            }
        }
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new FSprite[2];
        for (int i = 0; i < 2; i++)
            leaser.sprites[i] = new FSprite("Futile_White") { shader = camera.game.rainWorld.Shaders["FlatLight"], color = Orange };
        AddToContainer(leaser, camera, null);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        Vector2 head = Vector2.Lerp(lastPos, pos, timeStacker) - camPos;
        float spread = Mathf.Clamp(creature.mainBodyChunk.rad * 0.3f, 2f, 6f);
        for (int i = 0; i < 2; i++)
        {
            leaser.sprites[i].x = head.x + (i == 0 ? -spread : spread);
            leaser.sprites[i].y = head.y;
            leaser.sprites[i].width = leaser.sprites[i].height = (Heavy ? 16f : 12f) + 2f * Mathf.Sin((age + timeStacker) * 0.2f);
            leaser.sprites[i].color = Orange;
            leaser.sprites[i].alpha = 0.8f;
        }
    }
}

// Per-host particles: no shared textures, native creature colors or gameplay state are changed.
internal sealed class PlagueParticle : CosmeticSprite
{
    private readonly Creature host;
    private readonly float size;
    private readonly int lifetime;
    private readonly bool circular;
    private int age;

    internal PlagueParticle(Creature host, Vector2 origin, Vector2 velocity, float size, int lifetime)
        : this(host, origin, velocity, size, lifetime, false) { }

    internal PlagueParticle(Creature host, Vector2 origin, Vector2 velocity, float size, int lifetime, bool circular)
    {
        this.host = host;
        this.size = size;
        this.lifetime = lifetime;
        this.circular = circular;
        pos = lastPos = origin;
        vel = velocity;
    }

    public override void Update(bool eu)
    {
        if (host.dead || host.slatedForDeletetion || host.room != room) { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        lastPos = pos;
        pos += vel;
        vel *= 0.98f;
        if (++age >= lifetime) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new[] { new FSprite(circular ? "Circle20" : "Futile_White") {
            color = PlagueEyes.Orange, width = size, height = size
        } };
        AddToContainer(leaser, camera, null);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        FSprite sprite = leaser.sprites[0];
        Vector2 p = Vector2.Lerp(lastPos, pos, timeStacker) - camPos;
        sprite.x = p.x;
        sprite.y = p.y;
        sprite.alpha = 0.9f * Mathf.Clamp01(1f - age / (float)lifetime);
    }
}

internal sealed class FaithMote : CosmeticSprite
{
    private readonly Player target;
    private int age;

    internal FaithMote(Vector2 origin, Player target)
    {
        this.target = target;
        pos = lastPos = origin;
        vel = Custom.RNV() * 3f;
    }

    public override void Update(bool eu)
    {
        if (target.dead || target.room != room) { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        Vector2 delta = target.mainBodyChunk.pos - pos;
        if (delta.sqrMagnitude < 100f || ++age > 100) { Destroy(); return; }
        vel = Vector2.Lerp(vel, delta.normalized * Mathf.Min(16f, 4f + age * 0.4f), 0.22f);
        base.Update(eu);
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new[] {
            new FSprite("Futile_White") { color = new Color(1f, 0.8f, 0.15f), width = 3f, height = 3f },
            new FSprite("Futile_White") { shader = camera.game.rainWorld.Shaders["FlatLight"], color = PlagueEyes.Orange, width = 16f, height = 16f, alpha = 0.45f }
        };
        AddToContainer(leaser, camera, null);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        Vector2 p = Vector2.Lerp(lastPos, pos, timeStacker) - camPos;
        foreach (FSprite sprite in leaser.sprites) { sprite.x = p.x; sprite.y = p.y; }
    }
}

internal class PlagueRing : CosmeticSprite
{
    private const int Segments = 96;
    private static readonly Vector2[] UnitDirections = CreateDirections();
    private readonly float opacity;
    private float radius;
    private readonly int lifetime;
    private readonly Player owner;
    protected readonly PlagueRingArt art;
    private readonly Vector2[] offsets = new Vector2[Segments * 2];
    private float imageSourceSize;
    private int age;
    private float rotation, lastRotation;

    private static Vector2[] CreateDirections()
    {
        var directions = new Vector2[Segments];
        for (int i = 0; i < Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        }
        return directions;
    }

    private static void WriteOffsets(Vector2[] target, float targetRadius)
    {
        float inner = Mathf.Max(0f, targetRadius - 1.5f);
        for (int i = 0; i < Segments; i++)
        {
            Vector2 direction = UnitDirections[i];
            target[i * 2] = direction * inner;
            target[i * 2 + 1] = direction * targetRadius;
        }
    }

    private static Vector2 RotateOffset(Vector2 offset, float cos, float sin) =>
        new(offset.x * cos - offset.y * sin, offset.x * sin + offset.y * cos);

    internal PlagueRing(Player owner, float radius) : this(owner, radius, null) { }

    internal PlagueRing(Player owner, float radius, PlagueRingArt art) : this(owner.mainBodyChunk.pos, radius, 1f, 0, art)
    {
        this.owner = owner;
    }

    internal float Radius => radius;
    internal void SetRadius(float value)
    {
        if (Mathf.Abs(radius - value) < 0.001f) return;
        radius = Mathf.Max(0f, value);
        WriteOffsets(offsets, radius);
    }

    protected PlagueRing(Vector2 origin, float radius, float opacity, int lifetime) : this(origin, radius, opacity, lifetime, null) { }

    protected PlagueRing(Vector2 origin, float radius, float opacity, int lifetime, PlagueRingArt art)
    {
        pos = lastPos = origin;
        this.opacity = opacity;
        this.radius = radius;
        this.lifetime = lifetime;
        this.art = art;
        WriteOffsets(offsets, radius);
    }

    protected virtual FAtlasElement EffectImage => art?.GetElement(lifetime > 0);
    protected virtual float InterpolatedRadius(float t) => radius;
    protected virtual float InterpolatedAlpha(float t) => opacity;

    public override void Update(bool eu)
    {
        if (owner != null && (owner.dead || owner.room != room || owner.slatedForDeletetion)) { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        lastRotation = rotation;
        rotation += (art?.RotationDegreesPerSecond ?? PlagueRingArt.DefaultRotation) / 40f;
        if (owner != null) { lastPos = pos; pos = owner.mainBodyChunk.pos; }
        if (lifetime > 0 && ++age >= lifetime) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        FAtlasElement image = EffectImage;
        if (image != null)
        {
            imageSourceSize = image.sourceSize.x;
            leaser.sprites = new FSprite[] { new PlagueRingRender.Image(image, camera.game.rainWorld.Shaders["Background"]) { color = Color.white, alpha = opacity,
                scale = radius * 2f / imageSourceSize } };
            AddToContainer(leaser, camera, null);
            return;
        }
        var triangles = new TriangleMesh.Triangle[Segments * 2];
        for (int i = 0; i < Segments; i++)
        {
            int a = i * 2;
            int b = (i + 1) % Segments * 2;
            triangles[a] = new TriangleMesh.Triangle(a, a + 1, b);
            triangles[a + 1] = new TriangleMesh.Triangle(a + 1, b + 1, b);
        }
        leaser.sprites = new FSprite[] { new PlagueRingRender.Mesh(triangles, camera.game.rainWorld.Shaders["Background"]) {
            color = owner == null ? PlagueEyes.Orange : new Color(1f, 0.72f, 0.25f), alpha = opacity
        } };
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
    {
        base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));
        // The masked overlay must render AFTER the terrain's shadow/creature grab.
        // Its shader clips character silhouettes rather than joining their shadow pass.
        if (container == null)
            foreach (FSprite sprite in leaser.sprites) sprite.MoveInFrontOfOtherNode(camera.levelGraphic);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        float t = SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused) ? 1f : timeStacker;
        Vector2 center = Vector2.Lerp(lastPos, pos, t) - camPos;
        float angle = Mathf.Lerp(lastRotation, rotation, t);
        float drawRadius = InterpolatedRadius(t);
        FSprite sprite = leaser.sprites[0];
        if (sprite is TriangleMesh mesh)
        {
            // Mesh vertices are already in camera space; rotate offsets around the infection center.
            float cos = Mathf.Cos(-angle * Mathf.Deg2Rad), sin = Mathf.Sin(-angle * Mathf.Deg2Rad);
            if (Mathf.Abs(drawRadius - radius) < 0.001f)
            {
                for (int i = 0; i < offsets.Length; i++)
                    mesh.MoveVertice(i, center + RotateOffset(offsets[i], cos, sin));
            }
            else
            {
                float inner = Mathf.Max(0f, drawRadius - 1.5f);
                for (int i = 0; i < Segments; i++)
                {
                    Vector2 direction = UnitDirections[i];
                    mesh.MoveVertice(i * 2, center + RotateOffset(direction * inner, cos, sin));
                    mesh.MoveVertice(i * 2 + 1, center + RotateOffset(direction * drawRadius, cos, sin));
                }
            }
        }
        else
        {
            sprite.x = center.x;
            sprite.y = center.y;
            sprite.rotation = angle;
            sprite.scale = drawRadius * 2f / imageSourceSize;
        }
        sprite.alpha = InterpolatedAlpha(t);
    }
}

// Expanding screen-clearing ring for the meditation scream with smoothstep tail fade.
internal sealed class MeditationScreamRing : PlagueRing
{
    private const int LifetimeTicks = 40;
    private const float MaxRadius = 1600f;
    private const float InitialAlpha = 0.95f;
    private const float FadeStartProgress = 0.30f;
    private const float RadiusPerTick = MaxRadius / LifetimeTicks;
    private int ticks, lastTicks;

    internal MeditationScreamRing(Vector2 origin, PlagueRingArt art)
        : base(origin, 0f, InitialAlpha, LifetimeTicks, art) { }

    protected override FAtlasElement EffectImage => art?.GetScreamElement();

    public override void Update(bool eu)
    {
        if (slatedForDeletetion || room == null) return;
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        // Advance radius before base.Update so the final tick reaches MaxRadius before Destroy().
        lastTicks = ticks;
        SetRadius(++ticks * RadiusPerTick);
        base.Update(eu);
    }

    protected override float InterpolatedRadius(float t) => ProgressAt(t) * MaxRadius;

    protected override float InterpolatedAlpha(float t)
    {
        float p = ProgressAt(t);
        if (p <= FadeStartProgress) return InitialAlpha;
        float u = Mathf.Clamp01((p - FadeStartProgress) / (1f - FadeStartProgress));
        float fade = 1f - u * u * (3f - 2f * u);
        return InitialAlpha * fade;
    }

    private float ProgressAt(float t) => Mathf.Clamp01(Mathf.Lerp(lastTicks, ticks, t) / LifetimeTicks);
}

internal sealed class PlagueBurst : PlagueRing
{
    internal PlagueBurst(Vector2 origin, float radius) : base(origin, radius, 0.4f, 22) { }
    internal PlagueBurst(Vector2 origin, float radius, PlagueRingArt art) : base(origin, radius, 0.4f, 22, art) { }
}
