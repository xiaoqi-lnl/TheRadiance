using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using RWCustom;
using UnityEngine;

namespace TheRadiance;

internal sealed class PlagueSystem
{
    internal const float MeditationRadius = 85f;
    private sealed class Host
    {
        internal AbstractCreature Creature, Owner;
        internal RainWorldGame Game;
        internal readonly PlagueState State = new();
        internal bool OriginallyAttackable;
        internal PlagueEyes Eyes;
        internal CreatureTemplate OriginalTemplate, InfectionTemplate;
        internal Leech.LeechSchool LeechSchool;
        internal int Scan;
        internal bool ReportedDamage;
    }

    private sealed class Death
    {
        internal Host Host;
        internal Room Room;
        internal Vector2 Pos;
    }

    private sealed class AuraClock { internal int Remaining; }
    private readonly Dictionary<AbstractCreature, Host> hosts = new();
    private readonly Queue<Death> deaths = new();
    private readonly ConditionalWeakTable<AbstractCreature, AuraClock> auras = new();
    private readonly Dictionary<Player, PlagueRing> auraRings = new();
    private readonly Dictionary<PlagueRing, RainWorldGame> rangeRings = new();
    private readonly ConditionalWeakTable<UnderwaterShock, object> infectedShocks = new();
    private bool infectedShockUpdate;
    private readonly List<Host> stepHosts = new();
    private readonly Func<Player, bool> isRadiance;
    private readonly Func<Player, double, double> recover;
    private readonly Action<string> log;
    private readonly float damagePerSecond, burstRadius;
    private readonly double pulseFaith, deathFaith;
    private PlagueRingArt ringArt;

    internal void ConfigureRingArt(PlagueRingArt art) => ringArt = art;

    internal PlagueSystem(Func<Player, bool> isRadiance, Func<Player, double, double> recover,
        float damagePerSecond, double pulseFaith, double deathFaith, float burstRadius, Action<string> log)
    {
        this.isRadiance = isRadiance;
        this.recover = recover;
        this.damagePerSecond = damagePerSecond;
        this.pulseFaith = pulseFaith;
        this.deathFaith = deathFaith;
        this.burstRadius = burstRadius;
        this.log = log;
    }

    internal void Attach()
    {
        On.Creature.Violence += Violence;
        On.UnderwaterShock.ctor_Room_PhysicalObject_Vector2_int_float_float_PhysicalObject_Color += ShockCreated;
        On.UnderwaterShock.Update += ShockUpdate;
        On.Creature.Die += Die;
        On.Creature.Grab += Grab;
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
        FlyingSword.BeforeHit = SkillHit;
    }

    internal void Detach()
    {
        On.Creature.Violence -= Violence;
        On.UnderwaterShock.ctor_Room_PhysicalObject_Vector2_int_float_float_PhysicalObject_Color -= ShockCreated;
        On.UnderwaterShock.Update -= ShockUpdate;
        On.Creature.Die -= Die;
        On.Creature.Grab -= Grab;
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
        FlyingSword.TargetOverride = null;
        FlyingSword.BeforeHit = null;
        ClearRings(null);
        foreach (Host host in hosts.Values) RestoreHost(host);
        hosts.Clear();
        deaths.Clear();
    }

    private void SkillHit(Creature target, Player owner)
    {
        if (isRadiance(owner) && target.room != null && owner.room?.game == target.room.game && SameLayer(target, owner))
            Infect(target, owner.abstractCreature);
    }

    internal void BeforeSkillHit(Creature target, Player owner) => SkillHit(target, owner);

    private bool Infected(AbstractCreature creature) => creature != null && hosts.ContainsKey(creature);

    private bool IsRadiance(AbstractCreature creature) =>
        creature?.realizedCreature is Player player ? isRadiance(player) :
        creature?.state is PlayerState state && state.slugcatCharacter.value == "Radiance";

    private static bool SameLayer(PhysicalObject a, PhysicalObject b) => SameLayer(a.abstractPhysicalObject, b.abstractPhysicalObject);

    private static bool SameLayer(AbstractPhysicalObject a, AbstractPhysicalObject b) =>
        a.rippleLayer == b.rippleLayer || a.rippleBothSides || b.rippleBothSides;

    private bool Infect(Creature creature, AbstractCreature owner)
    {
        if (creature == null || !PlagueRules.CanInfect(creature is Player, creature.dead) ||
            creature.slatedForDeletetion || creature.room == null || !creature.room.game.IsStorySession ||
            creature.bodyChunks == null || creature.bodyChunks.Length == 0 || hosts.ContainsKey(creature.abstractCreature)) return false;
        var host = new Host {
            Creature = creature.abstractCreature, Owner = owner, Game = creature.room.game,
            OriginallyAttackable = FlyingSword.IsAttackable(creature, owner),
            OriginalTemplate = creature.Template,
            InfectionTemplate = PlagueNativePolicy.CloneTemplate(creature.Template)
        };
        hosts.Add(creature.abstractCreature, host);
        creature.abstractCreature.creatureTemplate = host.InfectionTemplate;
        if (creature is DaddyLongLegs daddy) PlagueNativePolicy.ClearDaddyCaptures(daddy, isRadiance);
        if (creature is Leech leech) EnsureLeechSchool(host, leech);
        EnsureEyes(host, creature);
        if (creature.grasps != null)
            for (int i = 0; i < creature.grasps.Length; i++)
                if (creature.grasps[i]?.grabbed is Player player && isRadiance(player)) creature.ReleaseGrasp(i);
        ArtificialIntelligence ai = creature.abstractCreature.abstractAI?.RealAI;
        if (ai?.relationshipTracker != null)
            foreach (RelationshipTracker.DynamicRelationship relation in new List<RelationshipTracker.DynamicRelationship>(ai.relationshipTracker.relationships))
                ApplyRelationship(relation);
        log?.Invoke($"Plague infected {creature.Template.type}.");
        return true;
    }

    private bool? SwordTarget(Creature creature, Player owner) =>
        hosts.TryGetValue(creature.abstractCreature, out Host host) && host.Owner == owner.abstractCreature
            ? host.OriginallyAttackable : (bool?)null;

    private static Creature DamageAttacker(BodyChunk source) =>
        source?.owner is Weapon weapon ? weapon.thrownBy : source?.owner as Creature;

    internal bool BlocksDamage(Creature self, BodyChunk source, Creature.DamageType type)
    {
        if (self is not Player target || !isRadiance(target)) return false;
        return Infected(DamageAttacker(source)?.abstractCreature) ||
            (source == null && type == Creature.DamageType.Electric && infectedShockUpdate);
    }

    private void Violence(On.Creature.orig_Violence orig, Creature self, BodyChunk source, Vector2? momentum,
        BodyChunk hitChunk, PhysicalObject.Appendage.Pos appendage, Creature.DamageType type, float damage, float stun)
    {
        if (BlocksDamage(self, source, type)) return;
        Creature attacker = DamageAttacker(source);
        // Register BEFORE native damage/Die: even a ten-damage killing sword must spread the plague.
        if (attacker is Player owner && isRadiance(owner) && damage > 0f && self.room != null &&
            owner.room != null && owner.room.game == self.room.game && SameLayer(self, owner))
            Infect(self, owner.abstractCreature);
        orig(self, source, momentum, hitChunk, appendage, type, damage, stun);
    }

    private void ShockCreated(On.UnderwaterShock.orig_ctor_Room_PhysicalObject_Vector2_int_float_float_PhysicalObject_Color orig,
        UnderwaterShock self, Room room, PhysicalObject exempt, Vector2 pos, int lifeTime, float radius,
        float damage, PhysicalObject owner, Color color)
    {
        orig(self, room, exempt, pos, lifeTime, radius, damage, owner, color);
        // Keep attribution for the effect's lifetime, even if its host dies before the first update.
        if (owner is Creature creature && Infected(creature.abstractCreature))
            infectedShocks.GetValue(self, _ => new object());
    }

    private void ShockUpdate(On.UnderwaterShock.orig_Update orig, UnderwaterShock self, bool eu)
    {
        if (Infected((self.poTagHolder as Creature)?.abstractCreature) || Infected(self.killTagHolder?.abstractCreature))
            infectedShocks.GetValue(self, _ => new object());
        bool previous = infectedShockUpdate;
        infectedShockUpdate = infectedShocks.TryGetValue(self, out _);
        // Native UnderwaterShock uses Violence(null, ..., Electric). Scope this exception to its update.
        try { orig(self, eu); }
        finally { infectedShockUpdate = previous; }
    }

    private void Die(On.Creature.orig_Die orig, Creature self)
    {
        orig(self);
        if (self.dead) QueueDeath(self);
    }

    private bool Grab(On.Creature.orig_Grab orig, Creature self, PhysicalObject obj, int grasp, int chunk,
        Creature.Grasp.Shareability shareability, float dominance, bool overrideEqual, bool pacifying)
    {
        if (Infected(self.abstractCreature) && obj is Player player && isRadiance(player)) return false;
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
        Vector2 center = player.mainBodyChunk.pos;
        foreach (AbstractCreature abs in new List<AbstractCreature>(room.abstractRoom.creatures))
        {
            Creature creature = abs.realizedCreature;
            if (!InInfectionRange(creature, room, player.abstractCreature, center, MeditationRadius)) continue;
            Infect(creature, player.abstractCreature);
            // Infection travels through terrain; physical repulsion still requires a clear path.
            if (!FlyingSword.ClearPath(room, center, creature.mainBodyChunk.pos)) continue;
            foreach (BodyChunk body in creature.bodyChunks)
            {
                Vector2 away = body.pos - center;
                body.vel += (away.sqrMagnitude < 0.01f ? Vector2.up : away.normalized) * 4f;
            }
            creature.Stun(8);
        }
    }

    private static bool InInfectionRange(Creature creature, Room room, AbstractCreature source, Vector2 center, float radius) =>
        creature != null && PlagueRules.CanInfect(creature is Player, creature.dead) &&
        creature.room == room && !creature.slatedForDeletetion && creature.bodyChunks != null &&
        creature.bodyChunks.Length > 0 && SameLayer(source, creature.abstractCreature) &&
        (creature.mainBodyChunk.pos - center).sqrMagnitude <= radius * radius;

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
        if (!meditating || player.dead || player.room == null || ring != null) return;
        ring = new PlagueRing(player, MeditationRadius, ringArt);
        TrackRing(ring, player.room);
        auraRings.Add(player, ring);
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
        if (leech.huntPrey is Player player && isRadiance(player)) leech.huntPrey = null;
        for (int i = leech.school.prey.Count - 1; i >= 0; i--)
            if (leech.school.prey[i].creature is Player prey && isRadiance(prey)) leech.school.prey.RemoveAt(i);
    }

    private void LeechUpdate(On.Leech.orig_Update orig, Leech self, bool eu)
    {
        if (hosts.TryGetValue(self.abstractCreature, out Host host))
        {
            EnsureLeechSchool(host, self);
            if (self.room != null)
                foreach (AbstractCreature abs in self.room.abstractRoom.creatures)
                {
                    Creature other = abs.realizedCreature;
                    if (other != null && other.room == self.room &&
                        PlagueRules.RageTarget(IsRadiance(abs), other == self, other.dead) &&
                        other.bodyChunks != null && other.bodyChunks.Length > 0 && SameLayer(self, other) &&
                        (other.mainBodyChunk.pos - self.mainBodyChunk.pos).sqrMagnitude < 150f * 150f &&
                        FlyingSword.ClearPath(self.room, self.mainBodyChunk.pos, other.mainBodyChunk.pos))
                        self.school.AddPrey(other);
                }
        }
        orig(self, eu);
    }

    private void LeechConsider(On.Leech.orig_ConsiderOtherCreature orig, Leech self, Creature other)
    {
        if (Infected(self.abstractCreature))
        {
            if (other != null && other.room == self.room && self.room != null &&
                PlagueRules.RageTarget(IsRadiance(other.abstractCreature), other == self, other.dead) &&
                SameLayer(self, other) && other.bodyChunks != null && other.bodyChunks.Length > 0 &&
                (other.mainBodyChunk.pos - self.mainBodyChunk.pos).sqrMagnitude < 150f * 150f &&
                FlyingSword.ClearPath(self.room, self.mainBodyChunk.pos, other.mainBodyChunk.pos))
                self.school?.AddPrey(other);
            return; // Do not merge infected and healthy schools or inherit an old Radiance target.
        }
        if (other is Leech && Infected(other.abstractCreature)) return;
        orig(self, other);
    }

    private bool EelBiteArea(On.BigEel.orig_InBiteArea orig, BigEel self, Vector2 pos, float margin) =>
        Infected(self.abstractCreature) && PlagueNativePolicy.ProtectedBitePoint(self, pos, margin, isRadiance)
            ? false : orig(self, pos, margin);

    private void DaddyCollide(On.DaddyLongLegs.orig_Collide orig, DaddyLongLegs self, PhysicalObject other, int mine, int theirs)
    {
        if (Infected(self.abstractCreature) && other is Player player && isRadiance(player)) return;
        orig(self, other, mine, theirs);
    }

    private void DaddyEat(On.DaddyLongLegs.orig_Eat orig, DaddyLongLegs self, bool eu)
    {
        if (Infected(self.abstractCreature)) PlagueNativePolicy.ClearDaddyCaptures(self, isRadiance);
        orig(self, eu);
    }

    private CreatureTemplate.Relationship StaticRelationship(On.ArtificialIntelligence.orig_StaticRelationship orig,
        ArtificialIntelligence self, AbstractCreature other) => RageRelationship(self, other) ?? orig(self, other);

    private CreatureTemplate.Relationship? RageRelationship(ArtificialIntelligence ai, AbstractCreature other)
    {
        if (ai == null || !Infected(ai.creature) || other == null) return null;
        if (!PlagueRules.RageTarget(IsRadiance(other), other == ai.creature, other.realizedCreature?.dead ?? !other.state.alive))
            return new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Ignores, 0f);
        var attacks = new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Attacks, 1f);
        if (ai is IUseARelationshipTracker routing && routing.ModuleToTrackRelationship(attacks) == null)
        {
            var eats = new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Eats, 1f);
            if (routing.ModuleToTrackRelationship(eats) != null) return eats;
        }
        return attacks;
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
            creature.room.AddObject(host.Eyes);
        }
    }

    private void GameUpdate(On.RainWorldGame.orig_Update orig, RainWorldGame self)
    {
        orig(self);
        PruneRings();
        if (!self.IsStorySession || SwordMath.IsSimulationPaused(self.pauseMenu != null, self.pauseUpdate, self.GamePaused)) return;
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
            if (++host.Scan >= 10) { host.Scan = 0; FindRagePrey(creature); }
            int pulses = host.State.Advance(1d / 40d, true, true);
            for (int i = 0; i < pulses && !creature.dead; i++) DamagePulse(host, creature);
        }
        int pending = deaths.Count;
        for (int i = 0; i < pending; i++)
        {
            Death death = deaths.Dequeue();
            if (death.Host.Game != self) { deaths.Enqueue(death); continue; }
            ProcessDeath(death);
        }
    }

    private void FindRagePrey(Creature creature)
    {
        ArtificialIntelligence ai = creature.abstractCreature.abstractAI?.RealAI;
        if (ai?.tracker == null) return;
        Creature nearest = null;
        float distance = 800f * 800f;
        foreach (AbstractCreature abs in creature.room.abstractRoom.creatures)
        {
            Creature other = abs.realizedCreature;
            if (other == null || other.room != creature.room || !PlagueRules.RageTarget(IsRadiance(abs), other == creature, other.dead) ||
                other.slatedForDeletetion || !SameLayer(creature, other)) continue;
            float candidate = (other.mainBodyChunk.pos - creature.mainBodyChunk.pos).sqrMagnitude;
            if (candidate >= distance || !FlyingSword.ClearPath(creature.room, creature.mainBodyChunk.pos, other.mainBodyChunk.pos)) continue;
            nearest = other;
            distance = candidate;
        }
        if (nearest != null)
        {
            ai.tracker.SeeCreature(nearest.abstractCreature);
            Tracker.CreatureRepresentation rep = ai.tracker.RepresentationForCreature(nearest.abstractCreature, false);
            if (rep?.dynamicRelationship != null) ApplyRelationship(rep.dynamicRelationship);
        }
    }

    private void DamagePulse(Host host, Creature creature)
    {
        if (damagePerSecond <= 0f) return;
        HealthState health = creature.abstractCreature.state as HealthState;
        float before = health?.health ?? 0f;
        float damage = health == null ? (float)host.State.AccumulateStatelessDamage(damagePerSecond) : damagePerSecond;
        creature.SetKillTag(host.Owner);
        BodyChunk victim = creature.bodyChunks.Length > 1 ? creature.bodyChunks[1] : creature.mainBodyChunk;
        // Infection is internal damage; the owner's current ripple layer must not reject an existing DOT.
        // SetKillTag above retains credit without supplying a physical cross-layer attacker.
        creature.Violence(null, null, victim, null, Creature.DamageType.Blunt, damage, 0f);
        if (health == null || health.health < before)
        {
            GiveFaith(host, pulseFaith, creature.room, creature.mainBodyChunk.pos, 2);
            if (!host.ReportedDamage)
            {
                log?.Invoke($"Plague DOT confirmed {creature.Template.type}: {(health == null ? "poison load" : before.ToString("F3") + " -> " + health.health.ToString("F3"))}.");
                host.ReportedDamage = true;
            }
        }
        if (creature.dead) QueueDeath(creature);
    }

    private void QueueDeath(Creature creature)
    {
        if (hosts.TryGetValue(creature.abstractCreature, out Host host)) QueueDeath(host, creature);
    }

    private void QueueDeath(Host host, Creature creature)
    {
        if (!host.State.TryHandleDeath()) return;
        bool activeRoom = creature?.room != null && creature.room.world.activeRooms.Contains(creature.room);
        if (!PlagueRules.CanSettleDeath(creature != null, activeRoom))
        {
            RestoreHost(host);
            hosts.Remove(host.Creature);
            return;
        }
        deaths.Enqueue(new Death { Host = host, Room = creature.room, Pos = creature.mainBodyChunk.pos });
    }

    private void ProcessDeath(Death death)
    {
        Host host = death.Host;
        GiveFaith(host, deathFaith, death.Room, death.Pos, 7);
        if (death.Room != null)
        {
            TrackRing(new PlagueBurst(death.Pos, burstRadius, ringArt), death.Room);
            for (int i = 0; i < 14; i++)
                death.Room.AddObject(new Spark(death.Pos, Custom.RNV() * UnityEngine.Random.Range(2f, 8f), PlagueEyes.Orange, null, 12, 30));
            foreach (AbstractCreature abs in new List<AbstractCreature>(death.Room.abstractRoom.creatures))
            {
                Creature other = abs.realizedCreature;
                if (!InInfectionRange(other, death.Room, host.Creature, death.Pos, burstRadius)) continue;
                Infect(other, host.Owner);
            }
        }
        RestoreHost(host);
        hosts.Remove(host.Creature);
        log?.Invoke($"Plague death burst: {host.Creature.creatureTemplate.type}.");
    }

    private void GiveFaith(Host host, double amount, Room room, Vector2 origin, int motes)
    {
        if (host.Owner.realizedCreature is not Player player || player.dead) return;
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
        for (int i = 0; i < pending; i++) { Death death = deaths.Dequeue(); if (death.Host.Game != self) deaths.Enqueue(death); }
        orig(self);
    }
}

