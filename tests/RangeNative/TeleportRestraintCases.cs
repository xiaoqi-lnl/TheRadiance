using System;
using System.Collections.Generic;
using UnityEngine;

internal static partial class Program
{
    private static void TeleportNativeRestraints()
    {
        var f = new Fixture(); OpenRoom(f.Room); Pair(f.Owner);
        Set(f.Room, "updateList", new List<UpdatableAndDeletable>());
        object faith = NewFaith(10), state = NewTeleportState();

        var lizard = Make<Lizard>(f.Room, 280, 100);
        lizard.tongue = Bare<LizardTongue>();
        lizard.tongue.lizard = lizard;
        lizard.tongue.attached = f.Owner.mainBodyChunk;
        lizard.tongue.state = LizardTongue.State.Attatched;
        f.Room.updateList.Add(lizard);

        var other = Make<RangeCreature>(f.Room, 310, 100);
        var otherLizard = Make<Lizard>(f.Room, 320, 100);
        otherLizard.tongue = Bare<LizardTongue>();
        otherLizard.tongue.lizard = otherLizard;
        otherLizard.tongue.attached = other.mainBodyChunk;
        otherLizard.tongue.state = LizardTongue.State.Attatched;
        f.Room.updateList.Add(otherLizard);

        var worm = Make<TubeWorm>(f.Room, 350, 100);
        worm.tongues = new TubeWorm.Tongue[2];
        for (int i = 0; i < worm.tongues.Length; i++)
        {
            var tongue = Bare<TubeWorm.Tongue>();
            tongue.worm = worm; tongue.tongueNum = i;
            Set(tongue, "room", f.Room);
            tongue.baseChunk = worm.mainBodyChunk;
            tongue.attachedChunk = i == 0 ? f.Owner.mainBodyChunk : f.Owner.bodyChunks[1];
            tongue.mode = TubeWorm.Tongue.Mode.AttachedToObject;
            worm.tongues[i] = tongue;
        }
        f.Room.updateList.Add(worm);

        var otherWorm = Make<TubeWorm>(f.Room, 330, 100);
        otherWorm.tongues = new TubeWorm.Tongue[2];
        for (int i = 0; i < otherWorm.tongues.Length; i++)
        {
            var tongue = Bare<TubeWorm.Tongue>();
            tongue.worm = otherWorm; tongue.tongueNum = i;
            Set(tongue, "room", f.Room);
            tongue.baseChunk = otherWorm.mainBodyChunk;
            tongue.attachedChunk = other.mainBodyChunk;
            tongue.mode = TubeWorm.Tongue.Mode.AttachedToObject;
            otherWorm.tongues[i] = tongue;
        }
        f.Room.updateList.Add(otherWorm);

        var daddy = Make<DaddyLongLegs>(f.Room, 370, 100);
        daddy.tentacles = new DaddyTentacle[3];
        for (int i = 0; i < daddy.tentacles.Length; i++)
        {
            var tentacle = new DaddyTentacle(daddy, daddy, daddy.mainBodyChunk, 120, i, new Vector2(1, 0));
            Set(tentacle, "room", f.Room);
            tentacle.task = DaddyTentacle.Task.Grabbing;
            tentacle.grabChunk = i == 0 ? f.Owner.mainBodyChunk : i == 1 ? f.Owner.bodyChunks[1] : other.mainBodyChunk;
            tentacle.preliminaryGrabDest = new Vector2(370, 100);
            tentacle.floatGrabDest = tentacle.preliminaryGrabDest;
            daddy.tentacles[i] = tentacle;
        }
        f.Room.updateList.Add(daddy);

        False(CastTeleport(f.Owner, faith, state, new Vector2(400, 100), 120, 5, 1));
        True(lizard.tongue.state == LizardTongue.State.Attatched && lizard.tongue.attached == f.Owner.mainBodyChunk);
        foreach (var tongue in worm.tongues)
            True(tongue.mode == TubeWorm.Tongue.Mode.AttachedToObject);
        foreach (var tongue in otherWorm.tongues)
            True(tongue.mode == TubeWorm.Tongue.Mode.AttachedToObject && tongue.attachedChunk == other.mainBodyChunk);
        True(daddy.tentacles[0].task == DaddyTentacle.Task.Grabbing && daddy.tentacles[0].grabChunk == f.Owner.mainBodyChunk);
        True(daddy.tentacles[1].task == DaddyTentacle.Task.Grabbing && daddy.tentacles[1].grabChunk == f.Owner.bodyChunks[1]);
        Near(10, FaithLeft(faith));

        // Cooldown and insufficient faith must leave every active native restraint attached.
        object coolingDown = NewTeleportState();
        coolingDown.GetType().GetMethod("Commit", Hidden).Invoke(coolingDown, new object[] { 5d });
        False(CastTeleport(f.Owner, NewFaith(10), coolingDown, new Vector2(220, 100), 120, 5, 1));
        True(lizard.tongue.state == LizardTongue.State.Attatched && lizard.tongue.attached == f.Owner.mainBodyChunk);
        True(worm.tongues[0].mode == TubeWorm.Tongue.Mode.AttachedToObject);
        True(worm.tongues[1].mode == TubeWorm.Tongue.Mode.AttachedToObject);
        True(otherWorm.tongues[0].mode == TubeWorm.Tongue.Mode.AttachedToObject);
        True(otherWorm.tongues[1].mode == TubeWorm.Tongue.Mode.AttachedToObject);
        True(daddy.tentacles[0].task == DaddyTentacle.Task.Grabbing && daddy.tentacles[0].grabChunk == f.Owner.mainBodyChunk);
        True(daddy.tentacles[1].task == DaddyTentacle.Task.Grabbing && daddy.tentacles[1].grabChunk == f.Owner.bodyChunks[1]);
        object unaffordableFaith = NewFaith(4);
        False(CastTeleport(f.Owner, unaffordableFaith, NewTeleportState(), new Vector2(220, 100), 120, 5, 1));
        True(lizard.tongue.state == LizardTongue.State.Attatched && lizard.tongue.attached == f.Owner.mainBodyChunk);
        True(worm.tongues[0].mode == TubeWorm.Tongue.Mode.AttachedToObject);
        True(worm.tongues[1].mode == TubeWorm.Tongue.Mode.AttachedToObject);
        True(otherWorm.tongues[0].mode == TubeWorm.Tongue.Mode.AttachedToObject);
        True(otherWorm.tongues[1].mode == TubeWorm.Tongue.Mode.AttachedToObject);
        True(daddy.tentacles[0].task == DaddyTentacle.Task.Grabbing && daddy.tentacles[0].grabChunk == f.Owner.mainBodyChunk);
        True(daddy.tentacles[1].task == DaddyTentacle.Task.Grabbing && daddy.tentacles[1].grabChunk == f.Owner.bodyChunks[1]);
        Near(4, FaithLeft(unaffordableFaith));

        True(CastTeleport(f.Owner, faith, state, new Vector2(220, 100), 120, 5, 1));
        True(lizard.tongue.state == LizardTongue.State.Retracting && lizard.tongue.attached == null);
        True(otherLizard.tongue.state == LizardTongue.State.Attatched && otherLizard.tongue.attached == other.mainBodyChunk);
        True(worm.tongues[0].mode == TubeWorm.Tongue.Mode.Retracting && worm.tongues[0].attachedChunk == null);
        True(worm.tongues[1].mode == TubeWorm.Tongue.Mode.Retracting && worm.tongues[1].attachedChunk == null);
        foreach (var tongue in otherWorm.tongues)
            True(tongue.mode == TubeWorm.Tongue.Mode.AttachedToObject && tongue.attachedChunk == other.mainBodyChunk);
        True(daddy.tentacles[0].task == DaddyTentacle.Task.Locomotion && daddy.tentacles[0].grabChunk == null);
        True(daddy.tentacles[1].task == DaddyTentacle.Task.Locomotion && daddy.tentacles[1].grabChunk == null);
        True(daddy.tentacles[2].task == DaddyTentacle.Task.Grabbing && daddy.tentacles[2].grabChunk == other.mainBodyChunk);
        Near(5, FaithLeft(faith));

        var effect = f.Room.updateList.Find(item => item.GetType().Name == "TeleportGoldParticles") as CosmeticSprite;
        True(effect != null);
        Equal(30, (int)effect.GetType().GetField("ParticleCount", Hidden).GetRawConstantValue());
        var particles = (Array)effect.GetType().GetField("particles", Hidden).GetValue(effect);
        Equal(30, particles.Length);
        var particleType = particles.GetType().GetElementType();
        var startField = particleType.GetField("Start", Hidden);
        var travelField = particleType.GetField("Travel", Hidden);
        foreach (object particle in particles)
        {
            Vector2 start = (Vector2)startField.GetValue(particle);
            Vector2 travel = (Vector2)travelField.GetValue(particle);
            float startOffset = (start - effect.pos).magnitude;
            True(startOffset >= 2.59f && startOffset <= 10.41f);
            True(travel.magnitude >= 15.59f && travel.magnitude <= 1.3f * (float)Math.Sqrt(30f * 30f + 4f * 4f) + 0.01f);
        }
        Equal(1, f.Room.updateList.FindAll(item => item.GetType().Name == "TeleportGoldParticles").Count);
        var ageField = effect.GetType().GetField("age", Hidden);
        int age = (int)ageField.GetValue(effect);
        var view = View(effect, f.Room);
        for (int i = 0; i < 3; i++) effect.DrawSprites(view.Item1, view.Item2, i * .5f, Vector2.zero);
        Equal(age, (int)ageField.GetValue(effect));
        f.Room.game.pauseUpdate = true;
        effect.Update(false); Equal(age, (int)ageField.GetValue(effect));
        f.Room.game.pauseUpdate = false;
        for (int i = 0; i < 24; i++) effect.Update(false);
        True(effect.slatedForDeletetion);
        f.Room.updateList.Remove(effect);

        // An old room update-list entry must not make a restraint in another room a target.
        var stale = Make<Lizard>(f.Room, 400, 100);
        stale.tongue = Bare<LizardTongue>(); stale.tongue.lizard = stale;
        stale.tongue.attached = f.Owner.mainBodyChunk; stale.tongue.state = LizardTongue.State.Attatched;
        Set(stale, "room", NewRoom()); f.Room.updateList.Add(stale);
        True(stale.room != f.Room);
        Plugin.GetType("TheRadiance.TeleportRestraints", true).GetMethod("ReleasePlayerRestraints", Hidden)
            .Invoke(null, new object[] { f.Room, f.Owner });
        True(stale.tongue.state == LizardTongue.State.Attatched && stale.tongue.attached == f.Owner.mainBodyChunk);

        True(CastTeleport(f.Owner, NewFaith(2), NewTeleportState(), new Vector2(100, 100), 120, 1, 1));
        var cleanupEffect = f.Room.updateList.Find(item => item.GetType().Name == "TeleportGoldParticles") as CosmeticSprite;
        True(cleanupEffect != null);
        var otherGame = new Fixture(); OpenRoom(otherGame.Room); Pair(otherGame.Owner);
        True(CastTeleport(otherGame.Owner, NewFaith(2), NewTeleportState(), new Vector2(220, 100), 120, 1, 1));
        var otherEffect = otherGame.Room.updateList.Find(item => item.GetType().Name == "TeleportGoldParticles") as CosmeticSprite;
        True(otherEffect != null);
        object cleanupSystem = NewTeleportSystem();
        var clear = cleanupSystem.GetType().GetMethod("Clear", Hidden);
        clear.Invoke(cleanupSystem, new object[] { f.Room.game });
        True(cleanupEffect.slatedForDeletetion);
        False(otherEffect.slatedForDeletetion);
        clear.Invoke(cleanupSystem, new object[] { null });
        True(otherEffect.slatedForDeletetion);

    }
}
