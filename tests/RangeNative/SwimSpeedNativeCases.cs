using System;
using System.Reflection;
using System.Runtime.Serialization;
using UnityEngine;

internal static partial class Program
{
    private static void SwimSpeedDeepStrokeNative()
    {
        foreach (float submersion in new[] { 0.2f, 0.65f, 1f })
        {
            var native = CreateSwimmer(Player.AnimationIndex.DeepSwim, submersion);
            var radiance = CreateSwimmer(Player.AnimationIndex.DeepSwim, submersion);
            True(native.Player.slugcatStats != null, "native fixture stats getter is incomplete");
            True(native.Player.SwimDir(true).x > 0.99f, "native fixture swim direction is invalid");
            Near(submersion, native.Player.bodyChunks[0].submersion);
            Near(submersion, radiance.Player.bodyChunks[0].submersion);
            float beforeX = radiance.Player.bodyChunks[0].pos.x;
            native.Player.UpdateAnimation();
            InvokeSwimHandler(radiance.Player);
            foreach (var chunk in native.Player.bodyChunks) chunk.Update();
            foreach (var chunk in radiance.Player.bodyChunks) chunk.Update();
            float nativeDelta = native.Player.bodyChunks[0].pos.x - beforeX;
            float radianceDelta = radiance.Player.bodyChunks[0].pos.x - beforeX;
            True(Math.Abs(nativeDelta) > 0.001f, "native deep swimming did not produce an x stroke");
            Near(nativeDelta * 1.8f, radianceDelta);
        }
        foreach (var direction in new[] { new Vector2(1f,0f), new Vector2(-1f,0f), new Vector2(0f,1f), new Vector2(1f,-1f) })
        {
            var reference = CreateSwimmer(Player.AnimationIndex.DeepSwim, 1f);
            var radiance = CreateSwimmer(Player.AnimationIndex.DeepSwim, 1f);
            Vector2 first = new Vector2(7f,-2f), second = new Vector2(-3f,4f);
            foreach (Player player in new[] { reference.Player, radiance.Player })
            {
                player.input[0].x = (int)direction.x;
                player.input[0].y = (int)direction.y;
                player.input[0].analogueDir = direction.normalized;
                player.bodyChunks[0].vel = first;
                player.bodyChunks[1].vel = second;
            }
            reference.Player.UpdateAnimation();
            InvokeSwimHandler(radiance.Player);
            NearVector(first + (reference.Player.bodyChunks[0].vel-first)*1.8f, radiance.Player.bodyChunks[0].vel);
            NearVector(second + (reference.Player.bodyChunks[1].vel-second)*1.8f, radiance.Player.bodyChunks[1].vel);
        }
        DeepSwimSteadyMotionNative();
    }

    private static void DeepSwimSteadyMotionNative()
    {
        // Propulsion is state-dependent (orientation and low-speed assistance).
        // Replay each current Radiance state through vanilla before comparing the
        // new impulse. Total distances on divergent trajectories need not be 1.8x.
        var reference = CreateSwimmer(Player.AnimationIndex.DeepSwim, 1f);
        var radiance = CreateSwimmer(Player.AnimationIndex.DeepSwim, 1f);
        float start = radiance.Player.bodyChunks[0].pos.x;
        for (int tick = 0; tick < 120; tick++)
        {
            CopySwimStepState(radiance.Player, reference.Player);
            Vector2 first = radiance.Player.bodyChunks[0].vel;
            Vector2 second = radiance.Player.bodyChunks[1].vel;
            reference.Player.UpdateAnimation();
            InvokeSwimHandler(radiance.Player);
            NearVector(first + (reference.Player.bodyChunks[0].vel - first) * 1.8f, radiance.Player.bodyChunks[0].vel);
            NearVector(second + (reference.Player.bodyChunks[1].vel - second) * 1.8f, radiance.Player.bodyChunks[1].vel);
            AdvanceBody(radiance.Player);
        }
        True(radiance.Player.bodyChunks[0].pos.x > start, "deep swim did not advance under native body physics");
    }

    private static void CopySwimStepState(Player source, Player target)
    {
        for (int i = 0; i < 2; i++)
        {
            target.bodyChunks[i].pos = source.bodyChunks[i].pos;
            target.bodyChunks[i].lastPos = source.bodyChunks[i].lastPos;
            target.bodyChunks[i].vel = source.bodyChunks[i].vel;
        }
        foreach (string field in new[] { "swimForce", "swimCycle", "waterJumpDelay" })
            Set(target, field, typeof(Player).GetField(field, Hidden).GetValue(source));
        Set(target, "waterFriction", source.waterFriction);
    }

    private static void NearVector(Vector2 expected, Vector2 actual)
    {
        Near(expected.x, actual.x);
        Near(expected.y, actual.y);
    }

    private static void AdvanceBody(Player player)
    {
        foreach (var chunk in player.bodyChunks) chunk.Update();
        foreach (var connection in player.bodyChunkConnections) connection.Update();
    }

    private static void SwimSpeedSurfaceNative()
    {
        var native = CreateSwimmer(Player.AnimationIndex.SurfaceSwim, 1f);
        var radiance = CreateSwimmer(Player.AnimationIndex.SurfaceSwim, 1f);
        native.Player.UpdateAnimation();
        InvokeSwimHandler(radiance.Player);
        var speedField = typeof(Player).GetField("dynamicRunSpeed", Hidden);
        var nativeSpeeds = (float[])speedField.GetValue(native.Player);
        var radianceSpeeds = (float[])speedField.GetValue(radiance.Player);
        Near(nativeSpeeds[0] * 1.8f, radianceSpeeds[0]);
        Near(nativeSpeeds[1], radianceSpeeds[1]);
        Near(native.Player.bodyChunks[0].vel.y, radiance.Player.bodyChunks[0].vel.y);
        Near(native.Player.bodyChunks[1].vel.y, radiance.Player.bodyChunks[1].vel.y);
    }

    private static (Room Room, Player Player) CreateSwimmer(Player.AnimationIndex animation, float submersion)
    {
        var room = NewRoom();
        OpenRoom(room);
        room.water = true;
        room.gravity = 1f;
        Set(room, "floatWaterLevel", 100f + (submersion * 18f - 9f));
        Set(room, "waterObject", null);
        var player = Make<Player>(room, 100f, 100f);
        var chunks = new[] {
            new BodyChunk(player, 0, new Vector2(100f, 100f), 9f, 0.35f),
            new BodyChunk(player, 1, new Vector2(100f, 83f), 8f, 0.35f)
        };
        Set(player, "bodyChunks", chunks);
        Set(player, "bodyChunkConnections", new[] { new global::Creature.BodyChunkConnection(
            chunks[0], chunks[1], 17f, global::Creature.BodyChunkConnection.Type.Normal, 1f, 0.5f) });
        Set(player, "grasps", new Creature.Grasp[2]);
        player.SlugCatClass = new SlugcatStats.Name("Radiance", false);
        player.animation = animation;
        player.bodyMode = Player.BodyModeIndex.Swimming;
        player.airInLungs = 1f;
        Set(player, "waterFriction", 0.96f);
        Set(player, "airFriction", 0.999f);
        Set(player, "gravity", 0.9f);
        Set(player, "buoyancy", 0.95f);
        Set(player, "waterRetardationImmunity", 1f);
        Set(player, "grabbedBy", new System.Collections.Generic.List<Creature.Grasp>());
        var playerChunks = player.bodyChunks;
        playerChunks[0].pos = new Vector2(100f, 100f);
        playerChunks[0].lastPos = playerChunks[0].pos;
        playerChunks[1].lastPos = playerChunks[1].pos;
        var world = Bare<World>();
        Set(world, "game", room.game);
        player.abstractCreature.world = world;
        room.abstractRoom.world = world;
        var stats = Bare<SlugcatStats>();
        stats.swimForceFac = 1f;
        stats.swimBoostMinAir = 0.5f;
        stats.drownThreshold = 0.2f;
        room.game.session.characterStats = stats;
        var state = Bare<PlayerState>();
        Set(state, "playerNumber", 0);
        player.abstractCreature.state = state;
        Set(player, "dynamicRunSpeed", new[] { 2.7f, 0f });
        Set(player, "swimForce", 0.8f);
        Set(player, "swimCycle", 3.55f);
        Set(player, "waterJumpDelay", 20);
        var input = (Player.InputPackage[])Array.CreateInstance(typeof(Player.InputPackage), 2);
        input[0].x = 1;
        input[0].analogueDir = new Vector2(1f, 0f);
        Set(player, "input", input);
        return (room, player);
    }

    private static void SwimSpeedSurfaceRepeatedNative()
    {
        var native = CreateSwimmer(Player.AnimationIndex.SurfaceSwim, 0.65f);
        var radiance = CreateSwimmer(Player.AnimationIndex.SurfaceSwim, 0.65f);
        native.Player.bodyChunks[0].vel = radiance.Player.bodyChunks[0].vel = new Vector2(7f, 1f);
        native.Player.bodyChunks[1].vel = radiance.Player.bodyChunks[1].vel = new Vector2(-3f, -1f);
        for (int tick = 0; tick < 120; tick++)
        {
            float nativeBefore = native.Player.bodyChunks[1].vel.x;
            float boostedBefore = radiance.Player.bodyChunks[1].vel.x;
            native.Player.UpdateAnimation();
            InvokeSwimHandler(radiance.Player);
            Near(2.7f * 1.8f, SurfaceSpeed(radiance.Player));
            Near(2.7f, SurfaceSpeed(native.Player));
            Near((native.Player.bodyChunks[1].vel.x - nativeBefore) * 1.8f,
                radiance.Player.bodyChunks[1].vel.x - boostedBefore);
            Near(native.Player.bodyChunks[0].vel.x, radiance.Player.bodyChunks[0].vel.x);
            Near(native.Player.bodyChunks[0].vel.y, radiance.Player.bodyChunks[0].vel.y);
            Near(native.Player.bodyChunks[1].vel.y, radiance.Player.bodyChunks[1].vel.y);
        }
        Vector2 nativePos = native.Player.bodyChunks[1].pos;
        Vector2 boostedPos = radiance.Player.bodyChunks[1].pos;
        native.Player.bodyChunks[0].Update();
        native.Player.bodyChunks[1].Update();
        radiance.Player.bodyChunks[0].Update();
        radiance.Player.bodyChunks[1].Update();
        True(radiance.Player.bodyChunks[1].pos.x < boostedPos.x, "surface tail stroke did not reach body physics");
        True(native.Player.bodyChunks[1].pos.x < nativePos.x, "native surface tail did not advance");
    }

    private static float SurfaceSpeed(Player player)
        => ((float[])typeof(Player).GetField("dynamicRunSpeed", Hidden).GetValue(player))[0];

    private static void SwimSpeedJumpNative()
    {
        foreach (var animation in new[] { Player.AnimationIndex.SurfaceSwim, Player.AnimationIndex.DeepSwim })
        foreach (int delay in new[] { 0, 5, 20 })
        foreach (float verticalSpeed in new[] { 0f, 3f })
        {
            var native = CreateSwimmer(animation, 0.65f);
            var radiance = CreateSwimmer(animation, 0.65f);
            foreach (Player player in new[] { native.Player, radiance.Player })
            {
                player.bodyChunks[0].vel = new Vector2(1f, verticalSpeed);
                player.bodyChunks[1].vel = new Vector2(-2f, verticalSpeed);
                player.input[0].jmp = true;
                player.input[1].jmp = false;
                Set(player, "waterJumpDelay", delay);
                player.slugcatStats.swimBoostForce = 5f;
                player.slugcatStats.swimBoostCooldown = 20;
                player.slugcatStats.swimBoostCost = 0.1f;
            }
            native.Player.UpdateAnimation();
            InvokeSwimHandler(radiance.Player);
            // Surface fresh-jump impulses and a ready deep-swim boost stay native.
            if (animation == Player.AnimationIndex.SurfaceSwim || delay == 0)
            {
                for (int i = 0; i < 2; i++) NearVector(native.Player.bodyChunks[i].vel, radiance.Player.bodyChunks[i].vel);
                Near(SurfaceSpeed(native.Player), SurfaceSpeed(radiance.Player));
                AdvanceBody(native.Player); AdvanceBody(radiance.Player);
                for (int i = 0; i < 2; i++) NearVector(native.Player.bodyChunks[i].pos, radiance.Player.bodyChunks[i].pos);
            }
            Near(native.Player.airInLungs, radiance.Player.airInLungs);
            Near((int)typeof(Player).GetField("waterJumpDelay", Hidden).GetValue(native.Player),
                 (int)typeof(Player).GetField("waterJumpDelay", Hidden).GetValue(radiance.Player));
        }
    }

    private static void SwimSpeedUnreadyNative()
    {
        foreach (bool missingRoom in new[] { true, false })
        foreach (var animation in new[] { Player.AnimationIndex.SurfaceSwim, Player.AnimationIndex.DeepSwim })
        {
            var swimmer = CreateSwimmer(animation, 1f);
            if (missingRoom) swimmer.Player.room = null;
            else swimmer.Room.game = null;
            int calls = 0;
            InvokeSwimHandler(swimmer.Player, p => { calls++; p.bodyChunks[0].vel = new Vector2(2f, 3f); });
            Equal(1, calls);
            NearVector(new Vector2(2f,3f), swimmer.Player.bodyChunks[0].vel);
            Near(2.7f, SurfaceSpeed(swimmer.Player));
        }
    }

    private static void SwimSpeedIsolationNative()
    {
        foreach (string excluded in new[] { "other", "dead", "flight", "paused", "land", "leavingWater" })
        {
            var swimmer = CreateSwimmer(Player.AnimationIndex.SurfaceSwim, 1f);
            object plugin = CreateSwimPlugin();
            if (excluded == "other") swimmer.Player.SlugCatClass = SlugcatStats.Name.White;
            if (excluded == "dead") Set(swimmer.Player, "dead", true);
            if (excluded == "paused") swimmer.Room.game.pauseUpdate = true;
            if (excluded == "flight")
            {
                var states = typeof(TheRadiance.Plugin).GetField("flightStates", Hidden).GetValue(plugin);
                var flightType = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.FlightState", true);
                var flight = Activator.CreateInstance(flightType, true);
                flightType.GetMethod("UpdateToggle", Hidden).Invoke(flight, new object[] { true, false, true, true, true });
                states.GetType().GetMethod("Add").Invoke(states, new object[] { swimmer.Player.abstractCreature, flight });
            }
            if (excluded == "land")
            {
                swimmer.Player.animation = Player.AnimationIndex.None;
                swimmer.Player.bodyMode = Player.BodyModeIndex.Default;
            }
            int calls = 0;
            On.Player.orig_UpdateAnimation original = p => {
                calls++;
                p.bodyChunks[0].vel = new Vector2(2f,3f);
                p.bodyChunks[1].vel = new Vector2(4f,5f);
                if (excluded == "leavingWater") { p.animation = Player.AnimationIndex.None; p.bodyMode = Player.BodyModeIndex.Default; }
            };
            CallSwimHandler(plugin, swimmer.Player, original);
            Equal(1,calls);
            NearVector(new Vector2(2f,3f), swimmer.Player.bodyChunks[0].vel);
            NearVector(new Vector2(4f,5f), swimmer.Player.bodyChunks[1].vel);
            Near(2.7f, SurfaceSpeed(swimmer.Player));
        }
    }

    private static void SwimSpeedDarknessCompositionNative()
    {
        var swimmer = CreateSwimmer(Player.AnimationIndex.SurfaceSwim, 0.65f);
        var type = typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.DarknessMovement", true);
        foreach (float factor in new[] { 1f, 0.85f, 0.65f })
        {
            for (int tick = 0; tick < 4; tick++)
            {
                Action movement = () => {
                    InvokeSwimHandler(swimmer.Player);
                    type.GetMethod("ScaleBodyMode", Hidden).Invoke(null, new object[] { swimmer.Player });
                    Near(2.7f * 1.8f * factor, SurfaceSpeed(swimmer.Player));
                };
                type.GetMethod("Run", Hidden).Invoke(null, new object[] { swimmer.Player, factor, movement });
                Near(2.7f * 1.8f, SurfaceSpeed(swimmer.Player));
            }
        }
    }

    private static void SwimSpeedEnergyCellNative()
    {
        bool wasMsc = ModManager.MSC;
        ModManager.MSC = true;
        try
        {
            foreach (float speed in new[] { 10f, 73f, 74f, 100f })
            foreach (bool steering in new[] { true, false })
            {
                var native = CreateSwimmer(Player.AnimationIndex.DeepSwim, 1f);
                var radiance = CreateSwimmer(Player.AnimationIndex.DeepSwim, 1f);
                foreach (Player player in new[] { native.Player, radiance.Player })
                {
                    player.bodyChunks[1].pos = new Vector2(83f,100f);
                    player.bodyChunks[1].lastPos = player.bodyChunks[1].pos;
                    player.bodyChunks[0].vel = new Vector2(speed,0f);
                    if (!steering)
                    {
                        player.input[0].x = 0;
                        player.input[0].analogueDir = Vector2.zero;
                    }
                    var cell = Bare<MoreSlugcats.EnergyCell>();
                    cell.room = player.room;
                    cell.abstractPhysicalObject = player.abstractPhysicalObject;
                    cell.usingTime = 1f;
                    Set(cell,"bodyChunks",new[] { new BodyChunk(cell,0,new Vector2(100f,100f),5f,1f) });
                    var grasp = Bare<Creature.Grasp>();
                    Set(grasp,"grabbed",cell);
                    player.grasps[0] = grasp;
                    True(cell.Submersion > 0f,"EnergyCell fixture must be submerged");
                }
                native.Player.UpdateAnimation();
                InvokeSwimHandler(radiance.Player);
                if (!steering)
                {
                    NearVector(native.Player.bodyChunks[0].vel, radiance.Player.bodyChunks[0].vel);
                }
                else if (speed >= 74f)
                {
                    Near(75f,native.Player.bodyChunks[0].vel.magnitude);
                    NearVector(native.Player.bodyChunks[0].vel, radiance.Player.bodyChunks[0].vel);
                }
                else
                {
                    NearVector(Vector2.ClampMagnitude(new Vector2(speed,0f)+(native.Player.bodyChunks[0].vel-new Vector2(speed,0f))*1.8f,75f),
                        radiance.Player.bodyChunks[0].vel);
                }
                NearVector(native.Player.bodyChunks[1].vel*1.8f,radiance.Player.bodyChunks[1].vel);
            }
        }
        finally { ModManager.MSC = wasMsc; }
    }

    private static object CreateSwimPlugin()
    {
        var plugin = (TheRadiance.Plugin)FormatterServices.GetUninitializedObject(typeof(TheRadiance.Plugin));
        var flightStates = typeof(TheRadiance.Plugin).GetField("flightStates", Hidden);
        flightStates.SetValue(plugin, Activator.CreateInstance(flightStates.FieldType));
        return plugin;
    }

    private static void CallSwimHandler(object plugin, Player player, On.Player.orig_UpdateAnimation original)
        => typeof(TheRadiance.Plugin).GetMethod("PlayerUpdateAnimation", Hidden)
            .Invoke(plugin, new object[] { original, player });

    private static void InvokeSwimHandler(Player player, On.Player.orig_UpdateAnimation original = null)
        => CallSwimHandler(CreateSwimPlugin(), player, original ?? (p => p.UpdateAnimation()));
}
