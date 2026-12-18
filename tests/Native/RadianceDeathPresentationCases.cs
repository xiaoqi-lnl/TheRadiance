using System;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using TheRadiance;
using UnityEngine;
using System.Text;

internal static class RadianceDeathPresentationCases
{
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    internal static void Run()
    {
        Type boundary = typeof(Plugin).Assembly.GetType("TheRadiance.FaceLaserInput", true);
        FieldInfo reader = boundary.GetField("Reader", All), release = boundary.GetField("ThrowReleaseReader", All);
        FieldInfo conflict = boundary.GetField("ThrowConflictReader", All);
        PropertyInfo physical = typeof(Plugin).GetProperty("PhysicalThrowOverride", All);
        object oldReader = reader.GetValue(null), oldRelease = release.GetValue(null), oldConflict = conflict.GetValue(null), oldPhysical = physical.GetValue(null);
        try
        {
            reader.SetValue(null, new Func<KeyCode, bool>(_ => false));
            release.SetValue(null, new Func<Player, bool>(_ => true));
            conflict.SetValue(null, new Func<Player, KeyCode, bool>((_, __) => false));
            physical.SetValue(null, new Func<Player, bool>(_ => false));
            DeathInRealRoomEmitsOnceWithoutAssets();
            ActualRevivalAndGameShutdownRestore();
            RoomlessDeathRetainsGameOwnershipThroughShutdown();
            DrawCleanupDoesNotRetainLeaser();
            DeathTransitionAndReentryGatesInRealRoom();
            PlayerTickRoomRevivalAndShutdownCleanup();
            DeathAssetCombinationsUseProductionHook();
            PlayerDieOrigAndRadianceGate();
            FadeRestoresPerCameraAndPreservesNativeAlpha();
            CustomColorMeshFadesPerVertexWithoutAccumulation();
            OptionalDeathAssetsStayIndependent();
            DeathSheetUsesSixFullAtlasFrames();
            OldRoomParticlesEndWithoutResettingDeathGate();
        }
        finally { reader.SetValue(null, oldReader); release.SetValue(null, oldRelease); conflict.SetValue(null, oldConflict); physical.SetValue(null, oldPhysical); }
    }

    private static void RoomlessDeathRetainsGameOwnershipThroughShutdown()
    {
        MethodInfo die = typeof(Plugin).GetMethod("PlayerDie", All);
        var plugin = new FaceLaserPluginTests.Fixture(20);
        var other = new FaceLaserPluginTests.Fixture(20);
        var table = (ConditionalWeakTable<Player, RadianceDeathFade>)typeof(Plugin).GetField("radianceDeaths", All).GetValue(plugin.PluginInstance);
        var active = (HashSet<RadianceDeathFade>)typeof(Plugin).GetField("activeRadianceDeaths", All).GetValue(plugin.PluginInstance);
        Set(plugin.Player.abstractCreature, "world", Bare<World>());
        Set(plugin.Player.abstractCreature.world, "game", plugin.Room.game);
        Set(other.Player.abstractCreature, "world", Bare<World>());
        Set(other.Player.abstractCreature.world, "game", other.Room.game);
        Set(plugin.Player, "room", null);
        int origCalls = 0;
        On.Player.orig_Die orig = player => { origCalls++; Set(player, "dead", true); };
        Invoke(die, plugin.PluginInstance, orig, plugin.Player);
        if (!table.TryGetValue(plugin.Player, out RadianceDeathFade first) || CountDeathParticles(plugin.Room) != 0)
            throw new Exception("Roomless death did not establish its game-owned gate.");
        Invoke(die, plugin.PluginInstance, orig, plugin.Player);
        if (origCalls != 2 || !table.TryGetValue(plugin.Player, out RadianceDeathFade repeated) || !ReferenceEquals(first, repeated))
            throw new Exception("Roomless duplicate callback replaced the death gate or skipped orig.");
        Invoke(die, plugin.PluginInstance, orig, other.Player);
        if (!table.TryGetValue(other.Player, out _) || active.Count != 2) throw new Exception("Second game's death state was not registered.");
        var sprite = Bare<FSprite>(); sprite.alpha = .75f; sprite.isVisible = true;
        first.Advance(false);
        first.AfterDraw(Leaser(sprite));
        if (sprite.alpha >= .75f) throw new Exception("Roomless state did not retain drawable references.");
        int shutdownOrig = 0;
        Invoke(typeof(Plugin).GetMethod("RainWorldGameShutDownProcess", All), plugin.PluginInstance,
            (On.RainWorldGame.orig_ShutDownProcess)(_ => shutdownOrig++), plugin.Room.game);
        if (shutdownOrig != 1 || table.TryGetValue(plugin.Player, out _) || active.Count != 1 || !sprite.isVisible || sprite.alpha != .75f)
            throw new Exception("Game A shutdown did not clear roomless gate and restore draw references.");
        if (!table.TryGetValue(other.Player, out _) || active.Count != 1)
            throw new Exception("Game A shutdown incorrectly cleared Game B death state.");
        Invoke(typeof(Plugin).GetMethod("RainWorldGameShutDownProcess", All), plugin.PluginInstance,
            (On.RainWorldGame.orig_ShutDownProcess)(_ => { }), other.Room.game);
        if (table.TryGetValue(other.Player, out _) || active.Count != 0)
            throw new Exception("Game B shutdown did not clear its own death state.");
    }

    private static void DrawCleanupDoesNotRetainLeaser()
    {
        var fixture = new FaceLaserPluginTests.Fixture(20);
        Invoke(typeof(Plugin).GetMethod("PlayerDie", All), fixture.PluginInstance,
            (On.Player.orig_Die)(player => Set(player, "dead", true)), fixture.Player);
        var table = (ConditionalWeakTable<Player, RadianceDeathFade>)typeof(Plugin).GetField("radianceDeaths", All).GetValue(fixture.PluginInstance);
        table.TryGetValue(fixture.Player, out RadianceDeathFade fade);
        var graphics = Bare<PlayerGraphics>(); Set(graphics, "owner", fixture.Player);
        var camera = Bare<RoomCamera>(); Set(camera, "room", fixture.Room);
        var sprite = Bare<FSprite>(); sprite.alpha = .6f; sprite.isVisible = true;
        var leaser = Leaser(sprite); fade.AfterDraw(leaser);
        sprite.alpha = .3f;
        int origCalls = 0;
        On.PlayerGraphics.orig_DrawSprites orig = (_, _, _, _, _) => { origCalls++; sprite.alpha = .35f; sprite.isVisible = false; Set(leaser, "deleteMeNextFrame", true); };
        Invoke(typeof(Plugin).GetMethod("PlayerGraphicsDrawSprites", All), fixture.PluginInstance,
            orig, graphics, leaser, camera, 0f, Vector2.zero);
        var states = typeof(RadianceDeathFade).GetField("leasers", All).GetValue(fade);
        bool retained = (bool)states.GetType().GetMethod("ContainsKey").Invoke(states, new object[] { leaser });
        if (origCalls != 1 || retained || Math.Abs(sprite.alpha - .35f) > .001f || sprite.isVisible)
            throw new Exception("DrawSprites retained a cleaned leaser or overwrote the original draw state.");

        var foreignCamera = Bare<RoomCamera>(); Set(foreignCamera, "room", Bare<Room>());
        var foreignLeaser = Leaser(sprite); int before = (int)states.GetType().GetProperty("Count").GetValue(states);
        Invoke(typeof(Plugin).GetMethod("PlayerGraphicsDrawSprites", All), fixture.PluginInstance,
            (On.PlayerGraphics.orig_DrawSprites)((_, _, _, _, _) => { }), graphics, foreignLeaser, foreignCamera, 0f, Vector2.zero);
        int after = (int)states.GetType().GetProperty("Count").GetValue(states);
        if (after != before) throw new Exception("Room-mismatched DrawSprites leaser was cached by the death fade.");
    }

    private static void PlayerTickRoomRevivalAndShutdownCleanup()
    {
        var fixture = new FaceLaserPluginTests.Fixture(20);
        int sounds = 0;
        Set(fixture.PluginInstance, "RadianceDeathSoundForTests", new Func<SkillSoundEvent, Room, Vector2, bool>((_, __, ___) => { sounds++; return true; }));
        MethodInfo hook = typeof(Plugin).GetMethod("PlayerDie", All);
        Invoke(hook, fixture.PluginInstance, (On.Player.orig_Die)(player => Set(player, "dead", true)), fixture.Player);
        var table = (ConditionalWeakTable<Player, RadianceDeathFade>)typeof(Plugin).GetField("radianceDeaths", All).GetValue(fixture.PluginInstance);
        if (!table.TryGetValue(fixture.Player, out RadianceDeathFade fade)) throw new Exception("Death gate was not created.");
        Room oldRoom = fixture.Room;
        var oldFx = (RadianceDeathParticles)oldRoom.updateList.Find(x => x is RadianceDeathParticles);
        FSprite sprite = Bare<FSprite>(); sprite.alpha = .7f; sprite.isVisible = true;
        var leaser = Leaser(sprite); fade.AfterDraw(leaser);
        fixture.Update(false, 0); fixture.Update(false, 0); fixture.Update(false, 0);
        if (fade.Age != 3) throw new Exception("Death fade did not advance once per player tick.");
        fixture.SetPaused(true); fixture.Update(false, 0);
        if (fade.Age != 3) throw new Exception("Paused player tick advanced death fade.");
        fixture.SetPaused(false);
        fixture.ChangeRoom(); Room newRoom = fixture.Room;
        fixture.Update(false, 0);
        if (!oldFx.slatedForDeletetion || sprite.alpha != .7f) throw new Exception("Room transition did not clear old particles and restore old sprite.");
        if (!table.TryGetValue(fixture.Player, out RadianceDeathFade same) || !ReferenceEquals(fade, same) || fade.Age != 4)
            throw new Exception("Room transition reset death gate or fade age.");
        if (CountDeathParticles(newRoom) != 0 || sounds != 1) throw new Exception("Room transition replayed death presentation.");
    }

    private static void ActualRevivalAndGameShutdownRestore()
    {
        MethodInfo hook = typeof(Plugin).GetMethod("PlayerDie", All);
        var first = new FaceLaserPluginTests.Fixture(20); int sounds = 0;
        Set(first.PluginInstance, "RadianceDeathSoundForTests", new Func<SkillSoundEvent, Room, Vector2, bool>((_, __, ___) => { sounds++; return true; }));
        On.Player.orig_Die origDie = player => Set(player, "dead", true);
        Invoke(hook, first.PluginInstance, origDie, first.Player);
        var table = (ConditionalWeakTable<Player, RadianceDeathFade>)typeof(Plugin).GetField("radianceDeaths", All).GetValue(first.PluginInstance);
        if (!table.TryGetValue(first.Player, out RadianceDeathFade fade)) throw new Exception("Initial death gate missing.");
        var firstFx = (RadianceDeathParticles)first.Room.updateList.Find(x => x is RadianceDeathParticles);
        FSprite body = Bare<FSprite>(); body.alpha = .8f; body.isVisible = true;
        fade.Advance(false); fade.AfterDraw(Leaser(body));
        if (body.alpha >= .8f) throw new Exception("Fade fixture did not apply alpha.");
        Set(first.Player, "dead", false); first.Update(false, 0);
        if (table.TryGetValue(first.Player, out _) || !firstFx.slatedForDeletetion || body.alpha != .8f || !body.isVisible)
            throw new Exception("Revival tick failed to clear gate, particles, or sprite fade.");
        Invoke(hook, first.PluginInstance, origDie, first.Player);
        if (!table.TryGetValue(first.Player, out RadianceDeathFade next) || ReferenceEquals(fade, next) || CountDeathParticles(first.Room) != 2 || sounds != 2)
            throw new Exception("A subsequent real death did not create a fresh one-shot presentation.");

        var second = new FaceLaserPluginTests.Fixture(20);
        Invoke(hook, first.PluginInstance, origDie, second.Player);
        var secondTable = table;
        if (!secondTable.TryGetValue(second.Player, out _)) throw new Exception("Second game's death was not tracked by shared plugin.");
        Room firstRoom = first.Room; Room secondRoom = second.Room;
        Set(first.Player, "room", null);
        int originalCalls = 0;
        MethodInfo shutdown = typeof(Plugin).GetMethod("RainWorldGameShutDownProcess", All);
        Invoke(shutdown, first.PluginInstance, (On.RainWorldGame.orig_ShutDownProcess)(_ => originalCalls++), firstRoom.game);
        if (originalCalls != 1 || table.TryGetValue(first.Player, out _) || CountActiveDeathParticles(firstRoom) != 0 || !firstFx.slatedForDeletetion)
            throw new Exception("First game's shutdown did not preserve orig and clear its death presentation.");
        if (!table.TryGetValue(second.Player, out _) || CountDeathParticles(secondRoom) != 1)
            throw new Exception("First game's shutdown cleared another game's death presentation.");
        Invoke(shutdown, first.PluginInstance, (On.RainWorldGame.orig_ShutDownProcess)(_ => { }), secondRoom.game);
    }

    private static void DeathTransitionAndReentryGatesInRealRoom()
    {
        MethodInfo hook = typeof(Plugin).GetMethod("PlayerDie", All);
        var alive = new FaceLaserPluginTests.Fixture(20);
        int calls = 0, sounds = 0;
        Set(alive.PluginInstance, "RadianceDeathSoundForTests", new Func<SkillSoundEvent, Room, Vector2, bool>((_, __, ___) => { sounds++; return true; }));
        Invoke(hook, alive.PluginInstance, (On.Player.orig_Die)(_ => calls++), alive.Player);
        if (CountDeathParticles(alive.Room) != 0 || sounds != 0 || calls != 1) throw new Exception("Alive orig callback emitted death FX/audio.");

        var dead = new FaceLaserPluginTests.Fixture(20);
        Set(dead.Player, "dead", true); calls = sounds = 0;
        Invoke(hook, dead.PluginInstance, (On.Player.orig_Die)(_ => calls++), dead.Player);
        if (CountDeathParticles(dead.Room) != 0 || sounds != 0) throw new Exception("Redundant callback for already-dead player emitted presentation.");

        var reentrant = new FaceLaserPluginTests.Fixture(20); calls = sounds = 0;
        Set(reentrant.PluginInstance, "RadianceDeathSoundForTests", new Func<SkillSoundEvent, Room, Vector2, bool>((_, __, ___) => { sounds++; return true; }));
        On.Player.orig_Die orig = null;
        orig = player => { calls++; if (calls == 1) Invoke(hook, reentrant.PluginInstance, orig, player); Set(player, "dead", true); };
        Invoke(hook, reentrant.PluginInstance, orig, reentrant.Player);
        if (CountDeathParticles(reentrant.Room) != 1 || sounds != 1 || calls != 2) throw new Exception("Reentrant Die did not preserve orig calls while emitting once.");

        Set(reentrant.Player, "dead", false);
        Invoke(hook, reentrant.PluginInstance, orig, reentrant.Player);
        int historicalGroups = CountDeathParticles(reentrant.Room), activeGroups = CountActiveDeathParticles(reentrant.Room);
        if (historicalGroups != 2 || activeGroups != 1 || sounds != 2 || calls != 3)
            throw new Exception($"Revival followed by a real death mismatch: historical={historicalGroups}, active={activeGroups}, sounds={sounds}, orig={calls}.");
    }

    private static void DeathAssetCombinationsUseProductionHook()
    {
        string repo = FindRepoRoot();
        string baseRoot = Path.Combine(repo, "artifacts", "PR20-player-death-presentation", "asset-matrix");
        var cases = new[] { (Name: "none", Png: false, Wav: false), (Name: "wav", Png: false, Wav: true),
            (Name: "png", Png: true, Wav: false), (Name: "both", Png: true, Wav: true) };
        foreach (var item in cases)
        {
            string root = Path.Combine(baseRoot, item.Name);
            string soundDir = Path.Combine(root, "soundeffects"); Directory.CreateDirectory(soundDir);
            string mapDir = Path.Combine(root, "modify", "soundeffects"); Directory.CreateDirectory(mapDir);
            File.Copy(Path.Combine(repo, "mod", "modify", "soundeffects", "sounds.txt"), Path.Combine(mapDir, "sounds.txt"), true);
            if (item.Wav) File.WriteAllBytes(Path.Combine(soundDir, "theradiance-death.wav"), MakePcmWave());
            string pngPath = Path.Combine(root, "illustrations", "radiance_death_particle.png");
            if (item.Png) { Directory.CreateDirectory(Path.GetDirectoryName(pngPath)); File.WriteAllBytes(pngPath, new byte[] { 1 }); }
            string eventRoot = root;
            SkillAudio.AttachForTests(root);
            var fixture = new FaceLaserPluginTests.Fixture(20, configDirectory: Path.Combine(root, "config"));
            Set(fixture.PluginInstance, "radianceDeathArtwork", new RadianceDeathArtwork(
                "illustrations/radiance_death_particle.png", null,
                relative => Path.Combine(eventRoot, relative.Replace('/', Path.DirectorySeparatorChar)),
                (file, atlas) => item.Png ? new FAtlasElement { name = atlas, sourceSize = new Vector2(16, 16),
                    sourcePixelSize = new Vector2(16, 16), sourceRect = new Rect(0, 0, 16, 16), uvRect = new Rect(0, 0, 1, 1),
                    uvTopLeft = new Vector2(0, 1), uvTopRight = new Vector2(1, 1), uvBottomRight = new Vector2(1, 0), uvBottomLeft = new Vector2(0, 0) } : null));
            int soundCalls = 0;
            SoundLoader loader = item.Wav ? BuildLoader(root, SkillSoundEvent.PlayerDeath) : null;
            fixture.PluginInstance.GetType().GetField("RadianceDeathSoundForTests", All).SetValue(fixture.PluginInstance,
                new Func<SkillSoundEvent, Room, Vector2, bool>((evt, _, position) =>
                    SkillAudio.DispatchIfReady(evt, eventRoot, loader, position, 1f,
                        (id, _, _, _) => { if (id.value != "theradiance_death") throw new Exception("Wrong death SoundID: " + id.value); soundCalls++; },
                        null, _ => AudioDataLoadState.Loaded)));
            MethodInfo hook = typeof(Plugin).GetMethod("PlayerDie", All);
            Invoke(hook, fixture.PluginInstance, (On.Player.orig_Die)(player => Set(player, "dead", true)), fixture.Player);
            if (CountDeathParticles(fixture.Room) != 1) throw new Exception(item.Name + ": production hook did not add exactly one particle group.");
            var particle = (RadianceDeathParticles)fixture.Room.updateList.Find(x => x is RadianceDeathParticles);
            FAtlasElement actualArtwork = (FAtlasElement)typeof(RadianceDeathParticles).GetField("artwork", All).GetValue(particle);
            if ((actualArtwork != null) != item.Png) throw new Exception(item.Name + ": PNG presence did not select expected particle artwork.");
            FAtlasElement[] particleFrames = (FAtlasElement[])typeof(RadianceDeathParticles).GetField("artworkFrames", All).GetValue(particle);
            if (particleFrames != null) throw new Exception("Legacy 16x16 single-image art must retain its single-image path.");
            if (soundCalls != (item.Wav ? 1 : 0)) throw new Exception(item.Name + $": expected {(item.Wav ? 1 : 0)} dispatched sound, got {soundCalls}.");
        }
    }

    private static void DeathSheetUsesSixFullAtlasFrames()
    {
        var atlas = (FAtlas)FormatterServices.GetUninitializedObject(typeof(FAtlas));
        var sheet = new FAtlasElement
        {
            name = "DeathSheet", atlas = atlas, sourceSize = new Vector2(80, 479),
            sourcePixelSize = new Vector2(80, 479), sourceRect = new Rect(0, 0, 80, 479),
            uvRect = new Rect(0, 0, 1, 1), uvTopLeft = new Vector2(0, 1), uvTopRight = new Vector2(1, 1),
            uvBottomRight = new Vector2(1, 0), uvBottomLeft = new Vector2(0, 0)
        };
        FAtlasElement[] frames = RadianceDeathArtwork.Frames(sheet);
        int[] topRows = { 0, 80, 160, 240, 320, 399 };
        if (frames == null || frames.Length != 6) throw new Exception("Death sheet did not produce six frames.");
        for (int i = 0; i < frames.Length; i++)
        {
            FAtlasElement frame = frames[i];
            if (!ReferenceEquals(frame.atlas, atlas) || frame.sourceSize.x != 80 || frame.sourceSize.y != 80 ||
                frame.sourcePixelSize.x != 80 || frame.sourcePixelSize.y != 80 || frame.sourceRect.x != 0 ||
                frame.sourceRect.y != 0 || frame.sourceRect.width != 80 || frame.sourceRect.height != 80)
                throw new Exception("Death frame lost its shared atlas or 80x80 transparent canvas.");
            float expectedBottom = (479f - topRows[i] - 80f) / 479f;
            Near(expectedBottom, frame.uvRect.y);
            Near(80f / 479f, frame.uvRect.height);
        }
        if (Environment.GetEnvironmentVariable("RADIANCE_DEATH_PREVIEW_DUMP") == "1")
        {
            var fixture = new FaceLaserPluginTests.Fixture(20,
                configDirectory: Path.Combine(FindRepoRoot(), "artifacts", "death-render-sample"));
            var particleGroup = new RadianceDeathParticles(fixture.Player, sheet);
            Array actual = (Array)typeof(RadianceDeathParticles).GetField("particles", All).GetValue(particleGroup);
            for (int i = 0; i < actual.Length; i++)
            {
                object particle = actual.GetValue(i);
                Type type = particle.GetType();
                Vector2 start = (Vector2)type.GetField("Start", All).GetValue(particle);
                Vector2 travel = (Vector2)type.GetField("Travel", All).GetValue(particle);
                string sample = string.Join(",", i.ToString(), start.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                    start.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture), travel.x.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                    travel.y.ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                    ((float)type.GetField("Size", All).GetValue(particle)).ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                    ((float)type.GetField("Rotation", All).GetValue(particle)).ToString("R", System.Globalization.CultureInfo.InvariantCulture),
                    type.GetField("Life", All).GetValue(particle).ToString());
                Console.WriteLine("DEATH_RENDER_SAMPLE|" + sample);
            }
            typeof(RadianceDeathParticles).GetMethod("Finish", All).Invoke(particleGroup, null);
        }
        int previous = -1;
        for (int tick = 0; tick <= 30; tick++)
        {
            int frame = RadianceDeathParticles.AnimationFrame(tick, 7);
            if (tick < 7 && frame != -1) throw new Exception("Staggered particle appeared before its start.");
            if (frame < previous) throw new Exception("Death animation frames must progress monotonically.");
            if (frame > 5) throw new Exception("Death animation cycled past its final glint.");
            previous = frame;
        }
        if (RadianceDeathParticles.AnimationFrame(6, 7) != -1 || RadianceDeathParticles.AnimationFrame(7, 7) != 0 ||
            RadianceDeathParticles.AnimationFrame(11, 7) != 1 || RadianceDeathParticles.AnimationFrame(50, 7) != 5)
            throw new Exception("Staggered frame timing is not a one-way six-frame sequence.");
        Vector2 direction = Vector2.right, tangent = Vector2.up;
        for (int i = 0; i < RadianceDeathParticles.ParticleCount; i++)
        {
            Vector2 travel = RadianceDeathParticles.TravelFor(i, direction, tangent, .5f);
            float length = travel.magnitude;
            if (i % 3 == 0 ? length < 8f || length > 20f : length < 55f || length > 100f)
                throw new Exception("Death particles do not preserve the intended inner/outer travel groups.");
        }
        if (RadianceDeathParticles.EaseOut(.5f) <= .5f || RadianceDeathParticles.EaseOut(1f) != 1f)
            throw new Exception("Death spread must begin fast and settle smoothly.");
        if (RadianceDeathParticles.FadeAlpha(0, 48) != 1f || RadianceDeathParticles.FadeAlpha(38, 48) != .5f ||
            RadianceDeathParticles.FadeAlpha(48, 48) != 0f)
            throw new Exception("Death sheet particles must fade only through their final twenty ticks.");
    }

    private static void DeathInRealRoomEmitsOnceWithoutAssets()
    {
        var fixture = new FaceLaserPluginTests.Fixture(20);
        Player player = fixture.Player;
        var plugin = fixture.PluginInstance;
        Set(plugin, "radianceDeathArtwork", new RadianceDeathArtwork(null, null));
        MethodInfo hook = typeof(Plugin).GetMethod("PlayerDie", All);
        if (hook == null) throw new Exception("Production Player.Die hook is missing.");
        int originalCalls = 0;
        On.Player.orig_Die orig = dying => { originalCalls++; Set(dying, "dead", true); };
        Invoke(hook, plugin, orig, player);
        int particlesAfterFirst = CountDeathParticles(fixture.Room);
        Invoke(hook, plugin, orig, player);
        int particlesAfterRepeat = CountDeathParticles(fixture.Room);
        if (particlesAfterFirst != 1 || particlesAfterRepeat != 1 || originalCalls != 2)
            throw new Exception($"Real-room death emission mismatch: first={particlesAfterFirst}, repeat={particlesAfterRepeat}, orig={originalCalls}.");
    }

    private static int CountDeathParticles(Room room)
    {
        int count = 0;
        foreach (UpdatableAndDeletable item in room.updateList)
            if (item is RadianceDeathParticles) count++;
        return count;
    }

    private static int CountActiveDeathParticles(Room room)
    {
        int count = 0;
        foreach (UpdatableAndDeletable item in room.updateList)
            if (item is RadianceDeathParticles && !item.slatedForDeletetion) count++;
        return count;
    }

    private static void PlayerDieOrigAndRadianceGate()
    {
        var plugin = Bare<Plugin>();
        var table = new ConditionalWeakTable<Player, RadianceDeathFade>();
        var active = new HashSet<RadianceDeathFade>();
        Set(plugin, "radianceDeaths", table);
        Set(plugin, "activeRadianceDeaths", active);
        MethodInfo hook = typeof(Plugin).GetMethod("PlayerDie", All);
        if (hook == null) throw new Exception("Production Player.Die hook is missing.");

        Player radiance = PlayerFor("Radiance");
        int originalCalls = 0;
        On.Player.orig_Die orig = player => { originalCalls++; Set(player, "dead", true); };
        Invoke(hook, plugin, orig, radiance);
        if (!radiance.dead || originalCalls != 1) throw new Exception("Player.Die orig was not preserved before death presentation.");
        if (!table.TryGetValue(radiance, out RadianceDeathFade first) || active.Count != 1)
            throw new Exception("Confirmed Radiance death did not establish exactly one presentation gate.");

        // A room transition while this same death is still active must not reset the gate.
        Set(radiance, "room", Bare<Room>());
        Invoke(hook, plugin, orig, radiance);
        if (originalCalls != 2 || active.Count != 1 || !table.TryGetValue(radiance, out RadianceDeathFade repeated) || !ReferenceEquals(first, repeated))
            throw new Exception("Repeated Player.Die after room transition replayed or replaced the death presentation.");

        Set(radiance, "dead", false);
        Set(radiance, "room", null);
        first.Restore();
        Invoke(hook, plugin, orig, radiance);
        if (originalCalls != 3 || active.Count != 1 || !table.TryGetValue(radiance, out RadianceDeathFade nextLife) || ReferenceEquals(first, nextLife))
            throw new Exception("A later real death after revival did not receive a fresh presentation gate.");

        Player other = PlayerFor("White");
        Invoke(hook, plugin, orig, other);
        if (!other.dead || originalCalls != 4 || table.TryGetValue(other, out _))
            throw new Exception("Non-Radiance Player.Die was changed by the Radiance presentation hook.");
    }

    private static void FadeRestoresPerCameraAndPreservesNativeAlpha()
    {
        Player owner = PlayerFor("Radiance");
        var fade = new RadianceDeathFade(owner);
        FSprite bodyA = Bare<FSprite>(); bodyA.alpha = .6f; bodyA.isVisible = true;
        FSprite bodyB = Bare<FSprite>(); bodyB.alpha = .8f; bodyB.isVisible = false;
        RoomCamera.SpriteLeaser cameraA = Leaser(bodyA);
        RoomCamera.SpriteLeaser cameraB = Leaser(bodyB);

        for (int i = 0; i < 20; i++) fade.Advance(false); // Halfway: alpha factor is absolute 0.5.
        fade.AfterDraw(cameraA);
        fade.AfterDraw(cameraB);
        Near(.3f, bodyA.alpha);
        Near(.4f, bodyB.alpha);
        if (!bodyA.isVisible || bodyB.isVisible) throw new Exception("Fade changed original visibility flags.");

        fade.BeforeDraw(cameraA);
        Near(.6f, bodyA.alpha); // Restore before the next orig DrawSprites chain.
        bodyA.alpha = .25f; bodyA.isVisible = false; // The native draw recalculated this frame's base.
        fade.AfterDraw(cameraA);
        Near(.125f, bodyA.alpha);
        if (bodyA.isVisible) throw new Exception("Fade overrode the original draw's hidden state.");

        fade.BeforeDraw(cameraB);
        Near(.8f, bodyB.alpha);
        if (bodyB.isVisible) throw new Exception("Second camera original visibility was not restored.");
        fade.Restore();
        Near(.25f, bodyA.alpha);
        Near(.8f, bodyB.alpha);
        if (bodyA.isVisible || bodyB.isVisible) throw new Exception("Revival/cleanup failed to restore native visibility.");

        Equal(1f, RadianceDeathFade.AlphaFactor(0, RadianceDeathFade.FadeTicks));
        Equal(0f, RadianceDeathFade.AlphaFactor(RadianceDeathFade.FadeTicks, RadianceDeathFade.FadeTicks));
    }

    private static void CustomColorMeshFadesPerVertexWithoutAccumulation()
    {
        var owner = new FaceLaserPluginTests.Fixture(20).Player;
        var fade = new RadianceDeathFade(owner);
        var mesh = Bare<TriangleMesh>();
        Set(mesh, "customColor", true);
        Color[] colors = { new Color(.2f, .4f, .6f, .8f), new Color(.7f, .5f, .3f, .4f) };
        Set(mesh, "verticeColors", colors);
        var leaser = Leaser(mesh);
        for (int i = 0; i < 20; i++) fade.Advance(false);
        fade.AfterDraw(leaser);
        Near(.4f, colors[0].a); Near(.2f, colors[1].a);
        fade.BeforeDraw(leaser);
        Near(.8f, colors[0].a); Near(.4f, colors[1].a);
        colors[0] = new Color(.1f, .3f, .5f, .6f); // The native orig recalculated this frame.
        fade.AfterDraw(leaser);
        Near(.3f, colors[0].a); Near(.1f, colors[0].r); Near(.3f, colors[0].g);
        for (int i = 20; i < RadianceDeathFade.FadeTicks; i++) fade.Advance(false);
        fade.BeforeDraw(leaser); fade.AfterDraw(leaser);
        Near(0f, colors[0].a);
        fade.Restore();
        Near(.6f, colors[0].a); Near(.1f, colors[0].r); Near(.3f, colors[0].g); Near(.5f, colors[0].b);
    }

    private static void OptionalDeathAssetsStayIndependent()
    {
        string repo = FindRepoRoot();
        var artwork = new RadianceDeathArtwork("illustrations/radiance_death_particle.png", null,
            _ => Path.Combine(repo, "artifacts", "PR20-player-death-presentation", "missing.png"));
        if (artwork.Get() != null) throw new Exception("Missing optional PNG did not select procedural gold particles.");

        string root = Path.Combine(repo, "artifacts", "PR20-player-death-presentation", "audio-missing");
        string validRoot = Path.Combine(repo, "artifacts", "PR20-player-death-presentation", "audio-valid");
        PrepareAudioRoot(repo, root, false); PrepareAudioRoot(repo, validRoot, true);
        SkillAudio.AttachForTests(root);
        SkillAudio.SoundIdFor(SkillSoundEvent.PlayerDeath);
        int missingDispatches = 0;
        if (SkillAudio.DispatchIfReady(SkillSoundEvent.PlayerDeath, root, null, Vector2.zero, 1f,
            (_, __, ___, ____) => missingDispatches++, null, clip => clip.loadState) || missingDispatches != 0)
            throw new Exception("Missing optional death WAV was not silent.");

        SoundLoader loader = BuildLoader(validRoot, SkillSoundEvent.PlayerDeath);
        int dispatches = 0;
        bool played = SkillAudio.DispatchIfReady(SkillSoundEvent.PlayerDeath, validRoot, loader, Vector2.zero, 1f,
            (id, _, _, _) => { if (id.value != "theradiance_death") throw new Exception("Wrong native event mapping: " + id.value); dispatches++; },
            null, _ => AudioDataLoadState.Loaded);
        if (!played || dispatches != 1) throw new Exception("Loaded mapped Radiance death WAV did not dispatch once.");
    }

    private static void PrepareAudioRoot(string repo, string root, bool withWave)
    {
        string map = Path.Combine(root, "modify", "soundeffects"); Directory.CreateDirectory(map);
        File.Copy(Path.Combine(repo, "mod", "modify", "soundeffects", "sounds.txt"), Path.Combine(map, "sounds.txt"), true);
        string sounds = Path.Combine(root, "soundeffects"); Directory.CreateDirectory(sounds);
        if (withWave) File.WriteAllBytes(Path.Combine(sounds, "theradiance-death.wav"), MakePcmWave());
    }

    private static void OldRoomParticlesEndWithoutResettingDeathGate()
    {
        var fixture = new FaceLaserPluginTests.Fixture(20);
        Player owner = fixture.Player;
        Set(owner, "dead", true);
        Room oldRoom = fixture.Room;
        fixture.ChangeRoom();
        var particles = new RadianceDeathParticles(owner, null);
        Set(particles, "room", oldRoom);
        particles.Update(false);
        if (!particles.slatedForDeletetion)
            throw new Exception("Death particles survived after their owner left the original room.");
    }

    private static Player PlayerFor(string character)
    {
        var player = Bare<Player>();
        Set(player, "SlugCatClass", new SlugcatStats.Name(character));
        Set(player, "abstractPhysicalObject", Bare<AbstractCreature>());
        Set(player, "dead", false);
        return player;
    }

    private static SoundLoader BuildLoader(string root, SkillSoundEvent evt)
    {
        string map = File.ReadAllText(Path.Combine(root, "modify", "soundeffects", "sounds.txt"));
        string id = SkillAudio.SoundIdFor(evt).value;
        string line = Array.Find(map.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries), x => x.TrimStart().StartsWith("[ADD]" + id, StringComparison.OrdinalIgnoreCase));
        if (line == null || !line.Contains("theradiance-death")) throw new Exception("Death event mapping missing from sounds.txt.");
        var loader = Bare<SoundLoader>();
        Type type = typeof(SoundLoader);
        FieldInfo triggersField = type.GetField("soundTriggers", All), allAudioField = type.GetField("allAudio", All);
        Type triggerType = triggersField.FieldType.GetElementType(), dataType = allAudioField.FieldType.GetElementType();
        Type instructionType = type.GetNestedType("SoundPlayInstruction", All);
        Array data = Array.CreateInstance(dataType, 1), instructions = Array.CreateInstance(instructionType, 1);
        object entry = Activator.CreateInstance(dataType);
        dataType.GetField("name", All).SetValue(entry, "theradiance-death");
        Array clips = Array.CreateInstance(typeof(AudioClip), 1);
        clips.SetValue(Bare<AudioClip>(), 0);
        dataType.GetField("audio", All).SetValue(entry, clips); data.SetValue(entry, 0);
        object instruction = Activator.CreateInstance(instructionType);
        instructionType.GetField("audioClip", All).SetValue(instruction, 0); instructions.SetValue(instruction, 0);
        allAudioField.SetValue(loader, data);
        object trigger = FormatterServices.GetUninitializedObject(triggerType); triggerType.GetField("sounds", All).SetValue(trigger, instructions);
        Array triggers = Array.CreateInstance(triggerType, ExtEnum<SoundID>.values.Count);
        triggers.SetValue(trigger, SkillAudio.SoundIdFor(evt).Index); triggersField.SetValue(loader, triggers);
        bool[] working = new bool[ExtEnum<SoundID>.values.Count]; working[SkillAudio.SoundIdFor(evt).Index] = true;
        type.GetField("workingTriggers", All).SetValue(loader, working);
        PropertyInfo loading = type.GetProperty("loadingDone", All);
        if (loading?.GetSetMethod(true) != null) loading.GetSetMethod(true).Invoke(loader, new object[] { true });
        else type.GetField("loadingDone", All).SetValue(loader, true);
        return loader;
    }

    private static byte[] MakePcmWave()
    {
        const int sampleRate = 22050, samples = 2205;
        byte[] data = new byte[samples * 2];
        for (int i = 0; i < samples; i++) { short sample = (short)(Math.Sin(i * 2 * Math.PI * 440 / sampleRate) * 1200); data[i * 2] = (byte)sample; data[i * 2 + 1] = (byte)(sample >> 8); }
        using var output = new MemoryStream(); using var writer = new BinaryWriter(output);
        writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + data.Length); writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16); writer.Write((short)1); writer.Write((short)1); writer.Write(sampleRate); writer.Write(sampleRate * 2); writer.Write((short)2); writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(data.Length); writer.Write(data); return output.ToArray();
    }

    private static string FindRepoRoot()
    {
        DirectoryInfo directory = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "mod", "modify", "soundeffects", "sounds.txt")))
            directory = directory.Parent;
        if (directory == null) throw new DirectoryNotFoundException("Could not locate the repository sounds.txt from the native test assembly.");
        return directory.FullName;
    }

    private static RoomCamera.SpriteLeaser Leaser(FSprite sprite)
    {
        var leaser = Bare<RoomCamera.SpriteLeaser>();
        Set(leaser, "sprites", new[] { sprite });
        return leaser;
    }

    private static T Bare<T>() => (T)FormatterServices.GetUninitializedObject(typeof(T));

    private static void Invoke(MethodInfo method, object target, params object[] args)
    {
        try { method.Invoke(target, args); }
        catch (TargetInvocationException error) { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw(); }
    }

    private static void Set(object target, string name, object value)
    {
        for (Type type = target.GetType(); type != null; type = type.BaseType)
        {
            FieldInfo field = type.GetField(name, All);
            if (field != null) { field.SetValue(target, value); return; }
            PropertyInfo property = type.GetProperty(name, All);
            if (property?.GetSetMethod(true) != null) { property.SetValue(target, value, null); return; }
        }
        throw new Exception("Cannot set fixture member " + name);
    }

    private static void Near(float expected, float actual)
    {
        if (Math.Abs(expected - actual) > .001f) throw new Exception("expected " + expected + ", got " + actual);
    }

    private static void Equal(float expected, float actual)
    {
        if (Math.Abs(expected - actual) > .001f) throw new Exception("expected " + expected + ", got " + actual);
    }
}
