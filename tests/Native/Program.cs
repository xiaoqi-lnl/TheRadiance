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
            ("D2 P2 real Plague protection covers immediate and deferred bites without swallowing orig", FatalHitNativeCases.RunPlagueProtection),
            ("D2 fatal-hit hooks attach/detach and death is target-gated, deduplicated, and exception-safe", FatalHitNativeCases.Run),
            ("D2 confirmed native bites and PuffBall direct hits kill Radiance only", FatalHitNativeCases.RunConfirmedHits),
            ("D2 false-trigger controls: actual grabs, area smoke, misses and invincibility do not kill", FatalHitNativeCases.RunRejectedTriggers),
            ("Plague adapters retain their owning instance with no Attach and when stacked", PlagueAdapterInstanceOwnership),
            ("BigSpider HookGen typed static handler registers and detaches", BigSpiderTypedHookLifecycle),
            ("Plague production C hook registration attaches every declared Violence event and detaches", PlagueHookRegistrationLifecycle),
            ("DamageDiag snapshots capture current rank and actual damage once per session event", FaceLaserPluginTests.DamageDiagnosticSnapshotsAreBounded),
            ("D1 HUD feedback dims and bobs real native food pips without changing channels", FaithHudFeedbackNativeCases.RunAll),
            ("Beam attachment cancels flight before native physics", FlightBeamTests.CancelBeforeNativeUpdate),
            ("Beam body and animation states count as flight support", FlightBeamTests.SupportStates),
            ("Beam departure jump requires a fresh airborne press for flight", FlightBeamTests.JumpOffNeedsNewPress),
            ("Beam grab cancels flight and cannot immediately reopen it", FlightBeamTests.GrabCancelsFlight),
            ("Beam tile brushing without attachment preserves flight", FlightBeamTests.BrushingDoesNotCancel),
            ("Darkness interrupted sword stays consumed until real Throw release and fresh press", FaceLaserPluginTests.DarknessInterruptedSwordRequiresRealThrowRelease),
            ("Darkness tier3 cancels pending laser without dropping flight or queuing a held key", FaceLaserPluginTests.DarknessInterruptionCancelsCastWithoutDroppingFlight),
            ("Darkness laser recalculates only the remaining darkness windup and commits the final profile", FaceLaserPluginTests.DarknessLaserRecalculatesOnlyDarknessWindup),
            ("Darkness current-tier mapping updates all consumers, flight budget and release guards", FaceLaserPluginTests.DarknessEffectiveTierConsumersAndReleaseGuards),
            ("Skill learning gates airborne movement meditation through PlayerUpdate", FaceLaserPluginTests.SkillLearningAirMeditationUsesCurrentTier),
            ("L grace PlayerUpdate selection, permission recheck and exact spend", FaceLaserPluginTests.LaserInputGraceThroughPlayerUpdate),
            ("B combat feedback: actual laser/spikes/rain hit audio, deduplication, empty shot and particle lifecycle", FaceLaserPluginTests.CombatFeedbackHitsAndParticles),
            ("Face laser priority, exact spend, cooldown and true throw release run through Plugin.PlayerUpdate", FaceLaserPluginTests.ValidIntentAndLowFaithBlockSwordThroughPlayerUpdate),
            ("A2 held up+I spikes and down+I rain repeat through warning, cooldown and real PlayerUpdate resolve", FaceLaserPluginTests.HeldIGroundSkillsRepeatThroughPlayerUpdate),
            ("Curved feather mesh preserves artwork geometry", FeatherGraphicsTests.Run),
            ("Meditation closed-eye draw uses production graphics hook and restores native state", MeditationEyesTests.Run),
            ("Meditation arm draw uses interpolated native shoulders and restores temporary pose", MeditationArmPoseTests.Run),
            ("C2 self glow radius tiers, native pending radius and production lifecycle hooks", SelfGlowNativeCases.Run),
            ("Game shutdown releases owned effects through the production hook", FaceLaserPluginTests.ShutdownReleasesOwnedEffects),
            ("PR20 Radiance Player.Die gate, independent optional assets, death fade, and room cleanup", RadianceDeathPresentationCases.Run),
            ("C meditation presentation: real edge, pause, rank, independent views and room reset", MeditationPresentationTests.Run),
            ("C meditation presentation: actual PlayerUpdate edge and audio request boundary", FaceLaserPluginTests.MeditationPresentationThroughPlayerUpdate),
            ("Shared teleport preview, source-change cancellation, real pause observation and preparing mutual exclusion run through Plugin.PlayerUpdate", FaceLaserPluginTests.SharedTeleportMeditationThroughPlayerUpdate),
#if HAS_DMS
            ("DMS default registration preserves choices through the real DMS merge", DmsDefaultSkinBindingTests.Run),
#endif
            ("Production IsTarget accepts a neutral and the plague callback preserves repeat eligibility", () => {
                var f = new SwordTargetFixture();
                True(f.IsTarget()); // Neutral, uninfected acquisition must be eligible.
                f.SetSnapshot(true);
                f.InstallCallback();
                True(f.IsTarget()); // Same production IsTarget path used by lock, collision and final hit.
                True(f.IsTarget()); // Subsequent sword remains eligible after infection changes relationships.
                f.SetSnapshot(false);
                False(f.IsTarget());
            }),
            ("Production IsTarget allows neutral without callback but protects players and dead", () => {
                var f = new SwordTargetFixture();
                False(f.IsTarget(f.Owner));
                f.SetDead(true);
                False(f.IsTarget());
                f.SetDead(false);
                True(f.IsTarget());
            }),
            ("Production IsTarget preserves weapon and ripple-layer filters before plague callback", () => {
                var f = new SwordTargetFixture();
                f.InstallCallback(alwaysTrue: true);
                f.SetWeaponEligibility(false);
                False(f.IsTarget());
                f.SetWeaponEligibility(true);
                f.SetRippleLayers(0, 1);
                False(f.IsTarget());
                f.SetRippleBothSides(true);
                True(f.IsTarget());
            }),
            ("Production IsTarget preserves room, deletion and body-chunk filters", () => {
                var f = new SwordTargetFixture();
                f.InstallCallback(alwaysTrue: true);
                f.SetRoomMismatch();
                False(f.IsTarget());
                f.SetRoomMatch();
                f.SetDeleted(true);
                False(f.IsTarget());
                f.SetDeleted(false);
                f.SetNoChunks();
                False(f.IsTarget());
            }),
            ("Current companion protection precedes a stale positive infection snapshot", () => {
                var f = new SwordTargetFixture();
                f.SetSnapshot(true);
                f.InstallCallback();
                True(f.IsTarget());
                f.SetRecognizedCompanion();
                False(f.IsTarget());
                False(f.ShouldTarget(true, true, false));
                False(f.ShouldTarget(true, false, true));
                False(f.ShouldTarget(true, null, true));
            }),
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
        cases = cases.Concat(PlagueSeverityBoundaryCases.Cases).Concat(PlagueSeverityBoundaryCases.CWindowCases).ToArray();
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

    private static void PlagueHookRegistrationLifecycle()
    {
        var messages = new System.Collections.Generic.List<string>();
        var type = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.PlagueSystem", true);
        var system = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
            new object[] { new Func<Player, bool>(_ => false), new Func<Player, double, double>((_, amount) => amount),
                0.25f, 1d, 5d, 30d, 120f, new Action<string>(messages.Add) }, null);
        try
        {
            var hooksType = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.PlagueDamageHooks", true);
            var damageHooks = hooksType.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                new[] { typeof(Action<Creature, Action>), typeof(Action<string>) }, null)
                .Invoke(new object[] { new Action<Creature, Action>((_, action) => action()), new Action<string>(messages.Add) });
            var events = (System.Collections.IEnumerable)hooksType.GetMethod("NativeEvents", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
            EventInfo bigSpider = null;
            foreach (EventInfo candidate in events) if (candidate.DeclaringType.FullName == "On.BigSpider") bigSpider = candidate;
            if (bigSpider != null)
            {
                Delegate adapter = (Delegate)hooksType.GetMethod("CreateHandler", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(damageHooks, new object[] { bigSpider });
                Console.WriteLine("production adapter method=" + adapter.Method + " target=" + (adapter.Target == null ? "<null>" : adapter.Target.GetType().FullName) +
                    " parameters=" + string.Join(",", adapter.Method.GetParameters().Select(p => p.ParameterType.FullName)));
            }
            try { type.GetMethod("Attach", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(system, null); }
            catch (TargetInvocationException exception) { throw new Exception(string.Join("\n", messages) + "\n" + exception.InnerException); }
            int count = 0;
            foreach (EventInfo hook in events)
            {
                count++;
                if (!messages.Contains("Plague C native hook registered: " + hook.DeclaringType.FullName + "." + hook.Name))
                    throw new Exception("C registration log missing for " + hook.DeclaringType.FullName + "." + hook.Name);
            }
            if (count == 0) throw new Exception("No declared native Violence events were registered.");
        }
        finally
        {
            type.GetMethod("Detach", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(system, null);
        }
    }

    private static void BigSpiderTypedHookLifecycle()
    {
        On.BigSpider.hook_Violence handler = BigSpiderViolenceProbe;
        Console.WriteLine("typed handler method=" + handler.Method + " target=" + (handler.Target == null ? "<null>" : handler.Target.GetType().FullName) +
            " parameters=" + string.Join(",", handler.Method.GetParameters().Select(p => p.ParameterType.FullName)));
        On.BigSpider.Violence += handler;
        try { On.BigSpider.Violence -= handler; }
        catch { throw; }
    }

    private static void PlagueAdapterInstanceOwnership()
    {
        var hooksType = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.PlagueDamageHooks", true);
        var constructor = hooksType.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            new[] { typeof(Action<Creature, Action>) }, null);
        int firstScopes = 0, secondScopes = 0, nativeCalls = 0;
        object first = constructor.Invoke(new object[] { new Action<Creature, Action>((_, action) => { firstScopes++; action(); }) });
        object second = constructor.Invoke(new object[] { new Action<Creature, Action>((_, action) => { secondScopes++; action(); }) });
        EventInfo hook = typeof(On.BigSpider).GetEvent("Violence");
        MethodInfo create = hooksType.GetMethod("CreateHandler", BindingFlags.Instance | BindingFlags.NonPublic);
        On.BigSpider.hook_Violence firstHandler = (On.BigSpider.hook_Violence)create.Invoke(first, new object[] { hook });
        On.BigSpider.hook_Violence secondHandler = (On.BigSpider.hook_Violence)create.Invoke(second, new object[] { hook });
        BigSpider target = Bare<NativeHookProbeBigSpider>();
        var abstractCreature = Bare<AbstractCreature>();
        Type fixtureType = typeof(PlagueSeverityBoundaryCases).GetNestedType("Fixture", BindingFlags.NonPublic);
        abstractCreature.creatureTemplate = (CreatureTemplate)fixtureType
            .GetMethod("Template", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        abstractCreature.state = new HealthState(abstractCreature);
        abstractCreature.realizedCreature = target;
        target.abstractPhysicalObject = abstractCreature;
        typeof(PhysicalObject).GetProperty("bodyChunks").GetSetMethod(true).Invoke(target,
            new object[] { new[] { new BodyChunk(target, 0, Vector2.zero, 5f, 1f) } });
        On.BigSpider.orig_Violence native = (self, source, momentum, chunk, appendage, type, damage, stun) => nativeCalls++;

        // Original contract: a newly created adapter is immediately usable without global Attach.
        secondHandler(native, target, null, null, null, null, Creature.DamageType.Blunt, 0f, 0f);
        Equal(0, firstScopes); Equal(1, secondScopes); Equal(1, nativeCalls);

        MethodInfo attach = hooksType.GetMethod("Attach", BindingFlags.Instance | BindingFlags.NonPublic);
        MethodInfo detach = hooksType.GetMethod("Detach", BindingFlags.Instance | BindingFlags.NonPublic);
        bool firstAttached = false, secondAttached = false;
        try
        {
            attach.Invoke(first, null); firstAttached = true;
            secondHandler = (On.BigSpider.hook_Violence)create.Invoke(second, new object[] { hook });
            attach.Invoke(second, null); secondAttached = true;
            target.Violence(null, null, target.mainBodyChunk, null, Creature.DamageType.Blunt, 0f, 0f);
            Equal(1, firstScopes); Equal(2, secondScopes);

            detach.Invoke(first, null); firstAttached = false;
            target.Violence(null, null, target.mainBodyChunk, null, Creature.DamageType.Blunt, 0f, 0f);
            Equal(1, firstScopes); Equal(3, secondScopes);
        }
        finally
        {
            if (secondAttached) detach.Invoke(second, null);
            if (firstAttached) detach.Invoke(first, null);
        }
    }

    private static void BigSpiderViolenceProbe(On.BigSpider.orig_Violence orig, BigSpider self,
        BodyChunk source, Vector2? momentum, BodyChunk hitChunk, PhysicalObject.Appendage.Pos appendage,
        Creature.DamageType type, float damage, float stun)
    {
        orig(self, source, momentum, hitChunk, appendage, type, damage, stun);
    }

    private sealed class NativeHookProbeBigSpider : BigSpider
    {
        private NativeHookProbeBigSpider() : base(null, null) { }
        public override void Stun(int st) { }
    }

    internal static T Bare<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Equal(int expected, int actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Near(double expected, double actual) { if (Math.Abs(expected - actual) > 0.00001) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Same(object expected, object actual) { if (!ReferenceEquals(expected, actual)) throw new Exception("wrong source or kill attribution"); }
    private static void True(bool value) { if (!value) throw new Exception("expected true"); }
    private static void False(bool value) { if (value) throw new Exception("expected false"); }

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

    private sealed class SwordTargetFixture
    {
        private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        internal readonly Player Owner = Bare<Player>();
        internal readonly ProbeCreature Target = Bare<ProbeCreature>();
        private AbstractCreature ownerPhysical;
        private AbstractCreature targetPhysical;
        private readonly object plague;
        private readonly IDictionary hosts;
        private readonly object host;
        private readonly Type plagueType;
        private readonly Type hostType;
        private readonly Type swordType;

        internal SwordTargetFixture()
        {
            ownerPhysical = ConfigureCreature(Owner);
            targetPhysical = ConfigureCreature(Target);
            plagueType = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.PlagueSystem", true);
            swordType = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.FlyingSword", true);
            plague = Activator.CreateInstance(plagueType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { new Func<Player, bool>(_ => true), new Func<Player, double, double>((_, amount) => amount), 0.25f, 1d, 5d, 30d, 120f, null }, null);
            hosts = (IDictionary)plagueType.GetField("hosts", All).GetValue(plague);
            hostType = plagueType.GetNestedType("Host", BindingFlags.NonPublic);
            host = Activator.CreateInstance(hostType, true);
            hostType.GetField("Creature", All).SetValue(host, Target.abstractCreature);
            hostType.GetField("Owner", All).SetValue(host, Owner.abstractCreature);
            (hostType.GetField("OriginallyAttackable", All) ?? hostType.GetField("OriginallyHostile", All)).SetValue(host, true);
            hosts.Add(Target.abstractCreature, host);
        }

        private static AbstractCreature ConfigureCreature(Creature creature)
        {
            var abs = Bare<AbstractCreature>();
            abs.creatureTemplate = Bare<CreatureTemplate>();
            abs.state = new HealthState(abs);
            abs.realizedCreature = creature;
            Set(creature, "abstractPhysicalObject", abs);
            Set(creature, "bodyChunks", new[] { new BodyChunk(creature, 0, Vector2.zero, 5f, 1f) });
            Set(creature, "canBeHitByWeapons", true);
            Set(abs, "rippleLayer", 0);
            Set(abs, "rippleBothSides", false);
            return abs;
        }

        private static void Set(object instance, string name, object value)
        {
            Type type = instance.GetType();
            for (; type != null; type = type.BaseType) {
                PropertyInfo property = type.GetProperty(name, All);
                if (property?.GetSetMethod(true) != null) { property.SetValue(instance, value, null); return; }
                FieldInfo field = type.GetField(name, All);
                if (field != null) { field.SetValue(instance, value); return; }
                field = type.GetField("<" + name + ">k__BackingField", All);
                if (field != null) { field.SetValue(instance, value); return; }
            }
            throw new Exception("Could not initialize native fixture member " + name);
        }

        internal void InstallCallback(bool alwaysTrue = false)
        {
            MethodInfo callback = plagueType.GetMethod("SwordTarget", BindingFlags.Instance | BindingFlags.NonPublic);
            Func<Creature, Player, bool?> del = (creature, owner) => alwaysTrue ? true : (bool?)callback.Invoke(plague, new object[] { creature, owner });
            swordType.GetField("TargetOverride", All).SetValue(null, del);
        }
        internal void SetSnapshot(bool value)
        {
            FieldInfo snapshot = hostType.GetField("OriginallyAttackable", All) ?? hostType.GetField("OriginallyHostile", All);
            snapshot.SetValue(host, value);
        }
        internal void SetWeaponEligibility(bool value) => Set(Target, "canBeHitByWeapons", value);
        internal void SetRecognizedCompanion()
        {
            var ai = Bare<LizardAI>();
            var tracker = Bare<FriendTracker>();
            Set(tracker, "friend", Owner);
            Set(ai, "friendTracker", tracker);
            FieldInfo abstractAI = typeof(AbstractCreature).GetField("abstractAI", All);
            object wrapper = FormatterServices.GetUninitializedObject(abstractAI.FieldType);
            Set(wrapper, "RealAI", ai);
            abstractAI.SetValue(Target.abstractCreature, wrapper);
        }
        internal void SetDead(bool value) => Set(Target, "dead", value);
        internal void SetRoomMismatch() => Set(Target, "room", Bare<Room>());
        internal void SetRoomMatch() => Set(Target, "room", Owner.room);
        internal void SetDeleted(bool value) => Set(Target, "slatedForDeletetion", value);
        internal void SetNoChunks() => Set(Target, "bodyChunks", Array.Empty<BodyChunk>());
        internal bool ShouldTarget(bool companion, bool? snapshot, bool eligible) => (bool)typeof(TheRadiance.Plugin).Assembly
            .GetType("TheRadiance.SwordMath", true).GetMethod("ShouldTarget", BindingFlags.Static | BindingFlags.NonPublic)
            .Invoke(null, new object[] { companion, snapshot, eligible });
        internal void SetRippleLayers(int ownerLayer, int targetLayer) { Set(ownerPhysical, "rippleLayer", ownerLayer); Set(targetPhysical, "rippleLayer", targetLayer); }
        internal void SetRippleBothSides(bool value) => Set(ownerPhysical, "rippleBothSides", value);
        internal bool IsTarget(Creature creature = null) => (bool)swordType.GetMethod("IsTarget", All).Invoke(null, new object[] { creature ?? Target, Owner });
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
                0.25f, 1d, 5d, 30d, 120f, null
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
    internal Action<BodyChunk, float> DamageReceiver;
    public override void Violence(BodyChunk source, Vector2? momentum, BodyChunk hitChunk,
        PhysicalObject.Appendage.Pos appendage, DamageType type, float damage, float stun)
    {
        if (DamageReceiver != null) { DamageReceiver(source, damage); return; }
        ReceiveDamage(source, damage);
    }
    internal void ReceiveDamage(BodyChunk source, float damage)
    {
        LastSource = source;
        if (!RippleViolenceCheck(source)) return;
        AcceptedHits++;
        AppliedDamage += damage;
        if (State is HealthState health) health.health -= damage;
    }
}
