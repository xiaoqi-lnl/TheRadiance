using System;
using System.Collections.Generic;
using RWCustom;
using UnityEngine;

namespace TheRadiance;

// One short-lived visual. The owner controls every transition from PlayerUpdate;
// DrawSprites only renders and never applies damage or advances time.
internal sealed class FaceLaser : CosmeticSprite
{
    internal const float WarningLength = 144f;
    private const float FiredLengthMultiplier = 3f;
    private static readonly Color Gold = new(1f, 0.78f, 0.28f);
    private static readonly Color White = new(1f, 0.96f, 0.78f);
    private readonly Player owner;
    private Vector2 origin, direction;
    private float length, elapsed;
    private float beamWidth = 8f;
    private readonly float flashSeconds;
    private bool fired;
    private bool finished;
    internal Action<UpdatableAndDeletable> TrackParticles;

    internal FaceLaser(Player owner, int x, int y) : this(owner, x, y, 0.15f) { }

    internal FaceLaser(Player owner, int x, int y, float flashSeconds)
    {
        this.owner = owner;
        direction = new Vector2(x, y).normalized;
        origin = owner.bodyChunks[0].pos;
        this.flashSeconds = Mathf.Max(0f, flashSeconds);
    }

    internal void Fire(Vector2 lockedOrigin, float damage, float width, PlagueSystem plague)
    {
        if (fired || owner.room == null) return;
        fired = true;
        Room firingRoom = owner.room;
        SkillAudio.Play(SkillSoundEvent.LaserFire, firingRoom, lockedOrigin);
        origin = lockedOrigin;
        beamWidth = Mathf.Max(1f, width);
        float visibleLength = RoomRayLength(firingRoom, origin, direction);
        length = visibleLength * FiredLengthMultiplier;
        var hit = new HashSet<Creature>();
        foreach (AbstractCreature abs in owner.room.abstractRoom.creatures)
        {
            Creature creature = abs.realizedCreature;
            if (!FlyingSword.IsTarget(creature, owner) || hit.Contains(creature)) continue;
            BodyChunk hitChunk = null;
            foreach (BodyChunk chunk in creature.bodyChunks)
                if (FaceLaserMath.HitsRay(origin.x, origin.y, direction.x, direction.y,
                    direction.x * length, direction.y * length, chunk.pos.x, chunk.pos.y,
                    width * 0.5f + chunk.rad, owner.room.PixelWidth, owner.room.PixelHeight))
                { hitChunk = chunk; break; }
            if (hitChunk == null) continue;
            hit.Add(creature);
            Vector2 hitPosition = hitChunk.pos;
            plague.ScopeSkillHit(creature, owner, () => {
                plague.ExplicitSkillHit(creature, owner);
                creature.SetKillTag(owner.abstractCreature);
                creature.Violence(null, null, hitChunk, null, Creature.DamageType.Blunt, damage, 0f);
            });
            SkillAudio.PlayLaserHit(firingRoom, hitPosition);
        }
        // The beam extends beyond the room for rendering; only its in-room span is visible.
        // Spawn once on Fire, even for an empty shot, independent of camera drawing.
        var particles = new LaserGoldParticles(owner, origin, direction, visibleLength);
        firingRoom.AddObject(particles);
        TrackParticles?.Invoke(particles);
    }

    internal void Cancel() { finished = true; Destroy(); }
    internal Player Owner => owner;
    internal bool BelongsTo(RainWorldGame game) => room != null && ReferenceEquals(room.game, game);

    internal void AdvanceVisual(float dt, bool simulationActive, Vector2 headOrigin)
    {
        if (!simulationActive || finished) return;
        origin = headOrigin;
        if (fired && (elapsed += Mathf.Max(0f, dt)) >= flashSeconds) { finished = true; Destroy(); }
    }

    public override void Update(bool eu)
    {
        base.Update(eu);
        if (finished || owner == null || owner.room != room || owner.dead || owner.inShortcut || owner.enteringShortCut.HasValue)
        { Cancel(); return; }
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam)
    {
        sLeaser.sprites = new FSprite[6];
        sLeaser.sprites[0] = new FSprite("Futile_White") { color = Gold, alpha = fired ? 0.95f : 0.62f };
        sLeaser.sprites[1] = new FSprite("Futile_White") { color = White, alpha = fired ? 1f : 0f };
        sLeaser.sprites[2] = new FSprite("Futile_White") { color = Gold, alpha = 0f };
        sLeaser.sprites[3] = new FSprite("Futile_White") { color = White, alpha = 0f };
        sLeaser.sprites[4] = new FSprite("Futile_White") { color = Gold, alpha = 0f };
        sLeaser.sprites[5] = new FSprite("Futile_White") { color = White, alpha = 0f };
        AddToContainer(sLeaser, rCam, null);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(sLeaser, rCam, timeStacker, camPos);
        if (finished || owner.room != rCam.room) { sLeaser.sprites[0].isVisible = sLeaser.sprites[1].isVisible = false; return; }
        Vector2 start = origin;
        Vector2 end = fired ? origin + direction * length : origin + direction * WarningLength;
        Vector2 mid = (start + end) * 0.5f - camPos;
        // FNode.UpdateMatrix applies the negated rotation to vertices in world space.
        // Negate here so the rendered beam points along the same ray as hit testing.
        float angle = -Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        FSprite outer = sLeaser.sprites[0], core = sLeaser.sprites[1];
        outer.isVisible = true; outer.SetPosition(mid); outer.rotation = angle;
        outer.scaleX = Vector2.Distance(start, end) / 16f; outer.scaleY = fired ? beamWidth / 16f : 0.12f;
        if (fired)
        {
            core.isVisible = true; core.SetPosition(mid); core.rotation = angle;
            core.scaleX = outer.scaleX; core.scaleY = Mathf.Min(3.5f, beamWidth * 0.42f) / 16f;
            float fade = flashSeconds <= 0 ? 0 : Mathf.Clamp01(1f - elapsed / flashSeconds);
            outer.alpha = 0.95f * fade; core.alpha = fade;
            Vector2 side = new(-direction.y, direction.x);
            for (int i = 0; i < 4; i++)
            {
                FSprite spark = sLeaser.sprites[i + 2];
                spark.isVisible = true;
                float sign = (i & 1) == 0 ? 1f : -1f;
                spark.SetPosition(start + direction * (elapsed * 22f) + side * (sign * elapsed * 16f) - camPos);
                spark.rotation = angle + (i < 2 ? 45f : -45f);
                spark.scaleX = 0.6f * fade; spark.scaleY = 0.075f;
                spark.alpha = fade * (i < 2 ? 1f : 0.75f);
            }
        }
        else { core.isVisible = false; for (int i = 2; i < 6; i++) sLeaser.sprites[i].isVisible = false; }
    }

    public override void ApplyPalette(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, RoomPalette palette) { }

    public override void AddToContainer(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, FContainer newContainer)
    {
        newContainer ??= rCam.ReturnFContainer("Foreground");
        foreach (FSprite sprite in sLeaser.sprites) newContainer.AddChild(sprite);
    }

    private static float RoomRayLength(Room room, Vector2 from, Vector2 dir)
    {
        float best = float.PositiveInfinity;
        if (dir.x > 0.0001f) best = Math.Min(best, (room.PixelWidth - from.x) / dir.x);
        if (dir.x < -0.0001f) best = Math.Min(best, -from.x / dir.x);
        if (dir.y > 0.0001f) best = Math.Min(best, (room.PixelHeight - from.y) / dir.y);
        if (dir.y < -0.0001f) best = Math.Min(best, -from.y / dir.y);
        return Mathf.Max(0, best);
    }
}

internal static class FaceLaserInput
{
    internal static Func<KeyCode, bool> Reader = Input.GetKey;
    internal static Func<Player, KeyCode, bool> ThrowConflictReader = (player, key) => {
        Options.ControlSetup controls = ControlsFor(player);
        return controls != null && controls.GetActive() && controls.KeyboardThrow == key;
    };
    internal static Func<Player, bool> ThrowReleaseReader = player => {
        Options.ControlSetup controls = ControlsFor(player);
        return controls != null && controls.GetActive() && !controls.GetButton(4);
    };
    internal static bool IsDown(KeyCode key) => Reader(key);
    internal static bool IsThrowReleased(Player player) => ThrowReleaseReader(player);
    internal static Options.ControlSetup ControlsFor(Player player)
    {
        Options.ControlSetup[] controls = player?.room?.game?.rainWorld?.options?.controls;
        if (controls == null || player.playerState == null) return null;
        int playerNumber = player.playerState.playerNumber;
        if (playerNumber < 0 || playerNumber >= controls.Length) return null;
        return controls[playerNumber];
    }
}
