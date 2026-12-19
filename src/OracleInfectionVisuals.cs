using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal static class OracleInfectionPalette
{
    internal static readonly Color PlagueDarkOrange = new(0.45f, 0.14f, 0.02f);
    internal static readonly Color PlagueOrange = new(1f, 0.48f, 0.06f);
    internal static readonly Color PlagueWarmAmber = new(1f, 0.64f, 0.14f);
    internal static readonly Color PlagueBrightGold = new(1f, 0.88f, 0.42f);
    internal static readonly Color PlagueHighlight = new(1f, 0.94f, 0.64f);
    internal static readonly Color SwarmerBodyOrange = new(1f, 0.52f, 0.08f);
    internal static readonly Color SwarmerCoreGold = new(1f, 0.88f, 0.42f);

    internal static TriangleMesh CreateStripMesh(int segments, Color defaultColor)
    {
        var triangles = new TriangleMesh.Triangle[segments * 2];
        for (int i = 0; i < segments; i++)
        {
            int v = i * 2;
            triangles[i * 2] = new TriangleMesh.Triangle(v, v + 1, v + 2);
            triangles[i * 2 + 1] = new TriangleMesh.Triangle(v + 1, v + 3, v + 2);
        }
        var mesh = new TriangleMesh("Futile_White", triangles, customColor: true);
        for (int i = 0; i < mesh.verticeColors.Length; i++) mesh.verticeColors[i] = defaultColor;
        return mesh;
    }

    internal static TriangleMesh CreateRingMesh(int segments, Color defaultColor)
    {
        var triangles = new TriangleMesh.Triangle[segments * 2];
        for (int i = 0; i < segments; i++)
        {
            int a = i * 2;
            int b = (i + 1) % segments * 2;
            triangles[a] = new TriangleMesh.Triangle(a, a + 1, b);
            triangles[a + 1] = new TriangleMesh.Triangle(a + 1, b + 1, b);
        }
        var mesh = new TriangleMesh("Futile_White", triangles, customColor: true);
        for (int i = 0; i < mesh.verticeColors.Length; i++) mesh.verticeColors[i] = defaultColor;
        return mesh;
    }

    internal static bool IsPaused(Room room) =>
        room?.game != null && SwordMath.IsSimulationPaused(
            room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused);
}

internal sealed class OracleInfectionOrbsEffect : CosmeticSprite
{
    internal const int OrbCount = 3;
    private const int TrailPoints = 8;
    private const int AbsorbTicks = 14;
    private const int RestoreFadeTicks = 20;

    private enum OrbMode { Idle, Absorbing, Absorbed }

    private sealed class OrbState
    {
        internal OrbMode Mode = OrbMode.Idle;
        internal Vector2 Pos, LastPos;
        internal readonly Vector2[] Trail = new Vector2[TrailPoints];
        internal readonly Vector2[] LastTrail = new Vector2[TrailPoints];
        internal Vector2 AbsorbStart, AbsorbCtrl;
        internal int AbsorbTick;
        internal int RestoreTick = RestoreFadeTicks;
    }

    private readonly Oracle oracle;
    private readonly OrbState[] orbs = new OrbState[OrbCount];
    private int age;
    private int stageCount;
    private float stageProgress;
    private int finalAbsorbIndex = -1;
    private Action onFinish;

    internal bool IsFinishing { get; private set; }

    internal OracleInfectionOrbsEffect(Oracle oracle)
    {
        this.oracle = oracle;
        pos = lastPos = oracle.firstChunk.pos;
        for (int i = 0; i < OrbCount; i++)
        {
            Vector2 p = OrbitPoint(i, 0f, 38f, 0f);
            var orb = new OrbState { Pos = p, LastPos = p };
            for (int j = 0; j < TrailPoints; j++) orb.Trail[j] = orb.LastTrail[j] = p;
            orbs[i] = orb;
        }
    }

    internal void SyncProgress(int count, float progress)
    {
        stageCount = Math.Max(0, Math.Min(OrbCount, count));
        stageProgress = Mathf.Clamp01(progress);
    }

    internal void TriggerFinalAbsorb(int index, Action onLanded)
    {
        if (index < 0 || index >= OrbCount)
        {
            onLanded?.Invoke();
            Destroy();
            return;
        }
        IsFinishing = true;
        finalAbsorbIndex = index;
        onFinish = onLanded;
        TriggerAbsorb(index);
    }

    internal void TriggerAbsorb(int index)
    {
        if (index < 0 || index >= OrbCount) return;
        OrbState orb = orbs[index];
        orb.Mode = OrbMode.Absorbing;
        orb.AbsorbTick = 0;
        orb.AbsorbStart = orb.Pos;
        Vector2 center = oracle != null && oracle.firstChunk != null ? oracle.firstChunk.pos : pos;
        Vector2 toCenter = center - orb.AbsorbStart;
        Vector2 perp = toCenter.sqrMagnitude > 1f
            ? new Vector2(-toCenter.y, toCenter.x).normalized * (index % 2 == 0 ? 42f : -42f)
            : new Vector2(0f, 36f);
        orb.AbsorbCtrl = (orb.AbsorbStart + center) * 0.5f + perp;
    }

    internal void RestoreOrb(int index)
    {
        if (index < 0 || index >= OrbCount) return;
        OrbState orb = orbs[index];
        if (orb.Mode == OrbMode.Idle) return;
        orb.Mode = OrbMode.Idle;
        orb.RestoreTick = 0;
        Vector2 target = OrbitPoint(index, age, 38f, 0f);
        orb.Pos = orb.LastPos = target;
        for (int j = 0; j < TrailPoints; j++) orb.Trail[j] = orb.LastTrail[j] = target;
    }

    private Vector2 OrbitPoint(int index, float simAge, float radius, float charging)
    {
        Vector2 center = oracle != null && oracle.firstChunk != null ? oracle.firstChunk.pos : pos;
        float angle = index * (Mathf.PI * 2f / OrbCount) + simAge * 0.045f;
        float wobble = Mathf.Sin(simAge * 0.09f + index * 2.1f) * 4f;
        float quiver = charging > 0f ? Mathf.Sin(simAge * 0.75f + index * 1.7f) * 2.5f * charging : 0f;
        float r = radius + wobble + quiver;
        float vertical = Mathf.Sin(angle) * r * 0.68f + 16f + Mathf.Cos(simAge * 0.06f + index) * 4f;
        return center + new Vector2(Mathf.Cos(angle) * r, vertical);
    }

    public override void Update(bool eu)
    {
        if (oracle == null || !oracle.Alive || oracle.slatedForDeletetion || oracle.room != room)
        {
            onFinish = null;
            IsFinishing = false;
            Destroy();
            return;
        }
        if (OracleInfectionPalette.IsPaused(room)) return;

        lastPos = pos;
        pos = oracle.firstChunk.pos;
        age++;

        for (int i = 0; i < OrbCount; i++)
        {
            OrbState orb = orbs[i];
            orb.LastPos = orb.Pos;
            for (int j = 0; j < TrailPoints; j++) orb.LastTrail[j] = orb.Trail[j];

            if (orb.Mode == OrbMode.Absorbed) continue;

            if (orb.Mode == OrbMode.Absorbing)
            {
                orb.AbsorbTick++;
                float u = Mathf.Clamp01(orb.AbsorbTick / (float)AbsorbTicks);
                float ease = u * u;
                Vector2 target = oracle.firstChunk.pos;
                orb.Pos = Custom.Bezier(orb.AbsorbStart, orb.AbsorbCtrl, target, target, ease);
                ShiftTrail(orb);
                if (orb.AbsorbTick >= AbsorbTicks)
                {
                    orb.Mode = OrbMode.Absorbed;
                    if (IsFinishing && i == finalAbsorbIndex)
                    {
                        Action callback = onFinish;
                        onFinish = null;
                        IsFinishing = false;
                        callback?.Invoke();
                        Destroy();
                        return;
                    }
                    room.AddObject(new OracleAbsorbFlashEffect(target));
                    room.PlaySound(SoundID.Moon_Wake_Up_Swarmer_Ping, oracle.firstChunk, false, 0.7f, 1.05f + i * 0.14f);
                }
                continue;
            }

            if (orb.RestoreTick < RestoreFadeTicks) orb.RestoreTick++;
            bool isCharging = i == stageCount && stageProgress > 0f;
            float charging = isCharging ? stageProgress : 0f;
            float orbitRadius = isCharging ? Mathf.Lerp(38f, 23f, charging) : 38f;
            Vector2 desired = OrbitPoint(i, age, orbitRadius, charging);
            orb.Pos = Vector2.Lerp(orb.Pos, desired, 0.35f);
            ShiftTrail(orb);
        }
    }

    public override void Destroy()
    {
        onFinish = null;
        IsFinishing = false;
        base.Destroy();
    }

    private static void ShiftTrail(OrbState orb)
    {
        for (int j = TrailPoints - 1; j > 0; j--) orb.Trail[j] = orb.Trail[j - 1];
        orb.Trail[0] = orb.Pos;
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new FSprite[OrbCount * 3];
        for (int i = 0; i < OrbCount; i++)
        {
            int b = i * 3;
            leaser.sprites[b] = OracleInfectionPalette.CreateStripMesh(TrailPoints - 1, OracleInfectionPalette.PlagueBrightGold);
            leaser.sprites[b + 1] = new FSprite("Futile_White")
            {
                shader = camera.game.rainWorld.Shaders["FlatLight"],
                color = OracleInfectionPalette.PlagueOrange
            };
            leaser.sprites[b + 2] = new FSprite("Circle20")
            {
                color = OracleInfectionPalette.PlagueBrightGold
            };
        }
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
        => base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        float t = OracleInfectionPalette.IsPaused(room) ? 1f : timeStacker;

        for (int i = 0; i < OrbCount; i++)
        {
            OrbState orb = orbs[i];
            int b = i * 3;
            var trailMesh = (TriangleMesh)leaser.sprites[b];
            FSprite glow = leaser.sprites[b + 1];
            FSprite core = leaser.sprites[b + 2];

            bool visible = orb.Mode != OrbMode.Absorbed;
            trailMesh.isVisible = visible;
            glow.isVisible = visible;
            core.isVisible = visible;
            if (!visible) continue;

            float restoreAlpha = orb.Mode == OrbMode.Idle
                ? Mathf.Clamp01(orb.RestoreTick / (float)RestoreFadeTicks)
                : 1f;
            bool isCharging = orb.Mode == OrbMode.Idle && i == stageCount && stageProgress > 0f;
            float boost = isCharging ? 1f + 0.45f * stageProgress : orb.Mode == OrbMode.Absorbing ? 1.3f : 1f;

            Vector2 head = Vector2.Lerp(orb.LastPos, orb.Pos, t) - camPos;
            glow.SetPosition(head);
            glow.width = glow.height = 24f * boost;
            glow.alpha = 0.55f * restoreAlpha * (isCharging ? 1f + 0.25f * stageProgress : 1f);

            core.SetPosition(head);
            core.width = core.height = 6.2f * boost;
            core.color = isCharging
                ? Color.Lerp(OracleInfectionPalette.PlagueBrightGold, OracleInfectionPalette.PlagueHighlight, stageProgress)
                : OracleInfectionPalette.PlagueBrightGold;
            core.alpha = 0.95f * restoreAlpha;

            for (int j = 0; j < TrailPoints; j++)
            {
                Vector2 pt = Vector2.Lerp(orb.LastTrail[j], orb.Trail[j], t) - camPos;
                Vector2 tangent;
                if (j == 0)
                {
                    Vector2 next = Vector2.Lerp(orb.LastTrail[1], orb.Trail[1], t) - camPos;
                    tangent = pt - next;
                }
                else
                {
                    Vector2 prev = Vector2.Lerp(orb.LastTrail[j - 1], orb.Trail[j - 1], t) - camPos;
                    tangent = prev - pt;
                }
                Vector2 perp = tangent.sqrMagnitude > 0.0001f
                    ? new Vector2(-tangent.y, tangent.x).normalized
                    : new Vector2(0f, 1f);
                float u = j / (float)(TrailPoints - 1);
                float halfWidth = Mathf.Lerp(2.4f * boost, 0.2f, u);
                trailMesh.MoveVertice(j * 2, pt + perp * halfWidth);
                trailMesh.MoveVertice(j * 2 + 1, pt - perp * halfWidth);
                Color col = Color.Lerp(OracleInfectionPalette.PlagueBrightGold, OracleInfectionPalette.PlagueOrange, u);
                col.a = (1f - u) * 0.72f * restoreAlpha;
                trailMesh.verticeColors[j * 2] = col;
                trailMesh.verticeColors[j * 2 + 1] = col;
            }
        }
    }
}

internal sealed class OracleAbsorbFlashEffect : CosmeticSprite
{
    private const int Lifetime = 18;
    private const int SparkCount = 12;

    private struct SparkSeed
    {
        internal Vector2 Dir;
        internal float Dist, Size;
    }

    private readonly SparkSeed[] sparks = new SparkSeed[SparkCount];
    private int age;

    internal OracleAbsorbFlashEffect(Vector2 origin)
    {
        pos = lastPos = origin;
        var rng = new System.Random((int)(origin.x * 31f + origin.y * 17f));
        for (int i = 0; i < SparkCount; i++)
        {
            float ang = (float)(i * (Math.PI * 2 / SparkCount) + rng.NextDouble() * 0.4);
            sparks[i] = new SparkSeed
            {
                Dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)),
                Dist = 20f + (float)rng.NextDouble() * 26f,
                Size = 2f + (float)rng.NextDouble() * 2f
            };
        }
    }

    public override void Update(bool eu)
    {
        if (OracleInfectionPalette.IsPaused(room)) return;
        if (++age >= Lifetime) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new FSprite[1 + SparkCount];
        leaser.sprites[0] = new FSprite("Futile_White")
        {
            shader = camera.game.rainWorld.Shaders["FlatLight"],
            color = OracleInfectionPalette.PlagueBrightGold
        };
        for (int i = 0; i < SparkCount; i++)
            leaser.sprites[1 + i] = new FSprite("Circle20") { color = OracleInfectionPalette.PlagueOrange };
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
        => base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        float t = OracleInfectionPalette.IsPaused(room) ? 0f : timeStacker;
        float p = Mathf.Clamp01((age + t) / Lifetime);
        float alpha = 1f - p * p;
        Vector2 center = pos - camPos;

        FSprite flash = leaser.sprites[0];
        flash.SetPosition(center);
        flash.width = flash.height = Mathf.Lerp(28f, 96f, Mathf.Sqrt(p));
        flash.alpha = 0.75f * alpha;

        float travel = 1f - Mathf.Pow(0.84f, age + t);
        for (int i = 0; i < SparkCount; i++)
        {
            SparkSeed s = sparks[i];
            FSprite sp = leaser.sprites[1 + i];
            sp.SetPosition(center + s.Dir * (s.Dist * travel));
            sp.width = sp.height = s.Size * (0.5f + 0.5f * alpha);
            sp.alpha = 0.9f * alpha;
        }
    }
}

internal sealed class OracleInfectionBurstEffect : CosmeticSprite
{
    private const int Lifetime = 55;
    private const int RingSegments = 48;
    private const int SparkCount = 28;

    private struct SparkSeed
    {
        internal Vector2 Dir;
        internal float Reach, Size, Buoyancy;
        internal Color Color;
    }

    private readonly SparkSeed[] sparks = new SparkSeed[SparkCount];
    private readonly Vector2[] unitDirs = new Vector2[RingSegments];
    private int age;

    internal OracleInfectionBurstEffect(Vector2 origin)
    {
        pos = lastPos = origin;
        for (int i = 0; i < RingSegments; i++)
        {
            float a = i * (Mathf.PI * 2f / RingSegments);
            unitDirs[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }
        var rng = new System.Random((int)(origin.x * 73f + origin.y * 139f));
        for (int i = 0; i < SparkCount; i++)
        {
            float a = (float)(i * (Math.PI * 2 / SparkCount) + (rng.NextDouble() - 0.5) * 0.25);
            bool gold = i % 3 == 0;
            sparks[i] = new SparkSeed
            {
                Dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)),
                Reach = 90f + (float)rng.NextDouble() * 190f,
                Size = gold ? 3.5f + (float)rng.NextDouble() * 2.5f : 2.5f + (float)rng.NextDouble() * 2f,
                Buoyancy = 16f + (float)rng.NextDouble() * 24f,
                Color = gold ? OracleInfectionPalette.PlagueBrightGold : OracleInfectionPalette.PlagueOrange
            };
        }
    }

    public override void Update(bool eu)
    {
        if (OracleInfectionPalette.IsPaused(room)) return;
        if (++age >= Lifetime) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new FSprite[3 + SparkCount];
        leaser.sprites[0] = new FSprite("Futile_White")
        {
            anchorX = 0f,
            anchorY = 0f,
            color = new Color(1f, 0.58f, 0.14f)
        };
        leaser.sprites[1] = OracleInfectionPalette.CreateRingMesh(RingSegments, OracleInfectionPalette.PlagueBrightGold);
        leaser.sprites[2] = OracleInfectionPalette.CreateRingMesh(RingSegments, OracleInfectionPalette.PlagueOrange);
        for (int i = 0; i < SparkCount; i++)
            leaser.sprites[3 + i] = new FSprite("Circle20") { color = sparks[i].Color };
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
        => base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Foreground"));

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        float t = OracleInfectionPalette.IsPaused(room) ? 0f : timeStacker;
        float elapsed = Mathf.Clamp(age + t, 0f, Lifetime);
        Vector2 center = pos - camPos;

        // Momentary full-screen warm orange wash
        FSprite wash = leaser.sprites[0];
        wash.SetPosition(Vector2.zero);
        wash.width = camera.sSize.x + 8f;
        wash.height = camera.sSize.y + 8f;
        float washIn = Mathf.Clamp01(elapsed / 4f);
        float washOut = 1f - Mathf.Clamp01((elapsed - 4f) / 30f);
        wash.alpha = 0.28f * washIn * washOut * washOut;

        DrawRing((TriangleMesh)leaser.sprites[1], center, elapsed, 0f, 40f, 460f, 7f, OracleInfectionPalette.PlagueBrightGold);
        DrawRing((TriangleMesh)leaser.sprites[2], center, elapsed, 6f, 49f, 340f, 5f, OracleInfectionPalette.PlagueOrange);

        float dragProgress = (1f - Mathf.Pow(0.91f, elapsed)) / (1f - Mathf.Pow(0.91f, Lifetime));
        float sparkProgress = Mathf.Clamp01(elapsed / Lifetime);
        float sparkAlpha = 1f - sparkProgress * sparkProgress;
        for (int i = 0; i < SparkCount; i++)
        {
            SparkSeed s = sparks[i];
            FSprite sp = leaser.sprites[3 + i];
            Vector2 p = center + s.Dir * (s.Reach * dragProgress) + Vector2.up * (s.Buoyancy * sparkProgress * sparkProgress);
            sp.SetPosition(p);
            sp.width = sp.height = s.Size * (0.45f + 0.55f * sparkAlpha);
            sp.alpha = 0.92f * sparkAlpha;
        }
    }

    private void DrawRing(TriangleMesh mesh, Vector2 center, float elapsed, float delay, float duration, float maxRadius, float startThickness, Color color)
    {
        if (elapsed < delay)
        {
            mesh.isVisible = false;
            return;
        }
        float p = Mathf.Clamp01((elapsed - delay) / duration);
        if (p >= 1f)
        {
            mesh.isVisible = false;
            return;
        }
        mesh.isVisible = true;
        float ease = 1f - (1f - p) * (1f - p);
        float outer = Mathf.Lerp(12f, maxRadius, ease);
        float inner = Mathf.Max(0f, outer - Mathf.Lerp(startThickness, 1.2f, p));
        Color c = color;
        c.a = (1f - p * p) * 0.85f;
        for (int i = 0; i < RingSegments; i++)
        {
            Vector2 d = unitDirs[i];
            mesh.MoveVertice(i * 2, center + d * inner);
            mesh.MoveVertice(i * 2 + 1, center + d * outer);
            mesh.verticeColors[i * 2] = c;
            mesh.verticeColors[i * 2 + 1] = c;
        }
    }
}

internal sealed class OracleInfectedAuraEffect : CosmeticSprite
{
    private const int PustuleCount = 6;
    private const int DustCount = 10;
    private const int ArcPool = 3;
    private const int ArcSegments = 5;
    private const int ArcPoints = ArcSegments + 1;
    private const int SparkPool = 14;

    private struct PustuleSeed
    {
        internal int Source; // 0=head, 1=chunk0, 2=chunk1
        internal Vector2 Offset;
        internal float Radius, Phase;
    }

    private struct DustMote
    {
        internal Vector2 Pos, LastPos, Vel;
        internal int Age, Life;
        internal float Size;
    }

    private struct ArcState
    {
        internal bool Active;
        internal int Age, Life, Cooldown;
        internal float Width, FlickerPhase;
        internal Vector2 Perp;
        internal Vector2[] Points;
        internal Vector2[] LastPoints;
        internal Vector2[] BasePoints;
        internal float[] Offsets;
    }

    private struct SparkParticle
    {
        internal bool Active;
        internal Vector2 Pos, LastPos, Vel;
        internal int Age, Life;
        internal float Size, Phase;
    }

    private readonly Oracle oracle;
    private readonly bool isPebbles;
    private readonly PustuleSeed[] pustules = new PustuleSeed[PustuleCount];
    private readonly DustMote[] dust = new DustMote[DustCount];
    private readonly ArcState[] arcs = new ArcState[ArcPool];
    private readonly SparkParticle[] sparks = new SparkParticle[SparkPool];
    private readonly Vector2[] arcDrawScratch = new Vector2[ArcPoints];
    private readonly List<(Vector2 Start, Vector2 Elbow, Vector2 End)> armSegmentScratch = new(8);
    private readonly System.Random rng;
    private LightSource light;
    private int age;

    private int ActiveArcCount => isPebbles ? ArcPool : 2;

    internal OracleInfectedAuraEffect(Oracle oracle)
    {
        this.oracle = oracle;
        isPebbles = oracle.ID == Oracle.OracleID.SS;
        pos = lastPos = oracle.firstChunk.pos;
        rng = new System.Random(isPebbles ? 5151 : 7272);
        for (int i = 0; i < PustuleCount; i++)
        {
            float ang = i * (Mathf.PI * 2f / PustuleCount) + 0.35f;
            pustules[i] = new PustuleSeed
            {
                Source = i % 3,
                Offset = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (i % 3 == 0 ? 5.5f : 6.5f),
                Radius = 2.6f + (i % 3) * 0.85f,
                Phase = i * 1.1f
            };
        }
        for (int i = 0; i < DustCount; i++)
        {
            ResetDust(ref dust[i], initial: true);
        }
        for (int i = 0; i < ArcPool; i++)
        {
            arcs[i] = new ArcState
            {
                Points = new Vector2[ArcPoints],
                LastPoints = new Vector2[ArcPoints],
                BasePoints = new Vector2[ArcPoints],
                Offsets = new float[ArcPoints],
                Cooldown = i < ActiveArcCount ? NextInitialArcCooldown(i) : int.MaxValue
            };
        }
    }

    private int NextInitialArcCooldown(int slot) =>
        isPebbles ? 4 + slot * 7 + rng.Next(8) : 10 + slot * 16 + rng.Next(18);

    private int NextArcCooldown() =>
        isPebbles ? 10 + rng.Next(23) : 28 + rng.Next(48);

    private Vector2 PickAnchorPos()
    {
        Vector2 refPos = oracle.firstChunk != null ? oracle.firstChunk.pos : pos;
        OracleGraphics og = oracle.graphicsModule as OracleGraphics;
        Vector2 headPos = og?.head != null ? og.head.pos : refPos;
        Vector2 chunk0Pos = oracle.bodyChunks != null && oracle.bodyChunks.Length > 0 ? oracle.bodyChunks[0].pos : refPos;
        Vector2 chunk1Pos = oracle.bodyChunks != null && oracle.bodyChunks.Length > 1 ? oracle.bodyChunks[1].pos : chunk0Pos;

        int pick = rng.Next(4);
        if (pick == 0) return headPos;
        if (pick == 1) return chunk0Pos;
        if (pick == 2) return chunk1Pos;

        int nearCount = 0;
        Vector2 chosenJoint = headPos;
        if (oracle.arm?.joints != null)
        {
            for (int j = 0; j < oracle.arm.joints.Length; j++)
            {
                var joint = oracle.arm.joints[j];
                if (joint == null) continue;
                if ((joint.pos - refPos).sqrMagnitude <= 85f * 85f)
                {
                    nearCount++;
                    if (rng.Next(nearCount) == 0) chosenJoint = joint.pos;
                }
            }
        }
        return chosenJoint;
    }

    private void TriggerArc(ref ArcState arc)
    {
        double armChance = isPebbles ? 0.50 : 0.35;
        if (rng.NextDouble() < armChance && TryTriggerArmArc(ref arc))
            return;

        Vector2 anchor = PickAnchorPos();
        float startAng = (float)(rng.NextDouble() * Math.PI * 2);
        float startDist = 6f + (float)rng.NextDouble() * 16f;
        Vector2 p0 = anchor + new Vector2(Mathf.Cos(startAng), Mathf.Sin(startAng)) * startDist;

        float arcLen = isPebbles ? 24f + (float)rng.NextDouble() * 30f : 16f + (float)rng.NextDouble() * 18f;
        float arcAng = (float)(rng.NextDouble() * Math.PI * 2);
        Vector2 dir = new(Mathf.Cos(arcAng), Mathf.Sin(arcAng));
        Vector2 pEnd = p0 + dir * arcLen;

        arc.BasePoints[0] = p0;
        arc.BasePoints[ArcPoints - 1] = pEnd;
        for (int j = 1; j < ArcPoints - 1; j++)
            arc.BasePoints[j] = Vector2.Lerp(p0, pEnd, j / (float)ArcSegments);

        FinalizeArc(ref arc, dir, p0, maxJitter: 5f);
    }

    private bool TryTriggerArmArc(ref ArcState arc)
    {
        Oracle.OracleArm arm = oracle?.arm;
        if (arm?.joints == null || arm.joints.Length < 2) return false;

        armSegmentScratch.Clear();
        Vector2 basePos = arm.BasePos(1f);
        if (arm.joints[0] != null && !float.IsNaN(basePos.x) && !float.IsNaN(basePos.y) &&
            (arm.joints[0].pos - basePos).sqrMagnitude >= 16f)
        {
            Vector2 mid = (basePos + arm.joints[0].pos) * 0.5f;
            armSegmentScratch.Add((basePos, mid, arm.joints[0].pos));
        }

        for (int j = 0; j < arm.joints.Length; j++)
        {
            Oracle.OracleArm.Joint joint = arm.joints[j];
            if (joint == null) continue;

            Vector2 start = joint.pos;
            Vector2 end;
            if (j + 1 < arm.joints.Length)
            {
                if (arm.joints[j + 1] == null) continue;
                end = arm.joints[j + 1].pos;
            }
            else if (oracle.bodyChunks != null && oracle.bodyChunks.Length > 1)
            {
                end = oracle.bodyChunks[1].pos;
            }
            else if (oracle.firstChunk != null)
            {
                end = oracle.firstChunk.pos;
            }
            else
            {
                continue;
            }

            if ((end - start).sqrMagnitude < 16f) continue;
            Vector2 elbow = joint.ElbowPos(1f, end);
            if (float.IsNaN(elbow.x) || float.IsNaN(elbow.y))
                elbow = (start + end) * 0.5f;

            armSegmentScratch.Add((start, elbow, end));
        }

        if (armSegmentScratch.Count == 0) return false;

        var seg = armSegmentScratch[rng.Next(armSegmentScratch.Count)];
        float len1 = Vector2.Distance(seg.Start, seg.Elbow);
        float len2 = Vector2.Distance(seg.Elbow, seg.End);
        float totalLen = len1 + len2;
        if (totalLen < 4f) return false;

        float targetLen = isPebbles ? 22f + (float)rng.NextDouble() * 42f : 18f + (float)rng.NextDouble() * 24f;
        float span = Math.Min(totalLen, targetLen);
        float d0 = totalLen > span ? (float)rng.NextDouble() * (totalLen - span) : 0f;
        float d1 = d0 + span;
        bool reverse = rng.NextDouble() < 0.5;

        for (int k = 0; k < ArcPoints; k++)
        {
            float u = k / (float)ArcSegments;
            float d = Mathf.Lerp(reverse ? d1 : d0, reverse ? d0 : d1, u);
            Vector2 pt;
            if (d <= len1 && len1 > 0.001f)
                pt = Vector2.Lerp(seg.Start, seg.Elbow, d / len1);
            else if (len2 > 0.001f)
                pt = Vector2.Lerp(seg.Elbow, seg.End, Mathf.Clamp01((d - len1) / len2));
            else
                pt = seg.End;
            arc.BasePoints[k] = pt;
        }

        Vector2 chord = arc.BasePoints[ArcPoints - 1] - arc.BasePoints[0];
        Vector2 dir = chord.sqrMagnitude > 0.001f ? chord.normalized : Vector2.right;
        Vector2 sparkNode = (d0 <= len1 && d1 >= len1)
            ? seg.Elbow
            : (d0 < len1 ? seg.Start : seg.End);

        FinalizeArc(ref arc, dir, sparkNode, maxJitter: 4f);
        return true;
    }

    private void FinalizeArc(ref ArcState arc, Vector2 dir, Vector2 sparkOrigin, float maxJitter)
    {
        arc.Perp = new Vector2(-dir.y, dir.x);
        arc.Offsets[0] = 0f;
        arc.Offsets[ArcPoints - 1] = 0f;
        for (int j = 1; j < ArcPoints - 1; j++)
        {
            float sign = (j % 2 == 0 ? 1f : -1f) * (rng.NextDouble() < 0.75 ? 1f : -1f);
            arc.Offsets[j] = sign * (3.5f + (float)rng.NextDouble() * maxJitter);
        }
        for (int j = 0; j < ArcPoints; j++)
            arc.Points[j] = arc.LastPoints[j] = arc.BasePoints[j] + arc.Perp * arc.Offsets[j];

        arc.Active = true;
        arc.Age = 0;
        arc.Life = 5 + rng.Next(5);
        arc.Width = isPebbles ? 1.5f + (float)rng.NextDouble() * 0.7f : 1.1f + (float)rng.NextDouble() * 0.4f;
        arc.FlickerPhase = (float)(rng.NextDouble() * Math.PI * 2);

        int sparkBurst = isPebbles ? 3 + rng.Next(2) : 1 + rng.Next(2);
        SpawnSparks(sparkBurst, sparkOrigin, arc.Points[ArcPoints / 2]);
    }

    private void JitterArc(ref ArcState arc)
    {
        for (int j = 1; j < ArcPoints - 1; j++)
        {
            float sign = rng.NextDouble() < 0.3 ? -Mathf.Sign(arc.Offsets[j]) : Mathf.Sign(arc.Offsets[j]);
            if (sign == 0f) sign = 1f;
            float mag = 4f + (float)rng.NextDouble() * 5f;
            arc.Offsets[j] = sign * mag;
            arc.Points[j] = arc.BasePoints[j] + arc.Perp * arc.Offsets[j];
        }
    }

    private void SpawnSparks(int count, Vector2 start, Vector2 mid)
    {
        int spawned = 0;
        for (int k = 0; k < SparkPool && spawned < count; k++)
        {
            if (sparks[k].Active) continue;
            Vector2 origin = rng.NextDouble() < 0.5 ? start : mid;
            float ang = (float)(rng.NextDouble() * Math.PI * 2);
            float speed = 1.2f + (float)rng.NextDouble() * 2.0f;
            sparks[k] = new SparkParticle
            {
                Active = true,
                Pos = origin,
                LastPos = origin,
                Vel = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * speed,
                Age = 0,
                Life = 14 + rng.Next(11),
                Size = isPebbles ? 1.6f + (float)rng.NextDouble() * 1.0f : 1.4f + (float)rng.NextDouble() * 0.7f,
                Phase = (float)(rng.NextDouble() * Math.PI * 2)
            };
            spawned++;
        }
    }

    private void ResetDust(ref DustMote mote, bool initial)
    {
        Vector2 origin = oracle != null && oracle.firstChunk != null ? oracle.firstChunk.pos : pos;
        float ang = (float)(rng.NextDouble() * Math.PI * 2);
        float dist = 10f + (float)rng.NextDouble() * 34f;
        mote.Pos = mote.LastPos = origin + new Vector2(Mathf.Cos(ang) * dist, Mathf.Sin(ang) * dist * 0.8f);
        mote.Vel = new Vector2(((float)rng.NextDouble() - 0.5f) * 0.25f, 0.22f + (float)rng.NextDouble() * 0.32f);
        mote.Life = 48 + rng.Next(36);
        mote.Age = initial ? rng.Next(mote.Life) : 0;
        mote.Size = 1.6f + (float)rng.NextDouble() * 1.6f;
    }

    public override void Update(bool eu)
    {
        if (oracle == null || !oracle.Alive || oracle.slatedForDeletetion || oracle.room != room)
        {
            Destroy();
            return;
        }
        if (OracleInfectionPalette.IsPaused(room)) return;

        lastPos = pos;
        pos = oracle.firstChunk.pos;
        age++;

        if (light == null || light.slatedForDeletetion || light.room != room)
        {
            light?.Destroy();
            light = new LightSource(pos, false, OracleInfectionPalette.PlagueOrange, oracle)
            {
                requireUpKeep = true,
                affectedByPaletteDarkness = 0f,
                noGameplayImpact = true
            };
            room.AddObject(light);
        }
        light.stayAlive = true;
        light.setPos = pos;
        light.setRad = 320f + 22f * Mathf.Sin(age * 0.06f);
        light.setAlpha = 0.62f + 0.08f * Mathf.Sin(age * 0.06f);

        if (oracle.graphicsModule is OracleGraphics og && og.lightsource != null)
            og.lightsource.color = OracleInfectionPalette.PlagueOrange;

        for (int i = 0; i < DustCount; i++)
        {
            dust[i].LastPos = dust[i].Pos;
            dust[i].Pos += dust[i].Vel;
            dust[i].Vel.x += Mathf.Sin(age * 0.08f + i) * 0.01f;
            if (++dust[i].Age >= dust[i].Life) ResetDust(ref dust[i], initial: false);
        }

        for (int i = 0; i < ActiveArcCount; i++)
        {
            if (arcs[i].Active)
            {
                for (int j = 0; j < ArcPoints; j++)
                    arcs[i].LastPoints[j] = arcs[i].Points[j];

                arcs[i].Age++;
                if (arcs[i].Age >= arcs[i].Life)
                {
                    arcs[i].Active = false;
                    arcs[i].Cooldown = NextArcCooldown();
                    continue;
                }

                if (arcs[i].Age % 2 == 0)
                    JitterArc(ref arcs[i]);
            }
            else if (--arcs[i].Cooldown <= 0)
            {
                TriggerArc(ref arcs[i]);
            }
        }

        for (int i = 0; i < SparkPool; i++)
        {
            if (!sparks[i].Active) continue;
            sparks[i].LastPos = sparks[i].Pos;
            sparks[i].Pos += sparks[i].Vel;
            sparks[i].Vel *= 0.93f;
            sparks[i].Vel.y -= 0.09f;
            if (++sparks[i].Age >= sparks[i].Life)
                sparks[i].Active = false;
        }
    }

    public override void Destroy()
    {
        light?.Destroy();
        light = null;
        base.Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new FSprite[PustuleCount * 3 + DustCount + ArcPool + SparkPool];
        for (int i = 0; i < PustuleCount; i++)
        {
            int b = i * 3;
            leaser.sprites[b] = new FSprite("Circle20") { color = OracleInfectionPalette.PlagueDarkOrange };
            leaser.sprites[b + 1] = new FSprite("Circle20") { color = OracleInfectionPalette.PlagueOrange };
            leaser.sprites[b + 2] = new FSprite("Circle20") { color = OracleInfectionPalette.PlagueHighlight };
        }
        int dBase = PustuleCount * 3;
        for (int i = 0; i < DustCount; i++)
            leaser.sprites[dBase + i] = new FSprite("Circle20") { color = OracleInfectionPalette.PlagueWarmAmber };

        int arcBase = dBase + DustCount;
        for (int i = 0; i < ArcPool; i++)
        {
            TriangleMesh arcMesh = OracleInfectionPalette.CreateStripMesh(ArcSegments, OracleInfectionPalette.PlagueBrightGold);
            arcMesh.isVisible = false;
            leaser.sprites[arcBase + i] = arcMesh;
        }

        int sparkBase = arcBase + ArcPool;
        for (int i = 0; i < SparkPool; i++)
        {
            leaser.sprites[sparkBase + i] = new FSprite("Circle20")
            {
                color = OracleInfectionPalette.PlagueBrightGold,
                isVisible = false
            };
        }
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
        => base.AddToContainer(leaser, camera, container ?? camera.ReturnFContainer("Midground"));

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        float t = OracleInfectionPalette.IsPaused(room) ? 1f : timeStacker;

        OracleGraphics og = oracle.graphicsModule as OracleGraphics;
        Vector2 headPos = og?.head != null ? Vector2.Lerp(og.head.lastPos, og.head.pos, t) : Vector2.Lerp(oracle.firstChunk.lastPos, oracle.firstChunk.pos, t);
        Vector2 chunk0Pos = Vector2.Lerp(oracle.bodyChunks[0].lastPos, oracle.bodyChunks[0].pos, t);
        Vector2 chunk1Pos = oracle.bodyChunks.Length > 1
            ? Vector2.Lerp(oracle.bodyChunks[1].lastPos, oracle.bodyChunks[1].pos, t)
            : chunk0Pos;

        for (int i = 0; i < PustuleCount; i++)
        {
            PustuleSeed p = pustules[i];
            Vector2 anchor = p.Source == 0 ? headPos : p.Source == 1 ? chunk0Pos : chunk1Pos;
            Vector2 screen = anchor + p.Offset - camPos;
            float pulse = 1f + 0.16f * Mathf.Sin((age + t) * 0.10f + p.Phase);
            float diameter = p.Radius * 2f * pulse;

            int b = i * 3;
            FSprite rim = leaser.sprites[b];
            FSprite body = leaser.sprites[b + 1];
            FSprite spec = leaser.sprites[b + 2];
            rim.SetPosition(screen);
            rim.width = rim.height = diameter;
            body.SetPosition(screen);
            body.width = body.height = diameter * 0.78f;
            spec.SetPosition(screen + new Vector2(-diameter * 0.14f, diameter * 0.14f));
            spec.width = spec.height = diameter * 0.28f;
            spec.alpha = 0.85f;
        }

        int dBase = PustuleCount * 3;
        for (int i = 0; i < DustCount; i++)
        {
            DustMote m = dust[i];
            FSprite sp = leaser.sprites[dBase + i];
            float progress = Mathf.Clamp01(m.Age / (float)m.Life);
            float fade = Mathf.Sin(progress * Mathf.PI);
            sp.SetPosition(Vector2.Lerp(m.LastPos, m.Pos, t) - camPos);
            sp.width = sp.height = m.Size;
            sp.alpha = 0.55f * fade;
        }

        int arcBase = dBase + DustCount;
        for (int i = 0; i < ArcPool; i++)
        {
            var mesh = (TriangleMesh)leaser.sprites[arcBase + i];
            if (i >= ActiveArcCount || !arcs[i].Active)
            {
                mesh.isVisible = false;
                continue;
            }
            mesh.isVisible = true;
            ArcState arc = arcs[i];
            for (int j = 0; j < ArcPoints; j++)
                arcDrawScratch[j] = Vector2.Lerp(arc.LastPoints[j], arc.Points[j], t) - camPos;

            float lifeFrac = Mathf.Clamp01((arc.Age + t) / arc.Life);
            float fade = lifeFrac < 0.45f ? 1f : Mathf.Clamp01(1f - (lifeFrac - 0.45f) / 0.55f);
            float flicker = isPebbles
                ? 0.74f + 0.22f * Mathf.Sin((arc.Age + t) * 2.8f + arc.FlickerPhase)
                : 0.64f + 0.22f * Mathf.Sin((arc.Age + t) * 2.3f + arc.FlickerPhase);
            float baseAlpha = flicker * fade * (isPebbles ? 0.96f : 0.88f);

            for (int j = 0; j < ArcPoints; j++)
            {
                Vector2 pt = arcDrawScratch[j];
                Vector2 tangent = j == 0
                    ? arcDrawScratch[1] - pt
                    : j == ArcPoints - 1
                        ? pt - arcDrawScratch[j - 1]
                        : arcDrawScratch[j + 1] - arcDrawScratch[j - 1];
                Vector2 perp = tangent.sqrMagnitude > 0.0001f
                    ? new Vector2(-tangent.y, tangent.x).normalized
                    : new Vector2(0f, 1f);

                float u = j / (float)ArcSegments;
                float profile = Mathf.Sin(u * Mathf.PI);
                float halfWidth = Mathf.Lerp(0.35f, arc.Width, profile) * 0.5f;
                mesh.MoveVertice(j * 2, pt + perp * halfWidth);
                mesh.MoveVertice(j * 2 + 1, pt - perp * halfWidth);

                Color col = Color.Lerp(
                    OracleInfectionPalette.PlagueBrightGold,
                    OracleInfectionPalette.PlagueHighlight,
                    profile * (isPebbles ? 0.95f : 0.72f));
                col.a = baseAlpha * Mathf.Lerp(0.65f, 1f, profile);
                mesh.verticeColors[j * 2] = col;
                mesh.verticeColors[j * 2 + 1] = col;
            }
        }

        int sparkBase = arcBase + ArcPool;
        for (int i = 0; i < SparkPool; i++)
        {
            FSprite sp = leaser.sprites[sparkBase + i];
            if (!sparks[i].Active)
            {
                sp.isVisible = false;
                continue;
            }
            sp.isVisible = true;
            SparkParticle spark = sparks[i];
            float p = Mathf.Clamp01((spark.Age + t) / spark.Life);
            float fade = 1f - p * p;
            float pulse = 0.5f + 0.5f * Mathf.Sin((spark.Age + t) * 1.9f + spark.Phase);

            sp.SetPosition(Vector2.Lerp(spark.LastPos, spark.Pos, t) - camPos);
            float speed = spark.Vel.magnitude;
            if (speed > 0.05f)
            {
                sp.rotation = Custom.VecToDeg(spark.Vel);
                float stretch = 1f + Mathf.Min(1.1f, speed * 0.45f);
                sp.width = spark.Size * (0.75f + 0.25f * fade);
                sp.height = spark.Size * stretch * (0.65f + 0.35f * fade);
            }
            else
            {
                sp.rotation = 0f;
                sp.width = sp.height = spark.Size * (0.65f + 0.35f * fade);
            }
            sp.color = Color.Lerp(
                OracleInfectionPalette.PlagueBrightGold,
                OracleInfectionPalette.PlagueHighlight,
                pulse * (isPebbles ? 0.95f : 0.7f));
            sp.alpha = (isPebbles ? 0.92f : 0.78f) * fade * (0.75f + 0.25f * pulse);
        }
    }
}

internal static class OracleInfectedTint
{
    private sealed class PaletteSnapshot
    {
        internal Color[] SpriteColors;
        internal float[] SpriteAlphas;
        internal Color[][] MeshVerticeColors;
    }

    private static ConditionalWeakTable<RoomCamera.SpriteLeaser, PaletteSnapshot> snapshots = new();

    internal static void ClearSnapshots() => snapshots = new ConditionalWeakTable<RoomCamera.SpriteLeaser, PaletteSnapshot>();

    internal static void Apply(OracleGraphics graphics, RoomCamera.SpriteLeaser leaser, float simTime)
    {
        if (graphics?.oracle == null || leaser?.sprites == null || leaser.sprites.Length == 0) return;

        int len = leaser.sprites.Length;
        if (!snapshots.TryGetValue(leaser, out PaletteSnapshot snap) || snap.SpriteColors.Length != len)
        {
            snap = new PaletteSnapshot
            {
                SpriteColors = new Color[len],
                SpriteAlphas = new float[len],
                MeshVerticeColors = new Color[len][]
            };
            for (int i = 0; i < len; i++)
            {
                FSprite sp = leaser.sprites[i];
                snap.SpriteColors[i] = sp != null ? sp.color : Color.white;
                snap.SpriteAlphas[i] = sp != null ? sp.alpha : 1f;
                if (sp is TriangleMesh tm && tm.verticeColors != null && tm.verticeColors.Length > 0)
                    snap.MeshVerticeColors[i] = (Color[])tm.verticeColors.Clone();
            }
            snapshots.Remove(leaser);
            snapshots.Add(leaser, snap);
        }

        float pulse = 0.5f + 0.5f * Mathf.Sin(simTime * 0.14f);
        Color eyeGlow = Color.Lerp(OracleInfectionPalette.SwarmerBodyOrange, OracleInfectionPalette.PlagueBrightGold, pulse);
        Color skinTarget = OracleInfectionPalette.PlagueWarmAmber;
        Color robeTarget = OracleInfectionPalette.PlagueOrange;
        Color metalTarget = OracleInfectionPalette.PlagueDarkOrange;

        // Body chunks & neck
        for (int i = 0; i < graphics.oracle.bodyChunks.Length; i++)
            TintSprite(leaser, snap, graphics.firstBodyChunkSprite + i, skinTarget, 0.62f);
        TintSprite(leaser, snap, graphics.neckSprite, skinTarget, 0.62f);

        // Head, chin, earmuffs
        TintSprite(leaser, snap, graphics.HeadSprite, skinTarget, 0.62f);
        TintSprite(leaser, snap, graphics.ChinSprite, skinTarget, 0.62f);
        for (int side = 0; side < 2; side++)
        {
            for (int part = 0; part < 3; part++)
                TintSprite(leaser, snap, graphics.PhoneSprite(side, part), metalTarget, 0.45f);
            TintSprite(leaser, snap, graphics.HandSprite(side, 0), skinTarget, 0.62f);
            TintHandSleeve(graphics, leaser, snap, graphics.HandSprite(side, 1), robeTarget);
            TintSprite(leaser, snap, graphics.FootSprite(side, 0), skinTarget, 0.62f);
            TintSprite(leaser, snap, graphics.FootSprite(side, 1), skinTarget, 0.62f);
        }

        // Gown / robe (recompute base gradient deterministically from public Gown.Color)
        if (graphics.gowns != null && graphics.gowns.Length > 0 &&
            graphics.robeSprite >= 0 && graphics.robeSprite < len &&
            leaser.sprites[graphics.robeSprite] is TriangleMesh gownMesh &&
            gownMesh.verticeColors != null && gownMesh.verticeColors.Length > 0)
        {
            int divs = Mathf.Max(2, Mathf.RoundToInt(Mathf.Sqrt(gownMesh.verticeColors.Length)));
            if (divs * divs == gownMesh.verticeColors.Length)
            {
                OracleGraphics.Gown gown = graphics.gowns[0];
                for (int i = 0; i < divs; i++)
                {
                    Color baseCol = gown.Color(i / (float)(divs - 1));
                    Color tinted = Color.Lerp(baseCol, robeTarget, 0.66f);
                    for (int j = 0; j < divs; j++)
                        gownMesh.verticeColors[j * divs + i] = tinted;
                }
            }
        }

        // Arm joints (use snapshot vertex colors when available so Lerp never accumulates across frames)
        if (graphics.armJointGraphics != null)
        {
            for (int j = 0; j < graphics.armJointGraphics.Length; j++)
            {
                OracleGraphics.ArmJointGraphics arm = graphics.armJointGraphics[j];
                if (arm == null) continue;
                for (int k = 0; k < 2; k++)
                {
                    for (int h = 0; h < 2; h++)
                    {
                        int segIdx = arm.SegmentSprite(k, h);
                        if (segIdx >= 0 && segIdx < len && leaser.sprites[segIdx] is TriangleMesh segMesh &&
                            segMesh.verticeColors != null && segMesh.verticeColors.Length > 0 &&
                            snap.MeshVerticeColors[segIdx] != null &&
                            snap.MeshVerticeColors[segIdx].Length == segMesh.verticeColors.Length)
                        {
                            Color segTarget = h == 0 ? metalTarget : robeTarget;
                            Color[] origVerts = snap.MeshVerticeColors[segIdx];
                            for (int v = 0; v < segMesh.verticeColors.Length; v++)
                                segMesh.verticeColors[v] = Color.Lerp(origVerts[v], segTarget, 0.42f);
                        }
                        else
                        {
                            TintSprite(leaser, snap, segIdx, h == 0 ? metalTarget : robeTarget, 0.40f);
                        }
                        TintSprite(leaser, snap, arm.JointSprite(k, h), metalTarget, 0.38f);
                    }
                }
                for (int m = 0; m < 4; m++) TintSprite(leaser, snap, arm.MetalPartSprite(m), metalTarget, 0.35f);
                for (int c = 0; c < 3; c++) TintSprite(leaser, snap, arm.CogSprite(c), metalTarget, 0.35f);
            }
        }

        // Halo (Pebbles)
        if (graphics.halo != null)
        {
            Color haloColor = Color.Lerp(OracleInfectionPalette.PlagueOrange, OracleInfectionPalette.PlagueBrightGold, pulse * 0.65f);
            int start = graphics.halo.firstSprite;
            int end = Math.Min(len, start + graphics.halo.totalSprites);
            for (int i = start; i < end; i++)
                TintSprite(leaser, snap, i, haloColor, 0.85f);
        }

        // Eyes & Moon third eye (vivid pulsing plague orange-gold)
        for (int e = 0; e < 2; e++)
        {
            int idx = graphics.EyeSprite(e);
            if (idx >= 0 && idx < len && leaser.sprites[idx] != null)
            {
                leaser.sprites[idx].color = eyeGlow;
                leaser.sprites[idx].alpha = Mathf.Max(leaser.sprites[idx].alpha, 0.92f);
            }
        }
        if (graphics.IsMoon)
        {
            int third = graphics.MoonThirdEyeSprite;
            if (third >= 0 && third < len && leaser.sprites[third] != null)
                leaser.sprites[third].color = eyeGlow;
        }

        // Background glow behind Oracle
        if (graphics.fadeSprite >= 0 && graphics.fadeSprite < len && leaser.sprites[graphics.fadeSprite] != null)
        {
            leaser.sprites[graphics.fadeSprite].color = OracleInfectionPalette.PlagueOrange;
            leaser.sprites[graphics.fadeSprite].alpha = Mathf.Max(snap.SpriteAlphas[graphics.fadeSprite], 0.44f);
        }
    }

    private static void TintHandSleeve(OracleGraphics graphics, RoomCamera.SpriteLeaser leaser, PaletteSnapshot snap, int idx, Color target)
    {
        if (idx < 0 || idx >= leaser.sprites.Length || leaser.sprites[idx] == null) return;
        if (leaser.sprites[idx] is TriangleMesh mesh && mesh.verticeColors != null && mesh.verticeColors.Length > 0)
        {
            if (graphics.gowns != null && graphics.gowns.Length > 0)
            {
                Color cA = Color.Lerp(graphics.gowns[0].Color(0.4f), target, 0.66f);
                Color cB = Color.Lerp(graphics.gowns[0].Color(0f), target, 0.66f);
                for (int l = 0; l + 3 < mesh.verticeColors.Length; l += 4)
                {
                    mesh.verticeColors[l] = cA;
                    mesh.verticeColors[l + 1] = cB;
                    mesh.verticeColors[l + 2] = cA;
                    mesh.verticeColors[l + 3] = cB;
                }
            }
            else
            {
                Color c = Color.Lerp(snap.SpriteColors[idx], target, 0.62f);
                for (int v = 0; v < mesh.verticeColors.Length; v++) mesh.verticeColors[v] = c;
            }
        }
        else
        {
            TintSprite(leaser, snap, idx, target, 0.62f);
        }
    }

    private static void TintSprite(RoomCamera.SpriteLeaser leaser, PaletteSnapshot snap, int idx, Color target, float amount)
    {
        if (idx < 0 || idx >= leaser.sprites.Length || leaser.sprites[idx] == null) return;
        leaser.sprites[idx].color = Color.Lerp(snap.SpriteColors[idx], target, amount);
    }
}

internal sealed class OracleOvergrowthEffect : CosmeticSprite
{
    private const int VineSegments = 10;
    private const int SporeCount = 18;

    private struct VineSpec
    {
        internal Vector2 Root;
        internal Vector2 Dir;
        internal Vector2 Perp;
        internal float Length;
        internal float BaseWidth;
        internal float Bend;
        internal float Phase;
    }

    private struct BubbleSpec
    {
        internal Vector2 Pos;
        internal float Radius;
        internal float Phase;
    }

    private struct SporeState
    {
        internal Vector2 Pos, LastPos, Vel;
        internal int Age, Life;
        internal float Size;
    }

    private readonly Oracle oracle;
    private readonly VineSpec[] vines;
    private readonly BubbleSpec[] bubbles;
    private readonly SporeState[] spores = new SporeState[SporeCount];
    private readonly System.Random sporeRng;
    private int age;

    internal OracleOvergrowthEffect(Oracle oracle, Room room, string speaker)
    {
        this.oracle = oracle;
        pos = lastPos = oracle.firstChunk.pos;
        int seed = speaker == "moon" ? 104729 : 224737;
        seed ^= (room.abstractRoom?.name ?? speaker).GetHashCode();
        var rng = new System.Random(seed);
        sporeRng = new System.Random(seed ^ 0x5A17);

        BuildTerrainAttachments(room, oracle.firstChunk.pos, rng, out vines, out bubbles);
        for (int i = 0; i < SporeCount; i++) ResetSpore(ref spores[i], initial: true);
    }

    private static void BuildTerrainAttachments(Room room, Vector2 center, System.Random rng,
        out VineSpec[] builtVines, out BubbleSpec[] builtBubbles)
    {
        var candidates = new List<(Vector2 pos, Vector2 normal)>();
        int minTx = Math.Max(1, room.GetTilePosition(center).x - 28);
        int maxTx = Math.Min(room.TileWidth - 2, room.GetTilePosition(center).x + 28);
        int minTy = Math.Max(1, room.GetTilePosition(center).y - 20);
        int maxTy = Math.Min(room.TileHeight - 2, room.GetTilePosition(center).y + 22);

        for (int tx = minTx; tx <= maxTx; tx++)
        {
            for (int ty = minTy; ty <= maxTy; ty++)
            {
                if (!room.GetTile(tx, ty).Solid) continue;
                // Ceiling
                if (!room.GetTile(tx, ty - 1).Solid)
                    candidates.Add((new Vector2(tx * 20f + 10f, ty * 20f), new Vector2(0f, -1f)));
                // Floor
                if (!room.GetTile(tx, ty + 1).Solid)
                    candidates.Add((new Vector2(tx * 20f + 10f, (ty + 1) * 20f), new Vector2(0f, 1f)));
                // Left wall (air to the right)
                if (!room.GetTile(tx + 1, ty).Solid)
                    candidates.Add((new Vector2((tx + 1) * 20f, ty * 20f + 10f), new Vector2(1f, 0f)));
                // Right wall (air to the left)
                if (!room.GetTile(tx - 1, ty).Solid)
                    candidates.Add((new Vector2(tx * 20f, ty * 20f + 10f), new Vector2(-1f, 0f)));
            }
        }

        // Fallback anchors around chamber perimeter if a test room has sparse tiles
        if (candidates.Count < 8)
        {
            for (int i = 0; i < 16; i++)
            {
                float a = i * (Mathf.PI * 2f / 16f);
                Vector2 n = new(-Mathf.Cos(a), -Mathf.Sin(a));
                candidates.Add((center - n * 240f, n));
            }
        }

        // Shuffle deterministically
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            var tmp = candidates[i];
            candidates[i] = candidates[j];
            candidates[j] = tmp;
        }

        int vineTarget = 17;
        var vineList = new List<VineSpec>(vineTarget);
        var bubbleList = new List<BubbleSpec>(32);

        for (int i = 0; i < candidates.Count && vineList.Count < vineTarget; i++)
        {
            (Vector2 root, Vector2 normal) = candidates[i];
            bool tooClose = false;
            for (int k = 0; k < vineList.Count; k++)
            {
                if ((vineList[k].Root - root).sqrMagnitude < 46f * 46f) { tooClose = true; break; }
            }
            if (tooClose) continue;

            float tilt = ((float)rng.NextDouble() - 0.5f) * 0.65f;
            Vector2 dir = (normal + new Vector2(-normal.y, normal.x) * tilt).normalized;
            float len = 62f + (float)rng.NextDouble() * 88f;
            var spec = new VineSpec
            {
                Root = root - normal * 2f,
                Dir = dir,
                Perp = new Vector2(-dir.y, dir.x),
                Length = len,
                BaseWidth = 4.5f + (float)rng.NextDouble() * 2.5f,
                Bend = ((float)rng.NextDouble() - 0.5f) * 32f,
                Phase = (float)rng.NextDouble() * Mathf.PI * 2f
            };
            vineList.Add(spec);

            // Cluster 1-2 bubbles along this vine
            int cluster = rng.NextDouble() < 0.6 ? 2 : 1;
            for (int c = 0; c < cluster && bubbleList.Count < 32; c++)
            {
                float along = 0.12f + (float)rng.NextDouble() * 0.68f;
                Vector2 pt = SampleVinePoint(spec, along, 0f) + spec.Perp * (((float)rng.NextDouble() - 0.5f) * 10f);
                bubbleList.Add(new BubbleSpec
                {
                    Pos = pt,
                    Radius = 4.2f + (float)rng.NextDouble() * 7.8f,
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f
                });
            }
        }

        // Fill remaining bubbles up to 30 along walls/floor surfaces
        int bubbleTarget = 30;
        for (int i = 0; i < candidates.Count && bubbleList.Count < bubbleTarget; i++)
        {
            (Vector2 surface, Vector2 normal) = candidates[(i * 7) % candidates.Count];
            Vector2 pt = surface + normal * (3f + (float)rng.NextDouble() * 5f);
            bool duplicate = false;
            for (int k = 0; k < bubbleList.Count; k++)
            {
                if ((bubbleList[k].Pos - pt).sqrMagnitude < 24f * 24f) { duplicate = true; break; }
            }
            if (duplicate) continue;
            bubbleList.Add(new BubbleSpec
            {
                Pos = pt,
                Radius = 4.5f + (float)rng.NextDouble() * 8.5f,
                Phase = (float)rng.NextDouble() * Mathf.PI * 2f
            });
        }

        builtVines = vineList.ToArray();
        builtBubbles = bubbleList.ToArray();
    }

    private static Vector2 SampleVinePoint(VineSpec spec, float u, float swayTime)
    {
        float curve = Mathf.Sin(u * Mathf.PI) * spec.Bend;
        float sway = swayTime == 0f ? 0f : Mathf.Sin(swayTime + spec.Phase + u * 1.7f) * (6.5f * u * u);
        return spec.Root + spec.Dir * (spec.Length * u) + spec.Perp * (curve + sway);
    }

    private void ResetSpore(ref SporeState spore, bool initial)
    {
        Vector2 origin = bubbles.Length > 0
            ? bubbles[sporeRng.Next(bubbles.Length)].Pos
            : pos;
        spore.Pos = spore.LastPos = origin + new Vector2(((float)sporeRng.NextDouble() - 0.5f) * 14f, ((float)sporeRng.NextDouble() - 0.5f) * 14f);
        spore.Vel = new Vector2(((float)sporeRng.NextDouble() - 0.5f) * 0.22f, 0.16f + (float)sporeRng.NextDouble() * 0.26f);
        spore.Life = 70 + sporeRng.Next(60);
        spore.Age = initial ? sporeRng.Next(spore.Life) : 0;
        spore.Size = 1.6f + (float)sporeRng.NextDouble() * 1.8f;
    }

    public override void Update(bool eu)
    {
        if (oracle == null || oracle.slatedForDeletetion || oracle.room != room)
        {
            Destroy();
            return;
        }
        if (OracleInfectionPalette.IsPaused(room)) return;

        age++;
        for (int i = 0; i < SporeCount; i++)
        {
            spores[i].LastPos = spores[i].Pos;
            spores[i].Pos += spores[i].Vel;
            spores[i].Vel.x += Mathf.Sin(age * 0.05f + i) * 0.008f;
            if (++spores[i].Age >= spores[i].Life) ResetSpore(ref spores[i], initial: false);
        }
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        int total = vines.Length + bubbles.Length * 3 + SporeCount;
        leaser.sprites = new FSprite[total];
        int idx = 0;
        for (int i = 0; i < vines.Length; i++)
            leaser.sprites[idx++] = OracleInfectionPalette.CreateStripMesh(VineSegments, OracleInfectionPalette.PlagueDarkOrange);
        for (int i = 0; i < bubbles.Length; i++)
        {
            leaser.sprites[idx++] = new FSprite("Circle20") { color = OracleInfectionPalette.PlagueDarkOrange };
            leaser.sprites[idx++] = new FSprite("Circle20") { color = OracleInfectionPalette.PlagueOrange };
            leaser.sprites[idx++] = new FSprite("Circle20") { color = OracleInfectionPalette.PlagueHighlight };
        }
        for (int i = 0; i < SporeCount; i++)
            leaser.sprites[idx++] = new FSprite("Circle20") { color = OracleInfectionPalette.PlagueWarmAmber };
        AddToContainer(leaser, camera, null);
    }

    public override void AddToContainer(RoomCamera.SpriteLeaser leaser, RoomCamera camera, FContainer container)
    {
        sLeaserRemove(leaser);
        FContainer mid = container ?? camera.ReturnFContainer("Midground");
        int vineAndBubbleCount = vines.Length + bubbles.Length * 3;
        for (int i = 0; i < leaser.sprites.Length; i++)
            mid.AddChild(leaser.sprites[i]);
        // Keep vines behind bubbles and both behind characters in Midground; spores remain in Midground above them.
        for (int i = vineAndBubbleCount - 1; i >= 0; i--)
            leaser.sprites[i].MoveToBack();
    }

    private static void sLeaserRemove(RoomCamera.SpriteLeaser leaser)
    {
        foreach (FSprite sp in leaser.sprites) sp.RemoveFromContainer();
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        float t = OracleInfectionPalette.IsPaused(room) ? 0f : timeStacker;
        float simAge = age + t;
        float swayTime = simAge * 0.025f;

        int idx = 0;
        for (int i = 0; i < vines.Length; i++)
        {
            VineSpec spec = vines[i];
            var mesh = (TriangleMesh)leaser.sprites[idx++];
            for (int s = 0; s <= VineSegments; s++)
            {
                float u = s / (float)VineSegments;
                Vector2 pt = SampleVinePoint(spec, u, swayTime) - camPos;
                Vector2 tangent;
                if (s < VineSegments)
                    tangent = SampleVinePoint(spec, (s + 0.5f) / VineSegments, swayTime) - camPos - pt;
                else
                    tangent = pt - (SampleVinePoint(spec, (s - 0.5f) / VineSegments, swayTime) - camPos);
                Vector2 perp = tangent.sqrMagnitude > 0.0001f
                    ? new Vector2(-tangent.y, tangent.x).normalized
                    : spec.Perp;
                float halfW = Mathf.Lerp(spec.BaseWidth, 0.5f, Mathf.Pow(u, 0.85f));
                mesh.MoveVertice(s * 2, pt + perp * halfW);
                mesh.MoveVertice(s * 2 + 1, pt - perp * halfW);
                Color col = u < 0.55f
                    ? Color.Lerp(OracleInfectionPalette.PlagueDarkOrange, OracleInfectionPalette.PlagueOrange, u / 0.55f)
                    : Color.Lerp(OracleInfectionPalette.PlagueOrange, OracleInfectionPalette.PlagueBrightGold, (u - 0.55f) / 0.45f);
                mesh.verticeColors[s * 2] = col;
                mesh.verticeColors[s * 2 + 1] = col;
            }
        }

        for (int i = 0; i < bubbles.Length; i++)
        {
            BubbleSpec b = bubbles[i];
            Vector2 screen = b.Pos - camPos;
            float pulse = 1f + 0.12f * Mathf.Sin(simAge * 0.055f + b.Phase);
            float diameter = b.Radius * 2f * pulse;

            FSprite rim = leaser.sprites[idx++];
            FSprite body = leaser.sprites[idx++];
            FSprite spec = leaser.sprites[idx++];
            rim.SetPosition(screen);
            rim.width = rim.height = diameter;
            body.SetPosition(screen);
            body.width = body.height = diameter * 0.80f;
            spec.SetPosition(screen + new Vector2(-diameter * 0.15f, diameter * 0.15f));
            spec.width = spec.height = diameter * 0.28f;
            spec.alpha = 0.88f;
        }

        for (int i = 0; i < SporeCount; i++)
        {
            SporeState sp = spores[i];
            FSprite sprite = leaser.sprites[idx++];
            float p = Mathf.Clamp01(sp.Age / (float)sp.Life);
            sprite.SetPosition(Vector2.Lerp(sp.LastPos, sp.Pos, t) - camPos);
            sprite.width = sprite.height = sp.Size;
            sprite.alpha = 0.58f * Mathf.Sin(p * Mathf.PI);
        }
    }
}

internal sealed class OracleWarmDustParticle : CosmeticSprite
{
    private const int Lifetime = 38;
    private int age;
    private readonly float size;

    internal OracleWarmDustParticle(Vector2 origin, Vector2 velocity, float size)
    {
        pos = lastPos = origin;
        vel = velocity;
        this.size = size;
    }

    public override void Update(bool eu)
    {
        if (OracleInfectionPalette.IsPaused(room)) return;
        lastPos = pos;
        pos += vel;
        vel *= 0.96f;
        if (++age >= Lifetime) Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new[] { new FSprite("Circle20") { color = OracleInfectionPalette.PlagueBrightGold, width = size, height = size } };
        AddToContainer(leaser, camera, null);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        float t = OracleInfectionPalette.IsPaused(room) ? 0f : timeStacker;
        float p = Mathf.Clamp01((age + t) / Lifetime);
        FSprite sprite = leaser.sprites[0];
        sprite.SetPosition(Vector2.Lerp(lastPos, pos, t) - camPos);
        sprite.alpha = 0.52f * Mathf.Sin(p * Mathf.PI);
    }
}
