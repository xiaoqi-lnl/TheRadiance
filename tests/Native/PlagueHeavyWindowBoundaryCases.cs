using System;
using System.Collections;
using System.Reflection;
using TheRadiance;
using UnityEngine;

internal static partial class PlagueSeverityBoundaryCases
{
    internal static readonly (string Name, Action Test)[] CWindowCases = {
        ("C plague threshold and native life/death boundaries", ThresholdBoundaries),
        ("C plague real window lifecycle and protection", WindowLifecycle),
        ("C plague B pulse snapshots and death rewards", RewardBoundaries),
    };

    private static HealthState Health(Creature c) => (HealthState)c.State;
    private static object State(object host) => host.GetType().GetField("State", Private).GetValue(host);
    private static double Remaining(object host) => Convert.ToDouble(State(host).GetType()
        .GetProperty("HeavyWindowRemaining", All).GetValue(State(host)));
    private static double Endurance(object host) => (double)host.GetType().GetField("HealthEndurance", Private).GetValue(host);
    private static void Tick(Fixture f, int count = 1, Action duringNative = null)
    {
        for (int i = 0; i < count; i++) {
            On.RainWorldGame.orig_Update orig = self => duringNative?.Invoke();
            f.Call("GameUpdate", orig, f.Room.game);
        }
    }
    private static void RouteDamage(Fixture f, ProbeCreature c)
    {
        c.DamageReceiver = (source, damage) => {
            On.Creature.orig_Violence orig = (self, from, momentum, chunk, appendage, type, amount, stun) =>
                c.ReceiveDamage(from, amount);
            f.Call("Violence", orig, c, source, null, c.mainBodyChunk, null, Creature.DamageType.Blunt, damage, 0f);
        };
    }
    private static void ThresholdBoundaries()
    {
        var f = new Fixture();
        var c = f.Creature(); Health(c).health = 0.61f;
        f.Call("Infect", c, f.Owner.abstractCreature);
        object host = f.Host(c.abstractCreature);
        Equal("Light", Severity(host));
        RouteDamage(f, c);
        c.Violence(null, null, c.mainBodyChunk, null, Creature.DamageType.Blunt, 0.01f, 0f);
        Equal("Heavy", Severity(host)); Near(0.60f, Health(c).health); Near(8, Remaining(host));
        Health(c).health = 0.3f;
        f.Call("SkillHit", c, f.Owner);
        Near(0.3f, Health(c).health); Near(8, Remaining(host)); // no second heal
        var low = f.Creature(); Health(low).health = 0.30f;
        f.Call("Infect", low, f.Owner.abstractCreature);
        Equal("Heavy", Severity(f.Host(low.abstractCreature))); Near(0.60f, Health(low).health);
        var exact = f.Creature(); Health(exact).health = 0.60f;
        f.Call("Infect", exact, f.Owner.abstractCreature);
        Equal("Heavy", Severity(f.Host(exact.abstractCreature)));
        var high = f.Creature(); f.Call("Infect", high, f.Owner.abstractCreature);
        f.Call("SkillHit", high, f.Owner); Near(1, Health(high).health);
        var absent = f.Creature(false); f.Call("Infect", absent, f.Owner.abstractCreature);
        Equal("Light", Severity(f.Host(absent.abstractCreature)));
        f.Call("SkillHit", absent, f.Owner);
        Equal("Heavy", Severity(f.Host(absent.abstractCreature))); Near(8, Remaining(f.Host(absent.abstractCreature)));
        Equal(false, (bool)f.Call("Infect", f.Owner, f.Owner.abstractCreature));

        // Real SkillEffectMath.Hit must defer recovery through a species override that never calls base Violence.
        var survivor = f.Creature(); f.Call("Infect", survivor, f.Owner.abstractCreature);
        Equal(true, f.SkillDamage(survivor, 0.7f)); Near(0.60f, Health(survivor).health);
        var unconverted = f.Creature(); f.Call("Infect", unconverted, f.Owner.abstractCreature);
        object deadHost = f.Host(unconverted.abstractCreature);
        unconverted.DamageReceiver = (source, damage) => {
            Near(1, Health(unconverted).health); // no premature heal before native damage
            unconverted.ReceiveDamage(source, damage);
            f.Kill(unconverted, f.Owner.abstractCreature);
        };
        Equal(true, f.SkillDamage(unconverted, 2f));
        Equal(true, unconverted.dead); Near(0, Remaining(deadHost));
        if (Health(unconverted).health > 0) throw new Exception("native lethal hit was rescued");
        var newLethal = f.Creature(); Health(newLethal).health = 0.3f;
        object newDeadHost = null;
        newLethal.DamageReceiver = (source, damage) => {
            Near(0.3f, Health(newLethal).health);
            newDeadHost = f.Host(newLethal.abstractCreature);
            newLethal.ReceiveDamage(source, damage); f.Kill(newLethal, f.Owner.abstractCreature);
        };
        f.SkillDamage(newLethal, 1f); Equal(true, newLethal.dead); Near(0, Remaining(newDeadHost));
        var direct = f.Creature(); f.Call("Infect", direct, f.Owner.abstractCreature);
        Health(direct).health = 0.2f; f.Owner.room = null;
        Tick(f); Near(0.60f, Health(direct).health); Near(8, Remaining(f.Host(direct.abstractCreature)));
        ExternalSpeciesBoundaries();
    }
    private static void ExternalSpeciesBoundaries()
    {
        var f = new Fixture();
        Type hooks = typeof(Plugin).Assembly.GetType("TheRadiance.PlagueDamageHooks")
            ?? throw new Exception("missing outermost native species damage hooks");
        object bridge = Activator.CreateInstance(hooks, All, null,
            new object[] { new Action<Creature, Action>((c, action) => f.Call("ScopeNativeDamage", c, action)), null }, null);
        MethodInfo attach = hooks.GetMethod("Attach", All);
        MethodInfo detach = hooks.GetMethod("Detach", All);
        attach.Invoke(bridge, null);
        try
        {
        MethodInfo create = hooks.GetMethod("CreateHandler", All);
        // Every installed native override must expose a compatible, constructible On adapter.
        var events = (System.Collections.Generic.IEnumerable<EventInfo>)hooks.GetMethod("NativeEvents",
            BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, null);
        int adapters = 0;
        foreach (EventInfo e in events) { create.Invoke(bridge, new object[] { e }); adapters++; }
        if (adapters == 0) throw new Exception("native override discovery was empty");
        var scavenger = f.Species<Scavenger>();
        typeof(PhysicalObject).GetProperty("bodyChunks").GetSetMethod(true).Invoke(scavenger, new object[] {
            new[] { new BodyChunk(scavenger, 0, Vector2.zero, 5f, 1f),
                new BodyChunk(scavenger, 1, Vector2.zero, 5f, 1f),
                new BodyChunk(scavenger, 2, Vector2.zero, 5f, 1f) }
        });
        Health(scavenger).health = 0.61f;
        f.Call("Infect", scavenger, f.Owner.abstractCreature);
        object host = f.Host(scavenger.abstractCreature);
        // The actual On.Scavenger adapter must hold C recovery until the complete receiver returns.
        var scavengerHook = (On.Scavenger.hook_Violence)create.Invoke(bridge, new object[] { typeof(On.Scavenger).GetEvent("Violence") });
        On.Scavenger.orig_Violence scavengerNative = (self, source, momentum, chunk, appendage, type, damage, stun) => {
            On.Creature.orig_Violence baseNative = (c, from, m, hit, ap, t, d, st) => Health(c).health = -0.09909f;
            f.Call("Violence", baseNative, self, source, momentum, chunk, appendage, type, damage, stun);
            // Native Scavenger.Violence's post-base lethal condition: cannot be preempted by C healing.
            if (damage > 0.5f && Health(self).health < 0f) f.Kill(self, null);
        };
        scavengerHook(scavengerNative, scavenger, null, null, scavenger.mainBodyChunk, null,
            Creature.DamageType.Blunt, 0.6f, 0f);
        Equal(true, scavenger.dead); Near(0, Remaining(host));
        if (Health(scavenger).health >= 0) throw new Exception("post-base lethal check was rescued");

        f.Owner.room = null;
        var lizard = f.Species<Lizard>(); Health(lizard).health = 0.61f;
        f.Call("Infect", lizard, f.Owner.abstractCreature);
        var lizardHook = (On.Lizard.hook_Violence)create.Invoke(bridge, new object[] { typeof(On.Lizard).GetEvent("Violence") });
        On.Lizard.orig_Violence lizardNative = (self, source, momentum, chunk, appendage, type, damage, stun) =>
            Health(self).health -= damage; // Native Lizard receiver bypasses base Violence.
        lizardHook(lizardNative, lizard, null, null, lizard.mainBodyChunk, null, Creature.DamageType.Blunt, 0.2f, 0f);
        Equal("Heavy", Severity(f.Host(lizard.abstractCreature)));
        Near(0.60f, Health(lizard).health); Near(8, Remaining(f.Host(lizard.abstractCreature)));
        Tick(f, 10); double before = Remaining(f.Host(lizard.abstractCreature));
        On.Lizard.orig_Violence throws = (self, source, momentum, chunk, appendage, type, damage, stun) =>
            throw new InvalidOperationException("native override failure");
        try { lizardHook(throws, lizard, null, null, lizard.mainBodyChunk, null, Creature.DamageType.Blunt, 0.2f, 0f); }
        catch (InvalidOperationException) { }
        Tick(f); Near(before - 0.025, Remaining(f.Host(lizard.abstractCreature)));
        }
        finally { detach.Invoke(bridge, null); }
    }
    private static void WindowLifecycle()
    {
        var f = new Fixture(); var c = f.Creature();
        f.Call("Infect", c, f.Owner.abstractCreature);
        object host = f.Host(c.abstractCreature);
        f.Owner.room = null;
        Tick(f, 1, () => { Health(c).health = 0.3f; });
        Near(8, Remaining(host)); // completion update is not one of the 320 subsequent steps
        Tick(f, 100); Near(5.5, Remaining(host)); Near(0, c.AppliedDamage); Near(0, f.Recovered);
        f.Room.game.pauseUpdate = true; Tick(f, 20); f.Room.game.pauseUpdate = false;
        Near(5.5, Remaining(host));
        c.abstractCreature.realizedCreature = null; Tick(f, 20);
        var replacement = f.Creature();
        f.AbstractRoom.creatures.Remove(replacement.abstractCreature);
        replacement.abstractPhysicalObject = c.abstractCreature;
        c.abstractCreature.realizedCreature = replacement;
        c = replacement;
        Health(c).health = 0.4f;
        Near(5.5, Remaining(host));
        f.Room.world.activeRooms.Remove(f.Room); Tick(f, 20); f.Room.world.activeRooms.Add(f.Room);
        Near(5.5, Remaining(host));
        c.room = null; Tick(f, 20); c.room = f.Room; // between rooms
        Near(5.5, Remaining(host));
        var destination = new Fixture();
        destination.Room.game = f.Room.game; destination.Room.world = f.Room.world;
        f.Room.world.activeRooms.Add(destination.Room);
        c.room = destination.Room; Tick(f); Near(5.475, Remaining(host));
        c.room = f.Room;
        f.Owner.room = f.Room; f.Call("SkillHit", c, f.Owner); f.Owner.room = null;
        Near(5.475, Remaining(host)); Near(0.4f, Health(c).health);
        Health(c).health = 0.6f;
        RouteDamage(f, c);
        Tick(f, 219); Near(0, Remaining(host)); Near(0, c.AppliedDamage); Near(0, f.Recovered);
        Tick(f, 39); Near(0, c.AppliedDamage);
        Tick(f); Near(0.5, c.AppliedDamage); Near(1.5, f.Recovered); Near(0.1f, Health(c).health);
        // State and window survive replacement of the realized object, not only temporary abstraction.
        Health(c).health = 0.2f; Tick(f);
        Near(0, Remaining(host)); Near(0.2f, Health(c).health);
        On.Creature.orig_Grab grab = (self, obj, grasp, chunk, share, dominance, equal, pacifying) => true;
        Equal(false, (bool)f.Call("Grab", grab, c, f.Owner, 0, 0,
            Creature.Grasp.Shareability.CanOnlyShareWithNonExclusive, 1f, false, false));
        f.Call("Shutdown", new On.RainWorldGame.orig_ShutDownProcess(self => {}), f.Room.game);
        Equal(false, f.HasHost(c.abstractCreature));
    }
    private static void RewardBoundaries()
    {
        var f = new Fixture(); var c = f.Creature(); Health(c).health = 0.8f;
        c.Template.baseDamageResistance = 2f;
        f.Call("Infect", c, f.Owner.abstractCreature); object host = f.Host(c.abstractCreature);
        RouteDamage(f, c); f.Owner.room = null;
        Tick(f, 40); Near(0.60f, Health(c).health); Near(1, f.Recovered); Near(8, Remaining(host));
        Near(2, Endurance(host)); // C recovery must not resample B's fixed H
        Tick(f, 320); Near(1, f.Recovered);
        Tick(f, 40); Near(2.5, f.Recovered); Near(0.5, c.AppliedDamage - 0.25);
        foreach (float h in new[] { 1f, 100f }) {
            var d = new Fixture(); var victim = d.Creature(); victim.Template.baseDamageResistance = h;
            d.Call("Infect", victim, d.Owner.abstractCreature); d.Call("SkillHit", victim, d.Owner);
            object dh = d.Host(victim.abstractCreature); Near(8, Remaining(dh));
            var other = d.AddPlayer("Radiance");
            Type faithType = typeof(Plugin).Assembly.GetType("TheRadiance.FaithState", true);
            object faith = Activator.CreateInstance(faithType, All, null, new object[] { 98d, 0d }, null);
            // Capture requests from B's real death queue before using A's existing cap/death contract.
            d.Owner.room = null; d.Kill(victim, other.abstractCreature); d.Kill(victim, other.abstractCreature);
            d.FlushDeaths();
            Near(h == 1f ? 7.5 : 45, d.Recovered); Equal(false, d.RecoveredBy.ContainsKey(other));
            faithType.GetMethod("Recover", All).Invoke(faith, new object[] { d.Recovered });
            Near(100, Convert.ToDouble(faithType.GetProperty("Remaining", All).GetValue(faith)));
            object deadFaith = Activator.CreateInstance(faithType, All, null, new object[] { 0d, 0d }, null);
            faithType.GetMethod("Tick", All).Invoke(deadFaith, new object[] { 0.025, true, false, 0d });
            Near(0, (double)faithType.GetMethod("Recover", All).Invoke(deadFaith, new object[] { d.Recovered }));
            d.FlushDeaths(); Near(h == 1f ? 7.5 : 45, d.Recovered);
        }
    }
}
