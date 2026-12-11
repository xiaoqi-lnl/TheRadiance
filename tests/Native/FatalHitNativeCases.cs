using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Serialization;
using TheRadiance;

internal static class FatalHitNativeCases
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static bool simulateLizardBiteResult;
    private static bool simulateNewGrasp;

    internal static void Run()
    {
        HookLifecycleUsesExactNativeHitEvents();
        KillGuardDeduplicatesAndRecoversAfterFailure();
    }

    internal static void RunConfirmedHits()
    {
        ActualCreatureViolenceEntryKillsOnlyMatchingBiteSources();
        ActualPuffBallCollisionRequiresAcceptedDirectTargetHit();
        Console.WriteLine("D2 confirmed: Lizard Bite=1 death, Vulture Bite=1 death, accepted PuffBall direct hit=1 death.");
    }

    internal static void RunRejectedTriggers()
    {
        ActualGraspAndAreaSmokeDoNotKill();
        ActualLizardBiteMissAndNativeEarlyReturnDoNotKill();
        Console.WriteLine("D2 rejected: native Lizard/Vulture Grab=0 deaths, toxic area smoke reached Radiance=0 deaths, misses/early returns=0 deaths.");
    }

    private static void ActualGraspAndAreaSmokeDoNotKill()
    {
        var type = typeof(Plugin).Assembly.GetType("TheRadiance.FatalHitSystem", true);
        var system = Activator.CreateInstance(type, All, null,
            new object[] { new Func<Player, bool>(p => p.SlugCatClass?.value == "Radiance") }, null);
        type.GetMethod("Attach", All).Invoke(system, null);
        try
        {
            var room = Bare<Room>();
            foreach (Creature attacker in new Creature[] { Bare<Lizard>(), Bare<Vulture>() })
            {
                ConfigureAttacker(attacker, room);
                SetMember(attacker, "grasps", new Creature.Grasp[1]);
                SetMember(attacker.abstractCreature, "stuckObjects", new List<AbstractPhysicalObject.AbstractObjectStick>());
                var held = Bare<DieProbePlayer>();
                ConfigurePlayer(held, room, "Radiance");
                SetMember(held, "grabbedBy", new List<Creature.Grasp>());
                SetMember(held.abstractCreature, "stuckObjects", new List<AbstractPhysicalObject.AbstractObjectStick>());
                bool grabbed = attacker.Grab(held, 0, 0, Creature.Grasp.Shareability.CanOnlyShareWithNonExclusive, 1f, true, true);
                Require(grabbed && attacker.grasps[0]?.grabbed == held && held.grabbedBy.Count == 1,
                    "native grasp negative control did not establish a real hold: " + attacker.GetType().Name);
                Require(held.Calls == 0 && !held.dead, "mere native grasp killed Radiance: " + attacker.GetType().Name);
            }

            // A real toxic SporeCloud update must reach the player, not a disabled/missing cloud fixture.
            room.Tiles = new Room.Tile[4, 4];
            for (int x = 0; x < 4; x++) for (int y = 0; y < 4; y++)
                room.Tiles[x, y] = new Room.Tile(x, y, Room.Tile.TerrainType.Air, false, false, false, 0, 0);
            SetMember(room, "Width", 4); SetMember(room, "Height", 4);
            var roomAbs = Bare<AbstractRoom>(); roomAbs.creatures = new List<AbstractCreature>();
            SetMember(room, "abstractRoom", roomAbs);
            SetMember(room, "updateList", new List<UpdatableAndDeletable>());
            SetMember(room, "physicalObjects", new List<PhysicalObject>[] { new List<PhysicalObject>() });
            var exposed = Bare<DieProbePlayer>(); ConfigurePlayer(exposed, room, "Radiance");
            exposed.mainBodyChunk.pos = new UnityEngine.Vector2(30, 30);
            exposed.abstractCreature.creatureTemplate = Bare<CreatureTemplate>();
            exposed.abstractCreature.creatureTemplate.type = CreatureTemplate.Type.Slugcat;
            roomAbs.creatures.Add(exposed.abstractCreature);
            var cloud = new SporeCloud(exposed.mainBodyChunk.pos, UnityEngine.Vector2.zero,
                UnityEngine.Color.white, 1f, null, 0, null, 0) { room = room };
            cloud.Update(false);
            Require(exposed.repelLocusts > 0 && exposed.sporeParticleTicks > 0,
                "native toxic area smoke did not actually reach the nearby Radiance player");
            Require(exposed.Calls == 0 && !exposed.dead, "area smoke without a direct PuffBall collision killed Radiance");
        }
        finally { type.GetMethod("Detach", All).Invoke(system, null); }
    }

    private static void ActualCreatureViolenceEntryKillsOnlyMatchingBiteSources()
    {
        var type = typeof(Plugin).Assembly.GetType("TheRadiance.FatalHitSystem", true);
        var system = Activator.CreateInstance(type, All, null,
            new object[] { new Func<Player, bool>(p => p.SlugCatClass != null && p.SlugCatClass.value == "Radiance") }, null);
        // Keep the real Player.Violence virtual entry and HookGen chain, but stop the
        // final Unity/game-state damage receiver at its native boundary.
        On.Creature.Violence += StopNativeDamage;
        type.GetMethod("Attach", All).Invoke(system, null);
        try
        {
            var room = Bare<Room>();
            var target = Bare<DieProbePlayer>();
            ConfigurePlayer(target, room, "Radiance");
            var lizard = ConfigureAttacker(Bare<Lizard>(), room);
            var other = ConfigureAttacker(Bare<BigSpider>(), room);
            target.Violence(new BodyChunk(lizard, 0, UnityEngine.Vector2.zero, 5f, 1f), null,
                target.mainBodyChunk, null, Creature.DamageType.Bite, 0.1f, 0f);
            Require(target.Calls == 1, "a real Lizard Bite Violence call did not kill Radiance");

            var second = Bare<DieProbePlayer>();
            ConfigurePlayer(second, room, "Radiance");
            second.Violence(new BodyChunk(other, 0, UnityEngine.Vector2.zero, 5f, 1f), null,
                second.mainBodyChunk, null, Creature.DamageType.Bite, 0.1f, 0f);
            Require(second.Calls == 0, "a non-biter creature with Bite damage type was treated as Lizard/Vulture");

            var third = Bare<DieProbePlayer>();
            ConfigurePlayer(third, room, "Radiance");
            var vulture = ConfigureAttacker(Bare<Vulture>(), room);
            third.Violence(new BodyChunk(vulture, 0, UnityEngine.Vector2.zero, 5f, 1f), null,
                third.mainBodyChunk, null, Creature.DamageType.Bite, 0.1f, 0f);
            Require(third.Calls == 1, "a real Vulture Bite Violence call did not kill Radiance");

            var blunt = Bare<DieProbePlayer>();
            ConfigurePlayer(blunt, room, "Radiance");
            blunt.Violence(new BodyChunk(ConfigureAttacker(Bare<Lizard>(), room), 0, UnityEngine.Vector2.zero, 5f, 1f), null,
                blunt.mainBodyChunk, null, Creature.DamageType.Blunt, 0.1f, 0f);
            Require(blunt.Calls == 0, "a Lizard non-bite Violence call was treated as a bite");

            var nonRadiance = Bare<DieProbePlayer>();
            ConfigurePlayer(nonRadiance, room, "Other");
            nonRadiance.Violence(new BodyChunk(ConfigureAttacker(Bare<Lizard>(), room), 0, UnityEngine.Vector2.zero, 5f, 1f), null,
                nonRadiance.mainBodyChunk, null, Creature.DamageType.Bite, 0.1f, 0f);
            Require(nonRadiance.Calls == 0, "a real bite Violence call killed a non-Radiance player");

            var differentLayer = Bare<DieProbePlayer>();
            ConfigurePlayer(differentLayer, room, "Radiance");
            var layeredLizard = ConfigureAttacker(Bare<Lizard>(), room);
            SetMember(layeredLizard.abstractPhysicalObject, "rippleLayer", 1);
            differentLayer.Violence(new BodyChunk(layeredLizard, 0, UnityEngine.Vector2.zero, 5f, 1f), null,
                differentLayer.mainBodyChunk, null, Creature.DamageType.Bite, 0.1f, 0f);
            Require(differentLayer.Calls == 0, "a Bite Violence call across ripple layers was treated as a hit");

            var otherRoom = Bare<DieProbePlayer>();
            ConfigurePlayer(otherRoom, room, "Radiance");
            var remoteLizard = ConfigureAttacker(Bare<Lizard>(), Bare<Room>());
            otherRoom.Violence(new BodyChunk(remoteLizard, 0, UnityEngine.Vector2.zero, 5f, 1f), null,
                otherRoom.mainBodyChunk, null, Creature.DamageType.Bite, 0.1f, 0f);
            Require(otherRoom.Calls == 0, "a Bite Violence call from another room was treated as a hit");

            third = Bare<DieProbePlayer>();
            ConfigurePlayer(third, room, "Radiance");
            vulture = ConfigureAttacker(Bare<Vulture>(), room);
            third.Violence(new BodyChunk(vulture, 0, UnityEngine.Vector2.zero, 5f, 1f), null,
                third.mainBodyChunk, null, Creature.DamageType.Blunt, 0.1f, 0f);
            Require(third.Calls == 0, "a Vulture non-bite Violence call was treated as a bite");
        }
        finally
        {
            type.GetMethod("Detach", All).Invoke(system, null);
        }
        var detachedTarget = Bare<DieProbePlayer>();
        ConfigurePlayer(detachedTarget, Bare<Room>(), "Radiance");
        detachedTarget.Violence(new BodyChunk(ConfigureAttacker(Bare<Lizard>(), detachedTarget.room), 0,
            UnityEngine.Vector2.zero, 5f, 1f), null, detachedTarget.mainBodyChunk, null,
            Creature.DamageType.Bite, 0.1f, 0f);
        Require(detachedTarget.Calls == 0, "D2 violence handler remained active after Detach");
        On.Creature.Violence -= StopNativeDamage;
    }

    private static void StopNativeDamage(On.Creature.orig_Violence orig, Creature self, BodyChunk source,
        UnityEngine.Vector2? momentum, BodyChunk hitChunk, PhysicalObject.Appendage.Pos appendage,
        Creature.DamageType type, float damage, float stun) { }

    private static void ActualPuffBallCollisionRequiresAcceptedDirectTargetHit()
    {
        var type = typeof(Plugin).Assembly.GetType("TheRadiance.FatalHitSystem", true);
        var system = Activator.CreateInstance(type, All, null,
            new object[] { new Func<Player, bool>(p => p.SlugCatClass != null && p.SlugCatClass.value == "Radiance") }, null);
        type.GetMethod("Attach", All).Invoke(system, null);
        On.Weapon.HitSomething += StopWeaponCollisionEffects;
        On.PuffBall.Explode += StopPuffCloudEffects;
        try
        {
            var puff = Bare<PuffBall>();
            var puffAbs = Bare<AbstractPhysicalObject>();
            puff.abstractPhysicalObject = puffAbs;
            typeof(PhysicalObject).GetProperty("bodyChunks", All).GetSetMethod(true).Invoke(puff,
                new object[] { new[] { new BodyChunk(puff, 0, UnityEngine.Vector2.zero, 4f, 1f) } });

            var room = Bare<Room>();
            var target = Bare<DieProbePlayer>();
            ConfigurePlayer(target, room, "Radiance");
            var result = new SharedPhysics.CollisionResult(target, target.mainBodyChunk, null, true, UnityEngine.Vector2.zero);
            bool hit = puff.HitSomething(result, false);
            Require(hit && target.Calls == 1, "an accepted direct PuffBall collision did not kill Radiance");

            var missed = Bare<DieProbePlayer>();
            ConfigurePlayer(missed, room, "Radiance");
            bool missHit = puff.HitSomething(new SharedPhysics.CollisionResult(null, null, null, false, UnityEngine.Vector2.zero), false);
            Require(!missHit && missed.Calls == 0, "a PuffBall miss caused a fatal hit");

            var other = Bare<DieProbePlayer>();
            ConfigurePlayer(other, room, "Other");
            hit = puff.HitSomething(new SharedPhysics.CollisionResult(other, other.mainBodyChunk, null, true, UnityEngine.Vector2.zero), false);
            Require(hit && other.Calls == 0, "a direct PuffBall hit killed a non-Radiance player");

            var layered = Bare<DieProbePlayer>();
            ConfigurePlayer(layered, room, "Radiance");
            SetMember(layered.abstractPhysicalObject, "rippleLayer", 1);
            hit = puff.HitSomething(new SharedPhysics.CollisionResult(layered, layered.mainBodyChunk, null, true, UnityEngine.Vector2.zero), false);
            Require(!hit && layered.Calls == 0, "PuffBall accepted an invalid cross-layer collision");
        }
        finally
        {
            On.PuffBall.Explode -= StopPuffCloudEffects;
            On.Weapon.HitSomething -= StopWeaponCollisionEffects;
            type.GetMethod("Detach", All).Invoke(system, null);
        }
    }

    private static bool StopWeaponCollisionEffects(On.Weapon.orig_HitSomething orig, Weapon self,
        SharedPhysics.CollisionResult result, bool eu) => false;
    private static void StopPuffCloudEffects(On.PuffBall.orig_Explode orig, PuffBall self) { }

    private static void ActualLizardBiteMissAndNativeEarlyReturnDoNotKill()
    {
        var type = typeof(Plugin).Assembly.GetType("TheRadiance.FatalHitSystem", true);
        var system = Activator.CreateInstance(type, All, null,
            new object[] { new Func<Player, bool>(p => p.SlugCatClass != null && p.SlugCatClass.value == "Radiance") }, null);
        On.Lizard.Bite += SimulateLizardBiteNativeOutcome;
        type.GetMethod("Attach", All).Invoke(system, null);
        On.Room.PlaySound_SoundID_BodyChunk += StopRoomSound;
        try
        {
            var room = Bare<Room>();
            var lizard = ConfigureAttacker(Bare<Lizard>(), room);
            typeof(Creature).GetProperty("grasps", All).GetSetMethod(true).Invoke(lizard, new object[] { new Creature.Grasp[1] });
            var grabbedByType = typeof(Creature).GetProperty("grabbedBy", All)?.PropertyType
                ?? typeof(Creature).GetField("grabbedBy", All).FieldType;
            SetMember(lizard, "grabbedBy", Activator.CreateInstance(grabbedByType));
            MethodInfo bite = typeof(Lizard).GetMethod("Bite", BindingFlags.Instance | BindingFlags.NonPublic);
            Require(bite != null, "native Lizard.Bite method was not found");
            simulateLizardBiteResult = false;
            bite.Invoke(lizard, new object[] { null });

            var target = Bare<DieProbePlayer>();
            ConfigurePlayer(target, room, "Radiance");
            SetMember(target, "newToRoomInvinsibility", 1);
            bite.Invoke(lizard, new object[] { target.mainBodyChunk });
            Require(target.Calls == 0, "the native Lizard.Bite early return killed Radiance");

            var connected = Bare<DieProbePlayer>();
            ConfigurePlayer(connected, room, "Radiance");
            simulateLizardBiteResult = true;
            simulateNewGrasp = true;
            bite.Invoke(lizard, new object[] { connected.mainBodyChunk });
            Require(connected.Calls == 1, "a successful new grasp from Lizard.Bite did not kill Radiance");
            lizard.grasps[0] = null;

            var failedGrab = Bare<DieProbePlayer>();
            ConfigurePlayer(failedGrab, room, "Radiance");
            simulateNewGrasp = false;
            bite.Invoke(lizard, new object[] { failedGrab.mainBodyChunk });
            Require(failedGrab.Calls == 0, "a failed Lizard.Bite grab without Violence was treated as a hit");
        }
        finally
        {
            simulateLizardBiteResult = false;
            On.Lizard.Bite -= SimulateLizardBiteNativeOutcome;
            On.Room.PlaySound_SoundID_BodyChunk -= StopRoomSound;
            type.GetMethod("Detach", All).Invoke(system, null);
        }
    }

    private static void SimulateLizardBiteNativeOutcome(On.Lizard.orig_Bite orig, Lizard self, BodyChunk chunk)
    {
        if (!simulateLizardBiteResult) { orig(self, chunk); return; }
        if (!simulateNewGrasp) return;
        var grasp = Bare<Creature.Grasp>();
        SetMember(grasp, "grabbed", chunk?.owner);
        self.grasps[0] = grasp;
    }
    private static ChunkSoundEmitter StopRoomSound(On.Room.orig_PlaySound_SoundID_BodyChunk orig,
        Room self, SoundID soundId, BodyChunk chunk) => null;

    private static void ConfigurePlayer(DieProbePlayer player, Room room, string character)
    {
        player.SlugCatClass = new SlugcatStats.Name(character);
        player.SetAlive();
        var abs = Bare<AbstractCreature>();
        abs.realizedCreature = player;
        abs.state = Bare<PlayerState>();
        player.abstractPhysicalObject = abs;
        player.room = room;
        typeof(PhysicalObject).GetProperty("bodyChunks", All).GetSetMethod(true).Invoke(player,
            new object[] { new[] { new BodyChunk(player, 0, UnityEngine.Vector2.zero, 5f, 1f) } });
    }

    private static T ConfigureAttacker<T>(T attacker, Room room) where T : Creature
    {
        var abs = Bare<AbstractCreature>();
        abs.realizedCreature = attacker;
        attacker.abstractPhysicalObject = abs;
        attacker.room = room;
        typeof(PhysicalObject).GetProperty("bodyChunks", All).GetSetMethod(true).Invoke(attacker,
            new object[] { new[] { new BodyChunk(attacker, 0, UnityEngine.Vector2.zero, 5f, 1f) } });
        return attacker;
    }

    private static void SetMember(object target, string name, object value)
    {
        for (Type current = target.GetType(); current != null; current = current.BaseType)
        {
            FieldInfo field = current.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field != null) { field.SetValue(target, value); return; }
            PropertyInfo property = current.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (property?.GetSetMethod(true) != null) { property.GetSetMethod(true).Invoke(target, new[] { value }); return; }
        }
        throw new MissingMemberException(target.GetType().FullName, name);
    }

    private static void HookLifecycleUsesExactNativeHitEvents()
    {
        var type = typeof(Plugin).Assembly.GetType("TheRadiance.FatalHitSystem", true);
        Require(typeof(On.Lizard).GetEvent("Bite") != null, "native Lizard.Bite HookGen event is missing");
        Require(typeof(On.Creature).GetEvent("Violence") != null, "native Creature.Violence HookGen event is missing");
        Require(typeof(On.PuffBall).GetEvent("HitSomething") != null, "native PuffBall.HitSomething HookGen event is missing");
        var system = Activator.CreateInstance(type, All, null,
            new object[] { new Func<Player, bool>(_ => true) }, null);
        var attach = type.GetMethod("Attach", All);
        var detach = type.GetMethod("Detach", All);
        try
        {
            attach.Invoke(system, null);
        }
        finally { detach.Invoke(system, null); }
    }

    private static void KillGuardDeduplicatesAndRecoversAfterFailure()
    {
        var type = typeof(Plugin).Assembly.GetType("TheRadiance.FatalHitSystem", true);
        var system = Activator.CreateInstance(type, All, null,
            new object[] { new Func<Player, bool>(_ => true) }, null);
        MethodInfo kill = type.GetMethod("KillOnce", All);
        var player = Bare<DieProbePlayer>();
        player.SlugCatClass = new SlugcatStats.Name("Radiance");
        player.SetAlive();
        kill.Invoke(system, new object[] { player });
        kill.Invoke(system, new object[] { player });
        Require(player.Calls == 1, "a repeated native event invoked death more than once");

        player.SetAlive();
        player.ThrowOnDie = true;
        try { kill.Invoke(system, new object[] { player }); }
        catch (TargetInvocationException) { }
        player.SetAlive();
        player.ThrowOnDie = false;
        kill.Invoke(system, new object[] { player });
        Require(player.Calls == 3, "the reentrancy guard was not released after a failed Die callback");

        var nonRadianceSystem = Activator.CreateInstance(type, All, null,
            new object[] { new Func<Player, bool>(_ => false) }, null);
        var other = Bare<DieProbePlayer>();
        other.SetAlive();
        type.GetMethod("KillOnce", All).Invoke(nonRadianceSystem, new object[] { other });
        Require(other.Calls == 0, "a non-Radiance player was killed");
    }

    private static T Bare<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private sealed class DieProbePlayer : Player
    {
        private DieProbePlayer() : base(null, null) { }
        internal int Calls;
        internal bool ThrowOnDie;
        internal void SetAlive() { dead = false; }
        public override void Die()
        {
            Calls++;
            if (ThrowOnDie) throw new InvalidOperationException("test death failure");
            dead = true;
        }
    }
}
