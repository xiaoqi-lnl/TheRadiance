using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using TheRadiance;
using UnityEngine;

internal static partial class PlagueSeverityBoundaryCases
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
    private const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly Type SystemType = typeof(Plugin).Assembly.GetType("TheRadiance.PlagueSystem", true);

    private static void MeditationScreamArtworkFallback()
    {
        string fixtureRoot = Environment.GetEnvironmentVariable("RADIANCE_MEDITATION_SCREAM_FIXTURE_DIR");
        if (string.IsNullOrWhiteSpace(fixtureRoot)) fixtureRoot = Path.GetTempPath();
        // Own only this run's subdirectory, including when a caller supplies a fixture root.
        string fixtureDirectory = Path.Combine(fixtureRoot, "radiance-meditation-scream-" + Guid.NewGuid().ToString("N"));
        FAtlasManager previousAtlas = Futile.atlasManager;
        try
        {
            Directory.CreateDirectory(fixtureDirectory);
            string badInput = Path.Combine(fixtureDirectory, "meditation-scream-undecodable.fixture");
            byte[] badBytes = System.Text.Encoding.UTF8.GetBytes("not a PNG image; intentionally corrupt optional artwork fixture");
            File.WriteAllBytes(badInput, badBytes);

            InitializeScreamAtlas();
            RunArtworkFailureCase(Path.Combine(fixtureDirectory, "meditation-scream.missing"),
                badInput, false, badBytes);
            RunArtworkFailureCase(badInput, badInput, true, badBytes);
            RunCustomImageScreamAndStandardRingChecks(badInput);
        }
        finally
        {
            Futile.atlasManager = previousAtlas;
            if (Directory.Exists(fixtureDirectory)) Directory.Delete(fixtureDirectory, true);
        }
    }

    private static void RunArtworkFailureCase(string imagePath, string badInput, bool fileExists, byte[] badBytes)
    {
        var f = new Fixture();
        ProbeCreature target = f.Creature();
        target.mainBodyChunk.pos = new Vector2(500f, 500f);
        var logs = new List<string>();
        bool decoderReadFixture = false;
        Func<string, string, FAtlasElement> loader = (path, atlas) => {
            byte[] input = File.ReadAllBytes(path);
            decoderReadFixture = true;
            if (input.Length != badBytes.Length)
                throw new InvalidDataException("The undecodable artwork fixture changed.");
            for (int i = 0; i < badBytes.Length; i++)
                if (input[i] != badBytes[i]) throw new InvalidDataException("The undecodable artwork fixture changed.");
            throw new InvalidDataException("PNG decoding failed for the actual corrupt fixture bytes.");
        };
        Type artType = typeof(Plugin).Assembly.GetType("TheRadiance.PlagueRingArt", true);
        object art = Activator.CreateInstance(artType, BindingFlags.Instance | BindingFlags.NonPublic, null,
            new object[] { "", "", 15f, new Action<string>(logs.Add), imagePath,
                new Func<string, string>(_ => imagePath), loader }, null);
        f.Call("ConfigureRingArt", art);

        f.Call("MeditationScream", f.Owner);
        Equal(true, f.HasHost(target.abstractCreature)); // infection precedes optional artwork loading.
        object host = f.Host(target.abstractCreature);
        CosmeticSprite ring = (CosmeticSprite)f.Room.updateList.Find(item => item.GetType().Name == "MeditationScreamRing");
        Equal(true, ring != null);
        var view = ScreamRingView(ring, f.Room);
        ring.DrawSprites(view.Item1, view.Item2, 1f, Vector2.zero); // EffectImage requests the real failure branch.
        Equal(true, view.Item1.sprites.Length == 1 && view.Item1.sprites[0] is TriangleMesh);
        Equal(true, fileExists ? decoderReadFixture : !decoderReadFixture);
        Equal(true, logs.Count == 1);
        Equal(true, logs[0].Contains(fileExists ? "PNG decoding failed" : "artwork missing"));
        Equal(true, logs[0].Contains("expanding program ring"));

        ring.Update(false);
        ring.DrawSprites(view.Item1, view.Item2, 0.5f, Vector2.zero);
        var mesh = (TriangleMesh)view.Item1.sprites[0];
        Near(20d, (mesh.vertices[1] - ring.pos).magnitude);
        Near(18.5d, (mesh.vertices[0] - ring.pos).magnitude);
        Near(0.95d, mesh.alpha);
        ring.DrawSprites(view.Item1, view.Item2, 1f, Vector2.zero);
        Near(40d, (mesh.vertices[1] - ring.pos).magnitude);
        Near(38.5d, (mesh.vertices[0] - ring.pos).magnitude);
        Near(0.95d, mesh.alpha);
        PropertyInfo radiusProp = ring.GetType().BaseType.GetProperty("Radius", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        float radius = (float)radiusProp.GetValue(ring);
        f.Room.game.pauseUpdate = true;
        ring.Update(false);
        Near(radius, (float)radiusProp.GetValue(ring));
        ring.DrawSprites(view.Item1, view.Item2, 0.25f, Vector2.zero);
        Near(40d, (mesh.vertices[1] - ring.pos).magnitude);
        Near(0.95d, mesh.alpha);
        ring.DrawSprites(view.Item1, view.Item2, 0.75f, Vector2.zero);
        Near(40d, (mesh.vertices[1] - ring.pos).magnitude);
        Near(0.95d, mesh.alpha);
        Equal(true, ReferenceEquals(host, f.Host(target.abstractCreature)));
        f.Room.game.pauseUpdate = false;
        float previousAlpha = mesh.alpha;
        for (int tick = 2; tick <= 39; tick++)
        {
            ring.Update(false);
            ring.DrawSprites(view.Item1, view.Item2, 1f, Vector2.zero);
            if (tick <= 12) Near(0.95d, mesh.alpha);
            else Equal(true, mesh.alpha < previousAlpha);
            previousAlpha = mesh.alpha;
            if (tick == 26)
            {
                double pausedRadius = (mesh.vertices[1] - ring.pos).magnitude;
                double pausedAlpha = mesh.alpha;
                Near(1040d, pausedRadius);
                Near(0.475d, pausedAlpha);
                f.Room.game.pauseUpdate = true;
                ring.Update(false);
                ring.DrawSprites(view.Item1, view.Item2, 0.2f, Vector2.zero);
                Near(pausedRadius, (mesh.vertices[1] - ring.pos).magnitude);
                Near(pausedAlpha, mesh.alpha);
                ring.DrawSprites(view.Item1, view.Item2, 0.8f, Vector2.zero);
                Near(pausedRadius, (mesh.vertices[1] - ring.pos).magnitude);
                Near(pausedAlpha, mesh.alpha);
                f.Room.game.pauseUpdate = false;
            }
        }
        Equal(false, ring.slatedForDeletetion);
        double endRadius = (mesh.vertices[1] - ring.pos).magnitude;
        Equal(true, endRadius > 1400d);
        Near(1560d, endRadius);
        Equal(true, mesh.alpha > 0f && mesh.alpha < 0.01f);
        ring.Update(false);
        Equal(true, ring.slatedForDeletetion);
        Near(1600d, (float)radiusProp.GetValue(ring));
        var tracked = (IDictionary)SystemType.GetField("rangeRings", Private).GetValue(f.SystemInstance);
        Equal(true, tracked.Contains(ring));
        f.Call("PruneRings");
        Equal(false, tracked.Contains(ring));
    }

    private static void RunCustomImageScreamAndStandardRingChecks(string existingPath)
    {
        var f = new Fixture();
        var imageElement = new FAtlasElement
        {
            name = "ScreamFixture",
            sourceSize = new Vector2(512, 512),
            sourcePixelSize = new Vector2(512, 512),
            sourceRect = new Rect(0, 0, 512, 512),
            uvRect = new Rect(0, 0, 1, 1),
            uvBottomLeft = Vector2.zero,
            uvBottomRight = new Vector2(1, 0),
            uvTopLeft = new Vector2(0, 1),
            uvTopRight = Vector2.one
        };
        Type artType = typeof(Plugin).Assembly.GetType("TheRadiance.PlagueRingArt", true);
        object art = Activator.CreateInstance(artType, BindingFlags.Instance | BindingFlags.NonPublic, null,
            new object[] { "", "", 15f, null, existingPath,
                new Func<string, string>(_ => existingPath),
                new Func<string, string, FAtlasElement>((_, __) => imageElement) }, null);
        f.Call("ConfigureRingArt", art);

        f.Call("MeditationScream", f.Owner);
        var ring = (CosmeticSprite)f.Room.updateList.Find(item => item.GetType().Name == "MeditationScreamRing");
        Equal(true, ring != null);
        var view = ScreamRingView(ring, f.Room);
        FSprite sprite = view.Item1.sprites[0];
        Equal(false, sprite is TriangleMesh);

        ring.Update(false);
        ring.DrawSprites(view.Item1, view.Item2, 0.5f, Vector2.zero);
        Near(40d, sprite.width);
        Near(0.95d, sprite.alpha);
        ring.DrawSprites(view.Item1, view.Item2, 1f, Vector2.zero);
        Near(80d, sprite.width);
        Near(0.95d, sprite.alpha);

        float previousAlpha = sprite.alpha;
        for (int tick = 2; tick <= 39; tick++)
        {
            ring.Update(false);
            ring.DrawSprites(view.Item1, view.Item2, 1f, Vector2.zero);
            if (tick <= 12) Near(0.95d, sprite.alpha);
            else Equal(true, sprite.alpha < previousAlpha);
            previousAlpha = sprite.alpha;
            if (tick == 26)
            {
                Near(2080d, sprite.width);
                Near(0.475d, sprite.alpha);
                f.Room.game.pauseUpdate = true;
                ring.Update(false);
                ring.DrawSprites(view.Item1, view.Item2, 0.2f, Vector2.zero);
                Near(2080d, sprite.width);
                Near(0.475d, sprite.alpha);
                ring.DrawSprites(view.Item1, view.Item2, 0.8f, Vector2.zero);
                Near(2080d, sprite.width);
                Near(0.475d, sprite.alpha);
                f.Room.game.pauseUpdate = false;
            }
        }
        Equal(false, ring.slatedForDeletetion);
        Equal(true, sprite.width * 0.5f > 1400f);
        Near(3120d, sprite.width);
        Equal(true, sprite.alpha > 0f && sprite.alpha < 0.01f);
        ring.Update(false);
        Equal(true, ring.slatedForDeletetion);

        Type auraType = typeof(Plugin).Assembly.GetType("TheRadiance.PlagueRing", true);
        Type burstType = typeof(Plugin).Assembly.GetType("TheRadiance.PlagueBurst", true);
        var aura = (CosmeticSprite)Activator.CreateInstance(auraType, Private, null, new object[] { f.Owner, 85f }, null);
        var burst = (CosmeticSprite)Activator.CreateInstance(burstType, Private, null, new object[] { new Vector2(100f, 100f), 120f }, null);
        var auraView = ScreamRingView(aura, f.Room);
        var burstView = ScreamRingView(burst, f.Room);
        for (int i = 0; i < 15; i++) { aura.Update(false); burst.Update(false); }
        aura.DrawSprites(auraView.Item1, auraView.Item2, 1f, Vector2.zero);
        burst.DrawSprites(burstView.Item1, burstView.Item2, 1f, Vector2.zero);
        var auraMesh = (TriangleMesh)auraView.Item1.sprites[0];
        var burstMesh = (TriangleMesh)burstView.Item1.sprites[0];
        Near(85d, (auraMesh.vertices[1] - aura.pos).magnitude);
        Near(1d, auraMesh.alpha);
        Near(120d, (burstMesh.vertices[1] - burst.pos).magnitude);
        Near(0.4d, burstMesh.alpha);
    }

    private static void MeditationScreamRingTeardown()
    {
        var f = new Fixture();
        var tracked = (IDictionary)SystemType.GetField("rangeRings", Private).GetValue(f.SystemInstance);
        UpdatableAndDeletable detachedRing = null;
        try
        {
            f.Call("Attach");
            f.Call("MeditationScream", f.Owner);
            var ring = f.Room.updateList.Find(item => item.GetType().Name == "MeditationScreamRing");
            Equal(true, ring != null);
            Equal(true, tracked.Contains(ring));
            Equal(true, ReferenceEquals(f.Room.game, tracked[ring]));
            Equal(false, ring.slatedForDeletetion);
            bool shutdownCalled = false;
            On.RainWorldGame.orig_ShutDownProcess orig = self => shutdownCalled = true;
            f.Call("Shutdown", orig, f.Room.game);
            Equal(true, shutdownCalled);
            Equal(true, ring.slatedForDeletetion);
            Equal(0, tracked.Count);

            // A later session creates a fresh ring, then native room removal clears
            // its room reference before plugin teardown. Ownership must still hold.
            var next = new Fixture();
            f.Call("MeditationScream", next.Owner);
            ring = next.Room.updateList.Find(item => item.GetType().Name == "MeditationScreamRing");
            Equal(true, ring != null);
            Equal(true, tracked.Contains(ring));
            next.Room.updateList.Remove(ring);
            SetFixtureMember(ring, "room", null);
            Equal(false, ring.slatedForDeletetion);
            detachedRing = ring;
        }
        finally { f.Call("Detach"); }
        Equal(true, detachedRing.slatedForDeletetion);
        Equal(0, tracked.Count);
    }

    private static void InitializeScreamAtlas()
    {
        System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Creature.DamageType).TypeHandle);
        Futile.atlasManager = new FAtlasManager();
        var white = new FAtlasElement { name = "Futile_White", sourceSize = new Vector2(16, 16),
            sourcePixelSize = new Vector2(16, 16), sourceRect = new Rect(0, 0, 16, 16), uvRect = new Rect(0, 0, 1, 1),
            uvBottomLeft = Vector2.zero, uvBottomRight = new Vector2(1, 0), uvTopLeft = new Vector2(0, 1), uvTopRight = Vector2.one };
        typeof(FAtlasManager).GetField("_allElementsByName", All).SetValue(Futile.atlasManager,
            new Dictionary<string, FAtlasElement> { [white.name] = white });
    }

    private static Tuple<RoomCamera.SpriteLeaser, RoomCamera> ScreamRingView(CosmeticSprite ring, Room room)
    {
        SetFixtureMember(ring, "room", room);
        var rainWorld = Program.Bare<RainWorld>();
        rainWorld.Shaders = new Dictionary<string, FShader> { ["Background"] = Program.Bare<FShader>() };
        room.game.rainWorld = rainWorld;
        var camera = Program.Bare<RoomCamera>();
        SetFixtureMember(camera, "room", room);
        camera.game = room.game;
        string[] names = { "Shadows", "BackgroundShortcuts", "Background", "Midground", "Items", "Foreground", "Sand", "ForegroundLights", "Shortcuts", "Water", "GrabShaders", "Bloom", "WarpPoint", "HUD", "HUD2" };
        var layers = new FContainer[names.Length];
        var indices = new Dictionary<string, int>();
        for (int i = 0; i < names.Length; i++) { layers[i] = new FContainer(); indices.Add(names[i], i); }
        SetFixtureMember(camera, "SpriteLayers", layers);
        SetFixtureMember(camera, "SpriteLayerIndex", indices);
        camera.levelGraphic = new FSprite("Futile_White");
        camera.ReturnFContainer("Foreground").AddChild(camera.levelGraphic);
        var lease = (RoomCamera.SpriteLeaser)FormatterServices.GetUninitializedObject(typeof(RoomCamera.SpriteLeaser));
        ring.InitiateSprites(lease, camera);
        return Tuple.Create(lease, camera);
    }

    private static void SetFixtureMember(object instance, string name, object value)
    {
        for (Type type = instance.GetType(); type != null; type = type.BaseType)
        {
            PropertyInfo property = type.GetProperty(name, All);
            if (property?.GetSetMethod(true) != null) { property.SetValue(instance, value, null); return; }
            FieldInfo field = type.GetField(name, All);
            if (field != null) { field.SetValue(instance, value); return; }
        }
        throw new Exception("Could not set ring renderer fixture member " + name);
    }

    internal static readonly (string Name, Action Test)[] Cases = {
        ("Meditation scream infects one whole-room target per creature and ordinary same-frame aura cannot promote an existing host", () => {
            var f = new Fixture();
            ProbeCreature near = f.Creature();
            near.mainBodyChunk.pos = new Vector2(190f, 100f); // inside aura, outside physical repulsion.
            f.AddSecondChunk(near);
            ProbeCreature far = f.Creature();
            far.mainBodyChunk.pos = new Vector2(5000f, 5000f); // outside both the aura and camera.
            ProbeCreature crossLayer = f.Creature();
            Fixture.SetRipple(crossLayer.abstractCreature, 1, false);
            ProbeCreature targetAllowsCrossLayer = f.Creature();
            targetAllowsCrossLayer.mainBodyChunk.pos = new Vector2(190f, 100f);
            Fixture.SetRipple(targetAllowsCrossLayer.abstractCreature, 1, true);
            ProbeCreature otherRoom = f.Creature();
            otherRoom.room = Program.Bare<Room>();
            ProbeCreature dead = f.Creature();
            f.SetDead(dead, true);
            Player slugpup = f.AddPlayer("Slugpup");
            ProbeCreature laterPulse = f.Creature();
            laterPulse.mainBodyChunk.pos = new Vector2(5000f, 5000f);
            f.AbstractRoom.creatures.Remove(laterPulse.abstractCreature); // added after the scream, to exercise a later native aura pulse.
            ProbeCreature alreadyInfected = f.Creature();
            alreadyInfected.mainBodyChunk.pos = new Vector2(186f, 100f);
            f.Call("Infect", alreadyInfected, f.Owner.abstractCreature); // an existing Light host must not upgrade.
            object existingLightHost = f.Host(alreadyInfected.abstractCreature);
            f.Call("MeditationScream", f.Owner);
            Equal(true, f.HasHost(near.abstractCreature));
            Equal(true, f.HasHost(far.abstractCreature));
            Equal(false, f.HasHost(crossLayer.abstractCreature));
            Equal(true, f.HasHost(targetAllowsCrossLayer.abstractCreature));
            Equal(false, f.HasHost(otherRoom.abstractCreature));
            Equal(false, f.HasHost(dead.abstractCreature));
            Equal(false, f.HasHost(slugpup.abstractCreature));
            Equal(false, f.HasHost(f.Owner.abstractCreature));
            Equal("Light", Severity(f.Host(alreadyInfected.abstractCreature)));
            Equal("Light", Severity(f.Host(near.abstractCreature)));
            Equal("Light", Severity(f.Host(far.abstractCreature)));
            Equal(4, f.HostCount); // existing, near two-chunk, far, and target-opted layer: one host per creature.
            object nearHost = f.Host(near.abstractCreature);
            object farHost = f.Host(far.abstractCreature);
            object targetBothHost = f.Host(targetAllowsCrossLayer.abstractCreature);
            // Real aura path, same update: Infect's existing-host early return prevents a second
            // registration or qualification/upgrade side effect; physical aura behavior is unchanged.
            f.Call("PlayerTick", f.Owner, true, true);
            Equal(true, ReferenceEquals(existingLightHost, f.Host(alreadyInfected.abstractCreature)));
            Equal(true, ReferenceEquals(nearHost, f.Host(near.abstractCreature)));
            Equal(true, ReferenceEquals(farHost, f.Host(far.abstractCreature)));
            Equal(true, ReferenceEquals(targetBothHost, f.Host(targetAllowsCrossLayer.abstractCreature)));
            Equal("Light", Severity(f.Host(alreadyInfected.abstractCreature)));
            Equal("Light", Severity(f.Host(near.abstractCreature)));
            Equal("Light", Severity(f.Host(far.abstractCreature)));
            f.AbstractRoom.creatures.Add(laterPulse.abstractCreature);
            for (int i = 0; i < 19; i++) f.Call("PlayerTick", f.Owner, true, true);
            Equal(false, f.HasHost(laterPulse.abstractCreature));
            laterPulse.mainBodyChunk.pos = new Vector2(190f, 100f);
            f.Call("PlayerTick", f.Owner, true, true); // the next 20-tick aura pulse.
            Equal(true, f.HasHost(laterPulse.abstractCreature));

            var sourceAllowsCrossLayer = new Fixture();
            Fixture.SetRipple(sourceAllowsCrossLayer.Owner.abstractCreature, 0, true);
            ProbeCreature sourceOptedTarget = sourceAllowsCrossLayer.Creature();
            Fixture.SetRipple(sourceOptedTarget.abstractCreature, 1, false);
            sourceAllowsCrossLayer.Call("MeditationScream", sourceAllowsCrossLayer.Owner);
            Equal(true, sourceAllowsCrossLayer.HasHost(sourceOptedTarget.abstractCreature));
        }),
        ("Meditation scream missing and malformed artwork fall back to the drawn program ring after infection", MeditationScreamArtworkFallback),
        ("Meditation scream rings are destroyed and released on session shutdown and plugin detach", MeditationScreamRingTeardown),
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
        internal int HostCount => hosts.Count;
        internal static void SetRipple(AbstractCreature creature, int layer, bool bothSides)
        {
            SetMember(creature, "rippleLayer", layer);
            SetMember(creature, "rippleBothSides", bothSides);
        }

        private static void SetMember(object instance, string name, object value)
        {
            for (Type type = instance.GetType(); type != null; type = type.BaseType)
            {
                PropertyInfo property = type.GetProperty(name, All);
                if (property?.GetSetMethod(true) != null) { property.SetValue(instance, value, null); return; }
                FieldInfo field = type.GetField(name, All);
                if (field != null) { field.SetValue(instance, value); return; }
                field = type.GetField("<" + name + ">k__BackingField", All);
                if (field != null) { field.SetValue(instance, value); return; }
            }
            throw new Exception("Could not initialize ripple-layer fixture member " + name);
        }
        internal void AddSecondChunk(Creature creature)
        {
            typeof(PhysicalObject).GetProperty("bodyChunks").GetSetMethod(true).Invoke(creature,
                new object[] { new[] { creature.bodyChunks[0], new BodyChunk(creature, 1, new Vector2(200f, 100f), 5f, 1f) } });
        }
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
