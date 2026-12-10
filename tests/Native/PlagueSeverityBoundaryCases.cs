using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using TheRadiance;
using UnityEngine;

internal static partial class PlagueSeverityBoundaryCases
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Type SystemType = typeof(Plugin).Assembly.GetType("TheRadiance.PlagueSystem", true);

    internal static readonly (string Name, Action Test)[] Cases = {
        ("Production registration starts light and keeps the native relationship table", () => {
            var f = new Fixture();
            Creature target = f.Creature();
            CreatureTemplate original = target.Template;
            Equal(true, (bool)f.Call("Infect", target, f.Owner.abstractCreature));
            object host = f.Host(target.abstractCreature);
            Equal("Light", Severity(host));
            CreatureTemplate infection = target.Template;
            if (ReferenceEquals(original, infection)) throw new Exception("quantified identity copy was not installed");
            Equal(false, infection.quantified);
            Equal(original.defaultRelationship.type, infection.defaultRelationship.type);
            Near(original.defaultRelationship.intensity, infection.defaultRelationship.intensity);
            Equal(original.relationships.Length, infection.relationships.Length);
            for (int i = 0; i < original.relationships.Length; i++) {
                Equal(original.relationships[i].type, infection.relationships[i].type);
                Near(original.relationships[i].intensity, infection.relationships[i].intensity);
            }
            Equal(false, (bool)f.Call("Infect", target, f.Owner.abstractCreature)); // aura/spore re-entry is not a skill upgrade
            Equal("Light", Severity(host));
        }),
        ("Nonquantified Light host retains its exact native template", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            target.Template.quantified = false;
            CreatureTemplate original = target.Template;
            f.Call("Infect", target, f.Owner.abstractCreature);
            Equal(true, ReferenceEquals(original, target.Template));
        }),
        ("Light grasp uses native handling and Heavy blocks Radiance grasp", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            f.Call("Infect", target, f.Owner.abstractCreature);
            Equal(true, f.Grab(target));
            f.Call("SkillHit", target, f.Owner);
            Equal(false, f.Grab(target));
        }),
        ("Ordinary Radiance damage cannot create or promote infection", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            f.OrdinaryDamage(target);
            f.OrdinaryDamage(target, true);
            Equal(false, f.HasHost(target.abstractCreature));
            f.Call("Infect", target, f.Owner.abstractCreature);
            f.OrdinaryDamage(target);
            f.OrdinaryDamage(target, true);
            Equal("Light", Severity(f.Host(target.abstractCreature)));
        }),
        ("Nested skill scopes restore the outer hit identity", () => {
            var f = new Fixture();
            ProbeCreature outer = f.Creature(), inner = f.Creature();
            f.Call("ScopeSkillHit", outer, f.Owner, new Action(() => {
                f.Call("SkillHit", outer, f.Owner);
                f.SwordHit(inner, "Light");
                f.Violence(outer, "Light");
            }));
            Equal("Light", Severity(f.Host(outer.abstractCreature)));
            Equal("Light", Severity(f.Host(inner.abstractCreature)));
            f.SwordHit(outer, "Heavy");
        }),
        ("A dead Light host cannot be upgraded", () => {
            var f = new Fixture();
            ProbeCreature dead = f.Creature();
            f.Call("Infect", dead, f.Owner.abstractCreature);
            typeof(global::Creature).GetProperty("dead").GetSetMethod(true).Invoke(dead, new object[] { true });
            f.Call("SkillHit", dead, f.Owner);
            Equal("Light", Severity(f.Host(dead.abstractCreature)));
        }),
        ("Scoped sword pair advances once before native damage; an independent hit advances again", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            f.SwordHit(target, "Light");
            Equal("Light", Severity(f.Host(target.abstractCreature)));
            f.SwordHit(target, "Heavy");
            Equal("Heavy", Severity(f.Host(target.abstractCreature)));
        }),
        ("Sword scope clears after an override skips base and after an exception", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            f.Call("ScopeSkillHit", target, f.Owner, new Action(() => f.Call("SkillHit", target, f.Owner)));
            Equal("Light", Severity(f.Host(target.abstractCreature)));
            f.Violence(target, "Light");
            f.SwordHit(target, "Heavy");
            ProbeCreature second = f.Creature();
            try {
                f.Call("ScopeSkillHit", second, f.Owner, new Action(() => {
                    f.Call("SkillHit", second, f.Owner);
                    throw new InvalidOperationException("probe");
                }));
            } catch (InvalidOperationException) { }
            f.Violence(second, "Light");
            f.SwordHit(second, "Heavy");
        }),
        ("Heavy small-spider promotion leaves Radiance-targeting group without disturbing healthy spiders", () => {
            var f = new Fixture();
            Spider spider = f.Species<Spider>(); Spider healthy = f.Species<Spider>();
            var group = f.SpiderGroup(spider, healthy, f.Owner);
            f.Call("Infect", spider, f.Owner.abstractCreature);
            Equal(true, ReferenceEquals(group, spider.centipede));
            f.Call("SkillHit", spider, f.Owner);
            Equal(true, spider.centipede == null);
            Equal(true, ReferenceEquals(group, healthy.centipede));
            Equal(true, ReferenceEquals(f.Owner, group.prey));
            Equal(1, group.body.Count);
            Equal(true, ReferenceEquals(healthy, group.body[0].spider));
        }),
        ("Heavy small-spider selector suppresses only Radiance and group update cleans inherited target", () => {
            var f = new Fixture(); Spider spider = f.Species<Spider>(); Spider healthy = f.Species<Spider>();
            var other = f.Creature();
            f.Call("Infect", spider, f.Owner.abstractCreature);
            Equal(true, f.SpiderConsider(spider, f.Owner));
            f.Call("SkillHit", spider, f.Owner);
            Equal(false, f.SpiderConsider(spider, f.Owner));
            Equal(true, f.SpiderConsider(spider, other));
            Equal(true, f.SpiderConsider(spider, f.Species<Player>()));
            Equal(true, f.SpiderConsider(healthy, f.Owner));
            var group = f.SpiderGroup(spider, healthy, other);
            f.SpiderGroupUpdate(group, () => {});
            Equal(true, ReferenceEquals(group, spider.centipede));
            Equal(true, ReferenceEquals(other, group.prey));
            f.SpiderGroupUpdate(group, () => group.prey = f.Owner);
            Equal(true, spider.centipede == null);
            Equal(true, ReferenceEquals(group, healthy.centipede));
            Equal(true, ReferenceEquals(f.Owner, group.prey));
        }),
        ("Heavy lizard movement is boosted per native animation result without changing Light", () => {
            var f = new Fixture();
            Lizard lizard = f.Species<Lizard>();
            f.Call("Infect", lizard, f.Owner.abstractCreature);
            Near(0.5, f.LizardSpeed(lizard, 0.5f));
            f.Call("SkillHit", lizard, f.Owner);
            Near(0.55, f.LizardSpeed(lizard, 0.5f));
            Near(0.55, f.LizardSpeed(lizard, 0.5f));
            Near(0, f.LizardSpeed(lizard, 0f));
        }),
        ("Heavy big spider receives bounded native runSpeed only during movement", () => {
            var f = new Fixture();
            BigSpider spider = f.Species<BigSpider>();
            spider.runSpeed = 0.5f;
            f.Call("Infect", spider, f.Owner.abstractCreature);
            Near(0.5, f.SpiderSpeed(spider));
            Near(0.5, spider.runSpeed);
            f.SpiderNativeChange(spider, 0.7f);
            Near(0.7, spider.runSpeed); // Light must preserve all native changes.
            spider.runSpeed = 0.5f;
            f.Call("SkillHit", spider, f.Owner);
            Near(0.55, f.SpiderSpeed(spider));
            Near(0.5, spider.runSpeed);
            Near(0.55, f.SpiderSpeed(spider));
            Near(0.5, spider.runSpeed);
            try { f.SpiderSpeed(spider, true); throw new Exception("expected native exception"); }
            catch (InvalidOperationException) { }
            Near(0.5, spider.runSpeed);
            spider.runSpeed = 1f;
            Near(1, f.SpiderSpeed(spider));
            spider.runSpeed = 0.5f;
            f.SpiderRemoveDuringMove(spider);
            Near(0.5, spider.runSpeed);
            Near(0.5, f.SpiderSpeed(spider));
        }),
        ("Light DOT stays native and heavy DOT doubles without duplicate empty rewards", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            f.Call("Infect", target, f.Owner.abstractCreature);
            object host = f.Host(target.abstractCreature);
            f.Owner.room = null;
            f.Call("DamagePulse", host, target);
            f.Owner.room = f.Room;
            Near(0.75f, ((HealthState)target.State).health);
            Near(1, f.Recovered);
            f.Call("SkillHit", target, f.Owner);
            f.Owner.room = null;
            f.Call("DamagePulse", host, target);
            f.Owner.room = f.Room;
            Near(0.75f, ((HealthState)target.State).health);
            Near(1, f.Recovered); // C: an immediate direct pulse is suppressed inside the new window.
            object state = State(host);
            state.GetType().GetMethod("Advance", Private).Invoke(state, new object[] { 8d, true, true });
            f.Call("DamagePulse", host, target);
            Near(0.25f, ((HealthState)target.State).health);
            Near(2.5, f.Recovered); // 1.0 Light pulse + 1.5 Heavy pulse; damage itself remains 2x.
            var empty = f.Creature(false);
            f.Call("Infect", empty, f.Owner.abstractCreature);
            object emptyHost = f.Host(empty.abstractCreature);
            f.Call("SkillHit", empty, f.Owner);
            f.Owner.room = null;
            f.Call("DamagePulse", emptyHost, empty);
            Near(0, empty.AppliedDamage);
            object emptyState = State(emptyHost);
            emptyState.GetType().GetMethod("Advance", Private).Invoke(emptyState, new object[] { 8d, true, true });
            f.Call("DamagePulse", emptyHost, empty);
            Near(0.5, empty.AppliedDamage); // one heavy pulse; no reward for an empty/failed native hit is asserted by later pulse tests
        }),
        ("Only heavy death spreads and descendants register light", () => {
            var light = new Fixture();
            ProbeCreature lightSource = light.Creature();
            ProbeCreature lightNeighbor = light.Creature();
            light.Call("Infect", lightSource, light.Owner.abstractCreature);
            object lightHost = light.Host(lightSource.abstractCreature);
            light.Owner.room = null;
            light.Call("ProcessDeath", light.Death(lightHost, lightSource));
            if (light.HasHost(lightNeighbor.abstractCreature)) throw new Exception("light death spread infection");
            Near(5, light.Recovered);

            var heavy = new Fixture();
            ProbeCreature source = heavy.Creature();
            ProbeCreature neighbor = heavy.Creature();
            heavy.Call("Infect", source, heavy.Owner.abstractCreature);
            heavy.Call("SkillHit", source, heavy.Owner);
            Equal("Heavy", Severity(heavy.Host(source.abstractCreature)));
            heavy.Call("SpreadInfection", heavy.Death(heavy.Host(source.abstractCreature), source));
            Equal(true, heavy.HasHost(neighbor.abstractCreature));
            Equal("Light", Severity(heavy.Host(neighbor.abstractCreature)));
        }),
        ("An uninfected Radiance skill kill uses native killTag and pre-death H", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            target.Template.baseDamageResistance = 2.5f;
            f.SetArenaSession(); // ExplicitSkillHit still runs, but Arena does not create a story infection host.
            Equal(true, f.SkillDamage(target, 10f));
            f.Owner.room = null;
            f.Kill(target, null, self => self.Template.baseDamageResistance = 100f);
            f.Kill(target, null);
            f.FlushDeaths();
            Equal(false, f.HasHost(target.abstractCreature));
            Near(9, f.Recovered); // H=2.5 rounds to 9; native Die changing the template cannot turn it into H=100.
        }),
        ("Infected death keeps first infection owner over a later Radiance killTag and duplicate Die", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            Player secondRadiance = f.AddPlayer("Radiance");
            f.Call("Infect", target, f.Owner.abstractCreature);
            target.SetKillTag(secondRadiance.abstractCreature);
            f.Owner.room = null;
            secondRadiance.room = null;
            f.Kill(target, secondRadiance.abstractCreature);
            f.Kill(target, secondRadiance.abstractCreature);
            f.FlushDeaths();
            Near(5, f.Recovered);
            Near(5, f.RecoveredBy[f.Owner]);
            Near(0, f.RecoveredBy.TryGetValue(secondRadiance, out double other) ? other : 0);
        }),
        ("Heavy infection death pays 1.5x and keeps the original infection owner", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            f.Call("Infect", target, f.Owner.abstractCreature);
            f.Call("SkillHit", target, f.Owner);
            f.Owner.room = null;
            f.Kill(target, f.Owner.abstractCreature);
            f.FlushDeaths();
            Near(7.5, f.Recovered);
        }),
        ("Natural and non-Radiance kills do not reward a nearby Radiance player", () => {
            var natural = new Fixture();
            ProbeCreature first = natural.Creature();
            natural.Kill(first, null);
            natural.Kill(first, natural.Owner.abstractCreature); // a later duplicate callback cannot reassign the death
            natural.FlushDeaths();
            Near(0, natural.Recovered);

            var other = new Fixture();
            ProbeCreature second = other.Creature();
            Player white = other.AddPlayer("White");
            other.Kill(second, white.abstractCreature);
            other.Kill(second, other.Owner.abstractCreature); // non-Radiance death remains settled
            other.FlushDeaths();
            Near(0, other.Recovered);
        }),
        ("A dead infection owner cannot receive death faith or be revived", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            f.Call("Infect", target, f.Owner.abstractCreature);
            f.Owner.room = null;
            f.SetDead(f.Owner, true);
            f.Kill(target, f.Owner.abstractCreature);
            f.FlushDeaths();
            Near(0, f.Recovered);
            Equal(true, f.Owner.dead);
        }),
        ("Health policy separates normalized fraction from fixed H and defaults unsupported states", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            target.Template.baseDamageResistance = 2f;
            ((HealthState)target.abstractCreature.state).health = 0.35f;
            Type policy = typeof(Plugin).Assembly.GetType("TheRadiance.PlagueHealthPolicy", true);
            MethodInfo capture = policy.GetMethod("CaptureStandardDamageEndurance", BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo fraction = policy.GetMethod("TryGetHealthFraction", BindingFlags.Static | BindingFlags.NonPublic);
            object[] args = { target, 0d };
            Equal(true, (bool)fraction.Invoke(null, args));
            Near(0.35, (double)args[1]);
            Near(2, (double)capture.Invoke(null, new object[] { target }));
            ((HealthState)target.abstractCreature.state).health = 0.01f;
            Near(2, (double)capture.Invoke(null, new object[] { target })); // never use dying/current health as H

            ProbeCreature unsupported = f.Creature(false);
            unsupported.Template.baseDamageResistance = 100f;
            args = new object[] { unsupported, 0d };
            Equal(false, (bool)fraction.Invoke(null, args));
            Near(1, (double)capture.Invoke(null, new object[] { unsupported }));
        }),
        ("C can read an immutable severity reward snapshot and the current multiplier", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            f.Call("Infect", target, f.Owner.abstractCreature);
            MethodInfo method = SystemType.GetMethod("TryGetInfectionRewardSnapshot", Private);
            object[] args = { target.abstractCreature, null };
            Equal(true, (bool)method.Invoke(f.SystemInstance, args));
            object light = args[1];
            Near(1, (double)light.GetType().GetField("Multiplier", All).GetValue(light));
            f.Call("SkillHit", target, f.Owner);
            args = new object[] { target.abstractCreature, null };
            Equal(true, (bool)method.Invoke(f.SystemInstance, args));
            object heavy = args[1];
            Near(1.5, (double)heavy.GetType().GetField("Multiplier", All).GetValue(heavy));
            Near(1, (double)light.GetType().GetField("Multiplier", All).GetValue(light)); // old snapshot does not mutate
        }),
        ("Native AI keeps every relation except heavy Radiance suppression", () => {
            var f = new Fixture();
            ProbeCreature target = f.Creature();
            f.Call("Infect", target, f.Owner.abstractCreature);
            object host = f.Host(target.abstractCreature);
            CreatureTemplate.Relationship native = new(CreatureTemplate.Relationship.Type.Eats, 0.35f);
            var ai = f.AI(target.abstractCreature);
            CreatureTemplate.Relationship LightToRadiance = f.StaticRelationship(ai, f.Owner.abstractCreature, native);
            Equal(CreatureTemplate.Relationship.Type.Eats, LightToRadiance.type);
            Near(0.35, LightToRadiance.intensity);
            f.Call("SkillHit", target, f.Owner);
            CreatureTemplate.Relationship HeavyToRadiance = f.StaticRelationship(ai, f.Owner.abstractCreature, native);
            Equal(CreatureTemplate.Relationship.Type.Ignores, HeavyToRadiance.type);
            Near(0, HeavyToRadiance.intensity);
            AbstractCreature other = f.Creature().abstractCreature;
            CreatureTemplate.Relationship HeavyToOther = f.StaticRelationship(ai, other, native);
            Equal(CreatureTemplate.Relationship.Type.Eats, HeavyToOther.type);
            Near(0.385, HeavyToOther.intensity);
        }),
    };

    private static string Severity(object host)
    {
        object state = host.GetType().GetField("State", Private).GetValue(host);
        PropertyInfo property = state.GetType().GetProperty("Severity", All);
        if (property == null) throw new Exception("registered Host has no severity state");
        return property.GetValue(state).ToString();
    }

    private sealed class Fixture
    {
        private readonly object system;
        private readonly IDictionary hosts;
        internal readonly Player Owner;
        internal readonly Room Room;
        internal readonly AbstractRoom AbstractRoom;
        internal double Recovered;
        internal readonly Dictionary<Player, double> RecoveredBy = new();
        internal object SystemInstance => system;

        internal Fixture()
        {
            (Room, AbstractRoom, Owner) = CreateWorld();
            var isRadiance = new Func<Player, bool>(player =>
                player != null && player.SlugCatClass != null && player.SlugCatClass.value == "Radiance");
            system = Activator.CreateInstance(SystemType, Private, null, new object[] {
                isRadiance,
                new Func<Player, double, double>((player, amount) => {
                    Recovered += amount;
                    if (player != null) RecoveredBy[player] = (RecoveredBy.TryGetValue(player, out double current) ? current : 0d) + amount;
                    return amount;
                }),
                0.25f, 1d, 5d, 30d, 120f, null
            }, null);
            hosts = (IDictionary)SystemType.GetField("hosts", Private).GetValue(system);
        }

        internal object Call(string name, params object[] args)
        {
            MethodInfo method = SystemType.GetMethod(name, Private) ?? throw new Exception("missing production PlagueSystem method " + name);
            try { return method.Invoke(system, args); }
            catch (TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); throw; }
        }

        internal bool Grab(ProbeCreature target)
        {
            On.Creature.orig_Grab orig = (self, obj, grasp, chunk, share, dominance, equal, pacifying) => true;
            return (bool)Call("Grab", orig, target, Owner, 0, 0,
                global::Creature.Grasp.Shareability.CanOnlyShareWithNonExclusive, 1f, false, false);
        }

        internal void OrdinaryDamage(ProbeCreature target, bool thrownWeapon = false)
        {
            BodyChunk source = Owner.mainBodyChunk;
            if (thrownWeapon)
            {
                Spear spear = Program.Bare<Spear>();
                spear.thrownBy = Owner;
                source = new BodyChunk(spear, 0, new Vector2(100f, 100f), 5f, 1f);
            }
            bool called = false;
            On.Creature.orig_Violence orig = (self, source, momentum, chunk, appendage, type, damage, stun) => called = true;
            Call("Violence", orig, target, source, null, target.mainBodyChunk, null,
                global::Creature.DamageType.Stab, 10f, 0f);
            Equal(true, called);
        }

        internal void SwordHit(ProbeCreature target, string expected)
        {
            Call("ScopeSkillHit", target, Owner, new Action(() => {
                Call("SkillHit", target, Owner);
                Violence(target, expected);
            }));
        }

        internal void Violence(ProbeCreature target, string expected)
        {
            On.Creature.orig_Violence orig = (self, source, momentum, chunk, appendage, type, damage, stun) =>
                Equal(expected, Severity(Host(self.abstractCreature)));
            Call("Violence", orig, target, Owner.mainBodyChunk, null, target.mainBodyChunk, null,
                global::Creature.DamageType.Stab, 10f, 0f);
        }

        internal T Species<T>() where T : global::Creature
        {
            T creature = Program.Bare<T>();
            AbstractCreature abs = Program.Bare<AbstractCreature>();
            abs.creatureTemplate = Template(); abs.state = new HealthState(abs); abs.realizedCreature = creature;
            creature.abstractPhysicalObject = abs; creature.room = Room;
            SetChunks(creature); AbstractRoom.creatures.Add(abs);
            return creature;
        }

        internal Spider.Centipede SpiderGroup(Spider spider, Spider healthy, global::Creature prey)
        {
            var group = Program.Bare<Spider.Centipede>();
            group.spiders = new List<Spider> { spider, healthy };
            group.body = new List<Spider.Centipede.CentipedePart> {
                new Spider.Centipede.CentipedePart(group, spider),
                new Spider.Centipede.CentipedePart(group, healthy)
            };
            group.prey = prey; spider.centipede = group; healthy.centipede = group;
            return group;
        }

        internal bool SpiderConsider(Spider spider, global::Creature prey)
        {
            On.Spider.orig_ConsiderPrey orig = (self, other) => true;
            return (bool)Call("SpiderConsiderPrey", orig, spider, prey);
        }

        internal void SpiderGroupUpdate(Spider.Centipede group, Action next)
        {
            On.Spider.Centipede.orig_Update orig = (self, eu) => next();
            Call("SpiderCentipedeUpdate", orig, group, false);
        }

        internal float LizardSpeed(Lizard lizard, float native)
        {
            On.Lizard.orig_ActAnimation orig = self => native;
            return (float)Call("LizardActAnimation", orig, lizard);
        }

        internal void SpiderRemoveDuringMove(BigSpider spider)
        {
            On.BigSpider.orig_MoveTowards orig = (self, destination) => {
                Near(0.55, self.runSpeed);
                hosts.Remove(self.abstractCreature);
            };
            Call("SpiderMoveTowards", orig, spider, Vector2.zero);
        }

        internal void SpiderNativeChange(BigSpider spider, float speed)
        {
            On.BigSpider.orig_MoveTowards orig = (self, destination) => self.runSpeed = speed;
            Call("SpiderMoveTowards", orig, spider, Vector2.zero);
        }

        internal float SpiderSpeed(BigSpider spider, bool throws = false)
        {
            float observed = -1f;
            On.BigSpider.orig_MoveTowards orig = (self, destination) => {
                observed = self.runSpeed;
                if (throws) throw new InvalidOperationException("native test");
            };
            Call("SpiderMoveTowards", orig, spider, Vector2.zero);
            return observed;
        }

        internal ProbeCreature Creature(bool health = true)
        {
            ProbeCreature creature = Program.Bare<ProbeCreature>();
            AbstractCreature abs = Program.Bare<AbstractCreature>();
            abs.creatureTemplate = Template();
            abs.state = health ? new HealthState(abs) : (CreatureState)new NoHealthState(abs);
            abs.realizedCreature = creature;
            creature.abstractPhysicalObject = abs;
            creature.room = Room;
            typeof(Creature).GetProperty("dead").GetSetMethod(true).Invoke(creature, new object[] { false });
            typeof(Creature).GetProperty("grasps").GetSetMethod(true).Invoke(creature, new object[] { null });
            creature.canBeHitByWeapons = true;
            SetChunks(creature);
            AbstractRoom.creatures.Add(abs);
            return creature;
        }

        private static void SetChunks(Creature creature)
        {
            var setter = typeof(PhysicalObject).GetProperty("bodyChunks").GetSetMethod(true);
            setter.Invoke(creature, new object[] { new[] { new BodyChunk(creature, 0, new Vector2(100f, 100f), 5f, 1f) } });
        }

        internal object Host(AbstractCreature creature) => hosts[creature];
        internal bool HasHost(AbstractCreature creature) => hosts.Contains(creature);

        internal object Death(object host, Creature creature)
        {
            Type deathType = SystemType.GetNestedType("Death", BindingFlags.NonPublic);
            object death = FormatterServices.GetUninitializedObject(deathType);
            AbstractCreature owner = (AbstractCreature)host.GetType().GetField("Owner", Private).GetValue(host);
            double endurance = (double)host.GetType().GetField("HealthEndurance", Private).GetValue(host);
            object state = host.GetType().GetField("State", Private).GetValue(host);
            object severity = state.GetType().GetProperty("Severity", All).GetValue(state);
            Type rules = typeof(Plugin).Assembly.GetType("TheRadiance.PlagueRewardRules", true);
            object snapshot = rules.GetMethod("Snapshot", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new[] { severity });
            double baseReward = (double)rules.GetMethod("BaseDeathReward", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { endurance, 5d, 30d });
            double reward = (double)rules.GetMethod("Apply", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new[] { baseReward, snapshot });

            deathType.GetField("Host", Private).SetValue(death, host);
            deathType.GetField("Target", Private).SetValue(death, creature.abstractCreature);
            deathType.GetField("Owner", Private).SetValue(death, owner);
            deathType.GetField("Game", Private).SetValue(death, Room.game);
            deathType.GetField("Room", Private).SetValue(death, Room);
            deathType.GetField("Pos", Private).SetValue(death, creature.mainBodyChunk.pos);
            deathType.GetField("HealthEndurance", Private).SetValue(death, endurance);
            deathType.GetField("RewardSnapshot", Private).SetValue(death, snapshot);
            deathType.GetField("Reward", Private).SetValue(death, reward);
            return death;
        }

        internal Player AddPlayer(string character)
        {
            var name = new SlugcatStats.Name(character, false);
            Player player = Program.Bare<Player>();
            player.SlugCatClass = name;
            player.room = Room;
            SetDead(player, false);
            AbstractCreature abs = Program.Bare<AbstractCreature>();
            abs.creatureTemplate = Template();
            abs.state = Program.Bare<PlayerState>();
            abs.realizedCreature = player;
            player.abstractPhysicalObject = abs;
            SetChunks(player);
            AbstractRoom.creatures.Add(abs);
            return player;
        }

        internal void SetDead(Creature creature, bool dead) =>
            typeof(Creature).GetProperty("dead").GetSetMethod(true).Invoke(creature, new object[] { dead });

        internal void SetArenaSession()
        {
            object arena = FormatterServices.GetUninitializedObject(typeof(SandboxGameSession));
            typeof(RainWorldGame).GetField("session", All).SetValue(Room.game, arena);
        }

        internal bool SkillDamage(ProbeCreature target, float damage)
        {
            Type type = typeof(Plugin).Assembly.GetType("TheRadiance.SkillEffectMath", true);
            MethodInfo hit = type.GetMethod("Hit", BindingFlags.Static | BindingFlags.NonPublic);
            return (bool)hit.Invoke(null, new object[] {
                target, target.mainBodyChunk, Owner, Vector2.up, damage,
                global::Creature.DamageType.Stab, system, null
            });
        }

        internal void Kill(Creature creature, AbstractCreature killer, Action<Creature> duringNativeDie = null)
        {
            if (killer != null) creature.SetKillTag(killer);
            On.Creature.orig_Die orig = self => {
                duringNativeDie?.Invoke(self);
                SetDead(self, true);
            };
            Call("Die", orig, creature);
        }

        internal void FlushDeaths()
        {
            On.RainWorldGame.orig_Update orig = self => { };
            Call("GameUpdate", orig, Room.game);
        }

        internal ArtificialIntelligence AI(AbstractCreature creature)
        {
            Type aiType = typeof(ArtificialIntelligence).IsAbstract ? typeof(ScavengerAI) : typeof(ArtificialIntelligence);
            var ai = (ArtificialIntelligence)FormatterServices.GetUninitializedObject(aiType);
            typeof(ArtificialIntelligence).GetField("creature", All).SetValue(ai, creature);
            return ai;
        }

        internal CreatureTemplate.Relationship StaticRelationship(ArtificialIntelligence ai, AbstractCreature other,
            CreatureTemplate.Relationship native)
        {
            On.ArtificialIntelligence.orig_StaticRelationship orig = (self, target) => native;
            return (CreatureTemplate.Relationship)Call("StaticRelationship", orig, ai, other);
        }

        private static (Room, AbstractRoom, Player) CreateWorld()
        {
            var name = new SlugcatStats.Name("Radiance", false);
            RainWorldGame game = Program.Bare<RainWorldGame>(); typeof(RainWorldGame).GetProperty("cameras").GetSetMethod(true).Invoke(game, new object[] { new RoomCamera[0] });
            SaveState save = Program.Bare<SaveState>(); save.saveStateNumber = name;
            StoryGameSession session = Program.Bare<StoryGameSession>(); session.saveState = save; session.saveStateNumber = name;
            typeof(RainWorldGame).GetField("session", All).SetValue(game, session);
            World world = Program.Bare<World>();
            Room room = Program.Bare<Room>(); room.game = game; room.world = world;
            AbstractRoom abstractRoom = Program.Bare<AbstractRoom>(); abstractRoom.creatures = new List<AbstractCreature>();
            typeof(Room).GetProperty("abstractRoom").GetSetMethod(true).Invoke(room, new object[] { abstractRoom });
            typeof(Room).GetProperty("updateList").GetSetMethod(true).Invoke(room, new object[] { new List<UpdatableAndDeletable>() });
            typeof(Room).GetProperty("drawableObjects").GetSetMethod(true).Invoke(room, new object[] { new List<IDrawable>() });
            var objectLists = new List<PhysicalObject>[8];
            for (int i = 0; i < objectLists.Length; i++) objectLists[i] = new List<PhysicalObject>();
            typeof(Room).GetField("physicalObjects", All).SetValue(room, objectLists);
            var active = typeof(World).GetField("activeRooms", All);
            if (active != null && active.FieldType.IsAssignableFrom(typeof(List<Room>))) active.SetValue(world, new List<Room> { room });
            Player owner = Program.Bare<Player>();
            owner.SlugCatClass = name; owner.room = room; typeof(Creature).GetProperty("dead").GetSetMethod(true).Invoke(owner, new object[] { false });
            AbstractCreature ownerAbs = Program.Bare<AbstractCreature>(); ownerAbs.creatureTemplate = Template();
            ownerAbs.state = Program.Bare<PlayerState>(); ownerAbs.realizedCreature = owner;
            owner.abstractPhysicalObject = ownerAbs;
            SetChunks(owner);
            abstractRoom.creatures.Add(ownerAbs);
            return (room, abstractRoom, owner);
        }

        private static CreatureTemplate Template()
        {
            CreatureTemplate template = Program.Bare<CreatureTemplate>();
            template.type = CreatureTemplate.Type.Slugcat;
            template.defaultRelationship = new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Ignores, 0f);
            template.quantified = true;
            template.mappedNodeTypes = new bool[1];
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(global::Creature.DamageType).TypeHandle);
            template.damageRestistances = new float[ExtEnum<global::Creature.DamageType>.values.Count, 2];
            template.relationships = new CreatureTemplate.Relationship[Math.Max(128, CreatureTemplate.Type.Slugcat.Index + 1)];
            for (int i = 0; i < template.relationships.Length; i++)
                template.relationships[i] = new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Ignores, 0f);
            template.relationships[CreatureTemplate.Type.Slugcat.Index] = new CreatureTemplate.Relationship(CreatureTemplate.Relationship.Type.Eats, 0.35f);
            return template;
        }
    }

    private static void Equal(bool expected, bool actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Equal(string expected, string actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Equal(CreatureTemplate.Relationship.Type expected, CreatureTemplate.Relationship.Type actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Equal(int expected, int actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Near(double expected, double actual) { if (Math.Abs(expected - actual) > 0.0001) throw new Exception($"expected {expected}, got {actual}"); }
}
