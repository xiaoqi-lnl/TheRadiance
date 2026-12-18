using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.Serialization;
using System.Text;
using TheRadiance;
using UnityEngine;

internal static class Program
{
    private static readonly (SkillSoundEvent Event, string Id, string File)[] Cases = {
        (SkillSoundEvent.SwordVolley, "theradiance_sword", "theradiance-sword.wav"),
        (SkillSoundEvent.DreamNail, "theradiance_dreamnail", "theradiance-dreamnail.wav"),
        (SkillSoundEvent.LaserFire, "theradiance_laser", "theradiance-laser.wav"),
        (SkillSoundEvent.OrbLaunch, "theradiance_orb", "theradiance-orb.wav"),
        (SkillSoundEvent.OrbExplosion, "theradiance_orbburst", "theradiance-orbburst.wav"),
        (SkillSoundEvent.SpikesRelease, "theradiance_spike", "theradiance-spike.wav"),
        (SkillSoundEvent.SwordRainRelease, "theradiance_rain", "theradiance-rain.wav"),
        (SkillSoundEvent.TeleportWindup, "theradiance_teleport", "theradiance-teleport.wav"),
        (SkillSoundEvent.PlayerAppear, "theradiance_appear", "theradiance-appear.wav"),
        (SkillSoundEvent.LaserHit, "theradiance_laserhit", "theradiance-laserhit.wav"),
        (SkillSoundEvent.MeditationStart, "theradiance_meditationstart", "theradiance-meditationstart.wav")
    };
    private static int passed;
    private static int failed;

    private sealed class NativeFixture
    {
        public SoundLoader Loader;
        public List<AudioClip> Clips;
    }

    private static string filter;

    private static int Main(string[] args)
    {
        filter = args.Length > 0 ? args[0] : null;
        var repo = RepoRoot();
        var root = Path.Combine(repo, "artifacts", "feedback-E-native-tests");
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        var missingRoot = Path.Combine(root, "missing");
        var brokenRoot = Path.Combine(root, "broken");
        var validRoot = Path.Combine(root, "valid");
        var testAudioInputRoot = Path.Combine(root, "test-owned-audio-inputs");
        Directory.CreateDirectory(root);
        CopyDefinitions(repo, validRoot);
        CopyDefinitions(repo, missingRoot);
        CopyDefinitions(repo, brokenRoot);
        foreach (var item in Cases)
            if (item.Event != SkillSoundEvent.TeleportWindup && item.Event != SkillSoundEvent.PlayerAppear)
                WriteFile(validRoot, item.File, MakePcmWave());

        Test("Test-owned PCM WAV inputs validate and copy to mapped teleport/appearance aliases", () => {
            WriteFile(testAudioInputRoot, "teleport-fixture.wav", MakePcmWave());
            WriteFile(testAudioInputRoot, "appearance-fixture.wav", MakePcmWave());
            CopyPcmFixtureToSoundAlias(testAudioInputRoot, validRoot, "teleport-fixture.wav", "theradiance-teleport.wav");
            CopyPcmFixtureToSoundAlias(testAudioInputRoot, validRoot, "appearance-fixture.wav", "theradiance-appear.wav");
            True(SkillAudio.IsValidPcmWave(Path.Combine(validRoot, "soundeffects", "theradiance-teleport.wav")));
            True(SkillAudio.IsValidPcmWave(Path.Combine(validRoot, "soundeffects", "theradiance-appear.wav")));
        });

        SkillAudio.AttachForTests(validRoot);
        Test("Teleport windup and player-appearance SoundIDs use private alias mappings", () => {
            var windup = (SkillSoundEvent)Enum.Parse(typeof(SkillSoundEvent), "TeleportWindup");
            var appear = (SkillSoundEvent)Enum.Parse(typeof(SkillSoundEvent), "PlayerAppear");
            Equal("theradiance_teleport", SkillAudio.SoundIdFor(windup).value);
            Equal("theradiance_appear", SkillAudio.SoundIdFor(appear).value);
            string definition = File.ReadAllText(Path.Combine(repo, "mod", "modify", "soundeffects", "sounds.txt"));
            True(definition.Contains("[ADD]theradiance_teleport/vol=0.25/pitch=1/dopplerFac=0/ignoreEffects=1 : theradiance-teleport"));
            True(definition.Contains("[ADD]theradiance_appear/vol=0.25/pitch=1/dopplerFac=0/ignoreEffects=1 : theradiance-appear"));
            True(SkillAudio.IsValidPcmWave(Path.Combine(validRoot, "soundeffects", "theradiance-teleport.wav")));
            True(SkillAudio.IsValidPcmWave(Path.Combine(validRoot, "soundeffects", "theradiance-appear.wav")));
        });
        Test("Native trigger parser locks pitch and disables Doppler/timeSpeed effects for all owned sounds", () => {
            string definition = File.ReadAllText(Path.Combine(repo, "mod", "modify", "soundeffects", "sounds.txt"));
            var triggerType = typeof(SoundLoader).GetNestedType("SoundTrigger", BindingFlags.Public | BindingFlags.NonPublic);
            var instructionType = typeof(SoundLoader).GetNestedType("SoundPlayInstruction", BindingFlags.Public | BindingFlags.NonPublic);
            var triggerCtor = triggerType.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null,
                new[] { typeof(SoundID), instructionType.MakeArrayType(), typeof(float), typeof(SoundLoader), typeof(string[]) }, null);
            var doppler = RequiredField(triggerType, "dopplerFactor", BindingFlags.Instance | BindingFlags.NonPublic);
            var ignoreEffects = RequiredField(triggerType, "ignoreEffects", BindingFlags.Instance | BindingFlags.NonPublic);
            var minPitch = RequiredField(triggerType, "minPitch", BindingFlags.Instance | BindingFlags.NonPublic);
            var maxPitch = RequiredField(triggerType, "maxPitch", BindingFlags.Instance | BindingFlags.NonPublic);
            var minVol = RequiredField(triggerType, "minVol", BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (var item in Cases)
            {
                string line = Array.Find(File.ReadAllLines(Path.Combine(repo, "mod", "modify", "soundeffects", "sounds.txt")), x => x.StartsWith("[ADD]" + item.Id, StringComparison.Ordinal));
                True(line != null);
                string[] tokens = line.Substring(0, line.IndexOf(" : ", StringComparison.Ordinal)).Split('/');
                var trigger = triggerCtor.Invoke(new object[] { SkillAudio.SoundIdFor(item.Event), Array.CreateInstance(instructionType, 1), 1f, null, tokens });
                Equal(0f, (float)doppler.GetValue(trigger));
                Equal(1f, (float)ignoreEffects.GetValue(trigger));
                Equal(1f, (float)minPitch.GetValue(trigger));
                Equal(1f, (float)maxPitch.GetValue(trigger));
                Equal(.25f, (float)minVol.GetValue(trigger));
            }
        });
        Test("Repeated Attach does not register duplicate SoundIDs", () => {
            int afterFirst = ExtEnum<SoundID>.values.Count;
            SkillAudio.AttachForTests(Path.Combine(root, "ignored-second-attach"));
            Equal(afterFirst, ExtEnum<SoundID>.values.Count);
        });

        Test("Missing WAV returns false and warns once before reading loader clips", () => {
            int warnings = 0, dispatches = 0;
            var fixture = CreateLoaderFixture(validRoot, SkillSoundEvent.SwordVolley);
            False(Dispatch(SkillSoundEvent.SwordVolley, missingRoot, fixture.Loader,
                (_, _, _, _) => dispatches++, _ => warnings++, _ => AudioDataLoadState.Loaded));
            False(Dispatch(SkillSoundEvent.SwordVolley, missingRoot, fixture.Loader,
                (_, _, _, _) => dispatches++, _ => warnings++, _ => AudioDataLoadState.Loaded));
            Equal(0, dispatches);
            Equal(1, warnings);
        });

        Test("Damaged WAV returns false and warns once", () => {
            WriteFile(brokenRoot, "theradiance-laser.wav", Encoding.ASCII.GetBytes("not a RIFF wave"));
            int warnings = 0, dispatches = 0;
            var fixture = CreateLoaderFixture(brokenRoot, SkillSoundEvent.LaserFire);
            False(Dispatch(SkillSoundEvent.LaserFire, brokenRoot, fixture.Loader,
                (_, _, _, _) => dispatches++, _ => warnings++, _ => AudioDataLoadState.Loaded));
            False(Dispatch(SkillSoundEvent.LaserFire, brokenRoot, fixture.Loader,
                (_, _, _, _) => dispatches++, _ => warnings++, _ => AudioDataLoadState.Loaded));
            Equal(0, dispatches);
            Equal(1, warnings);
        });

        Test("Native Failed and Loading clip states preserve fallback", () => {
            var failedLoader = CreateLoaderFixture(validRoot, SkillSoundEvent.SwordVolley);
            False(Dispatch(SkillSoundEvent.SwordVolley, validRoot, failedLoader.Loader,
                (_, _, _, _) => throw new Exception("failed clip must not dispatch"), _ => { }, _ => AudioDataLoadState.Failed));
            var loadingLoader = CreateLoaderFixture(validRoot, SkillSoundEvent.SwordVolley);
            False(Dispatch(SkillSoundEvent.SwordVolley, validRoot, loadingLoader.Loader,
                (_, _, _, _) => throw new Exception("loading clip must not dispatch"), _ => { }, _ => AudioDataLoadState.Loading));
        });

        Test("Null clip slot preserves fallback", () => {
            var fixture = CreateLoaderFixture(validRoot, SkillSoundEvent.SwordVolley, nullClip: true);
            False(Dispatch(SkillSoundEvent.SwordVolley, validRoot, fixture.Loader,
                (_, _, _, _) => throw new Exception("null clip must not dispatch"), _ => { }, _ => AudioDataLoadState.Loaded));
        });

        Test("Every mapped trigger and variation candidate must be Loaded", () => {
            var names = ReadMappedNames(validRoot, SkillSoundEvent.SwordVolley);
            Equal(1, names.Length);
            var multiRoot = Path.Combine(root, "multi-candidate");
            WriteMapping(multiRoot, Cases[0].Id, "theradiance-candidate-a,theradiance-candidate-b");
            WriteFile(multiRoot, "theradiance-candidate-a.wav", MakePcmWave());
            WriteFile(multiRoot, "theradiance-candidate-b.wav", MakePcmWave());
            True(SkillAudio.IsValidPcmWave(Path.Combine(multiRoot, "soundeffects", "theradiance-candidate-a.wav")));
            var fixture = CreateLoaderFixture(multiRoot, SkillSoundEvent.SwordVolley);
            int calls = 0;
            False(Dispatch(multiRoot, SkillSoundEvent.SwordVolley, fixture.Loader,
                (_, _, _, _) => calls++, _ => { }, clip => calls++ == 0 ? AudioDataLoadState.Loaded : AudioDataLoadState.Failed));
            Equal(2, calls); // state reads only; dispatch did not run
            var loadedFixture = CreateLoaderFixture(multiRoot, SkillSoundEvent.SwordVolley);
            int stateReads = 0, routes = 0;
            True(Dispatch(multiRoot, SkillSoundEvent.SwordVolley, loadedFixture.Loader,
                (_, _, _, _) => routes++, _ => { }, _ => { stateReads++; return AudioDataLoadState.Loaded; }));
            Equal(2, stateReads);
            Equal(1, routes);
        });

        Test("A replacement loader gets an independent readiness plan", () => {
            var oldLoader = CreateLoaderFixture(validRoot, SkillSoundEvent.SwordVolley);
            False(Dispatch(SkillSoundEvent.SwordVolley, validRoot, oldLoader.Loader,
                (_, _, _, _) => throw new Exception("failed old loader must not dispatch"), _ => { }, _ => AudioDataLoadState.Failed));
            var newLoader = CreateLoaderFixture(validRoot, SkillSoundEvent.SwordVolley);
            int routes = 0;
            True(Dispatch(SkillSoundEvent.SwordVolley, validRoot, newLoader.Loader,
                (_, _, _, _) => routes++, _ => { }, _ => AudioDataLoadState.Loaded));
            Equal(1, routes);
        });

        Test("Renamed sounds.txt mapping validates and dispatches the renamed WAV", () => {
            var renamedRoot = Path.Combine(root, "renamed");
            WriteMapping(renamedRoot, Cases[0].Id, "theradiance-my-sword");
            WriteFile(renamedRoot, "theradiance-my-sword.wav", MakePcmWave());
            var fixture = CreateLoaderFixture(renamedRoot, SkillSoundEvent.SwordVolley);
            int dispatches = 0;
            True(Dispatch(SkillSoundEvent.SwordVolley, renamedRoot, fixture.Loader,
                (id, _, _, _) => { Equal(Cases[0].Id, id.value); dispatches++; }, _ => { }, _ => AudioDataLoadState.Loaded));
            Equal(1, dispatches);
            False(File.Exists(Path.Combine(renamedRoot, "soundeffects", "theradiance-sword.wav")));
            var unsafeRoot = Path.Combine(root, "unsafe-mapping");
            WriteMapping(unsafeRoot, Cases[0].Id, "shared-effect");
            WriteFile(unsafeRoot, "shared-effect.wav", MakePcmWave());
            var unsafeFixture = CreateLoaderFixture(unsafeRoot, SkillSoundEvent.SwordVolley);
            False(Dispatch(SkillSoundEvent.SwordVolley, unsafeRoot, unsafeFixture.Loader, (_, _, _, _) => throw new Exception("non-owned mapping dispatched"), _ => { }, _ => AudioDataLoadState.Loaded));
        });

        Test("Native variant-suffixed mapping is rejected", () => {
            var variantRoot = Path.Combine(root, "variant-mapping");
            WriteMapping(variantRoot, Cases[0].Id, "theradiance-custom_1");
            WriteFile(variantRoot, "theradiance-custom_1.wav", MakePcmWave());
            var fixture = CreateLoaderFixture(variantRoot, SkillSoundEvent.SwordVolley);
            int dispatches = 0;
            False(Dispatch(SkillSoundEvent.SwordVolley, variantRoot, fixture.Loader,
                (_, _, _, _) => dispatches++, _ => { }, _ => AudioDataLoadState.Loaded));
            Equal(0, dispatches);
        });

        Test("Startup filter blocks unsupported private variants but leaves other MOD variants alone", () => {
            int originalCalls = 0, warnings = 0;
            var noMappedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            False(SkillAudio.FilterNativeExternalFile(_ => { originalCalls++; return true; },
                "theradiance-custom_1", validRoot, noMappedNames, _ => warnings++));
            Equal(0, originalCalls);
            Equal(1, warnings);
            True(SkillAudio.FilterNativeExternalFile(_ => { originalCalls++; return true; },
                "other_mod_1", validRoot, noMappedNames, _ => warnings++));
            Equal(1, originalCalls);
            Equal(1, warnings);
        });

        Test("Partial multi-microphone dispatch failure is consumed, diagnosed once, and never retried", () => {
            var fixture = CreateLoaderFixture(validRoot, SkillSoundEvent.SwordVolley);
            int roomCalls = 0, microphoneRoutes = 0, warnings = 0;
            bool consumed = Dispatch(SkillSoundEvent.SwordVolley, validRoot, fixture.Loader,
                (_, _, _, _) => {
                    roomCalls++;
                    microphoneRoutes++;
                    microphoneRoutes++; // model Room.PlaySound routing to a second camera
                    throw new InvalidOperationException("simulated later microphone failure");
                }, _ => warnings++, _ => AudioDataLoadState.Loaded);
            True(consumed);
            Equal(1, roomCalls);
            Equal(2, microphoneRoutes);
            Equal(1, warnings);
        });

        Test("Native external-file hook filters only owned invalid files and installs once", () => {
            var invalidRoot = Path.Combine(root, "invalid-owned");
            WriteMapping(invalidRoot, Cases[0].Id, "theradiance-broken-owned");
            WriteFile(invalidRoot, "theradiance-broken-owned.wav", Encoding.ASCII.GetBytes("invalid"));
            int originalCalls = 0, warnings = 0;
            var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "theradiance-broken-owned", "theradiance-valid-owned", "unrelated-global" };
            False(SkillAudio.FilterNativeExternalFile(_ => { originalCalls++; return true; }, "theradiance-broken-owned", invalidRoot, owned, _ => warnings++));
            Equal(0, originalCalls);
            Equal(1, warnings);
            True(SkillAudio.FilterNativeExternalFile(_ => { originalCalls++; return true; }, "other-mod-sound", invalidRoot, owned, _ => warnings++));
            Equal(1, originalCalls);
            True(SkillAudio.FilterNativeExternalFile(_ => { originalCalls++; return true; }, "unrelated-global", invalidRoot, owned, _ => warnings++));
            Equal(2, originalCalls);
            WriteFile(invalidRoot, "theradiance-valid-owned.wav", MakePcmWave());
            True(SkillAudio.FilterNativeExternalFile(_ => { originalCalls++; return true; }, "theradiance-valid-owned", invalidRoot, owned, _ => warnings++));
            Equal(3, originalCalls);
            int installs = 0;
            True(SkillAudio.EnsureNativeHookInstalledForTests(() => installs++));
            False(SkillAudio.EnsureNativeHookInstalledForTests(() => installs++));
            Equal(1, installs);
        });
        Test("Dream and combat audio events map, dispatch once and degrade once when WAV is absent", () => {
            foreach (var item in Cases)
            {
                if (item.Event != SkillSoundEvent.DreamNail && item.Event != SkillSoundEvent.LaserHit && item.Event != SkillSoundEvent.MeditationStart) continue;
                Equal(item.Id, SkillAudio.SoundIdFor(item.Event).value);
                Equal(Path.GetFileNameWithoutExtension(item.File), ReadMappedNames(validRoot,item.Event)[0]);
                var fixture = CreateLoaderFixture(validRoot,item.Event);
                int calls=0,warnings=0;
                var position=new Vector2(23,41);
                True(SkillAudio.DispatchIfReady(item.Event,validRoot,fixture.Loader,position,1f,
                    (id,pos,vol,pitch)=>{Equal(item.Id,id.value);Equal(position,pos);calls++;},
                    _=>warnings++,_=>AudioDataLoadState.Loaded));
                Equal(1,calls);Equal(0,warnings);
                for(int i=0;i<2;i++)
                    False(Dispatch(item.Event,missingRoot,fixture.Loader,
                        (_,_,_,_)=>calls++,_=>warnings++,_=>AudioDataLoadState.Loaded));
                Equal(1,calls);Equal(1,warnings);
            }
        });
        Test("Ten native SoundIDs and default file mappings match the event contract", () => {
            string definition = File.ReadAllText(Path.Combine(repo, "mod", "modify", "soundeffects", "sounds.txt"));
            foreach (var item in Cases)
            {
                Equal(item.Id, SkillAudio.SoundIdFor(item.Event).value);
                True(SkillAudio.SoundIdFor(item.Event).Index >= 0);
                True(definition.Contains("[ADD]" + item.Id + "/vol=0.25/pitch=1/dopplerFac=0/ignoreEffects=1 : " + Path.GetFileNameWithoutExtension(item.File)));
            }
        });

        Test("Attach survives a configuration failure and can retry without duplicate IDs", () => {
            int before = ExtEnum<SoundID>.values.Count;
            SkillAudio.AttachForTests("\0invalid-path", _ => { });
            SkillAudio.AttachForTests(validRoot);
            Equal(before, ExtEnum<SoundID>.values.Count);
            True(SkillAudio.SoundIdFor(SkillSoundEvent.SwordVolley).Index >= 0);
        });

        Test("Public packages carry placement docs and an audio directory readme, never private WAVs", () => {
            string build = File.ReadAllText(Path.Combine(repo, "build.ps1"));
            string package = File.ReadAllText(Path.Combine(repo, "package-friends.ps1"));
            string readme = File.ReadAllText(Path.Combine(repo, "mod", "soundeffects", "README.txt"));
            True(build.Contains("feedback-E-custom-sounds.zh-CN.md"));
            True(build.Contains("soundeffects\\README.txt"));
            True(package.Contains("modify\\soundeffects\\sounds.txt"));
            True(package.Contains("soundeffects\\README.txt"));
            True(readme.Contains("D:\\SteamLibrary\\steamapps\\common\\Rain World\\RainWorld_Data\\StreamingAssets\\mods\\the-radiance\\soundeffects"));
            False(build.Contains("mod\\soundeffects\\*.wav"));
            False(package.Contains("mod\\soundeffects\\*.wav"));
            True(File.Exists(Path.Combine(root, "valid", "soundeffects", "theradiance-sword.wav")));
        });

        Console.WriteLine($"SkillAudioNative: {passed} passed, {failed} failed.");
        return failed == 0 && passed > 0 ? 0 : 1;
    }

    private static bool Dispatch(SkillSoundEvent evt, string root, SoundLoader loader,
        Action<SoundID, Vector2, float, float> callback, Action<string> warning,
        Func<AudioClip, AudioDataLoadState> stateReader) =>
        Dispatch(root, evt, loader, callback, warning, stateReader);

    private static bool Dispatch(string root, SkillSoundEvent evt, SoundLoader loader,
        Action<SoundID, Vector2, float, float> callback, Action<string> warning,
        Func<AudioClip, AudioDataLoadState> stateReader) =>
        SkillAudio.DispatchIfReady(evt, root, loader, new Vector2(12f, 34f), .4f, callback, warning, stateReader);

    private static NativeFixture CreateLoaderFixture(string root, SkillSoundEvent evt, bool nullClip = false)
    {
        var names = ReadMappedNames(root, evt);
        var loader = (SoundLoader)FormatterServices.GetUninitializedObject(typeof(SoundLoader));
        var loaderType = typeof(SoundLoader);
        var triggersField = RequiredField(loaderType, "soundTriggers", BindingFlags.Instance | BindingFlags.NonPublic);
        var allAudioField = RequiredField(loaderType, "allAudio", BindingFlags.Instance | BindingFlags.NonPublic);
        var triggerType = triggersField.FieldType.GetElementType();
        var dataType = allAudioField.FieldType.GetElementType();
        var instructionType = loaderType.GetNestedType("SoundPlayInstruction", BindingFlags.Public | BindingFlags.NonPublic);
        var triggerSounds = RequiredField(triggerType, "sounds", BindingFlags.Instance | BindingFlags.NonPublic);
        var instructionClip = RequiredField(instructionType, "audioClip", BindingFlags.Instance | BindingFlags.Public);
        var audioField = RequiredField(dataType, "audio", BindingFlags.Instance | BindingFlags.Public);
        var nameField = RequiredField(dataType, "name", BindingFlags.Instance | BindingFlags.Public);
        var allAudio = Array.CreateInstance(dataType, names.Length);
        var clips = new List<AudioClip>();
        var instructions = Array.CreateInstance(instructionType, names.Length);
        for (int i = 0; i < names.Length; i++)
        {
            object data = Activator.CreateInstance(dataType);
            nameField.SetValue(data, names[i]);
            var clipArray = Array.CreateInstance(typeof(AudioClip), 1);
            AudioClip clip = nullClip ? null : (AudioClip)FormatterServices.GetUninitializedObject(typeof(AudioClip));
            clipArray.SetValue(clip, 0);
            clips.Add(clip);
            audioField.SetValue(data, clipArray);
            allAudio.SetValue(data, i);

            object instruction = Activator.CreateInstance(instructionType);
            instructionClip.SetValue(instruction, i);
            instructions.SetValue(instruction, i);
        }
        allAudioField.SetValue(loader, allAudio);

        object trigger = FormatterServices.GetUninitializedObject(triggerType);
        triggerSounds.SetValue(trigger, instructions);
        var triggerArray = Array.CreateInstance(triggerType, ExtEnum<SoundID>.values.Count);
        int soundIndex = SkillAudio.SoundIdFor(evt).Index;
        triggerArray.SetValue(trigger, soundIndex);
        triggersField.SetValue(loader, triggerArray);
        var workingField = RequiredField(loaderType, "workingTriggers", BindingFlags.Instance | BindingFlags.Public);
        var working = new bool[ExtEnum<SoundID>.values.Count];
        working[soundIndex] = true;
        workingField.SetValue(loader, working);
        var loadingProperty = loaderType.GetProperty("loadingDone");
        var loadingSetter = loadingProperty?.GetSetMethod(nonPublic: true);
        if (loadingSetter != null) loadingSetter.Invoke(loader, new object[] { true });
        else RequiredField(loaderType, "loadingDone", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(loader, true);
        return new NativeFixture { Loader = loader, Clips = clips };
    }

    private static string[] ReadMappedNames(string root, SkillSoundEvent evt)
    {
        string id = Array.Find(Cases, x => x.Event == evt).Id;
        string path = Path.Combine(root, "modify", "soundeffects", "sounds.txt");
        foreach (var raw in File.ReadAllLines(path))
        {
            string line = raw.Trim();
            if (!line.StartsWith("[ADD]" + id, StringComparison.OrdinalIgnoreCase)) continue;
            int separator = line.IndexOf(" : ", StringComparison.Ordinal);
            if (separator < 0) continue;
            string lhs = line.Substring(5, separator - 5).Split('/')[0];
            if (!string.Equals(lhs, id, StringComparison.OrdinalIgnoreCase)) continue;
            var result = new List<string>();
            foreach (var item in line.Substring(separator + 3).Split(',')) result.Add(item.Trim().Split('/')[0]);
            return result.ToArray();
        }
        throw new InvalidOperationException("No native mapping line for " + id);
    }

    private static FieldInfo RequiredField(Type type, string name, BindingFlags flags) =>
        type.GetField(name, flags) ?? throw new InvalidOperationException("Missing native field " + type + "." + name);

    private static void CopyDefinitions(string repo, string root)
    {
        var directory = Path.Combine(root, "modify", "soundeffects");
        Directory.CreateDirectory(directory);
        File.Copy(Path.Combine(repo, "mod", "modify", "soundeffects", "sounds.txt"), Path.Combine(directory, "sounds.txt"), overwrite: true);
    }

    private static void CopyPcmFixtureToSoundAlias(string fixtureRoot, string testRoot, string fixtureName, string aliasName)
    {
        string source = Path.Combine(fixtureRoot, "soundeffects", fixtureName);
        if (!SkillAudio.IsValidPcmWave(source)) throw new InvalidDataException("Test-owned PCM fixture failed module preflight: " + fixtureName);
        var directory = Path.Combine(testRoot, "soundeffects");
        Directory.CreateDirectory(directory);
        File.Copy(source, Path.Combine(directory, aliasName), overwrite: true);
    }

    private static void WriteMapping(string root, string id, string basenames)
    {
        var directory = Path.Combine(root, "modify", "soundeffects");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "sounds.txt"), "[ADD]" + id + "/vol=0.25 : " + basenames + "\r\n");
    }
    private static string RepoRoot() => Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", ".."));

    private static void Test(string name, Action body)
    {
        if (!string.IsNullOrEmpty(filter) && name.IndexOf(filter,StringComparison.OrdinalIgnoreCase)<0) return;
        try { body(); passed++; Console.WriteLine("PASS " + name); }
        catch (Exception ex) { failed++; Console.Error.WriteLine("FAIL " + name + ": " + ex); }
    }

    private static byte[] MakePcmWave()
    {
        const int sampleRate = 22050;
        const short channels = 1;
        const short bits = 16;
        const int samples = 2205;
        byte[] data = new byte[samples * (bits / 8)];
        for (int i = 0; i < samples; i++)
        {
            short sample = (short)(Math.Sin(i * 2 * Math.PI * 440 / sampleRate) * 1200);
            data[i * 2] = (byte)(sample & 0xff);
            data[i * 2 + 1] = (byte)(sample >> 8);
        }
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + data.Length);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * bits / 8);
        writer.Write((short)(channels * bits / 8));
        writer.Write(bits);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(data.Length);
        writer.Write(data);
        return output.ToArray();
    }

    private static void WriteFile(string root, string name, byte[] bytes)
    {
        string dir = Path.Combine(root, "soundeffects");
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, name), bytes);
    }

    private static void True(bool value) { if (!value) throw new Exception("expected true"); }
    private static void False(bool value) { if (value) throw new Exception("expected false"); }
    private static void Equal<T>(T expected, T actual) { if (!Equals(expected, actual)) throw new Exception($"expected {expected}, got {actual}"); }
}
