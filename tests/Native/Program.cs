using System;
using System.Collections;
using System.Reflection;
using System.Linq;
using System.Runtime.Serialization;
using UnityEngine;

// Executes production handlers against real game objects without starting Unity.
// Only the native effect loop and the final species damage receiver are replaced:
// RippleViolenceCheck and SetKillTag are the installed game's actual methods.
internal static class Program
{
    private static int Main(string[] args)
    {
        var cases = new (string Name, Action Test)[] {
            ("Curved feather mesh preserves artwork geometry", FeatherGraphicsTests.Run),
            ("Infection-protected direct hit does not apply flight hit lock", () => {
                var f = new Fixture();
                var flight = new FlightProbe(f);
                flight.Hit(f.Attacker.mainBodyChunk, Creature.DamageType.Blunt,
                    () => Equal(0, f.Hit(f.Owner, f.Attacker.mainBodyChunk, Creature.DamageType.Blunt)));
                Equal(0, flight.HitLocked ? 1 : 0);
            }),
            ("Infection-protected water shock does not apply flight hit lock", () => {
                var f = new Fixture();
                var flight = new FlightProbe(f);
                f.ShockUpdate(f.Shock(f.Attacker), () => flight.Hit(null, Creature.DamageType.Electric,
                    () => Equal(0, f.Hit(f.Owner, null, Creature.DamageType.Electric))));
                Equal(0, flight.HitLocked ? 1 : 0);
            }),
            ("Unprotected damage still applies flight hit lock", () => {
                var f = new Fixture();
                var flight = new FlightProbe(f);
                flight.Hit(null, Creature.DamageType.Electric,
                    () => Equal(1, f.Hit(f.Owner, null, Creature.DamageType.Electric)));
                Equal(1, flight.HitLocked ? 1 : 0);
            }),
            ("Light direct attacks and water shocks retain native damage", () => {
                var f = new Fixture(heavy: false);
                Equal(1, f.Hit(f.Owner, f.Attacker.mainBodyChunk, Creature.DamageType.Blunt));
                f.ShockUpdate(f.Shock(f.Attacker), () => Equal(1, f.Hit(f.Owner, null, Creature.DamageType.Electric)));
            }),
            ("Direct infected attacks remain blocked only for Radiance", () => {
                var f = new Fixture();
                Equal(0, f.Hit(f.Owner, f.Attacker.mainBodyChunk, Creature.DamageType.Blunt));
                Equal(1, f.Hit(Fixture.Creature(), f.Attacker.mainBodyChunk, Creature.DamageType.Blunt));
            }),
            ("Infected underwater shock protects Radiance but still hits others", () => {
                var f = new Fixture();
                UnderwaterShock shock = f.Shock(f.Attacker);
                int forwarded = 0;
                f.ShockUpdate(shock, () => {
                    forwarded += f.Hit(f.Owner, null, Creature.DamageType.Electric);
                    forwarded += f.Hit(f.Attacker, null, Creature.DamageType.Electric);
                });
                Equal(1, forwarded);
            }),
            ("Healthy and unattributed underwater shocks still hit Radiance", () => {
                var f = new Fixture();
                foreach (Creature owner in new Creature[] { Fixture.Creature(), null }) {
                    int forwarded = 0;
                    f.ShockUpdate(f.Shock(owner), () => forwarded = f.Hit(f.Owner, null, Creature.DamageType.Electric));
                    Equal(1, forwarded);
                }
            }),
            ("Null-source environmental damage is not blanket immunity", () => {
                var f = new Fixture();
                Equal(1, f.Hit(f.Owner, null, Creature.DamageType.Electric));
                f.ShockUpdate(f.Shock(f.Attacker), () => {
                    Equal(1, f.Hit(f.Owner, null, Creature.DamageType.Blunt));
                    Equal(1, f.Hit(f.Owner, Fixture.Creature().mainBodyChunk, Creature.DamageType.Electric));
                });
            }),
            ("Shock attribution survives infected host removal before first update", () => {
                var f = new Fixture();
                UnderwaterShock shock = f.Shock(f.Attacker);
                f.Hosts.Clear(); // death settlement removes the infection while the effect lives on
                f.ShockUpdate(shock, () => Equal(0, f.Hit(f.Owner, null, Creature.DamageType.Electric)));
            }),
            ("Shock created before infection adopts current infected ownership", () => {
                var f = new Fixture();
                ProbeCreature attacker = Fixture.Creature();
                UnderwaterShock shock = f.Shock(attacker);
                f.Register(attacker);
                f.ShockUpdate(shock, () => Equal(0, f.Hit(f.Owner, null, Creature.DamageType.Electric)));
                f.Hosts.Clear();
                f.ShockUpdate(shock, () => Equal(0, f.Hit(f.Owner, null, Creature.DamageType.Electric)));
            }),
            ("Nested healthy shock and exception restore outer damage context", () => {
                var f = new Fixture();
                f.ShockUpdate(f.Shock(f.Attacker), () => {
                    try {
                        f.ShockUpdate(f.Shock(null), () => {
                            Equal(1, f.Hit(f.Owner, null, Creature.DamageType.Electric));
                            throw new InvalidOperationException("test exception");
                        });
                    } catch (InvalidOperationException) { }
                    Equal(0, f.Hit(f.Owner, null, Creature.DamageType.Electric));
                });
                Equal(1, f.Hit(f.Owner, null, Creature.DamageType.Electric));
            }),
            ("Throwing infected shock does not leak immunity after update", () => {
                var f = new Fixture();
                try { f.ShockUpdate(f.Shock(f.Attacker), () => { throw new InvalidOperationException("test exception"); }); }
                catch (InvalidOperationException) { }
                Equal(1, f.Hit(f.Owner, null, Creature.DamageType.Electric));
            }),
            ("DOT damages a HealthState host across ripple layers and retains kill tag", () => {
                var f = new Fixture(heavy: false);
                f.Owner.abstractCreature.rippleLayer = 1;
                f.Pulse();
                Near(0.75f, ((HealthState)f.Attacker.State).health);
                Same(f.Owner.abstractCreature, f.Attacker.killTag);
                Near(1, f.Recovered);
            }),
            ("DOT accumulates stateless poison across layers rather than empty rewards", () => {
                var f = new Fixture(false, false);
                f.Owner.abstractCreature.rippleLayer = 1;
                f.Pulse(); f.Pulse();
                Equal(2, f.Attacker.AcceptedHits);
                Near(0.75f, f.Attacker.AppliedDamage); // 0.25 then accumulated 0.5
                Same(f.Owner.abstractCreature, f.Attacker.killTag);
                Near(2, f.Recovered);
            }),
            ("DOT works without a realized owner and preserves abstract attribution", () => {
                var f = new Fixture(heavy: false);
                f.Owner.abstractCreature.realizedCreature = null;
                f.Pulse();
                Near(0.75f, ((HealthState)f.Attacker.State).health);
                Same(f.Owner.abstractCreature, f.Attacker.killTag);
                Near(0, f.Recovered);
            }),
            ("Same-layer DOT also has no physical attacker", () => {
                var f = new Fixture(heavy: false);
                f.Pulse();
                Same(null, f.Attacker.LastSource);
                Near(0.75f, ((HealthState)f.Attacker.State).health);
                Same(f.Owner.abstractCreature, f.Attacker.killTag);
            })
        };
        cases = cases.Concat(new (string Name, Action Test)[] {
            ("Progression API is real and returns false for a missing player", () => {
                var type = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.DivineProgression", true);
                var flags = BindingFlags.Static | BindingFlags.NonPublic;
                var method = type.GetMethod("TryGetTier", flags);
                if (method == null || method.ReturnType != typeof(bool)) throw new Exception("TryGetTier(Player,out int) is missing");
                var parameters = method.GetParameters();
                if (parameters.Length != 2 || parameters[0].ParameterType != typeof(Player) || !parameters[1].IsOut || parameters[1].ParameterType != typeof(int).MakeByRefType())
                    throw new Exception("TryGetTier signature is not Player,out int");
                object[] args = { null, 0 };
                if ((bool)method.Invoke(null, args)) throw new Exception("null player received a fabricated tier");
                Equal(0, (int)args[1]);
            })
        }).ToArray();
        cases = cases.Concat(ProgressionBoundaryCases.Cases).ToArray();
        cases = cases.Concat(SwordVolleyBoundaryCases.Cases).ToArray();
        cases = cases.Concat(SwordTrajectoryBoundaryCases.Cases).ToArray();
        cases = cases.Concat(PlagueSeverityBoundaryCases.Cases).ToArray();
        int total = 0, failed = 0;
        foreach (var test in cases) {
            if (args.Length > 0 && test.Name.IndexOf(args[0], StringComparison.OrdinalIgnoreCase) < 0) continue;
            total++;
            try { test.Test(); Console.WriteLine("PASS " + test.Name); }
            catch (Exception e) { failed++; Console.WriteLine("FAIL " + test.Name + ": " + e.GetBaseException()); }
        }
        Console.WriteLine($"{total - failed}/{total} native-boundary regressions passed");
        return failed == 0 && total > 0 ? 0 : 1;
    }

    internal static T Bare<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Equal(int expected, int actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Near(double expected, double actual) { if (Math.Abs(expected - actual) > 0.00001) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Same(object expected, object actual) { if (!ReferenceEquals(expected, actual)) throw new Exception("wrong source or kill attribution"); }

    private sealed class FlightProbe
    {
        private readonly TheRadiance.Plugin plugin = Bare<TheRadiance.Plugin>();
        private readonly object flight;
        private readonly Type flightType = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.FlightState", true);
        private readonly Player owner;
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        internal FlightProbe(Fixture fixture)
        {
            owner = fixture.Owner;
            owner.SlugCatClass = new SlugcatStats.Name("Radiance");
            flight = Activator.CreateInstance(flightType, true);
            var field = typeof(TheRadiance.Plugin).GetField("flightStates", PrivateInstance);
            object table = Activator.CreateInstance(field.FieldType);
            field.FieldType.GetMethod("Add").Invoke(table, new[] { owner.abstractCreature, flight });
            field.SetValue(plugin, table);
            typeof(TheRadiance.Plugin).GetField("plague", PrivateInstance).SetValue(plugin, fixture.Plague);
        }

        internal bool HitLocked => (bool)flightType.GetProperty("SuppressToggleUntilJumpRelease", PrivateInstance).GetValue(flight);
        internal void Hit(BodyChunk source, Creature.DamageType type, Action next)
        {
            // Flight is the outer hook here; protection must not depend on subscription order.
            On.Creature.orig_Violence orig = (self, from, momentum, chunk, appendage, damageType, damage, stun) => next();
            typeof(TheRadiance.Plugin).GetMethod("CreatureViolence", PrivateInstance).Invoke(plugin,
                new object[] { orig, owner, source, null, owner.mainBodyChunk, null, type, 1f, 30f });
        }
    }

    private sealed class Fixture
    {
        private static readonly Type SystemType = Assembly.Load("TheRadiance").GetType("TheRadiance.PlagueSystem", true);
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly object system;
        internal object Plague => system;
        private readonly object host;
        internal readonly Player Owner = Create<Player>();
        internal readonly ProbeCreature Attacker;
        internal readonly IDictionary Hosts;
        internal double Recovered;

        internal Fixture(bool health = true, bool heavy = true)
        {
            system = Activator.CreateInstance(SystemType, PrivateInstance, null, new object[] {
                new Func<Player, bool>(player => ReferenceEquals(player, Owner)),
                new Func<Player, double, double>((player, amount) => { Recovered += amount; return amount; }),
                0.25f, 1d, 5d, 120f, null
            }, null);
            Hosts = (IDictionary)SystemType.GetField("hosts", PrivateInstance).GetValue(system);
            Attacker = Creature(health);
            host = Register(Attacker, heavy);
        }

        internal object Register(ProbeCreature creature, bool heavy = true)
        {
            Type hostType = SystemType.GetNestedType("Host", BindingFlags.NonPublic);
            object value = Activator.CreateInstance(hostType, true);
            hostType.GetField("Creature", PrivateInstance).SetValue(value, creature.abstractCreature);
            hostType.GetField("Owner", PrivateInstance).SetValue(value, Owner.abstractCreature);
            Hosts.Add(creature.abstractCreature, value);
            object state = hostType.GetField("State", PrivateInstance).GetValue(value);
            if (heavy) state.GetType().GetMethod("TryUpgradeToHeavy", PrivateInstance).Invoke(state, null);
            return value;
        }

        internal static ProbeCreature Creature(bool health = true) => Create<ProbeCreature>(health);
        private static T Create<T>(bool health = true) where T : Creature
        {
            T creature = Bare<T>();
            var abs = Bare<AbstractCreature>();
            abs.creatureTemplate = Bare<CreatureTemplate>();
            abs.state = health ? new HealthState(abs) : new NoHealthState(abs);
            abs.realizedCreature = creature;
            creature.abstractPhysicalObject = abs;
            typeof(PhysicalObject).GetProperty("bodyChunks").GetSetMethod(true).Invoke(creature,
                new object[] { new[] { new BodyChunk(creature, 0, new Vector2(), 5f, 1f) } });
            return creature;
        }

        private void Invoke(string name, params object[] args)
        {
            MethodInfo method = SystemType.GetMethod(name, PrivateInstance);
            if (method == null) throw new Exception("missing production shock handler: " + name);
            try { method.Invoke(system, args); }
            catch (TargetInvocationException e) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); throw; }
        }

        internal void Pulse() => Invoke("DamagePulse", host, Attacker);
        internal int Hit(Creature target, BodyChunk source, Creature.DamageType damageType)
        {
            int forwarded = 0;
            On.Creature.orig_Violence orig = (self, from, momentum, hit, appendage, type, damage, stun) => {
                Same(target, self); Same(source, from); Same(damageType, type);
                Near(1, damage); Near(30, stun);
                forwarded++;
            };
            Invoke("Violence", orig, target, source, null, target.mainBodyChunk, null, damageType, 1f, 30f);
            return forwarded;
        }

        internal UnderwaterShock Shock(Creature attacker)
        {
            var shock = Bare<UnderwaterShock>();
            On.UnderwaterShock.orig_ctor_Room_PhysicalObject_Vector2_int_float_float_PhysicalObject_Color orig =
                (self, room, exempt, pos, lifetime, radius, damage, owner, color) => {
                    self.poTagHolder = owner;
                    self.killTagHolder = owner as Creature;
                };
            // Baseline has no adapter; model only the native constructor's attribution fields.
            if (SystemType.GetMethod("ShockCreated", PrivateInstance) == null)
                orig(shock, null, attacker, new Vector2(), 14, 80f, 1f, attacker, new Color());
            else
                Invoke("ShockCreated", orig, shock, null, attacker, new Vector2(), 14, 80f, 1f, attacker, new Color());
            return shock;
        }

        internal void ShockUpdate(UnderwaterShock shock, Action action)
        {
            On.UnderwaterShock.orig_Update orig = (self, eu) => { Same(shock, self); action(); };
            // Without the adapter, native update forwards null-source electric damage unguarded.
            if (SystemType.GetMethod("ShockUpdate", PrivateInstance) == null) orig(shock, false);
            else Invoke("ShockUpdate", orig, shock, false);
        }
    }
}

internal sealed class ProbeCreature : Creature
{
    private ProbeCreature() : base(null, null) { }
    internal int AcceptedHits;
    internal float AppliedDamage;
    internal BodyChunk LastSource;
    public override void Violence(BodyChunk source, Vector2? momentum, BodyChunk hitChunk,
        PhysicalObject.Appendage.Pos appendage, DamageType type, float damage, float stun)
    {
        LastSource = source;
        if (!RippleViolenceCheck(source)) return;
        AcceptedHits++;
        AppliedDamage += damage;
        if (State is HealthState health) health.health -= damage;
    }
}
