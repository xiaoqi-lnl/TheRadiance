using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Configuration;
using UnityEngine;
using RWRoom = Room;
using RWSoundID = SoundID;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("SkillAudioNative")]

namespace TheRadiance;

public enum SkillSoundEvent
{
    SwordVolley,
    LaserFire,
    OrbLaunch,
    OrbExplosion,
    SpikesRelease,
    SwordRainRelease
}

/// <summary>Optional, one-shot custom SFX for successful Radiance skill events.</summary>
public static class SkillAudio
{
    private sealed class SoundDefinition
    {
        public readonly string Id;
        public readonly string FileName;

        public SoundDefinition(string id, string fileName)
        {
            Id = id;
            FileName = fileName;
        }
    }

    private static readonly Dictionary<SkillSoundEvent, SoundDefinition> Definitions = new()
    {
        [SkillSoundEvent.SwordVolley] = new("theradiance_sword", "theradiance-sword.wav"),
        [SkillSoundEvent.LaserFire] = new("theradiance_laser", "theradiance-laser.wav"),
        [SkillSoundEvent.OrbLaunch] = new("theradiance_orb", "theradiance-orb.wav"),
        [SkillSoundEvent.OrbExplosion] = new("theradiance_orbburst", "theradiance-orbburst.wav"),
        [SkillSoundEvent.SpikesRelease] = new("theradiance_spike", "theradiance-spike.wav"),
        [SkillSoundEvent.SwordRainRelease] = new("theradiance_rain", "theradiance-rain.wav")
    };

    private static readonly object Gate = new();
    private static readonly Dictionary<SkillSoundEvent, RWSoundID> SoundIds = new();
    private static readonly Dictionary<string, bool> ValidWavCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<SkillSoundEvent> NativeWarnings = new();
    private static bool attached;
    private static string modRoot;
    private static ConfigEntry<bool> enabled;
    private static ConfigEntry<float> masterVolume;
    private static Action<string> warning;

    /// <summary>
    /// Register all SoundIDs before Rain World's SoundLoader is created and prepare per-mod configuration.
    /// Call once from the BepInEx plugin's earliest Awake/OnEnable path.
    /// </summary>
    public static void Attach(ConfigFile config, string modFolder, Action<string> warn)
    {
        lock (Gate)
        {
            if (attached) return;

            foreach (var pair in Definitions)
                SoundIds.Add(pair.Key, new RWSoundID(pair.Value.Id, register: true));

            modRoot = string.IsNullOrWhiteSpace(modFolder) ? null : Path.GetFullPath(modFolder);
            warning = warn;
            if (config != null)
            {
                enabled = config.Bind("SkillAudio", "Enabled", true,
                    "Play optional custom sounds for successful skills. Missing files preserve the skill's existing sound or silence.");
                masterVolume = config.Bind("SkillAudio", "Volume", 1f,
                    new ConfigDescription("Multiplier applied to the conservative per-sound volume in modify/soundeffects/sounds.txt.", new AcceptableValueRange<float>(0f, 1f)));
            }
            attached = true;
        }
    }

    /// <summary>
    /// Play a custom sound once for a successful event. False means the caller should preserve its existing sound,
    /// if that event has one; otherwise it remains silent.
    /// </summary>
    public static bool Play(SkillSoundEvent soundEvent, RWRoom room, Vector2 position)
    {
        if (room == null || !attached || enabled?.Value == false || modRoot == null)
            return false;

        return DispatchIfReady(soundEvent, modRoot, position, masterVolume?.Value ?? 1f,
            id => {
                var loader = room.game?.soundLoader;
                int index = id.Index;
                return loader != null && loader.loadingDone && index >= 0 && loader.workingTriggers != null &&
                    index < loader.workingTriggers.Length && loader.workingTriggers[index];
            },
            (id, pos, vol, pitch) => room.PlaySound(id, pos, vol, pitch), warning);
    }
    internal static RWSoundID SoundIdFor(SkillSoundEvent soundEvent)
    {
        if (!attached || !SoundIds.TryGetValue(soundEvent, out var id))
            throw new InvalidOperationException("SkillAudio.Attach must register sound IDs before use.");
        return id;
    }

    // Shared by Play and the isolated native runner so tests exercise the same availability and one-shot dispatch path.
    internal static bool DispatchIfReady(SkillSoundEvent soundEvent, string root, Vector2 position, float volume,
        Func<RWSoundID, bool> nativeTriggerReady, Action<RWSoundID, Vector2, float, float> dispatch, Action<string> warn)
    {
        if (!Definitions.TryGetValue(soundEvent, out var definition) || dispatch == null || string.IsNullOrWhiteSpace(root))
            return false;

        var file = Path.GetFullPath(Path.Combine(root, "soundeffects", definition.FileName));
        bool valid;
        lock (Gate)
        {
            if (!ValidWavCache.TryGetValue(file, out valid))
            {
                valid = IsValidPcmWave(file);
                ValidWavCache.Add(file, valid);
                if (!valid) SafeWarn(warn, "Optional skill sound unavailable or invalid; using the existing sound behavior: " + definition.FileName);
            }
        }
        if (!valid || !attached || !SoundIds.TryGetValue(soundEvent, out var soundId)) return false;
        if (nativeTriggerReady == null || !nativeTriggerReady(soundId))
        {
            WarnNativeOnce(soundEvent, warn);
            return false;
        }

        dispatch(soundId, position, Math.Max(0f, Math.Min(1f, volume)), 1f);
        return true;
    }
    internal static bool IsValidPcmWave(string file)
    {
        try
        {
            using var stream = File.OpenRead(file);
            using var reader = new BinaryReader(stream);
            if (stream.Length < 44 || ReadFourCc(reader) != "RIFF") return false;
            uint riffSize = reader.ReadUInt32();
            if (ReadFourCc(reader) != "WAVE" || riffSize < 36 || (long)riffSize + 8 > stream.Length) return false;

            ushort format = 0, channels = 0, bits = 0, blockAlign = 0;
            uint sampleRate = 0, byteRate = 0;
            long dataSize = 0;
            while (stream.Position + 8 <= (long)riffSize + 8)
            {
                string chunk = ReadFourCc(reader);
                uint size = reader.ReadUInt32();
                long end = stream.Position + size;
                if (end > stream.Length || end > (long)riffSize + 8) return false;
                if (chunk == "fmt ")
                {
                    if (size < 16) return false;
                    format = reader.ReadUInt16();
                    channels = reader.ReadUInt16();
                    sampleRate = reader.ReadUInt32();
                    byteRate = reader.ReadUInt32();
                    blockAlign = reader.ReadUInt16();
                    bits = reader.ReadUInt16();
                }
                else if (chunk == "data") dataSize = size;
                long paddedEnd = end + (size & 1);
                if (paddedEnd > (long)riffSize + 8) return false;
                stream.Position = paddedEnd;
            }

            return format == 1 && (channels == 1 || channels == 2) && sampleRate >= 8000 && sampleRate <= 96000 &&
                bits == 16 && blockAlign == channels * (bits / 8) && byteRate == sampleRate * blockAlign &&
                dataSize >= blockAlign && dataSize % blockAlign == 0;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (ArgumentException) { return false; }
    }

    private static string ReadFourCc(BinaryReader reader) => new string(reader.ReadChars(4));

    private static void WarnNativeOnce(SkillSoundEvent soundEvent, Action<string> warn)
    {
        lock (Gate)
        {
            if (!NativeWarnings.Add(soundEvent)) return;
        }
        SafeWarn(warn, "Optional skill sound is not available from Rain World SoundLoader; using the existing sound behavior: " + Definitions[soundEvent].FileName);
    }

    private static void SafeWarn(Action<string> warn, string message)
    {
        try { warn?.Invoke(message); }
        catch { /* Diagnostics must never prevent a skill from running. */ }
    }
}







