using System;
using UnityEngine;

namespace TheRadiance;

internal sealed class TeleportPreview : CosmeticSprite
{
    private const int Segments = 32;
    private static readonly Color ValidColor = new(1f, 0.90f, 0.65f);
    private static readonly Color InvalidColor = new(0.62f, 0.34f, 0.34f);
    private readonly Player owner;
    private readonly Action<TeleportPreview, Vector2, bool> onDrawn;
    private Vector2 direction;
    private bool valid;

    internal TeleportPreview(Player owner) : this(owner, null) { }
    internal TeleportPreview(Player owner, Action<TeleportPreview, Vector2, bool> onDrawn)
    {
        this.owner = owner; this.onDrawn = onDrawn;
    }
    internal void SetTarget(Vector2 target, Vector2 direction, bool valid)
    {
        pos = lastPos = target;
        this.direction = direction;
        this.valid = valid;
    }
    public override void Update(bool eu)
    {
        if (owner.dead || owner.room != room || owner.slatedForDeletetion) Destroy();
    }
    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        var triangles = new TriangleMesh.Triangle[Segments * 2];
        for (int i=0; i<Segments; i++)
        {
            int a=i*2, b=(i+1)%Segments*2;
            triangles[a]=new TriangleMesh.Triangle(a,a+1,b);
            triangles[a+1]=new TriangleMesh.Triangle(a+1,b+1,b);
        }
        leaser.sprites = new FSprite[] { new TriangleMesh("Futile_White", triangles, false, false),
            new FSprite("Futile_White"), new FSprite("Futile_White"), new FSprite("Futile_White") };
        AddToContainer(leaser, camera, null);
    }
    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container) =>
        base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));
    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float stacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, stacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        bool show = room.game.pauseMenu == null && !room.game.pauseUpdate && !room.game.GamePaused;
        Vector2 center = pos - camPos;
        var mesh = (TriangleMesh)leaser.sprites[0];
        mesh.isVisible = show && valid; mesh.color = ValidColor; mesh.alpha = 1f;
        for (int i=0; i<Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            Vector2 unit = new(Mathf.Cos(angle), Mathf.Sin(angle));
            mesh.MoveVertice(i*2, center + unit * 8.5f);
            mesh.MoveVertice(i*2+1, center + unit * 10f);
        }
        FSprite line=leaser.sprites[1];
        line.isVisible=show && valid; line.color=ValidColor; line.alpha=1f;
        line.x=center.x+direction.x*15f; line.y=center.y+direction.y*15f;
        line.width=1.5f; line.height=8f;
        line.rotation=90f-Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg;
        for (int i=0;i<2;i++)
        {
            FSprite cross=leaser.sprites[i+2];
            cross.isVisible=show && !valid; cross.color=InvalidColor; cross.alpha=1f;
            cross.x=center.x; cross.y=center.y; cross.width=2f; cross.height=20f;
            cross.rotation=i==0 ? 45f : -45f;
        }
        // A camera acknowledges only a marker whose center it actually renders onscreen.
        // Drawing acknowledges presentation; it never advances simulation or cooldown.
        Vector2 size = camera.sSize;
        if (show && center.x >= 0f && center.y >= 0f && center.x <= size.x && center.y <= size.y)
            onDrawn?.Invoke(this, pos, valid);
    }
}
