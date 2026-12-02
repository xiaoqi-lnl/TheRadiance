using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal sealed class PlagueEyes : CosmeticSprite
{
    internal static readonly Color Orange = new(1f, 0.38f, 0.05f);
    private readonly Creature creature;
    private int age;

    internal PlagueEyes(Creature creature) { this.creature = creature; pos = lastPos = creature.VisionPoint; }

    public override void Update(bool eu)
    {
        if (creature.dead || creature.slatedForDeletetion || creature.room != room) { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        lastPos = pos;
        pos = creature.VisionPoint;
        if (++age % 20 == 0)
            room.AddObject(new Spark(creature.mainBodyChunk.pos, Custom.RNV() * 0.8f + Vector2.up, Orange, null, 12, 25));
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
            leaser.sprites[i].width = leaser.sprites[i].height = 12f + 2f * Mathf.Sin((age + timeStacker) * 0.2f);
            leaser.sprites[i].alpha = 0.8f;
        }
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
    private readonly float opacity;
    private readonly int lifetime;
    private readonly Player owner;
    private readonly Vector2[] offsets = new Vector2[Segments * 2];
    private int age;

    internal PlagueRing(Player owner, float radius) : this(owner.mainBodyChunk.pos, radius, 1f, 0)
    {
        this.owner = owner;
    }

    protected PlagueRing(Vector2 origin, float radius, float opacity, int lifetime)
    {
        pos = lastPos = origin;
        this.opacity = opacity;
        this.lifetime = lifetime;
        for (int i = 0; i < Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            Vector2 direction = new(Mathf.Cos(angle), Mathf.Sin(angle));
            offsets[i * 2] = direction * Mathf.Max(0f, radius - 1.5f);
            offsets[i * 2 + 1] = direction * radius;
        }
    }

    public override void Update(bool eu)
    {
        if (owner != null && (owner.dead || owner.room != room || owner.slatedForDeletetion)) { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        if (owner != null) { lastPos = pos; pos = owner.mainBodyChunk.pos; }
        if (lifetime > 0 && ++age >= lifetime) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        var triangles = new TriangleMesh.Triangle[Segments * 2];
        for (int i = 0; i < Segments; i++)
        {
            int a = i * 2;
            int b = (i + 1) % Segments * 2;
            triangles[a] = new TriangleMesh.Triangle(a, a + 1, b);
            triangles[a + 1] = new TriangleMesh.Triangle(a + 1, b + 1, b);
        }
        leaser.sprites = new FSprite[] { new TriangleMesh("Futile_White", triangles, false, false) {
            color = owner == null ? PlagueEyes.Orange : new Color(1f, 0.72f, 0.25f), alpha = opacity
        } };
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container) =>
        base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        Vector2 center = Vector2.Lerp(lastPos, pos, timeStacker) - camPos;
        var mesh = (TriangleMesh)leaser.sprites[0];
        for (int i = 0; i < offsets.Length; i++) mesh.MoveVertice(i, center + offsets[i]);
    }
}

internal sealed class PlagueBurst : PlagueRing
{
    internal PlagueBurst(Vector2 origin, float radius) : base(origin, radius, 0.4f, 22) { }
}
