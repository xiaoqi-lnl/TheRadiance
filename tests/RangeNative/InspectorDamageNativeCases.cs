using System;
using UnityEngine;

internal static partial class Program
{
    private static void InspectorActiveSkillNativeDamageRoute()
    {
        var f = new Fixture();
        var swordType = Plugin.GetType("TheRadiance.FlyingSword", true);
        var targetField = swordType.GetField("TargetOverride", Hidden);
        var beforeHitField = swordType.GetField("BeforeHit", Hidden);
        var hitScopeField = swordType.GetField("HitScope", Hidden);
        object priorTarget = targetField.GetValue(null), priorBeforeHit = beforeHitField.GetValue(null), priorHitScope = hitScopeField.GetValue(null);
        var priorProbe = InspectorDamageProbe.InfectedBeforeDamage;
        try
        {
            targetField.SetValue(null, Delegate.CreateDelegate(targetField.FieldType, f.Plague, "SwordTarget"));
            beforeHitField.SetValue(null, Delegate.CreateDelegate(beforeHitField.FieldType, f.Plague, "SkillHit"));
            hitScopeField.SetValue(null, Delegate.CreateDelegate(hitScopeField.FieldType, f.Plague, "ScopeSkillHit"));
            var swordInspector = Make<InspectorDamageProbe>(f.Room, 150f, 100f);
            Set(swordInspector, "activeEye", -1);
            f.Room.abstractRoom.creatures.Add(swordInspector.abstractCreature);
            var skillInspector = Make<InspectorDamageProbe>(f.Room, 220f, 100f);
            Set(skillInspector, "activeEye", -1);
            f.Room.abstractRoom.creatures.Add(skillInspector.abstractCreature);
            InspectorDamageProbe.InfectedBeforeDamage = c => f.Hosts.Contains(c.abstractCreature);

            // Exercise the actual FlyingSword hit method (the collision/target gate is
            // checked separately below through the shared path).
            var swordCtor = swordType.GetConstructor(Hidden, null,
                new[] { typeof(Player), typeof(Creature), typeof(float), typeof(Action<string>) }, null);
            var sword = swordCtor.Invoke(new object[] { f.Owner, swordInspector, 7f, null });
            Set(sword, "room", f.Room);
            var flyingHit = swordType.GetMethod("Hit", Hidden);
            try
            {
                flyingHit.Invoke(sword, new object[] { swordInspector.mainBodyChunk });
            }
            catch (System.Reflection.TargetInvocationException ex)
                when (ex.InnerException is System.Security.SecurityException e &&
                      e.Message.Contains("ECall") && e.StackTrace.Contains("FlyingSword.Impact") &&
                      swordInspector.AcceptedHits == 1)
            {
                Console.WriteLine("Unity Impact ECall unavailable after confirmed hit; impact FX not tested.");
            }
            True(swordInspector.LastSource == null, "FlyingSword should use Inspector's native internal-damage route");
            True(swordInspector.LastMomentum == Vector2.zero);
            Near(7f, swordInspector.LastDamage);
            Near(20f, swordInspector.LastStun);
            True(swordInspector.InfectedAtDamage, "FlyingSword infection must precede Violence");
            Equal(1, swordInspector.AcceptedHits);
            Equal(0, swordInspector.DeathCalls);

            // This is the shared production hit used by Orb, spikes, and sword rain.
            True((bool)Call(Plugin.GetType("TheRadiance.SkillEffectMath", true), "Hit", skillInspector,
                skillInspector.mainBodyChunk, f.Owner, Vector2.right, 10_000_000f,
                global::Creature.DamageType.Stab, f.Plague, Vector2.right));
            True(skillInspector.LastSource == null, "Radiance skill should enter Inspector's native internal-damage route");
            True(skillInspector.LastMomentum == Vector2.zero, "Inspector active skill hit should preserve zero-momentum behavior");
            Near(10_000_000f, skillInspector.LastDamage);
            Near(0f, skillInspector.LastStun);
            True(skillInspector.LastAppendage == null);
            True(skillInspector.InfectedAtDamage, "skill infection must happen before Violence");
            True(ReferenceEquals(skillInspector.killTag, f.Owner.abstractCreature), "skill kill tag must remain attributed to Radiance");
            Equal(1, skillInspector.AcceptedHits);
            Equal(0, skillInspector.DeathCalls); // The compatibility path forwards damage; it never forces Die.

            // Small and zero configured damage remain small and zero rather than becoming an unconditional kill.
            True((bool)Call(Plugin.GetType("TheRadiance.SkillEffectMath", true), "Hit", skillInspector,
                skillInspector.mainBodyChunk, f.Owner, Vector2.right, 0.1f,
                global::Creature.DamageType.Stab, f.Plague, Vector2.right));
            Near(0.1f, skillInspector.LastDamage);
            True((bool)Call(Plugin.GetType("TheRadiance.SkillEffectMath", true), "Hit", skillInspector,
                skillInspector.mainBodyChunk, f.Owner, Vector2.right, 0f,
                global::Creature.DamageType.Stab, f.Plague, Vector2.right));
            Near(0f, skillInspector.LastDamage);
            Equal(0, skillInspector.DeathCalls);

            // Ordinary creatures and non-Radiance owners keep the former body-chunk source.
            var ordinary = (RangeCreature)Creature(f.Room, 180f, 100f);
            True((bool)Call(Plugin.GetType("TheRadiance.SkillEffectMath", true), "Hit", ordinary,
                ordinary.mainBodyChunk, f.Owner, Vector2.right, 3f,
                global::Creature.DamageType.Stab, f.Plague, Vector2.right));
            True(ReferenceEquals(ordinary.LastSource, f.Owner.mainBodyChunk));
            var otherOwner = Make<Player>(f.Room, 100f, 100f);
            otherOwner.SlugCatClass = new SlugcatStats.Name("Survivor", false);
            var sourceType = Plugin.GetType("TheRadiance.SkillDamageSource", true);
            True(ReferenceEquals(Call(sourceType, "ForActiveHit", skillInspector, otherOwner), otherOwner.mainBodyChunk));
            True((Vector2?)Call(sourceType, "MomentumForActiveHit", skillInspector, f.Owner, Vector2.up) == Vector2.zero);
            True((Vector2?)Call(sourceType, "MomentumForActiveHit", ordinary, f.Owner, Vector2.up) == Vector2.up);
            True((Vector2?)Call(sourceType, "MomentumForActiveHit", skillInspector, otherOwner, Vector2.up) == Vector2.up);

            // Existing eligibility still gates before the adapted Violence call.
            skillInspector.abstractPhysicalObject.rippleLayer = 1;
            int prior = skillInspector.AcceptedHits;
            False((bool)Call(Plugin.GetType("TheRadiance.SkillEffectMath", true), "Hit", skillInspector,
                skillInspector.mainBodyChunk, f.Owner, Vector2.right, 10f,
                global::Creature.DamageType.Stab, f.Plague, Vector2.right));
            Equal(prior, skillInspector.AcceptedHits);
            skillInspector.abstractPhysicalObject.rippleLayer = f.Owner.abstractPhysicalObject.rippleLayer;
            Set(skillInspector, "dead", true);
            False((bool)Call(Plugin.GetType("TheRadiance.SkillEffectMath", true), "Hit", skillInspector,
                skillInspector.mainBodyChunk, f.Owner, Vector2.right, 10f,
                global::Creature.DamageType.Stab, f.Plague, Vector2.right));
            Equal(prior, skillInspector.AcceptedHits);
        }
        finally
        {
            targetField.SetValue(null, priorTarget);
            beforeHitField.SetValue(null, priorBeforeHit);
            hitScopeField.SetValue(null, priorHitScope);
            InspectorDamageProbe.InfectedBeforeDamage = priorProbe;
        }
    }

    private sealed class InspectorDamageProbe : MoreSlugcats.Inspector
    {
        private InspectorDamageProbe() : base(null, null) { }
        internal static System.Func<Creature, bool> InfectedBeforeDamage;
        internal int AcceptedHits, DeathCalls;
        internal BodyChunk LastSource;
        internal Vector2? LastMomentum;
        internal PhysicalObject.Appendage.Pos LastAppendage;
        internal float LastDamage, LastStun;
        internal bool InfectedAtDamage;

        public override void Violence(BodyChunk source, Vector2? momentum, BodyChunk hitChunk,
            PhysicalObject.Appendage.Pos appendage, Creature.DamageType type, float damage, float stun)
        {
            AcceptedHits++;
            LastSource = source;
            LastMomentum = momentum;
            LastAppendage = appendage;
            LastDamage = damage;
            LastStun = stun;
            InfectedAtDamage = InfectedBeforeDamage?.Invoke(this) ?? false;
        }

        public override void Die() => DeathCalls++;
    }
}
