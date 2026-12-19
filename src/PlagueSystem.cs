using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Reflection;
using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal sealed class PlagueSystem
{
    internal const float MeditationRadius = 106.25f;
    internal const float RepulsionRadius = 85f;
    internal Func<Player,float> OwnerDamageMultiplier;
    internal Func<Player,float> MeditationRadiusFor;
    internal static Func<Creature, bool> IsProtectedFamiliar;
    internal static Func<AbstractCreature, bool> IsProtectedFamiliarAbstract;
    private sealed class Host
    {
        internal AbstractCreature Creature, Owner;
        internal RainWorldGame Game;
        internal readonly PlagueState State = new();
        internal bool OriginallyAttackable;
        internal PlagueEyes Eyes;
        internal CreatureTemplate OriginalTemplate, InfectionTemplate;
        internal Leech.LeechSchool LeechSchool;
        internal bool ReportedDamage;
        internal double HealthEndurance;
        internal int DamageDepth;
        internal long WindowStartedUpdate = -1;
    }

    private sealed class Death
    {
        internal Host Host;
        internal AbstractCreature Target, Owner;
        internal RainWorldGame Game;
        internal Room Room;
        internal Vector2 Pos;
        internal double HealthEndurance, Reward;
        internal PlagueRewardSnapshot RewardSnapshot;
    }

    private sealed class SkillHitContext
    {
        internal Creature Target;
        internal Player Owner;
        internal bool Registered;
        internal SkillHitContext Previous;
    }
    private SkillHitContext skillHitContext;
    private RainWorldGame updatingGame;
    private long updateSerial;

    internal void ScopeSkillHit(Creature target, Player owner, Action action)
    {
        var context = new SkillHitContext { Target = target, Owner = owner, Previous = skillHitContext };
        skillHitContext = context;
        bool completed = false;
        try { action(); completed = true; }
        finally
        {
            skillHitContext = context.Previous;
            if (completed && target?.abstractCreature != null && hosts.TryGetValue(target.abstractCreature, out Host host))
                UpdateHeavyTransition(host, target);
        }
    }

    private sealed class AuraClock { internal int Remaining; }
    private readonly Dictionary<AbstractCreature, Host> hosts = new();
    private readonly Queue<Death> deaths = new();
    private ConditionalWeakTable<AbstractCreature, object> settledDeaths = new();
    private readonly ConditionalWeakTable<AbstractCreature, AuraClock> auras = new();
    private readonly Dictionary<Player, PlagueRing> auraRings = new();
    private readonly Dictionary<PlagueRing, RainWorldGame> rangeRings = new();
    private sealed class ShockAttribution
    {
        internal Creature Owner;
        internal bool HeavyAtCreation;
    }
    private readonly ConditionalWeakTable<UnderwaterShock, ShockAttribution> infectedShocks = new();
    private Creature activeElectricOwner;
    private object activeElectricOrigin;
    private bool activeElectricHeavy;
    private NativeDamageContext activeNativeDamage;
    private sealed class NativeDamageContext
    {
        internal Creature Target, Attacker;
        internal BodyChunk Source;
        internal object Origin;
        internal NativeDamageContext Previous;
    }
    private readonly List<Host> stepHosts = new();
    private readonly Func<Player, bool> isRadiance;
    private readonly Func<Player, double, double> recover;
    private readonly Action<string> log;
    private readonly float damagePerSecond, burstRadius;
    private readonly double pulseFaith, deathRewardCoefficient, deathRewardCap;
    private PlagueRingArt ringArt;
    private readonly PlagueDamageHooks damageHooks;

    internal void ConfigureRingArt(PlagueRingArt art) => ringArt = art;

    internal PlagueSystem(Func<Player, bool> isRadiance, Func<Player, double, double> recover,
        float damagePerSecond, double pulseFaith, double deathRewardCoefficient, double deathRewardCap,
        float burstRadius, Action<string> log)
    {
        this.isRadiance = isRadiance;
        this.recover = recover;
        this.damagePerSecond = damagePerSecond;
        this.pulseFaith = pulseFaith;
        this.deathRewardCoefficient = deathRewardCoefficient;
        this.deathRewardCap = deathRewardCap;
        this.burstRadius = burstRadius;
        this.log = log;
        damageHooks = new PlagueDamageHooks(ScopeScaledNativeDamage, log);
    }

    internal void Attach()
    {
        damageHooks.Attach();
        On.Creature.Violence += Violence;
        On.UnderwaterShock.ctor_Room_PhysicalObject_Vector2_int_float_float_PhysicalObject_Color += ShockCreated;
        On.UnderwaterShock.Update += ShockUpdate;
        On.Creature.Die += Die;
        On.Creature.Grab += Grab;
        On.Lizard.GetFrameSpeed += LizardGetFrameSpeed;
        On.Lizard.MovementAnimation.Update += LizardMovementAnimationUpdate;
        On.BigSpider.MoveTowards += SpiderMoveTowards;
        On.Spider.ConsiderPrey += SpiderConsiderPrey;
        On.Spider.Centipede.Update += SpiderCentipedeUpdate;
        On.Leech.Update += LeechUpdate;
        On.Leech.ConsiderOtherCreature += LeechConsider;
        On.BigEel.InBiteArea += EelBiteArea;
        On.DaddyLongLegs.Collide += DaddyCollide;
        On.DaddyLongLegs.Eat += DaddyEat;
        On.ArtificialIntelligence.StaticRelationship += StaticRelationship;
        On.RainWorldGame.Update += GameUpdate;
        On.RainWorldGame.ShutDownProcess += Shutdown;
        On.ArtificialIntelligence.DynamicRelationship_CreatureRepresentation_AbstractCreature += DynamicRelationship;
        On.RelationshipTracker.DynamicRelationship.Update += RelationshipUpdate;
        On.RelationshipTracker.SortCreatureIntoModule += SortRelationship;
        FlyingSword.TargetOverride = SwordTarget;
        TargetInfectionPriority.SeverityLookup = InfectionPriority;
        FlyingSword.BeforeHit = SkillHit;
        FlyingSword.HitScope = ScopeSkillHit;
    }

    internal void Detach()
    {
        damageHooks.Detach();
        On.Creature.Violence -= Violence;
        On.UnderwaterShock.ctor_Room_PhysicalObject_Vector2_int_float_float_PhysicalObject_Color -= ShockCreated;
        On.UnderwaterShock.Update -= ShockUpdate;
        On.Creature.Die -= Die;
        On.Creature.Grab -= Grab;
        On.Lizard.GetFrameSpeed -= LizardGetFrameSpeed;
        On.Lizard.MovementAnimation.Update -= LizardMovementAnimationUpdate;
        On.BigSpider.MoveTowards -= SpiderMoveTowards;
        On.Spider.ConsiderPrey -= SpiderConsiderPrey;
        On.Spider.Centipede.Update -= SpiderCentipedeUpdate;
        On.Leech.Update -= LeechUpdate;
        On.Leech.ConsiderOtherCreature -= LeechConsider;
        On.BigEel.InBiteArea -= EelBiteArea;
        On.DaddyLongLegs.Collide -= DaddyCollide;
        On.DaddyLongLegs.Eat -= DaddyEat;
        On.ArtificialIntelligence.StaticRelationship -= StaticRelationship;
        On.RainWorldGame.Update -= GameUpdate;
        On.RainWorldGame.ShutDownProcess -= Shutdown;
        On.ArtificialIntelligence.DynamicRelationship_CreatureRepresentation_AbstractCreature -= DynamicRelationship;
        On.RelationshipTracker.DynamicRelationship.Update -= RelationshipUpdate;
        On.RelationshipTracker.SortCreatureIntoModule -= SortRelationship;
        if (FlyingSword.TargetOverride == (Func<Creature, Player, bool?>)SwordTarget)
            FlyingSword.TargetOverride = null;
        if (TargetInfectionPriority.SeverityLookup == (Func<AbstractCreature, int>)InfectionPriority)
            TargetInfectionPriority.SeverityLookup = null;
        FlyingSword.BeforeHit = null;
        FlyingSword.HitScope = null;
        ClearRings(null);
        foreach (Host host in hosts.Values) RestoreHost(host);
        hosts.Clear();
        deaths.Clear();
        settledDeaths = new ConditionalWeakTable<AbstractCreature, object>();
    }

    internal void SkillHit(Creature target, Player owner) => ExplicitSkillHit(target, owner);

    internal void ExplicitSkillHit(Creature target, Player owner) =>
        ApplyExplicitSkillHit(target, owner, forceHeavy: false);

    internal void ExplicitHeavySkillHit(Creature target, Player owner) =>
        ApplyExplicitSkillHit(target, owner, forceHeavy: true);

    private void ApplyExplicitSkillHit(Creature target, Player owner, bool forceHeavy)
    {
        if (target != null && IsProtectedFamiliar?.Invoke(target) != true &&
            PlagueRules.CanInfect(target is Player, target.dead) && !target.slatedForDeletetion &&
            isRadiance(owner) && target.room != null && owner.room?.game == target.room.game && SameLayer(target, owner))
        {
            if (skillHitContext != null && skillHitContext.Target == target && skillHitContext.Owner == owner)
            {
                if (skillHitContext.Registered) return;
                skillHitContext.Registered = true;
            }
            if (hosts.TryGetValue(target.abstractCreature, out Host existing))
            {
                UpdateHeavyTransition(existing, target, explicitHit: true);
            }
            else
            {
                Infect(target, owner.abstractCreature);
                if (forceHeavy && hosts.TryGetValue(target.abstractCreature, out Host infected))
                    UpdateHeavyTransition(infected, target, explicitHit: true);
            }
        }
    }

    internal bool IsHeavyInfected(Creature creature) => creature?.abstractCreature != null && Heavy(creature.abstractCreature);

    private bool Heavy(AbstractCreature creature) => creature != null &&
        hosts.TryGetValue(creature, out Host host) && host.State.Severity == PlagueState.InfectionSeverity.Heavy;

    // C consumes this immutable pre-event severity/multiplier snapshot for its recovery window.
    internal bool TryGetInfectionRewardSnapshot(AbstractCreature creature, out PlagueRewardSnapshot snapshot)
    {
        if (creature != null && hosts.TryGetValue(creature, out Host host))
        {
            snapshot = PlagueRewardRules.Snapshot(host.State.Severity);
            return true;
        }
        snapshot = PlagueRewardRules.Snapshot(PlagueState.InfectionSeverity.Light);
        return false;
    }

    private int InfectionPriority(AbstractCreature creature)
    {
        if (!TryGetInfectionRewardSnapshot(creature, out PlagueRewardSnapshot snapshot)) return 0;
        return snapshot.Severity == PlagueState.InfectionSeverity.Heavy ? 2 : 1;
    }

    private bool IsRadiance(AbstractCreature creature) =>
        creature?.realizedCreature is Player player ? isRadiance(player) :
        creature?.state is PlayerState state && state.slugcatCharacter.value == "Radiance";

    private bool IsProtectedFromHeavy(Creature creature) =>
        creature != null && ((creature is Player p && isRadiance(p)) || IsProtectedFamiliar?.Invoke(creature) == true);

    private bool IsProtectedFromHeavy(AbstractCreature creature) =>
        creature != null && (IsRadiance(creature)
            || IsProtectedFamiliarAbstract?.Invoke(creature) == true
            || (creature.realizedCreature != null && IsProtectedFamiliar?.Invoke(creature.realizedCreature) == true));

    private static bool SameLayer(PhysicalObject a, PhysicalObject b) => SameLayer(a.abstractPhysicalObject, b.abstractPhysicalObject);

    private static bool SameLayer(AbstractPhysicalObject a, AbstractPhysicalObject b) =>
        a.rippleLayer == b.rippleLayer || a.rippleBothSides || b.rippleBothSides;

    private bool Infect(Creature creature, AbstractCreature owner)
    {
        if (creature == null || IsProtectedFamiliar?.Invoke(creature) == true ||
            !PlagueRules.CanInfect(creature is Player, creature.dead) ||
            creature.slatedForDeletetion || creature.room == null || !creature.room.game.IsStorySession ||
            creature.bodyChunks == null || creature.bodyChunks.Length == 0 || hosts.ContainsKey(creature.abstractCreature)) return false;
        var host = new Host {
            Creature = creature.abstractCreature, Owner = owner, Game = creature.room.game,
            OriginallyAttackable = FlyingSword.IsAttackable(creature, owner),
            OriginalTemplate = creature.Template,
            InfectionTemplate = PlagueNativePolicy.CloneTemplate(creature.Template),
            HealthEndurance = PlagueHealthPolicy.CaptureStandardDamageEndurance(creature)
        };
        hosts.Add(creature.abstractCreature, host);
        creature.abstractCreature.creatureTemplate = host.InfectionTemplate;
        EnsureEyes(host, creature);
        UpdateHeavyTransition(host, creature);
        log?.Invoke($"Plague infected {creature.Template.type}.");
        return true;
    }

    // All promotions share native AI/protection activation and this host's one-time recovery.
    private void UpdateHeavyTransition(Host host, Creature creature, bool explicitHit = false)
    {
        if (creature == null || creature.dead || !host.Creature.state.alive) return;
        bool pendingDamage = host.DamageDepth > 0;
        for (SkillHitContext context = skillHitContext; context != null; context = context.Previous)
            if (context.Target == creature) { pendingDamage = true; break; }

        bool threshold = !pendingDamage && PlagueHealthPolicy.TryGetHealthFraction(creature, out double fraction)
            && fraction <= PlagueHealthPolicy.HeavyHealthFloor;
        if ((explicitHit || threshold) && host.State.TryUpgradeToHeavy()) ActivateHeavy(host, creature);
        if (!pendingDamage && host.State.TryStartHeavyWindow())
        {
            PlagueHealthPolicy.RestoreHeavyHealthFloor(creature);
            host.WindowStartedUpdate = updatingGame == host.Game ? updateSerial : -1;
        }
    }

    private void ActivateHeavy(Host host, Creature creature)
    {
        if (host.Eyes != null) host.Eyes.Heavy = true;
        if (creature is Spider spider && spider.centipede != null)
            RemoveHeavySpidersFromRadianceHunt(spider.centipede);
        if (creature is DaddyLongLegs daddy) PlagueNativePolicy.ClearDaddyCaptures(daddy, IsProtectedFromHeavy);
        if (creature is Leech leech) EnsureLeechSchool(host, leech);
        if (creature.grasps != null)
            for (int i = 0; i < creature.grasps.Length; i++)
                if (creature.grasps[i]?.grabbed is Creature grabbed && IsProtectedFromHeavy(grabbed)) creature.ReleaseGrasp(i);
        ArtificialIntelligence ai = creature.abstractCreature.abstractAI?.RealAI;
        if (ai?.relationshipTracker != null)
            foreach (RelationshipTracker.DynamicRelationship relation in new List<RelationshipTracker.DynamicRelationship>(ai.relationshipTracker.relationships))
                ApplyRelationship(relation);
    }

    private bool? SwordTarget(Creature creature, Player owner) =>
        hosts.TryGetValue(creature.abstractCreature, out Host host) && host.Owner == owner.abstractCreature
            ? host.OriginallyAttackable : (bool?)null;

    private static Creature DamageAttacker(BodyChunk source) => source?.owner switch
    {
        Weapon weapon => weapon.thrownBy,
        DartMaggot dart => dart.shotBy,
        Creature creature => creature,
        _ => null
    };

    internal bool BlocksDamage(Creature self, BodyChunk source, Creature.DamageType type)
    {
        if (!IsProtectedFromHeavy(self)) return false;
        return Heavy(DamageAttacker(source)?.abstractCreature) ||
            (source == null && type == Creature.DamageType.Electric && activeElectricHeavy);
    }

    // Keep this exact two-argument entry for the existing native-range harness and its health-window contract.
    private void ScopeNativeDamage(Creature creature, Action original)
    {
        if (creature?.abstractCreature == null || !hosts.TryGetValue(creature.abstractCreature, out Host host))
        {
            original();
            return;
        }
        host.DamageDepth++;
        bool completed = false;
        try { original(); completed = true; }
        finally
        {
            host.DamageDepth--;
            if (completed) UpdateHeavyTransition(host, creature);
        }
    }

    private void ScopeScaledNativeDamage(Creature target, BodyChunk source, Creature.DamageType type, float damage,
        Creature ownerOverride, object origin, Action<float> nativeCall)
    {
        Creature attacker = ownerOverride ?? DamageAttacker(source);
        bool electric = source == null && type == Creature.DamageType.Electric;
        bool heavyAttacker = Heavy(attacker?.abstractCreature);
        if (electric && ownerOverride == null)
        {
            attacker = activeElectricOwner;
            origin = activeElectricOrigin;
            heavyAttacker = activeElectricHeavy;
        }
        NativeDamageContext previous = activeNativeDamage;
        bool nestedSameHit = previous != null && ReferenceEquals(previous.Target, target) &&
            ReferenceEquals(previous.Source, source) &&
            ReferenceEquals(previous.Attacker, attacker) && ReferenceEquals(previous.Origin, origin);
        activeNativeDamage = new NativeDamageContext { Target = target, Source = source,
            Attacker = attacker, Origin = origin, Previous = previous };
        try
        {
            bool scale = damage > 0f && !nestedSameHit && !IsProtectedFromHeavy(target) && heavyAttacker;
            ScopeNativeDamage(target, () => nativeCall(scale ? damage * 1.5f : damage));
        }
        finally { activeNativeDamage = previous; }
    }
    private void Violence(On.Creature.orig_Violence orig, Creature self, BodyChunk source, Vector2? momentum,
        BodyChunk hitChunk, PhysicalObject.Appendage.Pos appendage, Creature.DamageType type, float damage, float stun)
    {
        if (BlocksDamage(self, source, type)) return;
        Creature attacker = DamageAttacker(source);
        SkillHitContext context = skillHitContext;
        // Only an explicitly scoped skill can register here; ordinary weapon/contact damage is native.
        if (context != null && context.Target == self && context.Owner == attacker && !context.Registered && damage > 0f)
            SkillHit(self, context.Owner);
        ScopeScaledNativeDamage(self, source, type, damage, null, null,
            scaledDamage => orig(self, source, momentum, hitChunk, appendage, type, scaledDamage, stun));
    }
    private void ShockCreated(On.UnderwaterShock.orig_ctor_Room_PhysicalObject_Vector2_int_float_float_PhysicalObject_Color orig,
        UnderwaterShock self, Room room, PhysicalObject exempt, Vector2 pos, int lifeTime, float radius,
        float damage, PhysicalObject owner, Color color)
    {
        orig(self, room, exempt, pos, lifeTime, radius, damage, owner, color);
        // Keep both the real source and the Heavy-at-emission snapshot for this effect's lifetime.
        if (owner is Creature creature && Heavy(creature.abstractCreature) && !infectedShocks.TryGetValue(self, out _))
            infectedShocks.Add(self, new ShockAttribution { Owner = creature, HeavyAtCreation = true });
    }

    private void ShockUpdate(On.UnderwaterShock.orig_Update orig, UnderwaterShock self, bool eu)
    {
        if (!infectedShocks.TryGetValue(self, out ShockAttribution attribution) &&
            self.poTagHolder is Creature tagHolder && Heavy(tagHolder.abstractCreature))
        {
            attribution = new ShockAttribution { Owner = tagHolder, HeavyAtCreation = true };
            infectedShocks.Add(self, attribution);
        }
        Creature previousOwner = activeElectricOwner;
        object previousOrigin = activeElectricOrigin;
        bool previousHeavy = activeElectricHeavy;
        activeElectricOwner = attribution?.Owner;
        activeElectricOrigin = attribution == null ? null : self;
        activeElectricHeavy = attribution?.HeavyAtCreation == true;
        // Do not infer attribution from killTagHolder; it may refer to unrelated earlier damage.
        try { orig(self, eu); }
        finally
        {
            activeElectricOwner = previousOwner;
            activeElectricOrigin = previousOrigin;
            activeElectricHeavy = previousHeavy;
        }
    }
    private void Die(On.Creature.orig_Die orig, Creature self)
    {
        // Freeze owner, severity and H before native death processing can alter the template/state.
        Host host = self?.abstractCreature != null && hosts.TryGetValue(self.abstractCreature, out Host found)
            ? found : null;
        AbstractCreature owner = host?.Owner ?? self?.killTag;
        PlagueRewardSnapshot rewardSnapshot = host != null
            ? PlagueRewardRules.Snapshot(host.State.Severity)
            : PlagueRewardRules.Snapshot(PlagueState.InfectionSeverity.Light);
        double endurance = host?.HealthEndurance ?? PlagueHealthPolicy.CaptureStandardDamageEndurance(self);

        orig(self);
        if (self.dead) QueueDeath(self, host, owner, rewardSnapshot, endurance);
    }

    private bool Grab(On.Creature.orig_Grab orig, Creature self, PhysicalObject obj, int grasp, int chunk,
        Creature.Grasp.Shareability shareability, float dominance, bool overrideEqual, bool pacifying)
    {
        if (Heavy(self.abstractCreature) && obj is Creature target && IsProtectedFromHeavy(target)) return false;
        return orig(self, obj, grasp, chunk, shareability, dominance, overrideEqual, pacifying);
    }

    internal void PlayerTick(Player player, bool meditating, bool active)
    {
        UpdateAuraRing(player, meditating && active);
        AuraClock clock = auras.GetValue(player.abstractCreature, _ => new AuraClock());
        if (!active) return;
        if (clock.Remaining > 0) clock.Remaining--;
        if (!meditating || clock.Remaining > 0) return;
        clock.Remaining = 20;
        Room room = player.room;
        float radius = MeditationRadiusFor?.Invoke(player) ?? MeditationRadius;
        Vector2 center = player.mainBodyChunk.pos;
        foreach (AbstractCreature abs in new List<AbstractCreature>(room.abstractRoom.creatures))
        {
            Creature creature = abs.realizedCreature;
            if (!InInfectionRange(creature, room, player.abstractCreature, center, radius)) continue;
            Infect(creature, player.abstractCreature);
            // Infection travels through terrain; physical repulsion still requires a clear path.
            if ((creature.mainBodyChunk.pos - center).sqrMagnitude > RepulsionRadius * RepulsionRadius) continue;
            if (!FlyingSword.ClearPath(room, center, creature.mainBodyChunk.pos)) continue;
            foreach (BodyChunk body in creature.bodyChunks)
            {
                Vector2 away = body.pos - center;
                body.vel += (away.sqrMagnitude < 0.01f ? Vector2.up : away.normalized) * 4f;
            }
            creature.Stun(8);
        }
    }

    // Called only on the successful false-to-true meditation edge. This is deliberately
    // independent of aura radius, camera visibility, terrain occlusion, and pulse cadence.
    internal void MeditationScream(Player player)
    {
        Room room = player?.room;
        if (room == null || room.game == null || player.dead || !room.game.IsStorySession) return;
        foreach (AbstractCreature abs in new List<AbstractCreature>(room.abstractRoom.creatures))
        {
            Creature creature = abs?.realizedCreature;
            if (creature == null || creature.room != room || creature is Player || creature.dead ||
                IsProtectedFamiliar?.Invoke(creature) == true ||
                creature.slatedForDeletetion || !PlagueRules.CanInfect(creature is Player, creature.dead) ||
                !SameLayer(player, creature)) continue;
            Infect(creature, player.abstractCreature);
        }
        TrackRing(new MeditationScreamRing(player.mainBodyChunk.pos, ringArt), room);
    }

    private static bool InInfectionRange(Creature creature, Room room, AbstractCreature source, Vector2 center, float radius)
    {
        if (creature == null || IsProtectedFamiliar?.Invoke(creature) == true ||
            !PlagueRules.CanInfect(creature is Player, creature.dead) ||
            creature.room != room || creature.slatedForDeletetion || creature.bodyChunks == null ||
            creature.bodyChunks.Length == 0 || !SameLayer(source, creature.abstractCreature)) return false;
        float radiusSquared = radius * radius;
        foreach (BodyChunk chunk in creature.bodyChunks)
            if ((chunk.pos - center).sqrMagnitude <= radiusSquared) return true;
        // The Leviathan's visible tail extends far beyond its last physical body chunk.
        // Only its native tail is included, not fins or arbitrary cosmetic attachments.
        if (creature is BigEel && creature.graphicsModule is BigEelGraphics graphics && graphics.tail != null)
            foreach (TailSegment segment in graphics.tail)
                if ((segment.pos - center).sqrMagnitude <= radiusSquared) return true;
        return false;
    }

    private void UpdateAuraRing(Player player, bool meditating)
    {
        auraRings.TryGetValue(player, out PlagueRing ring);
        if (ring != null && (ring.slatedForDeletetion || ring.room != player.room || !meditating || player.dead))
        {
            ring.Destroy();
            auraRings.Remove(player);
            rangeRings.Remove(ring);
            ring = null;
        }
        if (ring != null && meditating)
            ring.SetRadius(MeditationRadiusFor?.Invoke(player) ?? MeditationRadius);
        if (!meditating || player.dead || player.room == null || ring != null) return;
        float radius = MeditationRadiusFor?.Invoke(player) ?? MeditationRadius;
        ring = new PlagueRing(player, radius, ringArt);
        TrackRing(ring, player.room);
        auraRings.Add(player, ring);
    }

    internal void UpdateMeditationRadius(Player player)
    {
        if (player == null || !auraRings.TryGetValue(player, out PlagueRing ring)) return;
        ring.SetRadius(MeditationRadiusFor?.Invoke(player) ?? MeditationRadius);
    }

    private void TrackRing(PlagueRing ring, Room room)
    {
        room.AddObject(ring);
        rangeRings.Add(ring, room.game);
    }

    private void ClearRings(RainWorldGame game)
    {
        // A native room removal clears ring.room; ownership must survive that removal.
        foreach (Player player in new List<Player>(auraRings.Keys))
            if (game == null || rangeRings[auraRings[player]] == game) auraRings.Remove(player);
        foreach (PlagueRing ring in new List<PlagueRing>(rangeRings.Keys))
            if (game == null || rangeRings[ring] == game)
            {
                ring.Destroy();
                rangeRings.Remove(ring);
            }
    }

    private void PruneRings()
    {
        foreach (Player player in new List<Player>(auraRings.Keys))
            if (auraRings[player].slatedForDeletetion) auraRings.Remove(player);
        foreach (PlagueRing ring in new List<PlagueRing>(rangeRings.Keys))
            if (ring.slatedForDeletetion) rangeRings.Remove(ring);
    }

    private void EnsureLeechSchool(Host host, Leech leech)
    {
        if (host.LeechSchool == null) host.LeechSchool = new Leech.LeechSchool();
        if (leech.school != host.LeechSchool)
        {
            leech.school?.RemoveLeech(leech);
            leech.school = host.LeechSchool;
            leech.school.AddLeech(leech);
        }
        if (leech.huntPrey is Creature prey && IsProtectedFromHeavy(prey)) leech.huntPrey = null;
        for (int i = leech.school.prey.Count - 1; i >= 0; i--)
            if (leech.school.prey[i].creature is Creature c && IsProtectedFromHeavy(c)) leech.school.prey.RemoveAt(i);
    }

    // GetFrameSpeed is the final scalar consumed by FollowConnection's body-chunk pushes.
    private float LizardGetFrameSpeed(On.Lizard.orig_GetFrameSpeed orig, Lizard self, float runSpeed)
    {
        float speed = orig(self, runSpeed);
        return Heavy(self.abstractCreature) && speed > 0f ? speed * 1.3f : speed;
    }

    private static readonly FieldInfo MovementAnimationParent = typeof(Lizard.MovementAnimation).GetField("parent", BindingFlags.Instance | BindingFlags.NonPublic);

    private void LizardMovementAnimationUpdate(On.Lizard.MovementAnimation.orig_Update orig,
        Lizard.MovementAnimation self, float speedFac)
    {
        var parent = (Lizard)MovementAnimationParent.GetValue(self);
        orig(self, Heavy(parent?.abstractCreature) && speedFac > 0f ? speedFac * 1.3f : speedFac);
    }
    // Scale only the velocity increments produced by this active BigSpider steering call.
    private void SpiderMoveTowards(On.BigSpider.orig_MoveTowards orig, BigSpider self, Vector2 destination)
    {
        if (!Heavy(self.abstractCreature))
        {
            orig(self, destination);
            return;
        }
        BodyChunk main = self.mainBodyChunk;
        BodyChunk secondary = self.bodyChunks != null && self.bodyChunks.Length > 1 ? self.bodyChunks[1] : null;
        Vector2 mainBefore = main?.vel ?? Vector2.zero;
        Vector2 secondaryBefore = secondary?.vel ?? Vector2.zero;
        orig(self, destination);
        // Scale only the velocity increment produced by this active AI call. Existing momentum,
        // gravity, friction, collisions, and the persistent native runSpeed remain unchanged.
        if (main != null) main.vel = mainBefore + (main.vel - mainBefore) * 1.3f;
        if (secondary != null) secondary.vel = secondaryBefore + (secondary.vel - secondaryBefore) * 1.3f;
    }
    private bool SpiderConsiderPrey(On.Spider.orig_ConsiderPrey orig, Spider self, Creature other)
    {
        if (Heavy(self.abstractCreature) && other != null && IsProtectedFromHeavy(other)) return false;
        return orig(self, other);
    }

    private void RemoveHeavySpidersFromRadianceHunt(Spider.Centipede group)
    {
        if (group.prey == null || !IsProtectedFromHeavy(group.prey)) return;
        // Preserve the shared prey for healthy members. Tighten runs before native body
        // pruning, so remove the detached spider's body part before the next group update.
        foreach (Spider spider in new List<Spider>(group.spiders))
            if (Heavy(spider.abstractCreature))
            {
                group.AbandonSpider(spider);
                group.body.RemoveAll(part => part.spider == spider);
            }
    }

    private void SpiderCentipedeUpdate(On.Spider.Centipede.orig_Update orig, Spider.Centipede self, bool eu)
    {
        RemoveHeavySpidersFromRadianceHunt(self);
        orig(self, eu);
        // A healthy leader may have selected Radiance during the native group update.
        RemoveHeavySpidersFromRadianceHunt(self);
    }

    private void LeechUpdate(On.Leech.orig_Update orig, Leech self, bool eu)
    {
        if (hosts.TryGetValue(self.abstractCreature, out Host host) && Heavy(self.abstractCreature))
            EnsureLeechSchool(host, self);
        orig(self, eu);
    }

    private void LeechConsider(On.Leech.orig_ConsiderOtherCreature orig, Leech self, Creature other)
    {
        if (Heavy(self.abstractCreature))
        {
            // A private school must not merge with healthy schools or acquire Radiance as prey.
            if (other is Leech || (other != null && IsProtectedFromHeavy(other))) return;
        }
        else if (other is Leech && Heavy(other.abstractCreature)) return;
        orig(self, other);
    }

    private bool EelBiteArea(On.BigEel.orig_InBiteArea orig, BigEel self, Vector2 pos, float margin) =>
        Heavy(self.abstractCreature) && PlagueNativePolicy.ProtectedBitePoint(self, pos, margin, IsProtectedFromHeavy)
            ? false : orig(self, pos, margin);

    private void DaddyCollide(On.DaddyLongLegs.orig_Collide orig, DaddyLongLegs self, PhysicalObject other, int mine, int theirs)
    {
        if (Heavy(self.abstractCreature) && other is Creature target && IsProtectedFromHeavy(target)) return;
        orig(self, other, mine, theirs);
    }

    private void DaddyEat(On.DaddyLongLegs.orig_Eat orig, DaddyLongLegs self, bool eu)
    {
        if (Heavy(self.abstractCreature)) PlagueNativePolicy.ClearDaddyCaptures(self, IsProtectedFromHeavy);
        orig(self, eu);
    }

    private CreatureTemplate.Relationship BoostHostility(ArtificialIntelligence ai, CreatureTemplate.Relationship native)
    {
        if (ai != null && Heavy(ai.creature) &&
            (native.type == CreatureTemplate.Relationship.Type.Eats || native.type == CreatureTemplate.Relationship.Type.Attacks))
            return new CreatureTemplate.Relationship(native.type, Mathf.Min(1f, native.intensity * 1.1f));
        return native;
    }

    private CreatureTemplate.Relationship StaticRelationship(On.ArtificialIntelligence.orig_StaticRelationship orig,
        ArtificialIntelligence self, AbstractCreature other) => RageRelationship(self, other) ?? BoostHostility(self, orig(self, other));

    private CreatureTemplate.Relationship? RageRelationship(ArtificialIntelligence ai, AbstractCreature other)
    {
        if (ai == null || !Heavy(ai.creature) || other == null || !IsProtectedFromHeavy(other)) return null;
        return new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Ignores, 0f);
    }

    private CreatureTemplate.Relationship DynamicRelationship(
        On.ArtificialIntelligence.orig_DynamicRelationship_CreatureRepresentation_AbstractCreature orig,
        ArtificialIntelligence self, Tracker.CreatureRepresentation rep, AbstractCreature other)
    {
        CreatureTemplate.Relationship? replacement = RageRelationship(self, other ?? rep?.representedCreature);
        return replacement ?? orig(self, rep, other);
    }

    private void SortRelationship(On.RelationshipTracker.orig_SortCreatureIntoModule orig,
        RelationshipTracker self, RelationshipTracker.DynamicRelationship relation, CreatureTemplate.Relationship next)
    {
        orig(self, relation, RageRelationship(self.AI, relation.trackerRep.representedCreature) ?? next);
    }

    private void RelationshipUpdate(On.RelationshipTracker.DynamicRelationship.orig_Update orig,
        RelationshipTracker.DynamicRelationship self)
    {
        // Native species code still updates alive/grasp/visibility state; overwrite only relationship policy.
        orig(self);
        ApplyRelationship(self);
    }

    private void ApplyRelationship(RelationshipTracker.DynamicRelationship relation)
    {
        CreatureTemplate.Relationship? replacement = RageRelationship(relation.rt.AI, relation.trackerRep.representedCreature);
        if (!replacement.HasValue) return;
        relation.rt.SortCreatureIntoModule(relation, replacement.Value);
        relation.currentRelationship = replacement.Value;
        if (relation.state is ScavengerAI.ScavengerTrackState scavenger)
            scavenger.taggedViolenceType = replacement.Value.intensity > 0
                ? ScavengerAI.ViolenceType.Lethal : ScavengerAI.ViolenceType.None;
        relation.trackerRep.priority = replacement.Value.intensity * relation.trackedByModuleWeigth;
    }

    private void EnsureEyes(Host host, Creature creature)
    {
        if (host.Eyes == null || host.Eyes.slatedForDeletetion || host.Eyes.room != creature.room)
        {
            host.Eyes?.Destroy();
            host.Eyes = new PlagueEyes(creature);
            host.Eyes.Heavy = host.State.Severity == PlagueState.InfectionSeverity.Heavy;
            creature.room.AddObject(host.Eyes);
        }
    }

    private void GameUpdate(On.RainWorldGame.orig_Update orig, RainWorldGame self)
    {
        RainWorldGame previous = updatingGame;
        updatingGame = self;
        updateSerial++;
        try
        {
            orig(self);
            PruneRings();
            if (SwordMath.IsSimulationPaused(self.pauseMenu != null, self.pauseUpdate, self.GamePaused)) return;

            // Infection hosts exist only in story sessions; direct kill rewards also work in Arena.
            if (self.IsStorySession)
            {
                stepHosts.Clear();
                foreach (Host host in hosts.Values) if (host.Game == self) stepHosts.Add(host);
                foreach (Host host in stepHosts)
                {
                    Creature creature = host.Creature.realizedCreature;
                    bool activeRoom = creature?.room != null && creature.room.world.activeRooms.Contains(creature.room);
                    if (!host.Creature.state.alive || (creature?.dead ?? false)) { QueueDeath(host, creature); continue; }
                    if (creature == null || !activeRoom || creature.slatedForDeletetion)
                    {
                        host.Eyes?.Destroy();
                        host.Eyes = null;
                        host.LeechSchool = null;
                        continue;
                    }
                    EnsureEyes(host, creature);
                    UpdateHeavyTransition(host, creature);
                    if (host.State.HeavyWindowRemaining > 0m && host.WindowStartedUpdate == updateSerial) continue;
                    int pulses = host.State.Advance(1d / 40d, true, true, out int protectedFaithTicks);
                    if (protectedFaithTicks > 0)
                    {
                        var snapshot = PlagueRewardRules.Snapshot(host.State.Severity);
                        GiveFaith(host.Owner, protectedFaithTicks * PlagueRewardRules.Apply(pulseFaith, snapshot),
                            creature.room, creature.mainBodyChunk.pos, 2);
                    }
                    for (int i = 0; i < pulses && !creature.dead; i++) DamagePulse(host, creature);
                }
            }

            int pending = deaths.Count;
            for (int i = 0; i < pending; i++)
            {
                Death death = deaths.Dequeue();
                if (death.Game != self) { deaths.Enqueue(death); continue; }
                ProcessDeath(death);
            }
        }
        finally { updatingGame = previous; }
    }

    private void DamagePulse(Host host, Creature creature)
    {
        if (damagePerSecond <= 0f || host.State.HeavyWindowRemaining > 0m) return;
        // Snapshot before Violence: a severity change during the native hit belongs to the next pulse.
        PlagueRewardSnapshot rewardSnapshot = PlagueRewardRules.Snapshot(host.State.Severity);
        HealthState health = creature.abstractCreature.state as HealthState;
        float before = health?.health ?? 0f;
        float rate = damagePerSecond * host.State.DamageMultiplier * (OwnerDamageMultiplier?.Invoke(host.Owner?.realizedCreature as Player) ?? 1f);
        if (rate <= 0f) return;
        float damage = health == null ? (float)host.State.AccumulateStatelessDamage(rate) : rate;
        creature.SetKillTag(host.Owner);
        BodyChunk victim = creature.bodyChunks.Length > 1 ? creature.bodyChunks[1] : creature.mainBodyChunk;
        // Infection is internal damage; the owner's current ripple layer must not reject an existing DOT.
        // SetKillTag above retains credit without supplying a physical cross-layer attacker.
        bool damaged;
        float after;
        host.DamageDepth++;
        try
        {
            creature.Violence(null, null, victim, null, Creature.DamageType.Blunt, damage, 0f);
            after = health?.health ?? 0f;
            damaged = health == null || after < before;
        }
        finally { host.DamageDepth--; }
        // Measure real damage before C's recovery can raise health above the pre-pulse value.
        UpdateHeavyTransition(host, creature);
        if (damaged)
        {
            GiveFaith(host.Owner, PlagueRewardRules.Apply(pulseFaith, rewardSnapshot),
                creature.room, creature.mainBodyChunk.pos, 2);
            if (!host.ReportedDamage)
            {
                log?.Invoke($"Plague DOT confirmed {creature.Template.type}: {(health == null ? "poison load" : before.ToString("F3") + " -> " + after.ToString("F3"))}.");
                host.ReportedDamage = true;
            }
        }
        if (creature.dead) QueueDeath(creature);
    }

    private bool TryMarkDeath(AbstractCreature creature)
    {
        if (creature == null || settledDeaths.TryGetValue(creature, out _)) return false;
        settledDeaths.Add(creature, new object());
        return true;
    }

    private void QueueDeath(Creature creature)
    {
        if (creature == null || creature.abstractCreature == null) return;
        if (hosts.TryGetValue(creature.abstractCreature, out Host host))
        {
            QueueDeath(host, creature);
            return;
        }
        AbstractCreature owner = creature.killTag;
        QueueDeath(creature, null, owner,
            PlagueRewardRules.Snapshot(PlagueState.InfectionSeverity.Light),
            PlagueHealthPolicy.CaptureStandardDamageEndurance(creature));
    }

    private void QueueDeath(Host host, Creature creature)
    {
        if (host == null) return;
        QueueDeath(creature, host, host.Owner,
            PlagueRewardRules.Snapshot(host.State.Severity), host.HealthEndurance);
    }

    private void QueueDeath(Creature creature, Host host, AbstractCreature owner,
        PlagueRewardSnapshot rewardSnapshot, double endurance)
    {
        AbstractCreature target = creature?.abstractCreature ?? host?.Creature;
        if (target == null) return;
        if (host != null && !host.State.TryHandleDeath()) return;

        bool activeRoom = creature?.room != null && creature.room.world.activeRooms.Contains(creature.room);
        if (!PlagueRules.CanSettleDeath(creature != null, activeRoom))
        {
            TryMarkDeath(target);
            if (host != null)
            {
                RestoreHost(host);
                hosts.Remove(host.Creature);
            }
            return;
        }

        // Every confirmed death is marked, including natural/non-Radiance deaths, so a later
        // duplicate Die callback cannot turn a non-rewarding death into a reward.
        // Infected targets keep their first infection owner; uninfected targets use only
        // the native killTag captured before Die. Nearby Radiance players receive nothing.
        if (host == null && !IsRadiance(owner))
        {
            TryMarkDeath(target);
            return;
        }
        if (!TryMarkDeath(target)) return;

        double reward = IsRadiance(owner)
            ? PlagueRewardRules.Apply(
                PlagueRewardRules.BaseDeathReward(endurance, deathRewardCoefficient, deathRewardCap),
                rewardSnapshot)
            : 0d;

        deaths.Enqueue(new Death {
            Host = host,
            Target = target,
            Owner = owner,
            Game = host?.Game ?? creature.room.game,
            Room = creature.room,
            Pos = creature.mainBodyChunk.pos,
            HealthEndurance = endurance,
            RewardSnapshot = rewardSnapshot,
            Reward = reward
        });
    }

    private void ProcessDeath(Death death)
    {
        Host host = death.Host;
        if (death.Reward > 0d)
            GiveFaith(death.Owner, death.Reward, death.Room, death.Pos, 7);

        if (host == null)
        {
            log?.Invoke($"Radiance kill reward: {death.Target.creatureTemplate.type} ({death.Reward:F2}).");
            return;
        }

        if (death.Room != null && death.RewardSnapshot.Severity == PlagueState.InfectionSeverity.Heavy)
        {
            EmitBurst(death);
            SpreadInfection(death);
        }
        RestoreHost(host);
        hosts.Remove(host.Creature);
        log?.Invoke($"Plague death reward: {host.Creature.creatureTemplate.type} ({death.Reward:F2}).");
    }

    private void EmitBurst(Death death)
    {
        TrackRing(new PlagueBurst(death.Pos, burstRadius, ringArt), death.Room);
        for (int i = 0; i < 14; i++)
            death.Room.AddObject(new Spark(death.Pos, Custom.RNV() * UnityEngine.Random.Range(2f, 8f), PlagueEyes.Orange, null, 12, 30));
    }

    private void SpreadInfection(Death death)
    {
        foreach (AbstractCreature abs in new List<AbstractCreature>(death.Room.abstractRoom.creatures))
        {
            Creature other = abs.realizedCreature;
            if (!InInfectionRange(other, death.Room, death.Host.Creature, death.Pos, burstRadius)) continue;
            Infect(other, death.Host.Owner);
        }
    }

    private void GiveFaith(AbstractCreature owner, double amount, Room room, Vector2 origin, int motes)
    {
        if (amount <= 0d || owner?.realizedCreature is not Player player || player.dead || !isRadiance(player)) return;
        recover(player, amount);
        if (!PlagueRules.ShowMotes(!player.dead, room != null && player.room == room)) return;
        for (int i = 0; i < motes; i++) room.AddObject(new FaithMote(origin, player));
    }

    private static void RestoreHost(Host host)
    {
        host.Eyes?.Destroy();
        host.Eyes = null;
        if (host.Creature.creatureTemplate == host.InfectionTemplate)
            host.Creature.creatureTemplate = host.OriginalTemplate;
        if (host.Creature.realizedCreature is Leech leech && leech.school == host.LeechSchool)
        {
            leech.school.prey.Clear();
            leech.huntPrey = null;
        }
        host.LeechSchool = null;
    }

    private void Shutdown(On.RainWorldGame.orig_ShutDownProcess orig, RainWorldGame self)
    {
        ClearRings(self);
        foreach (Host host in new List<Host>(hosts.Values))
            if (host.Game == self) { RestoreHost(host); hosts.Remove(host.Creature); }
        int pending = deaths.Count;
        for (int i = 0; i < pending; i++) { Death death = deaths.Dequeue(); if (death.Game != self) deaths.Enqueue(death); }
        orig(self);
    }
}
