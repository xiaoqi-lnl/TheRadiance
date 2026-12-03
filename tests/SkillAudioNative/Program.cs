using System;
using System.IO;
using System.Reflection;
using System.Text;
using TheRadiance;
using UnityEngine;

internal static class Program
{
    private static readonly (SkillSoundEvent Event, string Id, string File)[] Cases = {
        (SkillSoundEvent.SwordVolley, "theradiance_sword", "theradiance-sword.wav"),
        (SkillSoundEvent.LaserFire, "theradiance_laser", "theradiance-laser.wav"),
        (SkillSoundEvent.OrbLaunch, "theradiance_orb", "theradiance-orb.wav"),
        (SkillSoundEvent.OrbExplosion, "theradiance_orbburst", "theradiance-orbburst.wav"),
        (SkillSoundEvent.SpikesRelease, "theradiance_spike", "theradiance-spike.wav"),
        (SkillSoundEvent.SwordRainRelease, "theradiance_rain", "theradiance-rain.wav")
    };
    private static int passed;
    private static int failed;

    private static int Main()
    {
        var repo = RepoRoot();
        var root = Path.Combine(repo, "artifacts", "feedback-E-native-tests");
        if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        var missingRoot = Path.Combine(root, "missing");
        var brokenRoot = Path.Combine(root, "broken");
        var validRoot = Path.Combine(root, "valid");
        Directory.CreateDirectory(root);

        SkillAudio.Attach(null, validRoot, null);
        Test("Registering twice is idempotent", () => {
            int afterFirst = ExtEnum<SoundID>.values.Count;
            SkillAudio.Attach(null, Path.Combine(root, "ignored-second-attach"), null);
            Equal(afterFirst, ExtEnum<SoundID>.values.Count);
        });

        Test("Missing WAV returns false, diagnoses once, and skips loader query", () => {
            int warnings = 0, nativeChecks = 0;
            var neverCheckLoader = new Func<SoundID, bool>(_ => { nativeChecks++; return true; });
            bool first = Dispatch(SkillSoundEvent.SwordVolley, missingRoot,
                (_, _, _, _) => throw new Exception("must not dispatch"), _ => warnings++, neverCheckLoader);
            bool second = Dispatch(SkillSoundEvent.SwordVolley, missingRoot,
                (_, _, _, _) => throw new Exception("must not dispatch"), _ => warnings++, neverCheckLoader);
            False(first);
            False(second);
            Equal(1, warnings);
            Equal(0, nativeChecks);
        });

        Test("Damaged WAV returns false, diagnoses once, and skips loader query", () => {
            WriteFile(brokenRoot, Cases[1].File, Encoding.ASCII.GetBytes("not a RIFF wave"));
            int warnings = 0, nativeChecks = 0;
            var neverCheckLoader = new Func<SoundID, bool>(_ => { nativeChecks++; return true; });
            False(Dispatch(SkillSoundEvent.LaserFire, brokenRoot,
                (_, _, _, _) => throw new Exception("must not dispatch"), _ => warnings++, neverCheckLoader));
            False(Dispatch(SkillSoundEvent.LaserFire, brokenRoot,
                (_, _, _, _) => throw new Exception("must not dispatch"), _ => warnings++, neverCheckLoader));
            Equal(1, warnings);
            Equal(0, nativeChecks);
        });

        Test("A non-working native trigger returns false without dispatch", () => {
            var readyRoot = Path.Combine(root, "native-rejected");
            WriteFile(readyRoot, Cases[0].File, MakePcmWave());
            int warnings = 0, dispatches = 0, nativeChecks = 0;
            var notWorking = new Func<SoundID, bool>(_ => { nativeChecks++; return false; });
            False(Dispatch(SkillSoundEvent.SwordVolley, readyRoot,
                (_, _, _, _) => dispatches++, _ => warnings++, notWorking));
            False(Dispatch(SkillSoundEvent.SwordVolley, readyRoot,
                (_, _, _, _) => dispatches++, _ => warnings++, notWorking));
            Equal(2, nativeChecks);
            Equal(0, dispatches);
            Equal(1, warnings);
        });
        Test("Six valid PCM WAVs dispatch one matching positional sound per event", () => {
            foreach (var item in Cases) WriteFile(validRoot, item.File, MakePcmWave());
            var pos = new Vector2(123f, 456f);
            int count = 0, nativeChecks = 0;
            foreach (var item in Cases)
            {
                bool played = Dispatch(item.Event, validRoot, (id, at, volume, pitch) => {
                    count++;
                    Equal(item.Id, id.value);
                    Equal(pos, at);
                    Equal(.4f, volume);
                    Equal(1f, pitch);
                }, _ => throw new Exception("valid WAV should not warn"), id => {
                    nativeChecks++;
                    Equal(item.Id, id.value);
                    return true;
                }, pos, .4f);
                True(played);
                Equal(Array.IndexOf(Cases, item) + 1, count);
                Equal(count, nativeChecks);
            }
        });

        Test("Native SoundIDs and sounds.txt definitions use the same six event mapping", () => {
            string definition = File.ReadAllText(Path.Combine(repo, "mod", "modify", "soundeffects", "sounds.txt"));
            foreach (var item in Cases)
            {
                Equal(item.Id, SkillAudio.SoundIdFor(item.Event).value);
                True(SkillAudio.SoundIdFor(item.Event).Index >= 0);
                True(definition.Contains("[ADD]" + item.Id + "/vol=0.25 : " + Path.GetFileNameWithoutExtension(item.File)));
            }
        });

        Test("Installed SoundLoader trigger gate is checked without random sound selection", () => {
            var method = typeof(SoundLoader).GetMethod("ShouldSoundPlay", BindingFlags.Instance | BindingFlags.Public);
            True(method != null);
            Equal(typeof(bool), method.ReturnType);
            string source = File.ReadAllText(Path.Combine(repo, "src", "SkillAudio.cs"));
            True(source.Contains("loader.loadingDone && index >= 0 && loader.workingTriggers != null"));
            False(source.Contains("loader.ShouldSoundPlay(soundId)"));
            False(source.Contains("loader.GetSoundData(soundId)"));
            False(source.Contains("loader.GetAudioClip(soundData.audioClip"));
        });

        Test("False result preserves the established sword sound ID, volume and pitch", () => {
            string source = File.ReadAllText(Path.Combine(repo, "src", "Plugin.cs"));
            True(source.Contains("room.PlaySound(SoundID.Slugcat_Throw_Spear,self.mainBodyChunk.pos,.6f,1.4f)"));
            False(Dispatch(SkillSoundEvent.SwordVolley, missingRoot,
                (_, _, _, _) => throw new Exception("missing sound dispatched"), _ => { }));
        });

        Test("Private WAVs stay ignored and package allowlists include mapping, not audio", () => {
            string ignore = File.ReadAllText(Path.Combine(repo, ".gitignore"));
            string build = File.ReadAllText(Path.Combine(repo, "build.ps1"));
            string package = File.ReadAllText(Path.Combine(repo, "package-friends.ps1"));
            True(ignore.Contains("mod/soundeffects/*.wav"));
            True(ignore.Contains("mod/soundeffects/*.ogg"));
            True(build.Contains("modify\\soundeffects\\sounds.txt"));
            True(package.Contains("modify\\soundeffects\\sounds.txt"));
            True(package.Contains("自定义技能音效说明.md"));
            False(package.Contains("mod\\soundeffects"));
            False(Directory.Exists(Path.Combine(repo, "mod", "soundeffects")));
            True(File.Exists(Path.Combine(root, "valid", "soundeffects", "theradiance-sword.wav")));
        });

        Console.WriteLine($"SkillAudioNative: {passed} passed, {failed} failed.");
        return failed == 0 ? 0 : 1;
    }

    private static string RepoRoot() => Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", ".."));

    private static bool Dispatch(SkillSoundEvent evt, string root,
        Action<SoundID, Vector2, float, float> callback, Action<string> warning,
        Func<SoundID, bool> nativeReady = null, Vector2? position = null, float volume = 1f) =>
        SkillAudio.DispatchIfReady(evt, root, position ?? new Vector2(12f, 34f), volume, nativeReady ?? (_ => true), callback, warning);

    private static void Test(string name, Action body)
    {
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


