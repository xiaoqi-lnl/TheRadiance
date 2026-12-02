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

internal sealed class PlagueBurst : CosmeticSprite
{
    private readonly float radius;
    private int age;

    internal PlagueBurst(Vector2 origin, float radius) { pos = lastPos = origin; this.radius = radius; }

    public override void Update(bool eu)
    {
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        if (++age > 22) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new[] { new FSprite("Futile_White") { shader = camera.game.rainWorld.Shaders["FlatLight"], color = PlagueEyes.Orange } };
        AddToContainer(leaser, camera, null);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        float t = Mathf.Clamp01((age + timeStacker) / 22f);
        leaser.sprites[0].x = pos.x - camPos.x;
        leaser.sprites[0].y = pos.y - camPos.y;
        leaser.sprites[0].width = leaser.sprites[0].height = Mathf.Lerp(12f, radius * 2f, t);
        leaser.sprites[0].alpha = (1f - t) * 0.7f;
    }
}
