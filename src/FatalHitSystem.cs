using System;
using System.Runtime.CompilerServices;

namespace TheRadiance;

// Fatality is driven only by native hit callbacks: successful Lizard bites, actual
// Bite-type Violence from Vultures, and PuffBall direct collision acceptance.
internal sealed class FatalHitSystem
{
    private readonly Func<Player, bool> isRadiance;
    private readonly ConditionalWeakTable<Player, object> resolving = new();
    private BiteContext biteContext;

    private sealed class BiteContext
    {
        internal Player Target;
        internal bool NativeBiteDamage;
        internal BiteContext Previous;
    }

    internal FatalHitSystem(Func<Player, bool> isRadiance) => this.isRadiance = isRadiance;

    internal void Attach()
    {
        On.Lizard.Bite += LizardBite;
        On.Creature.Violence += CreatureViolence;
        On.PuffBall.HitSomething += PuffBallHitSomething;
    }

    internal void Detach()
    {
        On.Lizard.Bite -= LizardBite;
        On.Creature.Violence -= CreatureViolence;
        On.PuffBall.HitSomething -= PuffBallHitSomething;
    }

    private void LizardBite(On.Lizard.orig_Bite orig, Lizard self, BodyChunk chunk)
    {
        Player target = chunk?.owner as Player;
        Creature.Grasp previousGrasp = self.grasps != null && self.grasps.Length > 0 ? self.grasps[0] : null;
        bool nativeEarlyReturn = (previousGrasp != null && (self.grabbedBy == null || self.grabbedBy.Count == 0))
            || (target != null && target.newToRoomInvinsibility > 0);
        if (target == null || !SameRoomAndLayer(self, target))
        {
            orig(self, chunk);
            return;
        }

        var context = new BiteContext { Target = target, Previous = biteContext };
        biteContext = context;
        try
        {
            orig(self, chunk);
            if (nativeEarlyReturn || target.dead) return;

            Creature.Grasp currentGrasp = self.grasps != null && self.grasps.Length > 0 ? self.grasps[0] : null;
            bool newlyGrabbedTarget = currentGrasp != null && currentGrasp != previousGrasp
                && currentGrasp.grabbed == target;
            if (newlyGrabbedTarget || context.NativeBiteDamage) KillOnce(target);
        }
        finally { biteContext = context.Previous; }
    }

    private void CreatureViolence(On.Creature.orig_Violence orig, Creature self, BodyChunk source,
        UnityEngine.Vector2? directionAndMomentum, BodyChunk hitChunk,
        PhysicalObject.Appendage.Pos onAppendagePos, Creature.DamageType type, float damage, float stunBonus)
    {
        orig(self, source, directionAndMomentum, hitChunk, onAppendagePos, type, damage, stunBonus);
        if (self is not Player player || type != Creature.DamageType.Bite
            || source?.owner is not Creature attacker || !SameRoomAndLayer(attacker, player)) return;

        if (attacker is Lizard && biteContext?.Target == player)
        {
            biteContext.NativeBiteDamage = true;
            return;
        }
        if (attacker is Lizard or Vulture) KillOnce(player);
    }

    private bool PuffBallHitSomething(On.PuffBall.orig_HitSomething orig, PuffBall self,
        SharedPhysics.CollisionResult result, bool eu)
    {
        bool directRadianceTarget = result.chunk?.owner is Player player && isRadiance(player);
        bool hit = orig(self, result, eu);
        if (hit && directRadianceTarget && result.chunk?.owner is Player target)
            KillOnce(target);
        return hit;
    }

    private void KillOnce(Player player)
    {
        if (player == null || player.dead || !isRadiance(player) || resolving.TryGetValue(player, out _)) return;
        resolving.Add(player, new object());
        try { player.Die(); }
        finally { resolving.Remove(player); }
    }

    private static bool SameRoomAndLayer(PhysicalObject attacker, Player target) =>
        attacker?.room != null && target?.room == attacker.room
        && (attacker.abstractPhysicalObject.rippleLayer == target.abstractPhysicalObject.rippleLayer
            || attacker.abstractPhysicalObject.rippleBothSides || target.abstractPhysicalObject.rippleBothSides);
}
