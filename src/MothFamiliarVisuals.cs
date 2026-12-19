using System;
using HUD;
using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal static class MothFamiliarVisuals
{
    internal static readonly Color WarmIvoryPlatinum = new(1f, 0.96f, 0.86f);
    internal static readonly Color WarmGold = new(1f, 0.80f, 0.32f);
    internal static readonly Color BrightGold = new(1f, 0.88f, 0.30f);
    internal static readonly Color PaleGold = new(1f, 0.94f, 0.66f);
    internal static readonly Color PaleGoldStripe = new(1f, 0.82f, 0.38f);
    internal static readonly Color WarmAmberMouth = new(0.68f, 0.44f, 0.16f);

    internal static void ApplyDreamEggPalette(Watcher.MothGrubGraphics graphics, RoomCamera.SpriteLeaser sLeaser, RoomPalette? palette)
    {
        if (graphics == null || sLeaser?.sprites == null) return;

        Color bodyGold = palette.HasValue ? Color.Lerp(PaleGold, palette.Value.fogColor, 0.06f) : PaleGold;
        Color stripeGold = palette.HasValue ? Color.Lerp(PaleGoldStripe, palette.Value.fogColor, 0.08f) : PaleGoldStripe;
        Color mouthColor = palette.HasValue ? Color.Lerp(WarmAmberMouth, palette.Value.fogColor, 0.05f) : WarmAmberMouth;

        graphics.bodyColor = bodyGold;

        // MothGrubGraphics sprites: 0..4 hidden chunk circles, 5=BodyMesh, 6=BodyStripeMesh,
        // 7=MouthSpriteV, 8=MouthSpriteH, 9..12=LimbMesh(0..1, 0..1) (13 total).
        if (sLeaser.sprites.Length > 5 && sLeaser.sprites[5] != null)
            sLeaser.sprites[5].color = bodyGold;
        if (sLeaser.sprites.Length > 6 && sLeaser.sprites[6] != null)
            sLeaser.sprites[6].color = stripeGold;
        if (sLeaser.sprites.Length > 7 && sLeaser.sprites[7] != null)
            sLeaser.sprites[7].color = mouthColor;
        if (sLeaser.sprites.Length > 8 && sLeaser.sprites[8] != null)
            sLeaser.sprites[8].color = mouthColor;
        for (int i = 9; i <= 12 && i < sLeaser.sprites.Length; i++)
        {
            if (sLeaser.sprites[i] != null)
                sLeaser.sprites[i].color = bodyGold;
        }
    }

    internal static void ApplyFamiliarIVars(Watcher.BigMoth moth)
    {
        if (moth == null) return;
        moth.iVars.bodyColor = WarmIvoryPlatinum;
        moth.iVars.secondaryColor = WarmGold;
        moth.iVars.taggedLeg = -1;
    }

    internal static void ApplyFamiliarPalette(Watcher.BigMothGraphics graphics, RoomCamera.SpriteLeaser sLeaser,
        RoomPalette palette, float eyePulse)
    {
        if (graphics == null || graphics.shadowMode || sLeaser?.sprites == null) return;
        ApplyRadianceColors(graphics, palette);
        ApplyHeadAntennaEyeColors(graphics, sLeaser, eyePulse);
    }

    internal static void BeforeFamiliarDrawSprites(Watcher.BigMothGraphics graphics)
    {
        if (graphics == null || graphics.shadowMode) return;
        ApplyRadianceColors(graphics, graphics.palette);
    }

    internal static void AfterFamiliarDrawSprites(Watcher.BigMothGraphics graphics, RoomCamera.SpriteLeaser sLeaser, float eyePulse)
    {
        if (graphics == null || graphics.shadowMode || sLeaser?.sprites == null) return;
        ApplyRadianceColors(graphics, graphics.palette);
        ApplyHeadAntennaEyeColors(graphics, sLeaser, eyePulse);
    }

    private static void ApplyRadianceColors(Watcher.BigMothGraphics graphics, RoomPalette palette)
    {
        graphics.bodyColor = Color.Lerp(WarmIvoryPlatinum, palette.fogColor, 0.04f);
        graphics.depthColor = Color.Lerp(WarmGold, palette.fogColor, 0.25f);
        graphics.tongueBaseColor = WarmGold;
        graphics.tongueTipColor = Color.Lerp(WarmGold, PlagueEyes.Orange, 0.45f);
    }

    private static void ApplyHeadAntennaEyeColors(Watcher.BigMothGraphics graphics, RoomCamera.SpriteLeaser sLeaser, float eyePulse)
    {
        int antennaCount = graphics.antennas?.Length ?? 2;
        int tongueSprite = 26;
        int headMesh = tongueSprite + 1 + antennaCount * 2 + 1;
        int eye0 = headMesh - 1;
        int eye1 = headMesh + 1;

        if (headMesh >= 0 && headMesh < sLeaser.sprites.Length && sLeaser.sprites[headMesh] != null)
            sLeaser.sprites[headMesh].color = graphics.bodyColor;

        Color antennaBase = Color.Lerp(graphics.bodyColor, WarmGold, 0.30f);
        for (int j = 0; j < antennaCount; j++)
        {
            int idx = headMesh - (1 + antennaCount * 2) + j * 2;
            if (idx >= 0 && idx + 1 < sLeaser.sprites.Length)
            {
                if (sLeaser.sprites[idx] != null) sLeaser.sprites[idx].color = antennaBase;
                if (sLeaser.sprites[idx + 1] != null) sLeaser.sprites[idx + 1].color = graphics.bodyColor;
            }
        }

        Color eyeColor = Color.Lerp(PlagueEyes.Orange, BrightGold, Mathf.Clamp01(eyePulse));
        if (eye0 >= 0 && eye0 < sLeaser.sprites.Length && sLeaser.sprites[eye0] != null)
            sLeaser.sprites[eye0].color = eyeColor;
        if (eye1 >= 0 && eye1 < sLeaser.sprites.Length && sLeaser.sprites[eye1] != null)
            sLeaser.sprites[eye1].color = eyeColor;
    }

    internal static void SpawnHitVisuals(Room room, Vector2 pos)
    {
        if (room == null) return;
        for (int i = 0; i < 6; i++)
        {
            Color sparkColor = (i & 1) == 0 ? PlagueEyes.Orange : WarmGold;
            room.AddObject(new Spark(pos, Custom.RNV() * UnityEngine.Random.Range(1.8f, 5.2f), sparkColor, null, 8, 16));
        }
        room.AddObject(new MothHitRingEffect(pos, 36f, 12));
    }

    internal static void SpawnCollectVisuals(Room room, Vector2 pos)
    {
        if (room == null) return;
        for (int i = 0; i < 10; i++)
        {
            Color sparkColor = (i & 1) == 0 ? WarmIvoryPlatinum : BrightGold;
            room.AddObject(new Spark(pos, Custom.RNV() * UnityEngine.Random.Range(2f, 6f), sparkColor, null, 12, 24));
        }
        room.AddObject(new MothHitRingEffect(pos, 64f, 18, BrightGold));
    }

    internal static void SpawnTeleportDepartureVisuals(Room room, Vector2 pos, float scale)
    {
        if (room == null || !room.BeingViewed) return;
        float clampedScale = Mathf.Clamp(scale, 0.3f, 1.2f);
        room.AddObject(new MothHitRingEffect(pos, 26f + 16f * clampedScale, 12, WarmGold));
        for (int i = 0; i < 6; i++)
            room.AddObject(new MothDustParticle(pos, Custom.RNV() * UnityEngine.Random.Range(0.9f, 2.2f)));
    }

    internal static void MoveSpritesInFrontOfLevel(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
    {
        if (container == null && camera?.levelGraphic != null && leaser?.sprites != null)
        {
            for (int i = leaser.sprites.Length - 1; i >= 0; i--)
                leaser.sprites[i].MoveInFrontOfOtherNode(camera.levelGraphic);
        }
    }

    internal static void SpawnTeleportArrivalVisuals(Room room, Vector2 pos, float scale, bool playSound)
    {
        if (room == null) return;
        float clampedScale = Mathf.Clamp(scale, 0.3f, 1.2f);
        if (room.BeingViewed)
        {
            room.AddObject(new MothTeleportFlashEffect(pos, clampedScale));
            room.AddObject(new MothHitRingEffect(pos, 46f + 34f * clampedScale, 16, BrightGold));
            room.AddObject(new MothHitRingEffect(pos, 28f + 22f * clampedScale, 11, WarmIvoryPlatinum));
            for (int i = 0; i < 8; i++)
            {
                float angle = i * (Mathf.PI * 2f / 8f) + UnityEngine.Random.Range(-0.2f, 0.2f);
                Vector2 dir = new(Mathf.Cos(angle), Mathf.Sin(angle));
                room.AddObject(new MothDustParticle(pos, dir * UnityEngine.Random.Range(1.2f, 2.6f)));
            }
            for (int i = 0; i < 6; i++)
            {
                Color sparkColor = (i & 1) == 0 ? WarmIvoryPlatinum : BrightGold;
                room.AddObject(new Spark(pos, Custom.RNV() * UnityEngine.Random.Range(2.0f, 5.2f), sparkColor, null, 10, 20));
            }
        }
        if (playSound)
        {
            room.PlaySound(SoundID.SS_Mycelia_Spark, pos, 0.65f, 1.18f + UnityEngine.Random.Range(-0.07f, 0.07f));
            try
            {
                room.PlaySound(
                    Watcher.WatcherEnums.WatcherSoundID.Moth_Wingflaps,
                    pos,
                    0.45f,
                    Mathf.Clamp(1.25f - 0.25f * clampedScale, 0.85f, 1.35f));
            }
            catch
            {
                // Watcher sound may be unavailable if Watcher DLC is disabled.
            }
        }
    }
}

internal sealed class MothEggEffect : CosmeticSprite
{
    internal const float MeditationInteractRadius = 95f;
    private const int MoteCount = 6;
    private const int StrandCount = 4;

    private readonly Watcher.MothGrub targetGrub;
    private readonly float meditationSeconds;
    private readonly Func<Player, bool> isRadiance;
    private readonly Func<Player, bool> isMeditating;
    private readonly Func<bool> canCollect;
    private readonly Action<MothEggEffect, Player> onCollected;
    private readonly Action onFull;
    private readonly Action<MothEggEffect> onInvalidated;

    private LightSource light;
    private Player absorbingPlayer;
    private float ageSeconds;
    private float pulsePhase;
    private float absorbProgress;
    private float lastAbsorbProgress;
    private bool notifiedFull;
    private bool invalidatedNotified;

    internal MothEggEffect(
        Watcher.MothGrub targetGrub,
        float meditationSeconds,
        Func<Player, bool> isRadiance,
        Func<Player, bool> isMeditating,
        Func<bool> canCollect,
        Action<MothEggEffect, Player> onCollected,
        Action onFull,
        Action<MothEggEffect> onInvalidated = null)
    {
        this.targetGrub = targetGrub;
        pos = lastPos = GetGrubAnchor(targetGrub);
        this.meditationSeconds = Mathf.Max(0.3f, meditationSeconds);
        this.isRadiance = isRadiance;
        this.isMeditating = isMeditating;
        this.canCollect = canCollect;
        this.onCollected = onCollected;
        this.onFull = onFull;
        this.onInvalidated = onInvalidated;
    }

    private static Vector2 GetGrubAnchor(Watcher.MothGrub grub)
    {
        if (grub?.bodyChunks == null || grub.bodyChunks.Length == 0) return Vector2.zero;
        if (grub.bodyChunks.Length >= 3 && grub.bodyChunks[1] != null && grub.bodyChunks[2] != null)
            return (grub.bodyChunks[1].pos + grub.bodyChunks[2].pos) * 0.5f;
        return grub.firstChunk != null ? grub.firstChunk.pos : Vector2.zero;
    }

    private bool IsTargetValidInRoom()
    {
        if (targetGrub == null || targetGrub.slatedForDeletetion || targetGrub.dead) return false;
        AbstractCreature abs = targetGrub.abstractCreature;
        if (abs == null || abs.slatedForDeletion || abs.state == null || !abs.state.alive) return false;
        if (room == null || abs.Room != room.abstractRoom) return false;
        if (targetGrub.room != null && targetGrub.room != room) return false;
        if (targetGrub.room == null && !targetGrub.inShortcut) return false;
        return true;
    }

    private void NotifyInvalidatedOnce()
    {
        if (invalidatedNotified) return;
        invalidatedNotified = true;
        onInvalidated?.Invoke(this);
    }

    public override void Update(bool eu)
    {
        base.Update(eu);
        if (slatedForDeletetion || room?.game == null)
        {
            NotifyInvalidatedOnce();
            Destroy();
            return;
        }
        if (!IsTargetValidInRoom())
        {
            NotifyInvalidatedOnce();
            Destroy();
            return;
        }

        if (light == null || light.slatedForDeletetion || light.room != room)
        {
            light?.Destroy();
            light = new LightSource(pos, false, MothFamiliarVisuals.PaleGold, this)
            {
                requireUpKeep = true,
                affectedByPaletteDarkness = 0f,
                noGameplayImpact = true
            };
            room.AddObject(light);
        }
        light.stayAlive = true;
        light.setPos = pos;

        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused))
            return;

        const float dt = 1f / 40f;
        ageSeconds += dt;
        lastAbsorbProgress = absorbProgress;
        lastPos = pos;
        if (targetGrub.room == room)
            pos = GetGrubAnchor(targetGrub);

        if (targetGrub.room != room)
        {
            absorbingPlayer = null;
            absorbProgress = Mathf.Max(0f, absorbProgress - dt * 0.75f);
            light.setPos = pos;
            light.setAlpha = 0f;
            return;
        }

        Player closest = null;
        float closestSq = MeditationInteractRadius * MeditationInteractRadius;
        if (room.game.Players != null)
        {
            foreach (AbstractCreature abs in room.game.Players)
            {
                if (abs?.realizedCreature is not Player player || player.room != room || player.dead
                    || player.inShortcut || player.enteringShortCut.HasValue
                    || !isRadiance(player) || !isMeditating(player))
                    continue;
                float dSq = (player.mainBodyChunk.pos - pos).sqrMagnitude;
                if (dSq <= closestSq)
                {
                    closestSq = dSq;
                    closest = player;
                }
            }
        }

        absorbingPlayer = closest;
        bool absorbing = absorbingPlayer != null;
        pulsePhase += dt * (absorbing ? 6.5f : 2.6f);

        if (absorbing)
        {
            absorbProgress += dt / meditationSeconds;
            if (absorbProgress >= 1f)
            {
                if (canCollect == null || canCollect())
                {
                    invalidatedNotified = true;
                    onCollected?.Invoke(this, absorbingPlayer);
                    Destroy();
                    return;
                }
                absorbProgress = 0.85f;
                if (!notifiedFull)
                {
                    notifiedFull = true;
                    onFull?.Invoke();
                }
            }
        }
        else
        {
            notifiedFull = false;
            absorbProgress = Mathf.Max(0f, absorbProgress - dt * 0.75f);
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(pulsePhase);
        light.setPos = pos;
        light.setRad = 68f + pulse * 14f + absorbProgress * 32f;
        light.setAlpha = 0.24f + pulse * 0.08f + absorbProgress * 0.24f;
    }

    public override void Destroy()
    {
        light?.Destroy();
        light = null;
        base.Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new FSprite[2 + MoteCount + StrandCount];
        leaser.sprites[0] = new FSprite("Futile_White")
        {
            shader = camera.game.rainWorld.Shaders["FlatLight"],
            color = MothFamiliarVisuals.PaleGold
        };
        leaser.sprites[1] = new FSprite("Futile_White")
        {
            shader = camera.game.rainWorld.Shaders["FlatLight"],
            color = MothFamiliarVisuals.WarmIvoryPlatinum
        };

        for (int i = 0; i < MoteCount; i++)
            leaser.sprites[2 + i] = new FSprite("Futile_White") { color = MothFamiliarVisuals.PaleGold };
        for (int i = 0; i < StrandCount; i++)
            leaser.sprites[2 + MoteCount + i] = new FSprite("Futile_White") { color = MothFamiliarVisuals.BrightGold };

        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
    {
        base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));
        // FlatLight glows and accents must render after camera.levelGraphic so LevelColor's
        // terrain/silhouette GrabPass does not capture the halo circle as a solid black disc.
        if (container == null && camera?.levelGraphic != null)
        {
            for (int i = leaser.sprites.Length - 1; i >= 0; i--)
                leaser.sprites[i].MoveInFrontOfOtherNode(camera.levelGraphic);
        }
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;

        if (targetGrub == null || targetGrub.dead || targetGrub.slatedForDeletetion || targetGrub.room != room)
        {
            for (int i = 0; i < leaser.sprites.Length; i++)
                leaser.sprites[i].isVisible = false;
            return;
        }

        bool paused = room.game != null && SwordMath.IsSimulationPaused(
            room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        float t = paused ? 1f : timeStacker;
        float progress = Mathf.Lerp(lastAbsorbProgress, absorbProgress, t);
        float pulse = 0.5f + 0.5f * Mathf.Sin(pulsePhase);
        Vector2 center = Vector2.Lerp(lastPos, pos, t) - camPos;

        FSprite outerGlow = leaser.sprites[0];
        outerGlow.isVisible = true;
        outerGlow.SetPosition(center);
        outerGlow.width = outerGlow.height = 54f + pulse * 10f + progress * 20f;
        outerGlow.alpha = 0.24f + pulse * 0.06f + progress * 0.12f;

        FSprite innerGlow = leaser.sprites[1];
        innerGlow.isVisible = true;
        innerGlow.SetPosition(center);
        innerGlow.width = innerGlow.height = 28f + pulse * 5f;
        innerGlow.alpha = 0.32f + pulse * 0.08f + progress * 0.12f;

        for (int i = 0; i < MoteCount; i++)
        {
            FSprite mote = leaser.sprites[2 + i];
            float cycle = (ageSeconds * (0.45f + i * 0.07f) + i * 0.23f) % 1f;
            float angle = i * 1.0472f + ageSeconds * 0.7f;
            Vector2 offset = new(Mathf.Sin(angle) * (8f + cycle * 7f), -3f + cycle * 28f);
            if (absorbingPlayer != null)
            {
                Vector2 toPlayer = absorbingPlayer.mainBodyChunk.pos - camPos - center;
                offset = Vector2.Lerp(offset, toPlayer, cycle * (0.45f + 0.55f * progress));
            }
            mote.SetPosition(center + offset);
            mote.width = mote.height = 2.0f + (1f - cycle) * 1.3f;
            mote.alpha = Mathf.Sin(cycle * Mathf.PI) * (0.50f + 0.35f * progress);
            mote.isVisible = true;
        }

        for (int i = 0; i < StrandCount; i++)
        {
            FSprite strand = leaser.sprites[2 + MoteCount + i];
            if (absorbingPlayer == null || progress <= 0.01f)
            {
                strand.isVisible = false;
                continue;
            }
            Vector2 target = absorbingPlayer.mainBodyChunk.pos - camPos;
            Vector2 delta = target - center;
            float len = delta.magnitude;
            if (len < 1f)
            {
                strand.isVisible = false;
                continue;
            }
            Vector2 dir = delta / len;
            Vector2 perp = new(-dir.y, dir.x);
            float sway = Mathf.Sin(ageSeconds * 9f + i * 1.7f) * (3.5f * (1f - progress * 0.5f));
            strand.isVisible = true;
            strand.SetPosition((center + target) * 0.5f + perp * sway);
            strand.width = len;
            strand.height = 1.4f + progress * 0.9f;
            strand.rotation = -Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            strand.alpha = 0.25f + 0.6f * progress;
        }
    }
}

internal sealed class MothTeleportFlashEffect : CosmeticSprite
{
    private const int Lifetime = 16;
    private readonly float maxRadius;
    private int age;

    internal MothTeleportFlashEffect(Vector2 origin, float scale)
    {
        pos = lastPos = origin;
        maxRadius = 42f + 36f * Mathf.Clamp(scale, 0.3f, 1.2f);
    }

    public override void Update(bool eu)
    {
        base.Update(eu);
        if (slatedForDeletetion || room?.game == null) { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        if (++age >= Lifetime) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new[]
        {
            new FSprite("Futile_White")
            {
                shader = camera.game.rainWorld.Shaders["FlatLight"],
                color = Color.Lerp(MothFamiliarVisuals.WarmIvoryPlatinum, MothFamiliarVisuals.BrightGold, 0.45f)
            }
        };
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
    {
        base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));
        MothFamiliarVisuals.MoveSpritesInFrontOfLevel(leaser, camera, container);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        bool paused = room.game != null && SwordMath.IsSimulationPaused(
            room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        float t = paused ? 1f : timeStacker;
        float progress = Mathf.Clamp01((age + t) / Lifetime);
        float ease = 1f - (1f - progress) * (1f - progress);
        float radius = Mathf.Lerp(14f, maxRadius, ease);
        Vector2 center = Vector2.Lerp(lastPos, pos, t) - camPos;
        FSprite sprite = leaser.sprites[0];
        sprite.SetPosition(center);
        sprite.width = sprite.height = radius * 2f;
        sprite.alpha = 0.58f * (1f - progress);
    }
}

internal sealed class MothHitRingEffect : CosmeticSprite
{
    private const int Segments = 24;
    private readonly float maxRadius;
    private readonly int lifetime;
    private readonly Color color;
    private int age;

    internal MothHitRingEffect(Vector2 origin, float maxRadius, int lifetime)
        : this(origin, maxRadius, lifetime, PlagueEyes.Orange) { }

    internal MothHitRingEffect(Vector2 origin, float maxRadius, int lifetime, Color color)
    {
        pos = lastPos = origin;
        this.maxRadius = Mathf.Max(8f, maxRadius);
        this.lifetime = Math.Max(1, lifetime);
        this.color = color;
    }

    public override void Update(bool eu)
    {
        base.Update(eu);
        if (slatedForDeletetion || room?.game == null) { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        if (++age >= lifetime) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        var triangles = new TriangleMesh.Triangle[Segments * 2];
        for (int i = 0; i < Segments; i++)
        {
            int a = i * 2;
            int b = ((i + 1) % Segments) * 2;
            triangles[a] = new TriangleMesh.Triangle(a, a + 1, b);
            triangles[a + 1] = new TriangleMesh.Triangle(a + 1, b + 1, b);
        }
        leaser.sprites = new FSprite[] { new TriangleMesh("Futile_White", triangles, false, true) { color = color } };
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
    {
        base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));
        MothFamiliarVisuals.MoveSpritesInFrontOfLevel(leaser, camera, container);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        bool paused = room.game != null && SwordMath.IsSimulationPaused(
            room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        float t = paused ? 1f : timeStacker;
        float progress = Mathf.Clamp01((age + t) / lifetime);
        float radius = Mathf.Lerp(5f, maxRadius, 1f - (1f - progress) * (1f - progress));
        float inner = Mathf.Max(0f, radius - 2f);
        Vector2 center = Vector2.Lerp(lastPos, pos, t) - camPos;
        var mesh = (TriangleMesh)leaser.sprites[0];
        for (int i = 0; i < Segments; i++)
        {
            float angle = i * Mathf.PI * 2f / Segments;
            Vector2 dir = new(Mathf.Cos(angle), Mathf.Sin(angle));
            mesh.MoveVertice(i * 2, center + dir * inner);
            mesh.MoveVertice(i * 2 + 1, center + dir * radius);
        }
        mesh.color = color;
        mesh.alpha = 0.85f * (1f - progress);
    }
}

internal sealed class MothDustParticle : CosmeticSprite
{
    private const int Lifetime = 24;
    private int age;

    internal MothDustParticle(Vector2 origin, Vector2 velocity)
    {
        pos = lastPos = origin;
        vel = velocity;
    }

    public override void Update(bool eu)
    {
        if (slatedForDeletetion || room?.game == null) { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        lastPos = pos;
        pos += vel;
        vel *= 0.94f;
        vel.y -= 0.02f;
        if (++age >= Lifetime) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new[]
        {
            new FSprite("Futile_White")
            {
                color = MothFamiliarVisuals.BrightGold,
                width = 2.5f,
                height = 2.5f
            }
        };
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
    {
        base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));
        MothFamiliarVisuals.MoveSpritesInFrontOfLevel(leaser, camera, container);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        Vector2 p = Vector2.Lerp(lastPos, pos, timeStacker) - camPos;
        FSprite sprite = leaser.sprites[0];
        sprite.x = p.x;
        sprite.y = p.y;
        sprite.color = MothFamiliarVisuals.BrightGold;
        sprite.alpha = 0.78f * Mathf.Clamp01(1f - age / (float)Lifetime);
    }
}

internal sealed class MothFaithExtensionBar
{
    private const int MaxSegments = MothFamiliarRules.MaxTotalFamiliars;
    private const float FallbackStep = 24f;

    private static readonly Color RingGold = new(1f, 0.82f, 0.18f);
    private static readonly Color FullFillGold = new(1f, 0.90f, 0.28f);
    private static readonly Color QuarterFillGold = new(1f, 0.84f, 0.22f);

    private readonly FSprite[] rings = new FSprite[MaxSegments];
    private readonly FSprite[] fills = new FSprite[MaxSegments];
    private readonly string[] ringElements = new string[MaxSegments];
    private readonly string[] fillElements = new string[MaxSegments];

    internal MothFaithExtensionBar(FContainer container)
    {
        string initialRing = ResolveElementName("FoodCircleA", "Circle20");
        string initialFill = ResolveElementName("FoodCircleB", "Circle20");
        for (int i = 0; i < MaxSegments; i++)
        {
            rings[i] = new FSprite(initialRing)
            {
                color = RingGold,
                alpha = 0.92f,
                scale = 1f,
                isVisible = false
            };
            fills[i] = new FSprite(initialFill)
            {
                color = FullFillGold,
                alpha = 0.96f,
                scale = 1f,
                isVisible = false
            };
            ringElements[i] = initialRing;
            fillElements[i] = initialFill;
            container.AddChild(rings[i]);
            container.AddChild(fills[i]);
        }
    }

    internal void Update(FoodMeter meter, FaithState state, int eggCount, decimal investedFaith, decimal segmentSize, float timeStacker)
    {
        if (meter == null || state == null || eggCount <= 0 || segmentSize <= 0m)
        {
            Hide();
            return;
        }

        int count = Math.Max(1, Math.Min(MaxSegments, eggCount));

        float meterFade = meter.fade > 0f && meter.lastFade == 0f
            ? meter.fade
            : Mathf.Clamp01(Mathf.Lerp(meter.lastFade, meter.fade, timeStacker));
        if (meterFade <= 0.001f)
        {
            Hide();
            return;
        }

        float step;
        Vector2 startPos;
        if (meter.circles != null && meter.circles.Count > 0)
        {
            step = meter.CircleDistance(timeStacker);
            startPos = meter.circles[meter.circles.Count - 1].DrawPos(timeStacker) + new Vector2(step, 0f);
        }
        else
        {
            step = FallbackStep;
            startPos = meter.DrawPos(timeStacker) + new Vector2(FallbackStep, 0f);
        }

        decimal totalProgress = Math.Max(0m, investedFaith) + Math.Max(0m, state.ExactRemaining - FaithState.Maximum);
        bool activeFocus = state.IsMeditating || totalProgress > 0m;
        float ringAlpha = meterFade * (activeFocus ? 0.96f : 0.85f);
        string ringName = ResolveElementName("FoodCircleA", "Circle20");

        for (int i = 0; i < MaxSegments; i++)
        {
            if (i >= count)
            {
                rings[i].isVisible = false;
                fills[i].isVisible = false;
                continue;
            }

            Vector2 circlePos = new(startPos.x + i * step, startPos.y);
            ApplyElement(rings[i], ref ringElements[i], ringName);
            rings[i].x = circlePos.x;
            rings[i].y = circlePos.y;
            rings[i].scale = 1f;
            rings[i].color = RingGold;
            rings[i].alpha = ringAlpha;
            rings[i].isVisible = true;

            decimal segStart = i * segmentSize;
            decimal segExact = Math.Max(0m, Math.Min(segmentSize, totalProgress - segStart));
            decimal fillRatioDec = segExact / segmentSize;
            float fillRatio = Mathf.Clamp01((float)fillRatioDec);
            if (fillRatio <= 0.001f)
            {
                fills[i].isVisible = false;
                continue;
            }

            if (fillRatio >= 0.999f)
            {
                string fullName = ResolveElementName("FoodCircleB", "Circle20");
                ApplyElement(fills[i], ref fillElements[i], fullName);
                fills[i].x = circlePos.x;
                fills[i].y = circlePos.y;
                fills[i].scale = fullName == "FoodCircleB" ? 1f : 0.65f;
                fills[i].color = FullFillGold;
                fills[i].alpha = meterFade * 0.98f;
                fills[i].isVisible = true;
            }
            else
            {
                int quarters = Math.Max(1, Math.Min(3, (int)Math.Floor(fillRatioDec * 4m)));
                string quarterPrimary = "QuarterPips" + quarters;
                bool hasQuarter = HasElement(quarterPrimary);
                string fillName = hasQuarter
                    ? quarterPrimary
                    : ResolveElementName("FoodCircleB", "Circle20");

                ApplyElement(fills[i], ref fillElements[i], fillName);
                fills[i].x = circlePos.x;
                fills[i].y = circlePos.y;
                fills[i].scale = hasQuarter
                    ? 1f
                    : (fillName == "FoodCircleB" ? 0.35f + 0.55f * fillRatio : 0.25f + 0.35f * fillRatio);
                fills[i].color = QuarterFillGold;
                fills[i].alpha = meterFade * (activeFocus ? 0.94f : 0.86f);
                fills[i].isVisible = true;
            }
        }
    }

    internal void Hide()
    {
        for (int i = 0; i < MaxSegments; i++)
        {
            rings[i].isVisible = false;
            fills[i].isVisible = false;
        }
    }

    internal void Dispose()
    {
        for (int i = 0; i < MaxSegments; i++)
        {
            rings[i]?.RemoveFromContainer();
            fills[i]?.RemoveFromContainer();
        }
    }

    private static bool HasElement(string name) =>
        Futile.atlasManager != null && Futile.atlasManager.DoesContainElementWithName(name);

    private static string ResolveElementName(string primary, string fallback) =>
        HasElement(primary) ? primary : fallback;

    private static void ApplyElement(FSprite sprite, ref string currentName, string desiredName)
    {
        if (sprite == null || string.Equals(currentName, desiredName, StringComparison.Ordinal))
            return;
        if (HasElement(desiredName))
        {
            sprite.element = Futile.atlasManager.GetElementWithName(desiredName);
            currentName = desiredName;
        }
    }
}
