using System;
using System.Collections.Generic;
using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal sealed class FlyingSword : CosmeticSprite, SharedPhysics.IProjectileTracer
{
    internal const float LockRange = 800f;
    internal static Func<Creature, Player, bool?> TargetOverride;
    internal static Action<Creature, Player> BeforeHit;
    internal static Action<Creature, Player, Action> HitScope;
    internal const float BaseSpeed = 20f;
    private const float HitRadius = 3f;
    private const int Lifetime = 120;
    private const int TrailCount = 6;
    private static readonly Color Gold = new(1f, 0.78f, 0.22f);
    private readonly Player owner;
    private readonly float damage;
    private readonly float speed;
    private readonly SwordTrajectory trajectory;
    private readonly Action<string> reportHit;
    private readonly Vector2[] trail = new Vector2[TrailCount];
    private PhysicalObject target;
    private int age;

    internal FlyingSword(Player owner, Creature target, float damage, Action<string> reportHit)
        : this(owner, target, damage, BaseSpeed, 0f, reportHit)
    {
    }

    internal FlyingSword(Player owner, Creature target, float damage, float speed, float initialAngleOffset,
        Action<string> reportHit)
        : this(owner, (PhysicalObject)target, damage, speed, initialAngleOffset, reportHit)
    {
    }

    internal FlyingSword(Player owner, PhysicalObject target, float damage, float speed, float initialAngleOffset,
        Action<string> reportHit)
    {
        this.owner = owner;
        this.target = target;
        this.damage = damage;
        this.speed = speed;
        trajectory = new SwordTrajectory(initialAngleOffset);
        this.reportHit = reportHit;
        pos = lastPos = owner.mainBodyChunk.pos;
        Vector2 initialVelocity = Custom.DirVec(pos, TargetPosition(target)) * speed;
        if (initialVelocity.sqrMagnitude < 1f) initialVelocity = Vector2.up * speed;
        if (initialAngleOffset != 0f)
        {
            float angle = Mathf.Atan2(initialVelocity.y, initialVelocity.x) + initialAngleOffset;
            initialVelocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed;
        }
        vel = initialVelocity;
        for (int i = 0; i < trail.Length; i++) trail[i] = pos;
    }

    internal static bool TryFireVolley(Player owner, Creature target, bool held, bool canAct,
        SwordAttackState attack, FaithState faith, double cost, float baseDamage, double baseCooldown,
        Action<Creature, float, float, float> launch)
    {
        if (!SkillLearning.IsLearned(owner, RadianceSkill.FlyingSword)) return false;
        int tier = DivineProgression.TryGetTier(owner, out int savedTier) ? savedTier : 1;
        SwordGrowthProfile growth = SwordGrowth.ForTier(tier, baseDamage, BaseSpeed, baseCooldown);
        if (!attack.TryFire(held, canAct, target != null, faith, cost, growth.CooldownSeconds)) return false;

        float center = (growth.ProjectileCount - 1) * 0.5f;
        for (int i = 0; i < growth.ProjectileCount; i++)
            launch(target, growth.Damage, growth.Speed, (i - center) * growth.FanAngleRadians);
        return true;
    }

    internal static bool TryFireVolley(Player owner, PhysicalObject target, bool held, bool canAct,
        SwordAttackState attack, FaithState faith, double cost, float baseDamage, double baseCooldown,
        Action<PhysicalObject, float, float, float> launch)
    {
        if (!SkillLearning.IsLearned(owner, RadianceSkill.FlyingSword)) return false;
        int tier = DivineProgression.TryGetTier(owner, out int savedTier) ? savedTier : 1;
        SwordGrowthProfile growth = SwordGrowth.ForTier(tier, baseDamage, BaseSpeed, baseCooldown);
        if (!attack.TryFire(held, canAct, target != null, faith, cost, growth.CooldownSeconds)) return false;

        float center = (growth.ProjectileCount - 1) * 0.5f;
        for (int i = 0; i < growth.ProjectileCount; i++)
            launch(target, growth.Damage, growth.Speed, (i - center) * growth.FanAngleRadians);
        return true;
    }

    internal static bool IsTarget(Creature creature, Player owner)
    {
        if (creature == null || creature.room != owner.room || creature.slatedForDeletetion ||
            creature.bodyChunks == null || creature.bodyChunks.Length == 0 ||
            creature is Player || creature.dead || !creature.canBeHitByWeapons ||
            PlagueSystem.IsProtectedFamiliar?.Invoke(creature) == true) return false;
        if (owner.abstractPhysicalObject.rippleLayer != creature.abstractPhysicalObject.rippleLayer &&
            !owner.abstractPhysicalObject.rippleBothSides && !creature.abstractPhysicalObject.rippleBothSides) return false;
        bool companion = IsCompanion(creature, owner.abstractCreature);
        bool? infectionPolicy = TargetOverride?.Invoke(creature, owner);
        return SwordMath.ShouldTarget(companion, infectionPolicy, IsAttackable(creature, owner.abstractCreature));
    }

    internal static bool IsCompanion(Creature creature, AbstractCreature owner)
    {
        ArtificialIntelligence ai = creature.abstractCreature.abstractAI?.RealAI;
        SocialMemory.Relationship friendship = creature.abstractCreature.state.socialMemory?.GetRelationship(owner.ID);
        return SwordMath.IsCompanion(ai?.friendTracker?.friend?.abstractCreature == owner,
            friendship?.like ?? 0f, friendship?.tempLike ?? 0f);
    }

    internal static bool IsAttackable(Creature creature, AbstractCreature owner) =>
        SwordMath.CanTarget(creature is Player, creature.dead, IsCompanion(creature, owner));

    internal static Creature FindTarget(Room room, Player owner, Vector2 origin)
    {
        Creature best = null;
        float bestDistance = LockRange * LockRange;
        int bestRank = int.MaxValue;
        foreach (AbstractCreature abstractCreature in room.abstractRoom.creatures)
        {
            Creature candidate = abstractCreature.realizedCreature;
            if (!IsTarget(candidate, owner)) continue;
            float distance = (candidate.mainBodyChunk.pos - origin).sqrMagnitude;
            if (distance > LockRange * LockRange || !ClearPath(room, origin, candidate.mainBodyChunk.pos)) continue;
            int rank = TargetInfectionPriority.Rank(candidate.abstractCreature);
            if (!TargetInfectionPriority.Prefer(rank, distance, bestRank, bestDistance, laterWinsTie: true)) continue;
            best = candidate;
            bestDistance = distance;
            bestRank = rank;
        }
        return best;
    }

    internal static bool IsPhysicalTarget(PhysicalObject target, Player owner)
    {
        if (target is Creature creature) return IsTarget(creature, owner);
        if (!(target is JellyFish jelly) || jelly.dead || target.room != owner.room ||
            target.slatedForDeletetion || target.bodyChunks == null || target.bodyChunks.Length == 0 ||
            !target.canBeHitByWeapons) return false;
        if (target.grabbedBy != null)
            foreach (Creature.Grasp grasp in target.grabbedBy)
                if (grasp.grabber == owner) return false;
        return target.abstractPhysicalObject.rippleLayer == owner.abstractPhysicalObject.rippleLayer ||
            target.abstractPhysicalObject.rippleBothSides || owner.abstractPhysicalObject.rippleBothSides;
    }

    private static Vector2 TargetPosition(PhysicalObject target) =>
        target is Creature creature ? creature.mainBodyChunk.pos : target.firstChunk.pos;

    internal static PhysicalObject FindPhysicalTarget(Room room, Player owner, Vector2 origin)
    {
        PhysicalObject best = null;
        float bestDistance = LockRange * LockRange;
        int bestRank = int.MaxValue;
        foreach (List<PhysicalObject> layer in room.physicalObjects)
        foreach (PhysicalObject candidate in layer)
        {
            if (!IsPhysicalTarget(candidate, owner)) continue;
            Vector2 position = TargetPosition(candidate);
            float distance = (position - origin).sqrMagnitude;
            if (distance > LockRange * LockRange || !ClearPath(room, origin, position)) continue;
            int rank = candidate is Creature creature ? TargetInfectionPriority.Rank(creature.abstractCreature) : 0;
            if (!TargetInfectionPriority.Prefer(rank, distance, bestRank, bestDistance, laterWinsTie: true)) continue;
            best = candidate;
            bestDistance = distance;
            bestRank = rank;
        }
        return best;
    }

    public bool HitThisObject(PhysicalObject obj) => IsPhysicalTarget(obj, owner);
    public bool HitThisChunk(BodyChunk chunk)
    {
        Vector2 step = pos - lastPos;
        float time = Custom.CirclesCollisionTime(lastPos.x, lastPos.y, chunk.pos.x, chunk.pos.y,
            step.x, step.y, HitRadius, chunk.rad);
        Vector2 contact = Vector2.Lerp(lastPos, pos, Mathf.Clamp01(time));
        return ClearPath(room, contact, chunk.pos);
    }

    internal static bool ClearPath(Room room, Vector2 from, Vector2 to) =>
        SwordMath.CanSee(room.VisualContact(from, to),
            SharedPhysics.RayTraceTilesForTerrainReturnFirstSolid(room, from, to).HasValue);


    public override void Update(bool eu)
    {
        if (owner.dead || owner.room != room || owner.inShortcut || owner.enteringShortCut.HasValue)
        { Destroy(); return; }
        if (SwordMath.IsSimulationPaused(room.game.pauseMenu != null, room.game.pauseUpdate, room.game.GamePaused)) return;
        if (++age > Lifetime || room.GetTile(pos).Solid) { Destroy(); return; }
        if (!IsPhysicalTarget(target, owner)) target = FindPhysicalTarget(room, owner, pos);
        if (target != null)
        {
            Vector2 aim = TargetPosition(target) - pos;
            vel = trajectory.Steer(vel, aim, speed);
        }
        for (int i = trail.Length - 1; i > 0; i--) trail[i] = trail[i - 1];
        trail[0] = pos;
        base.Update(eu);
        // Clip at terrain BEFORE sweeping bodies so targets behind a wall cannot be hit.
        Vector2? wall = SharedPhysics.ExactTerrainRayTracePos(room, lastPos, pos);
        Vector2 end = wall ?? pos;
        BodyChunk overlap = FindStartingOverlap(lastPos);
        if (overlap != null) { pos = lastPos; Hit(overlap); return; }
        pos = end; // HitThisChunk computes the contact on this same terrain-clipped sweep.
        SharedPhysics.CollisionResult hit = SharedPhysics.TraceProjectileAgainstBodyChunks(
            this, room, lastPos, ref end, HitRadius, -1, owner, false);
        if (hit.chunk != null)
        {
            pos = hit.collisionPoint;
            Hit(hit.chunk);
            return;
        }
        pos = end;
        if (wall.HasValue) { Impact(false); return; }
        if (pos.x < 0 || pos.y < 0 || pos.x > room.PixelWidth || pos.y > room.PixelHeight) Destroy();
    }

    private BodyChunk FindStartingOverlap(Vector2 origin)
    {
        foreach (List<PhysicalObject> layer in room.physicalObjects)
        foreach (PhysicalObject candidate in layer)
        {
            if (!IsPhysicalTarget(candidate, owner)) continue;
            foreach (BodyChunk chunk in candidate.bodyChunks)
                if ((chunk.pos - origin).sqrMagnitude <= (HitRadius + chunk.rad) * (HitRadius + chunk.rad) &&
                    ClearPath(room, origin, chunk.pos))
                    return chunk;
        }
        return null;
    }

    private void Hit(BodyChunk chunk)
    {
        if (chunk.owner is Creature creature && IsTarget(creature, owner))
        {
            void ApplyHit()
            {
                BeforeHit?.Invoke(creature, owner);
                creature.SetKillTag(owner.abstractCreature);
                Vector2? momentum = SkillDamageSource.MomentumForActiveHit(creature, owner, vel.normalized * 4f);
                creature.Violence(SkillDamageSource.ForActiveHit(creature, owner), momentum, chunk, null,
                    Creature.DamageType.Stab, damage, 20f);
            }
            if (HitScope != null) HitScope(creature, owner, ApplyHit);
            else ApplyHit();
            reportHit?.Invoke($"Flying sword hit {creature.Template.type}: damage={damage}.");
        }
        else if (chunk.owner is JellyFish jelly && IsPhysicalTarget(jelly, owner))
        {
            // Mirrors Rock.HitSomething's non-Creature chunk impulse: momentum / hit-chunk mass.
            // The sword's existing native-stab momentum is four units; JellyFish has no damage/death path.
            const float impulse = 4f;
            chunk.vel += vel.normalized * (impulse / chunk.mass);
            reportHit?.Invoke("Flying sword struck JellyFish: physical impulse only; no native damage, death, infection, or reward.");
        }
        Impact(true);
    }

    private void Impact(bool creatureHit)
    {
        room.PlaySound(creatureHit ? SoundID.Spear_Stick_In_Creature : SoundID.Spear_Stick_In_Wall, pos, 0.65f, 1.35f);
        for (int i = 0; i < 5; i++)
            room.AddObject(new Spark(pos, Custom.RNV() * UnityEngine.Random.Range(1f, 5f), Gold, null, 6, 14));
        Destroy();
    }

    public override void InitiateSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera)
    {
        leaser.sprites = new FSprite[TrailCount + 4];
        for (int i = 0; i < TrailCount; i++)
            leaser.sprites[i] = new FSprite("Futile_White") { color = Gold };
        leaser.sprites[TrailCount] = new TriangleMesh("Futile_White",
            new[] { new TriangleMesh.Triangle(0, 1, 2), new TriangleMesh.Triangle(0, 2, 3) }, false, false)
            { color = new Color(1f, 0.97f, 0.72f) };
        leaser.sprites[TrailCount + 1] = new FSprite("Futile_White") { color = Gold };
        leaser.sprites[TrailCount + 2] = new FSprite("Futile_White") { color = Gold };
        leaser.sprites[TrailCount + 3] = new FSprite("Futile_White") { color = Color.white };
        AddToContainer(leaser, camera, null);
    }

    public override void DrawSprites(RoomCamera.SpriteLeaser leaser, RoomCamera camera, float timeStacker, Vector2 camPos)
    {
        base.DrawSprites(leaser, camera, timeStacker, camPos);
        if (slatedForDeletetion || room != camera.room) return;
        Vector2 center = Vector2.Lerp(lastPos, pos, timeStacker);
        Vector2 direction = vel.normalized;
        Vector2 side = Custom.PerpendicularVector(direction);
        Vector2 start = center;
        for (int i = 0; i < TrailCount; i++)
        {
            Vector2 next = trail[i];
            Vector2 delta = next - start;
            Bar(leaser.sprites[i], (start + next) * 0.5f - camPos, 3f * (1f - (float)i / TrailCount),
                delta.magnitude + 1f, Custom.VecToDeg(delta));
            leaser.sprites[i].alpha = 0.45f * (1f - (float)i / TrailCount);
            start = next;
        }
        center -= camPos;
        TriangleMesh blade = (TriangleMesh)leaser.sprites[TrailCount];
        blade.MoveVertice(0, center + direction * 25f);
        blade.MoveVertice(1, center - direction * 2f + side * 4f);
        blade.MoveVertice(2, center - direction * 10f);
        blade.MoveVertice(3, center - direction * 2f - side * 4f);
        float angle = Custom.VecToDeg(direction);
        Bar(leaser.sprites[TrailCount + 1], center - direction * 10f, 15f, 3f, angle);
        Bar(leaser.sprites[TrailCount + 2], center - direction * 16f, 3f, 10f, angle);
        Bar(leaser.sprites[TrailCount + 3], center + direction * 5f, 1.5f, 25f, angle);
    }

    private static void Bar(FSprite sprite, Vector2 center, float width, float height, float rotation)
    {
        sprite.x = center.x;
        sprite.y = center.y;
        sprite.width = width;
        sprite.height = height;
        sprite.rotation = rotation;
    }
}
