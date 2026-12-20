using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheRadiance;

internal readonly struct MothDreamSnapshot
{
    internal readonly Vector2 Position;
    internal readonly float Scale;

    internal MothDreamSnapshot(Vector2 position, float scale)
    {
        Position = position;
        Scale = Mathf.Clamp(scale, 0.35f, 1.25f);
    }
}

internal static class MothDreamVisuals
{
    internal static readonly Color TeleportGold = new(1f, 0.82f, 0.38f);
    internal static readonly Color CreamGold = new(1f, 0.94f, 0.68f);
    internal static readonly Color CreamCore = new(1f, 0.98f, 0.88f);

    private static readonly HashSet<MothDreamEffectBase> ActiveEffects = new();

    internal static void Register(MothDreamEffectBase effect)
    {
        if (effect != null) ActiveEffects.Add(effect);
    }

    internal static void Unregister(MothDreamEffectBase effect)
    {
        if (effect != null) ActiveEffects.Remove(effect);
    }

    internal static void Clear(RainWorldGame target)
    {
        if (ActiveEffects.Count == 0) return;
        var list = new List<MothDreamEffectBase>(ActiveEffects);
        for (int i = 0; i < list.Count; i++)
        {
            MothDreamEffectBase effect = list[i];
            if (effect == null) continue;
            if (target == null || ReferenceEquals(effect.OwnerGame, target))
                effect.Finish();
        }
    }

    internal static Vector2 GetChestWorldPos(Player player, Vector2 fallback)
    {
        if (player?.bodyChunks != null
            && player.bodyChunks.Length > 1
            && player.bodyChunks[0] != null
            && player.bodyChunks[1] != null)
        {
            return Vector2.Lerp(player.bodyChunks[0].pos, player.bodyChunks[1].pos, 0.42f) + new Vector2(0f, 2f);
        }
        return player?.mainBodyChunk?.pos ?? fallback;
    }

    internal static void PlayRecall(Player owner, IReadOnlyList<MothDreamSnapshot> visibleRecalled)
    {
        if (owner?.room == null || owner.dead || owner.slatedForDeletetion || owner.inShortcut)
            return;

        Vector2 soundPos = GetChestWorldPos(owner, owner.mainBodyChunk?.pos ?? Vector2.zero);
        try
        {
            owner.room.PlaySound(SoundID.SS_Mycelia_Spark, soundPos, 0.58f, 0.86f);
            owner.room.PlaySound(SoundID.Moon_Wake_Up_Swarmer_Ping, soundPos, 0.36f, 0.78f);
        }
        catch { }

        if (!owner.room.BeingViewed)
            return;

        MothDreamSnapshot[] snapshots;
        if (visibleRecalled == null || visibleRecalled.Count == 0)
        {
            snapshots = Array.Empty<MothDreamSnapshot>();
        }
        else
        {
            snapshots = new MothDreamSnapshot[visibleRecalled.Count];
            for (int i = 0; i < visibleRecalled.Count; i++)
                snapshots[i] = visibleRecalled[i];
        }

        owner.room.AddObject(new MothDreamRecallEffect(owner, snapshots));
    }

    internal static void PlayWake(Player owner, IReadOnlyList<MothDreamSnapshot> awakened)
    {
        if (owner?.room == null || owner.dead || owner.slatedForDeletetion || owner.inShortcut)
            return;
        if (awakened == null || awakened.Count == 0)
            return;

        Vector2 soundPos = GetChestWorldPos(owner, owner.mainBodyChunk?.pos ?? Vector2.zero);
        try
        {
            owner.room.PlaySound(SoundID.Moon_Wake_Up_Swarmer_Ping, soundPos, 0.46f, 1.24f);
            owner.room.PlaySound(SoundID.SS_Mycelia_Spark, soundPos, 0.62f, 1.32f);
        }
        catch { }
        try
        {
            owner.room.PlaySound(Watcher.WatcherEnums.WatcherSoundID.Moth_Wingflaps, soundPos, 0.42f, 1.12f);
        }
        catch { }

        if (!owner.room.BeingViewed)
            return;

        var snapshots = new MothDreamSnapshot[awakened.Count];
        for (int i = 0; i < awakened.Count; i++)
            snapshots[i] = awakened[i];

        owner.room.AddObject(new MothDreamWakeEffect(owner, snapshots));
    }
}

internal abstract class MothDreamEffectBase : CosmeticSprite
{
    protected const int WingArcSegments = 8;

    protected readonly Player owner;
    internal readonly RainWorldGame OwnerGame;
    protected Vector2 chestPos;
    protected Vector2 lastChestPos;
    protected int age;
    protected readonly int lifetime;
    private bool finished;

    protected MothDreamEffectBase(Player owner, int lifetime)
    {
        this.owner = owner;
        OwnerGame = owner?.room?.game;
        this.lifetime = Math.Max(1, lifetime);
        chestPos = MothDreamVisuals.GetChestWorldPos(owner, Vector2.zero);
        lastChestPos = chestPos;
        pos = chestPos;
        lastPos = lastChestPos;
        MothDreamVisuals.Register(this);
    }

    internal void Finish()
    {
        if (finished) return;
        finished = true;
        MothDreamVisuals.Unregister(this);
        Destroy();
    }

    public override void Destroy()
    {
        finished = true;
        MothDreamVisuals.Unregister(this);
        base.Destroy();
    }

    public override void Update(bool eu)
    {
        base.Update(eu);
        if (slatedForDeletetion || room == null || room.game == null
            || owner == null || owner.dead || owner.slatedForDeletetion
            || owner.room != room || owner.inShortcut)
        {
            Finish();
            return;
        }

        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused))
            return;

        lastChestPos = chestPos;
        chestPos = MothDreamVisuals.GetChestWorldPos(owner, chestPos);
        pos = chestPos;
        lastPos = lastChestPos;

        if (++age >= lifetime)
            Finish();
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, FContainer newContatiner)
    {
        FContainer target = newContatiner ?? rCam.ReturnFContainer("Foreground");
        if (sLeaser?.sprites != null)
        {
            for (int i = 0; i < sLeaser.sprites.Length; i++)
            {
                FSprite sprite = sLeaser.sprites[i];
                if (sprite == null) continue;
                sprite.RemoveFromContainer();
                target.AddChild(sprite);
            }
        }
        MothFamiliarVisuals.MoveSpritesInFrontOfLevel(sLeaser, rCam, newContatiner);
    }

    protected static TriangleMesh CreateWingArcMesh()
    {
        var tris = new TriangleMesh.Triangle[WingArcSegments * 2];
        for (int i = 0; i < WingArcSegments; i++)
        {
            int v = i * 2;
            tris[i * 2] = new TriangleMesh.Triangle(v, v + 1, v + 2);
            tris[i * 2 + 1] = new TriangleMesh.Triangle(v + 1, v + 2, v + 3);
        }
        return new TriangleMesh("Futile_White", tris, customColor: false, atlasedImage: true)
        {
            isVisible = false,
            alpha = 0f
        };
    }

    protected static void UpdateWingArcMesh(
        TriangleMesh mesh,
        Vector2 screenCenter,
        float sideSign,
        float scale,
        float openness,
        float thickness)
    {
        if (mesh == null) return;
        float span = (22f + 24f * openness) * scale;
        float rise = (20f + 6f * openness) * scale;
        float sweepBack = (6f + 8f * (1f - openness)) * scale;

        Vector2 prevPoint = screenCenter;
        for (int i = 0; i <= WingArcSegments; i++)
        {
            float t = i / (float)WingArcSegments;
            float x = sideSign * (span * t + Mathf.Sin(t * Mathf.PI) * 5f * scale * openness);
            float y = rise * Mathf.Sin(t * Mathf.PI * 0.78f) - sweepBack * t * t;
            Vector2 pt = screenCenter + new Vector2(x, y);

            float nextT = Mathf.Min(1f, (i + 1) / (float)WingArcSegments);
            float nx = sideSign * (span * nextT + Mathf.Sin(nextT * Mathf.PI) * 5f * scale * openness);
            float ny = rise * Mathf.Sin(nextT * Mathf.PI * 0.78f) - sweepBack * nextT * nextT;
            Vector2 dir = i < WingArcSegments ? (screenCenter + new Vector2(nx, ny)) - pt : pt - prevPoint;
            if (dir.sqrMagnitude < 1e-5f) dir = new Vector2(sideSign, 0f);
            else dir.Normalize();
            Vector2 perp = new(-dir.y, dir.x);

            float taper = Mathf.Sin(t * Mathf.PI);
            float halfW = thickness * (0.18f + 0.82f * taper);
            int v = i * 2;
            mesh.MoveVertice(v, pt + perp * halfW);
            mesh.MoveVertice(v + 1, pt - perp * halfW);
            prevPoint = pt;
        }
    }

    protected static Vector2 QuadBezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float inv = 1f - t;
        return inv * inv * a + 2f * inv * t * b + t * t * c;
    }

    protected static FSprite CreateGoldFlake(bool creamAccent) =>
        new("Futile_White")
        {
            color = creamAccent ? MothDreamVisuals.CreamGold : MothDreamVisuals.TeleportGold,
            isVisible = false,
            alpha = 0f
        };
}

internal sealed class MothDreamRecallEffect : MothDreamEffectBase
{
    private readonly struct FlakeSpec
    {
        internal readonly int MothIndex;
        internal readonly float Stagger;
        internal readonly float Duration;
        internal readonly float Size;
        internal readonly float RotationStart;
        internal readonly float RotationSpin;
        internal readonly Vector2 SpreadDir;
        internal readonly float SpreadDist;
        internal readonly float Bulge;
        internal readonly float ArcSide;
        internal readonly bool CreamAccent;

        internal FlakeSpec(
            int mothIndex,
            float stagger,
            float duration,
            float size,
            float rotationStart,
            float rotationSpin,
            Vector2 spreadDir,
            float spreadDist,
            float bulge,
            float arcSide,
            bool creamAccent)
        {
            MothIndex = mothIndex;
            Stagger = stagger;
            Duration = duration;
            Size = size;
            RotationStart = rotationStart;
            RotationSpin = rotationSpin;
            SpreadDir = spreadDir;
            SpreadDist = spreadDist;
            Bulge = bulge;
            ArcSide = arcSide;
            CreamAccent = creamAccent;
        }
    }

    private readonly struct SparkleSpec
    {
        internal readonly Vector2 Dir;
        internal readonly float Radius;
        internal readonly float Size;
        internal readonly float Rotation;
        internal readonly float Spin;
        internal readonly bool CreamAccent;

        internal SparkleSpec(Vector2 dir, float radius, float size, float rotation, float spin, bool creamAccent)
        {
            Dir = dir;
            Radius = radius;
            Size = size;
            Rotation = rotation;
            Spin = spin;
            CreamAccent = creamAccent;
        }
    }

    private readonly MothDreamSnapshot[] snapshots;
    private readonly FlakeSpec[] flakes;
    private readonly SparkleSpec[] chestSparkles;
    private readonly float batch;
    private readonly int flakeStartIndex;
    private readonly int glowLightIndex;
    private readonly int chestSparkleStartIndex;

    internal MothDreamRecallEffect(Player owner, MothDreamSnapshot[] snapshots)
        : base(owner, snapshots.Length == 0 ? 12 : 20)
    {
        this.snapshots = snapshots;
        batch = MothFamiliarRules.ComputeDreamBatchIntensity(snapshots.Length);

        if (snapshots.Length == 0)
        {
            flakes = Array.Empty<FlakeSpec>();
            chestSparkles = new SparkleSpec[12];
            for (int i = 0; i < chestSparkles.Length; i++)
            {
                float angle = (i / (float)chestSparkles.Length) * Mathf.PI * 2f + (i % 2) * 0.25f;
                float seed = (i * 3.17f) % 1f;
                chestSparkles[i] = new SparkleSpec(
                    new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
                    14f + 10f * seed,
                    1.8f + 1.6f * seed,
                    seed * 90f,
                    (i % 2 == 0 ? 1f : -1f) * (50f + 40f * seed),
                    (i % 3) == 1);
            }
            flakeStartIndex = 0;
            glowLightIndex = 0;
            chestSparkleStartIndex = 1;
            return;
        }

        int perMoth = snapshots.Length <= 2 ? 16 : (snapshots.Length <= 4 ? 13 : 10);
        flakes = new FlakeSpec[snapshots.Length * perMoth];
        int idx = 0;
        for (int m = 0; m < snapshots.Length; m++)
        {
            float scale = snapshots[m].Scale;
            for (int k = 0; k < perMoth; k++)
            {
                float seed = (m * 7.31f + k * 2.17f) % 1f;
                float angle = (k / (float)perMoth) * Mathf.PI * 2f + m * 0.65f + (seed - 0.5f) * 0.4f;
                Vector2 spreadDir = new(Mathf.Cos(angle), Mathf.Sin(angle) * 0.78f + 0.14f);
                if (spreadDir.sqrMagnitude < 1e-4f) spreadDir = Vector2.up;
                else spreadDir.Normalize();

                float stagger = 1.2f + (k % 4) * 0.7f;
                float duration = 13.0f + ((k + 1) % 3) * 0.9f;
                float size = 1.8f + 2.2f * seed;
                float rotStart = seed * 90f;
                float rotSpin = (k % 2 == 0 ? 1f : -1f) * (70f + 50f * seed);
                float spreadDist = (6f + 12f * seed) * Mathf.Lerp(0.75f, 1.15f, scale);
                float bulge = Mathf.Max(22f, 24f + 16f * seed);
                float arcSide = k % 2 == 0 ? 1f : -1f;
                bool cream = (k % 3) == 1;

                flakes[idx++] = new FlakeSpec(m, stagger, duration, size, rotStart, rotSpin,
                    spreadDir, spreadDist, bulge, arcSide, cream);
            }
        }

        chestSparkles = new SparkleSpec[8];
        for (int i = 0; i < chestSparkles.Length; i++)
        {
            float angle = (i / (float)chestSparkles.Length) * Mathf.PI * 2f + 0.3f;
            float seed = (i * 5.13f) % 1f;
            chestSparkles[i] = new SparkleSpec(
                new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)),
                14f + 8f * seed,
                2.0f + 1.2f * seed,
                seed * 90f,
                (i % 2 == 0 ? 1f : -1f) * (60f + 40f * seed),
                (i % 3) == 0);
        }

        // Per moth: 2 wing arcs + 1 core FlatLight
        flakeStartIndex = snapshots.Length * 3;
        glowLightIndex = flakeStartIndex + flakes.Length;
        chestSparkleStartIndex = glowLightIndex + 1;
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam)
    {
        if (snapshots.Length == 0)
        {
            sLeaser.sprites = new FSprite[1 + chestSparkles.Length];
            sLeaser.sprites[glowLightIndex] = new FSprite("Futile_White")
            {
                shader = rCam.game.rainWorld.Shaders["FlatLight"],
                color = MothDreamVisuals.TeleportGold,
                isVisible = false,
                alpha = 0f
            };
            for (int i = 0; i < chestSparkles.Length; i++)
                sLeaser.sprites[chestSparkleStartIndex + i] = CreateGoldFlake(chestSparkles[i].CreamAccent);
            AddToContainer(sLeaser, rCam, null);
            return;
        }

        int total = chestSparkleStartIndex + chestSparkles.Length;
        sLeaser.sprites = new FSprite[total];
        for (int m = 0; m < snapshots.Length; m++)
        {
            int b = m * 3;
            sLeaser.sprites[b] = CreateWingArcMesh();
            sLeaser.sprites[b + 1] = CreateWingArcMesh();
            sLeaser.sprites[b + 2] = new FSprite("Futile_White")
            {
                shader = rCam.game.rainWorld.Shaders["FlatLight"],
                color = MothDreamVisuals.TeleportGold,
                isVisible = false,
                alpha = 0f
            };
        }

        for (int i = 0; i < flakes.Length; i++)
            sLeaser.sprites[flakeStartIndex + i] = CreateGoldFlake(flakes[i].CreamAccent);

        sLeaser.sprites[glowLightIndex] = new FSprite("Futile_White")
        {
            shader = rCam.game.rainWorld.Shaders["FlatLight"],
            color = MothDreamVisuals.TeleportGold,
            isVisible = false,
            alpha = 0f
        };

        for (int i = 0; i < chestSparkles.Length; i++)
            sLeaser.sprites[chestSparkleStartIndex + i] = CreateGoldFlake(chestSparkles[i].CreamAccent);

        AddToContainer(sLeaser, rCam, null);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(sLeaser, rCam, timeStacker, camPos);
        if (slatedForDeletetion || room != rCam.room || sLeaser?.sprites == null) return;

        bool paused = room?.game != null && SwordMath.IsSimulationPaused(
            room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        float ts = paused ? 1f : timeStacker;
        float t = age + ts;
        Vector2 liveChest = Vector2.Lerp(lastChestPos, chestPos, ts);
        Vector2 chestScreen = liveChest - camPos;

        if (snapshots.Length == 0)
        {
            float u = Mathf.Clamp01(t / lifetime);
            float bell = Mathf.Sin(u * Mathf.PI);

            FSprite light = sLeaser.sprites[glowLightIndex];
            light.isVisible = true;
            light.SetPosition(chestScreen);
            float radius = Mathf.Lerp(12f, 26f, bell);
            light.width = light.height = radius * 2f;
            light.alpha = 0.24f * bell;

            float pull = MothFamiliarRules.ComputeDreamRecallTravel(u);
            for (int i = 0; i < chestSparkles.Length; i++)
            {
                SparkleSpec sp = chestSparkles[i];
                FSprite s = sLeaser.sprites[chestSparkleStartIndex + i];
                s.isVisible = true;
                s.SetPosition(chestScreen + sp.Dir * (sp.Radius * (1f - pull)));
                float a = 0.88f * bell;
                float size = sp.Size * (0.6f + 0.4f * a);
                s.width = s.height = size;
                s.rotation = sp.Rotation + sp.Spin * u;
                s.alpha = a;
            }
            return;
        }

        // Per-moth folding wing arcs & core flash (frames 0..5)
        for (int m = 0; m < snapshots.Length; m++)
        {
            int b = m * 3;
            MothDreamSnapshot snap = snapshots[m];
            Vector2 mothScreen = snap.Position - camPos;
            var leftWing = sLeaser.sprites[b] as TriangleMesh;
            var rightWing = sLeaser.sprites[b + 1] as TriangleMesh;
            FSprite coreLight = sLeaser.sprites[b + 2];

            if (t <= 5f)
            {
                float u = Mathf.Clamp01(t / 5f);
                float openness = Mathf.Lerp(1.0f, 0.16f, u * u);
                float thickness = Mathf.Lerp(2.8f, 1.0f, u) * snap.Scale;
                Color wingColor = Color.Lerp(MothDreamVisuals.CreamCore, MothDreamVisuals.TeleportGold, u * 0.72f);
                float alpha = 0.74f * batch * (1f - u * u);

                if (leftWing != null)
                {
                    leftWing.isVisible = true;
                    leftWing.color = wingColor;
                    leftWing.alpha = alpha;
                    UpdateWingArcMesh(leftWing, mothScreen, -1f, snap.Scale, openness, thickness);
                }
                if (rightWing != null)
                {
                    rightWing.isVisible = true;
                    rightWing.color = wingColor;
                    rightWing.alpha = alpha;
                    UpdateWingArcMesh(rightWing, mothScreen, 1f, snap.Scale, openness, thickness);
                }

                coreLight.isVisible = true;
                coreLight.SetPosition(mothScreen);
                float radius = Mathf.Lerp(18f * snap.Scale, 5f, u);
                coreLight.width = coreLight.height = radius * 2f;
                coreLight.alpha = 0.22f * batch * (1f - u);
            }
            else
            {
                if (leftWing != null) leftWing.isVisible = false;
                if (rightWing != null) rightWing.isVisible = false;
                coreLight.isVisible = false;
            }
        }

        // Gold pixel flakes converging into chest
        for (int i = 0; i < flakes.Length; i++)
        {
            FlakeSpec spec = flakes[i];
            FSprite s = sLeaser.sprites[flakeStartIndex + i];
            float localT = t - spec.Stagger;
            if (localT < 0f || localT > spec.Duration)
            {
                s.isVisible = false;
                continue;
            }

            float u = Mathf.Clamp01(localT / spec.Duration);
            float p = MothFamiliarRules.ComputeDreamRecallTravel(u);
            MothDreamSnapshot snap = snapshots[spec.MothIndex];

            Vector2 toChest = liveChest - snap.Position;
            Vector2 perp = toChest.sqrMagnitude > 1e-4f
                ? new Vector2(-toChest.y, toChest.x).normalized
                : Vector2.right;

            Vector2 startPos = snap.Position + spec.SpreadDir * (spec.SpreadDist * Mathf.Min(1f, u * 4f));
            Vector2 ctrlPos = Vector2.Lerp(snap.Position, liveChest, 0.28f)
                + spec.SpreadDir * (spec.SpreadDist * 1.35f)
                + perp * (spec.ArcSide * spec.Bulge);

            Vector2 worldPos = QuadBezier(startPos, ctrlPos, liveChest, p);
            float fadeIn = u < 0.12f ? u / 0.12f : 1f;
            float fadeOut = u > 0.78f ? (1f - u) / 0.22f : 1f;
            float a = 0.92f * batch * fadeIn * fadeOut;

            s.isVisible = true;
            s.SetPosition(worldPos - camPos);
            float size = spec.Size * (0.6f + 0.4f * a);
            s.width = s.height = size;
            s.rotation = spec.RotationStart + spec.RotationSpin * u;
            s.alpha = a;
        }

        // Single gentle chest completion shimmer (frames 13..20)
        FSprite glowLight = sLeaser.sprites[glowLightIndex];
        if (t >= 13f && t <= 20f)
        {
            float gu = Mathf.Clamp01((t - 13f) / 7f);
            float bell = Mathf.Sin(gu * Mathf.PI);

            glowLight.isVisible = true;
            glowLight.SetPosition(chestScreen);
            float glowRadius = Mathf.Lerp(12f, 28f, bell);
            glowLight.width = glowLight.height = glowRadius * 2f;
            glowLight.alpha = 0.24f * bell;

            float pull = MothFamiliarRules.ComputeDreamRecallTravel(gu);
            for (int i = 0; i < chestSparkles.Length; i++)
            {
                SparkleSpec sp = chestSparkles[i];
                FSprite s = sLeaser.sprites[chestSparkleStartIndex + i];
                s.isVisible = true;
                s.SetPosition(chestScreen + sp.Dir * (sp.Radius * (1f - pull)));
                float a = 0.86f * bell;
                float size = sp.Size * (0.6f + 0.4f * a);
                s.width = s.height = size;
                s.rotation = sp.Rotation + sp.Spin * gu;
                s.alpha = a;
            }
        }
        else
        {
            glowLight.isVisible = false;
            for (int i = 0; i < chestSparkles.Length; i++)
                sLeaser.sprites[chestSparkleStartIndex + i].isVisible = false;
        }
    }
}

internal sealed class MothDreamWakeEffect : MothDreamEffectBase
{
    private readonly struct WakeFlakeSpec
    {
        internal readonly int MothIndex;
        internal readonly float Stagger;
        internal readonly float Duration;
        internal readonly float Size;
        internal readonly float RotationStart;
        internal readonly float RotationSpin;
        internal readonly Vector2 FlankOffset;
        internal readonly float Bulge;
        internal readonly float ArcSide;
        internal readonly bool CreamAccent;

        internal WakeFlakeSpec(
            int mothIndex,
            float stagger,
            float duration,
            float size,
            float rotationStart,
            float rotationSpin,
            Vector2 flankOffset,
            float bulge,
            float arcSide,
            bool creamAccent)
        {
            MothIndex = mothIndex;
            Stagger = stagger;
            Duration = duration;
            Size = size;
            RotationStart = rotationStart;
            RotationSpin = rotationSpin;
            FlankOffset = flankOffset;
            Bulge = bulge;
            ArcSide = arcSide;
            CreamAccent = creamAccent;
        }
    }

    private readonly MothDreamSnapshot[] snapshots;
    private readonly WakeFlakeSpec[] flakes;
    private readonly float batch;
    private readonly int mothVisualStartIndex;
    private readonly int glowLightIndex;

    internal MothDreamWakeEffect(Player owner, MothDreamSnapshot[] snapshots)
        : base(owner, 14)
    {
        this.snapshots = snapshots;
        batch = MothFamiliarRules.ComputeDreamBatchIntensity(snapshots.Length);

        int perMoth = snapshots.Length <= 2 ? 16 : (snapshots.Length <= 4 ? 13 : 10);
        flakes = new WakeFlakeSpec[snapshots.Length * perMoth];
        int idx = 0;
        for (int m = 0; m < snapshots.Length; m++)
        {
            float scale = snapshots[m].Scale;
            for (int k = 0; k < perMoth; k++)
            {
                float seed = (m * 5.73f + k * 3.11f) % 1f;
                float side = k % 2 == 0 ? 1f : -1f;
                float xSpread = side * (12f + 16f * seed) * scale;
                float ySpread = (((k % 5) - 2) * 6f) * scale;
                float stagger = (k % 3) * 0.7f;
                float duration = 9.5f + ((k + 1) % 2) * 1.1f;
                float size = 1.8f + 2.2f * seed;
                float rotStart = seed * 90f;
                float rotSpin = -side * (75f + 45f * seed);
                float bulge = Mathf.Max(20f, 22f + 14f * seed);
                bool cream = (k % 3) == 0;

                flakes[idx++] = new WakeFlakeSpec(m, stagger, duration, size, rotStart, rotSpin,
                    new Vector2(xSpread, ySpread), bulge, side, cream);
            }
        }

        // 0..flakes-1: flakes; then per moth: 1 veil FlatLight + 2 wing arcs; then 1 chest origin FlatLight
        mothVisualStartIndex = flakes.Length;
        glowLightIndex = mothVisualStartIndex + snapshots.Length * 3;
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam)
    {
        sLeaser.sprites = new FSprite[glowLightIndex + 1];

        for (int i = 0; i < flakes.Length; i++)
            sLeaser.sprites[i] = CreateGoldFlake(flakes[i].CreamAccent);

        for (int m = 0; m < snapshots.Length; m++)
        {
            int b = mothVisualStartIndex + m * 3;
            sLeaser.sprites[b] = new FSprite("Futile_White")
            {
                shader = rCam.game.rainWorld.Shaders["FlatLight"],
                color = MothDreamVisuals.TeleportGold,
                isVisible = false,
                alpha = 0f
            };
            sLeaser.sprites[b + 1] = CreateWingArcMesh();
            sLeaser.sprites[b + 2] = CreateWingArcMesh();
        }

        sLeaser.sprites[glowLightIndex] = new FSprite("Futile_White")
        {
            shader = rCam.game.rainWorld.Shaders["FlatLight"],
            color = MothDreamVisuals.TeleportGold,
            isVisible = false,
            alpha = 0f
        };

        AddToContainer(sLeaser, rCam, null);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser sLeaser, RoomCamera rCam, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(sLeaser, rCam, timeStacker, camPos);
        if (slatedForDeletetion || room != rCam.room || sLeaser?.sprites == null) return;

        bool paused = room?.game != null && SwordMath.IsSimulationPaused(
            room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
        float ts = paused ? 1f : timeStacker;
        float t = age + ts;
        Vector2 liveChest = Vector2.Lerp(lastChestPos, chestPos, ts);
        Vector2 chestScreen = liveChest - camPos;

        // Single gentle chest origin shimmer (frames 0..6)
        FSprite glowLight = sLeaser.sprites[glowLightIndex];
        if (t <= 6f)
        {
            float gu = Mathf.Clamp01(t / 6f);
            float bell = Mathf.Sin(gu * Mathf.PI);

            glowLight.isVisible = true;
            glowLight.SetPosition(chestScreen);
            float glowRadius = Mathf.Lerp(10f, 24f, bell);
            glowLight.width = glowLight.height = glowRadius * 2f;
            glowLight.alpha = 0.24f * bell;
        }
        else
        {
            glowLight.isVisible = false;
        }

        // Gold pixel flakes fanning out from chest to moth flanks
        for (int i = 0; i < flakes.Length; i++)
        {
            WakeFlakeSpec spec = flakes[i];
            FSprite s = sLeaser.sprites[i];
            float localT = t - spec.Stagger;
            if (localT < 0f || localT > spec.Duration)
            {
                s.isVisible = false;
                continue;
            }

            float u = Mathf.Clamp01(localT / spec.Duration);
            float p = MothFamiliarRules.ComputeDreamWakeTravel(u);
            MothDreamSnapshot snap = snapshots[spec.MothIndex];
            Vector2 targetPos = snap.Position + spec.FlankOffset;
            Vector2 delta = targetPos - liveChest;
            Vector2 perp = delta.sqrMagnitude > 1e-4f
                ? new Vector2(-delta.y, delta.x).normalized
                : Vector2.right;

            Vector2 ctrlPos = Vector2.Lerp(liveChest, targetPos, 0.42f) + perp * (spec.ArcSide * spec.Bulge);
            Vector2 worldPos = QuadBezier(liveChest, ctrlPos, targetPos, p);

            float fadeOut = u > 0.62f ? (1f - u) / 0.38f : 1f;
            float a = 0.92f * batch * fadeOut;

            s.isVisible = true;
            s.SetPosition(worldPos - camPos);
            float size = spec.Size * (0.6f + 0.4f * a);
            s.width = s.height = size;
            s.rotation = spec.RotationStart + spec.RotationSpin * u;
            s.alpha = a;
        }

        // Per-moth bridging veil light + unfurling twin wing arcs
        for (int m = 0; m < snapshots.Length; m++)
        {
            int b = mothVisualStartIndex + m * 3;
            MothDreamSnapshot snap = snapshots[m];
            Vector2 mothScreen = snap.Position - camPos;
            FSprite veil = sLeaser.sprites[b];
            var leftWing = sLeaser.sprites[b + 1] as TriangleMesh;
            var rightWing = sLeaser.sprites[b + 2] as TriangleMesh;

            if (t >= 2f && t <= 10f)
            {
                float vu = Mathf.Clamp01((t - 2f) / 8f);
                float bell = Mathf.Sin(vu * Mathf.PI);
                veil.isVisible = true;
                veil.SetPosition(mothScreen);
                float veilRadius = Mathf.Lerp(16f, 30f, vu) * snap.Scale;
                veil.width = veil.height = veilRadius * 2f;
                veil.alpha = 0.20f * batch * bell;
            }
            else
            {
                veil.isVisible = false;
            }

            if (t >= 2f && t <= 12.5f)
            {
                float wu = Mathf.Clamp01((t - 2f) / 10.5f);
                float easeOut = 1f - (1f - wu) * (1f - wu);
                float openness = Mathf.Lerp(0.22f, 1.05f, easeOut);
                float thickness = Mathf.Lerp(2.8f, 1.1f, wu) * snap.Scale;
                float alpha = 0.72f * batch * Mathf.Sin(wu * Mathf.PI);
                Color wingColor = Color.Lerp(MothDreamVisuals.CreamCore, MothDreamVisuals.TeleportGold, 0.58f);

                if (leftWing != null)
                {
                    leftWing.isVisible = true;
                    leftWing.color = wingColor;
                    leftWing.alpha = alpha;
                    UpdateWingArcMesh(leftWing, mothScreen, -1f, snap.Scale, openness, thickness);
                }
                if (rightWing != null)
                {
                    rightWing.isVisible = true;
                    rightWing.color = wingColor;
                    rightWing.alpha = alpha;
                    UpdateWingArcMesh(rightWing, mothScreen, 1f, snap.Scale, openness, thickness);
                }
            }
            else
            {
                if (leftWing != null) leftWing.isVisible = false;
                if (rightWing != null) rightWing.isVisible = false;
            }
        }
    }
}
