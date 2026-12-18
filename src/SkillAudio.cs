using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using BepInEx.Configuration;
using UnityEngine;
using RWRoom = Room;
using RWSoundID = SoundID;

[assembly: InternalsVisibleTo("SkillAudioNative")]
[assembly: InternalsVisibleTo("PlagueNativeTests")]

namespace TheRadiance;

public enum SkillSoundEvent
{
    SwordVolley,
    LaserFire,
    OrbLaunch,
    OrbExplosion,
    SpikesRelease,
    SwordRainRelease,
    TeleportWindup,
    PlayerAppear,
    LaserHit,
    MeditationStart,
    PlayerDeath,
    DreamNail
}

/// <summary>Optional one-shot custom sounds for successful Radiance skill events.</summary>
public static class SkillAudio
{
    private sealed class SoundDefinition
    {
        public readonly string Id;

        public SoundDefinition(string id) => Id = id;
    }

    private sealed class LoaderPlans
    {
        public readonly Dictionary<SkillSoundEvent, NativePlan> Events = new();
        public readonly HashSet<SkillSoundEvent> Warnings = new();
    }

    private sealed class NativePlan
    {
        public readonly int[] AudioIndices;
        public readonly HashSet<string> Names;

        public NativePlan(int[] audioIndices, HashSet<string> names)
        {
            AudioIndices = audioIndices;
            Names = names;
        }
    }

    private sealed class NativeMembers
    {
        public readonly FieldInfo Triggers;
        public readonly FieldInfo TriggerSounds;
        public readonly FieldInfo InstructionAudioClip;
        public readonly FieldInfo AllAudio;
        public readonly FieldInfo AudioClips;
        public readonly FieldInfo AudioName;

        public NativeMembers()
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Triggers = typeof(SoundLoader).GetField("soundTriggers", instance);
            AllAudio = typeof(SoundLoader).GetField("allAudio", instance);
            Type triggerType = typeof(SoundLoader).GetNestedType("SoundTrigger", BindingFlags.Public | BindingFlags.NonPublic);
            Type instructionType = typeof(SoundLoader).GetNestedType("SoundPlayInstruction", BindingFlags.Public | BindingFlags.NonPublic);
            Type audioDataType = typeof(SoundLoader).GetNestedType("ClipLoadData", BindingFlags.Public | BindingFlags.NonPublic);
            TriggerSounds = triggerType?.GetField("sounds", instance);
            InstructionAudioClip = instructionType?.GetField("audioClip", instance);
            AudioClips = audioDataType?.GetField("audio", instance);
            AudioName = audioDataType?.GetField("name", instance);
        }

        public bool IsAvailable => Triggers != null && TriggerSounds != null && InstructionAudioClip != null &&
            AllAudio != null && AudioClips != null && AudioName != null;
    }

    private static readonly Dictionary<SkillSoundEvent, SoundDefinition> Definitions = new()
    {
        [SkillSoundEvent.SwordVolley] = new("theradiance_sword"),
        [SkillSoundEvent.LaserFire] = new("theradiance_laser"),
        [SkillSoundEvent.OrbLaunch] = new("theradiance_orb"),
        [SkillSoundEvent.OrbExplosion] = new("theradiance_orbburst"),
        [SkillSoundEvent.SpikesRelease] = new("theradiance_spike"),
        [SkillSoundEvent.SwordRainRelease] = new("theradiance_rain"),
        [SkillSoundEvent.TeleportWindup] = new("theradiance_teleport"),
        [SkillSoundEvent.PlayerAppear] = new("theradiance_appear"),
        [SkillSoundEvent.LaserHit] = new("theradiance_laserhit"),
        [SkillSoundEvent.MeditationStart] = new("theradiance_meditationstart"),
        [SkillSoundEvent.PlayerDeath] = new("theradiance_death"),
        [SkillSoundEvent.DreamNail] = new("theradiance_dreamnail")
    };

    private static readonly object Gate = new();
    private static readonly Dictionary<SkillSoundEvent, RWSoundID> SoundIds = new();
    private static readonly HashSet<string> OwnedAudioNames = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, string[]> MappingCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, bool> WaveCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Diagnostics = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConditionalWeakTable<SoundLoader, LoaderPlans> LoaderPlanCache = new();
    private static readonly NativeMembers Native = new();
    private static bool attached;
    private static bool nativeHookInstalled;
    private static string modRoot;
    private static ConfigEntry<bool> enabled;
    internal static float DreamVolume => enabled?.Value == false ? 0f : masterVolume?.Value ?? 1f;
    private static ConfigEntry<float> masterVolume;
    private static Action<string> warning;

    /// <summary>Register IDs and install the narrowly scoped early filter before SoundLoader creation.</summary>
    public static void Attach(ConfigFile config, string modFolder, Action<string> warn) => AttachCore(config, modFolder, warn, installNativeHook: true);

    internal static void AttachForTests(string modFolder, Action<string> warn = null) => AttachCore(null, modFolder, warn, installNativeHook: false);

    internal static string ModRootFromPluginLocation(string pluginLocation)
    {
        if (string.IsNullOrWhiteSpace(pluginLocation)) return null;
        string pluginDirectory = Path.GetDirectoryName(Path.GetFullPath(pluginLocation));
        if (string.IsNullOrWhiteSpace(pluginDirectory)) return null;
        return Path.GetFullPath(Path.Combine(pluginDirectory, "..", ".."));
    }

    private static void AttachCore(ConfigFile config, string modFolder, Action<string> warn, bool installNativeHook)
    {
        lock (Gate)
        {
            if (attached) return;
            try
            {
                string preparedRoot = string.IsNullOrWhiteSpace(modFolder) ? null : Path.GetFullPath(modFolder);
                ConfigEntry<bool> preparedEnabled = config?.Bind("SkillAudio", "Enabled", true,
                    "Play optional custom sounds for successful skills. Missing files preserve the skill's existing sound or silence.");
                ConfigEntry<float> preparedVolume = config?.Bind("SkillAudio", "Volume", 1f,
                    new ConfigDescription("Multiplier applied to the conservative per-sound volume in modify/soundeffects/sounds.txt.", new AcceptableValueRange<float>(0f, 1f)));
                var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (preparedRoot != null)
                    foreach (var evt in Definitions.Keys)
                        if (TryMappedFiles(preparedRoot, evt, out var names, out _)) owned.UnionWith(names);

                foreach (var pair in Definitions)
                    if (!SoundIds.ContainsKey(pair.Key)) SoundIds.Add(pair.Key, new RWSoundID(pair.Value.Id, register: true));

                modRoot = preparedRoot;
                enabled = preparedEnabled;
                masterVolume = preparedVolume;
                warning = warn;
                OwnedAudioNames.Clear();
                OwnedAudioNames.UnionWith(owned);
                if (installNativeHook)
                    EnsureNativeHookInstalled(() => On.SoundLoader.CheckIfFileExistsAsExternal += SoundFileExistsHook);
                attached = true;
            }
            catch (Exception ex)
            {
                SafeWarn(warn, "Optional skill sound setup failed; skills remain available: " + ex.Message);
            }
        }
    }
    /// <summary>
    /// Request one custom positional sound for a successful event. False permits the caller to keep its existing sound.
    /// True means the native Room.PlaySound request was consumed; it does not prove that a listener heard it.
    /// </summary>
    public static bool Play(SkillSoundEvent soundEvent, RWRoom room, Vector2 position)
    {
        if (room == null || !attached || enabled?.Value == false || modRoot == null) return false;
        try
        {
            SoundLoader loader = room.game?.soundLoader;
            return DispatchIfReady(soundEvent, modRoot, loader, position, masterVolume?.Value ?? 1f,
                (id, pos, vol, pitch) => room.PlaySound(id, pos, vol, pitch), warning,
                clip => clip.loadState);
        }
        catch (Exception ex)
        {
            WarnOnce("preflight:" + soundEvent, warning, "Optional skill sound check failed; using existing sound behavior: " + ex.Message);
            return false;
        }
    }

    // This narrow adapter follows the actual native one-shot handles. Room.PlaySound's
    // consumed-request bool is deliberately not used as the playback state.
    internal static Tuple<Func<bool>, Action> StartMeditation(RWRoom room, Vector2 position)
    {
        if (room == null || !attached || enabled?.Value == false || modRoot == null ||
            (masterVolume?.Value ?? 1f) <= 0f) return null;
        Tuple<Func<bool>, Action> playback = null;
        try
        {
            SoundLoader loader = room.game?.soundLoader;
            RoomCamera selected = null;
            int listeners = 0;
            if (room.game?.cameras != null)
                foreach (RoomCamera camera in room.game.cameras)
                {
                    if (camera == null || camera.room != room || camera.virtualMicrophone == null) continue;
                    listeners++;
                    Vector2 point = position - camera.pos;
                    bool visible = point.x >= 0f && point.y >= 0f &&
                        point.x <= camera.sSize.x && point.y <= camera.sSize.y;
                    if (selected == null || visible) selected = camera;
                }
            if (selected == null) return null;
            VirtualMicrophone microphone = selected.virtualMicrophone;
            IList sounds = MeditationNative.ActiveSounds(microphone);
            // Do not dispatch an untrackable sound, and do not fan out to multiple listeners.
            if (sounds == null || !MeditationNative.CanRelease || (listeners > 1 && !MeditationNative.CanPlaySingle))
            {
                WarnOnce("meditation-native-handles", warning,
                    "Meditation start audio cannot obtain native playback handles; this event remains silent.");
                return null;
            }
            DispatchIfReady(SkillSoundEvent.MeditationStart, modRoot, loader, position, masterVolume?.Value ?? 1f,
                (id, pos, vol, pitch) =>
                {
                    // DispatchIfReady has already validated and cached the actual native clip plan.
                    var expected = MeditationClips(loader);
                    if (expected.Count == 0) return;
                    var before = new List<object>();
                    foreach (object sound in sounds) before.Add(sound);
                    try
                    {
                        if (listeners == 1) room.PlaySound(id, pos, vol, pitch);
                        else MeditationNative.PlaySingle(microphone, id, pos, vol, pitch);
                    }
                    finally
                    {
                        // Capture even if routing threw after it created the native sound.
                        // DispatchIfReady consumes that exception and must not replay it.
                        playback = MeditationNative.Capture(sounds, before, expected);
                    }
                }, warning, clip => clip.loadState);
        }
        catch (Exception ex)
        {
            WarnOnce("meditation-native-playback", warning, "Optional meditation start sound unavailable: " + ex.Message);
        }
        return playback;
    }

    private static HashSet<AudioClip> MeditationClips(SoundLoader loader)
    {
        var clips = new HashSet<AudioClip>();
        if (loader == null || !LoaderPlanCache.TryGetValue(loader, out var plans)) return clips;
        NativePlan plan;
        lock (plans)
            if (!plans.Events.TryGetValue(SkillSoundEvent.MeditationStart, out plan)) return clips;
        var data = Native.AllAudio.GetValue(loader) as Array;
        if (data == null) return clips;
        foreach (int index in plan.AudioIndices)
            if (index >= 0 && index < data.Length && data.GetValue(index) is object item &&
                Native.AudioClips.GetValue(item) is Array candidates)
                foreach (object candidate in candidates)
                    if (candidate is AudioClip clip && clip != null) clips.Add(clip);
        return clips;
    }

    private static class MeditationNative
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Type ObjectType = typeof(VirtualMicrophone).GetNestedType("SoundObject", BindingFlags.Public | BindingFlags.NonPublic);
        private static readonly FieldInfo SoundsField = FindSoundsField();
        private static readonly MemberInfo SourceMember = FindSourceMember();
        private static readonly MethodInfo DestroyMethod = ObjectType?.GetMethod("Destroy", Instance, null, Type.EmptyTypes, null);
        private static readonly MethodInfo SinglePlay = FindSinglePlay();

        private static FieldInfo FindSoundsField()
        {
            if (ObjectType == null) return null;
            FieldInfo named = typeof(VirtualMicrophone).GetField("soundObjects", Instance);
            if (named != null && typeof(IList).IsAssignableFrom(named.FieldType)) return named;
            FieldInfo found = null;
            foreach (FieldInfo field in typeof(VirtualMicrophone).GetFields(Instance))
            {
                Type type = field.FieldType;
                if (!typeof(IList).IsAssignableFrom(type) || !type.IsGenericType ||
                    type.GetGenericArguments().Length != 1 || type.GetGenericArguments()[0] != ObjectType) continue;
                if (found != null) return null;
                found = field;
            }
            return found;
        }

        private static MemberInfo FindSourceMember()
        {
            if (ObjectType == null) return null;
            FieldInfo named = ObjectType.GetField("audioSource", Instance);
            if (named != null && typeof(AudioSource).IsAssignableFrom(named.FieldType)) return named;
            PropertyInfo property = ObjectType.GetProperty("audioSource", Instance);
            if (property != null && property.CanRead && property.GetIndexParameters().Length == 0 &&
                typeof(AudioSource).IsAssignableFrom(property.PropertyType)) return property;
            MemberInfo found = null;
            foreach (FieldInfo field in ObjectType.GetFields(Instance))
                if (typeof(AudioSource).IsAssignableFrom(field.FieldType))
                {
                    if (found != null) return null;
                    found = field;
                }
            foreach (PropertyInfo candidate in ObjectType.GetProperties(Instance))
                if (candidate.CanRead && candidate.GetIndexParameters().Length == 0 &&
                    typeof(AudioSource).IsAssignableFrom(candidate.PropertyType))
                {
                    if (found != null) return null;
                    found = candidate;
                }
            return found;
        }

        private static MethodInfo FindSinglePlay()
        {
            MethodInfo found = null;
            foreach (MethodInfo method in typeof(VirtualMicrophone).GetMethods(Instance))
            {
                if (method.Name != "PlaySound") continue;
                var p = method.GetParameters();
                if (p.Length < 4 || p[0].ParameterType != typeof(RWSoundID) || p[1].ParameterType != typeof(Vector2) ||
                    p[2].ParameterType != typeof(float) || p[3].ParameterType != typeof(float)) continue;
                bool optional = true;
                for (int i = 4; i < p.Length; i++) optional &= p[i].IsOptional;
                if (optional && (found == null || p.Length < found.GetParameters().Length)) found = method;
            }
            return found;
        }

        internal static bool CanRelease => SourceMember != null || DestroyMethod != null;
        internal static bool CanPlaySingle => SinglePlay != null;
        internal static IList ActiveSounds(VirtualMicrophone microphone) => SoundsField?.GetValue(microphone) as IList;

        internal static void PlaySingle(VirtualMicrophone microphone, RWSoundID id, Vector2 position, float volume, float pitch)
        {
            var args = new object[SinglePlay.GetParameters().Length];
            args[0] = id; args[1] = position; args[2] = volume; args[3] = pitch;
            for (int i = 4; i < args.Length; i++) args[i] = Type.Missing;
            SinglePlay.Invoke(microphone, args);
        }

        private static AudioSource ReadSource(object sound)
        {
            try
            {
                if (SourceMember is FieldInfo field) return field.GetValue(sound) as AudioSource;
                if (SourceMember is PropertyInfo property) return property.GetValue(sound, null) as AudioSource;
            }
            catch (Exception) { /* Native object lifetime remains the fallback. */ }
            return null;
        }

        private static bool Contains(IList list, object target)
        {
            foreach (object item in list)
                if (ReferenceEquals(item, target)) return true;
            return false;
        }

        private sealed class Voice
        {
            private readonly IList sounds;
            private readonly object handle;
            private readonly AudioSource source;
            private readonly AudioClip clip;
            private bool advanced;

            internal Voice(IList sounds, object handle)
            {
                this.sounds = sounds;
                this.handle = handle;
                source = ReadSource(handle);
                try { if (source != null) clip = source.clip; }
                catch (Exception) { /* Use the native handle when clip access is unavailable. */ }
            }

            // A paused native voice remains in the active collection. Unlike isPlaying alone,
            // a nonzero cursor does not mistake an individually paused AudioSource for completion.
            // Native removal is authoritative even if the source was returned to its pool.
            internal bool HasKnownClip => clip != null;
            internal bool Matches(HashSet<AudioClip> expected) => clip != null && expected.Contains(clip);

            internal bool Active()
            {
                if (!Contains(sounds, handle)) return false;
                if (ReferenceEquals(source, null)) return true;
                try
                {
                    if (source == null) return false;
                    AudioSource current = ReadSource(handle);
                    if ((!ReferenceEquals(current, null) && !ReferenceEquals(current, source)) ||
                        (clip != null && source.clip != clip)) return false;
                    int cursor = source.timeSamples;
                    if (cursor > 0) advanced = true;
                    if (advanced && cursor == 0 && !source.isPlaying && !AudioListener.pause) return false;
                }
                catch (Exception) { /* Use the native handle lifetime if cursor access is unavailable. */ }
                return true;
            }

            internal void Stop()
            {
                try
                {
                    if (!Active()) return;
                    if (source != null && ReferenceEquals(ReadSource(handle), source)) source.Stop();
                    else DestroyMethod?.Invoke(handle, null);
                }
                catch (Exception ex)
                {
                    WarnOnce("meditation-native-stop", warning, "Optional meditation start sound cleanup failed: " + ex.Message);
                }
            }
        }

        internal static Tuple<Func<bool>, Action> Capture(IList sounds, List<object> before, HashSet<AudioClip> expected)
        {
            var voices = new List<Voice>();
            var unknown = new List<Voice>();
            foreach (object sound in sounds)
            {
                if (sound == null || !ObjectType.IsInstanceOfType(sound) ||
                    before.Exists(item => ReferenceEquals(item, sound))) continue;
                var voice = new Voice(sounds, sound);
                if (!voice.Active()) continue;
                if (voice.Matches(expected)) voices.Add(voice);
                else if (!voice.HasKnownClip) unknown.Add(voice);
            }
            // A single native handle created by this synchronous one-shot dispatch is
            // usable even on versions that expose its lifetime but not its AudioClip.
            // Never take ownership of a voice with a different known clip.
            if (voices.Count == 0 && unknown.Count == 1) voices.Add(unknown[0]);
            if (voices.Count == 0) return null;
            return Tuple.Create<Func<bool>, Action>(
                () => voices.Exists(voice => voice.Active()),
                () => { foreach (Voice voice in voices) voice.Stop(); });
        }
    }

    // Separate hit-only dispatch boundaries; native spear audio is not a custom WAV.
    // Tests replace only the final request, not target selection, damage or deduplication.
    internal static Action<SkillSoundEvent, RWRoom, Vector2> CustomHitRequest =
        (evt, room, position) => Play(evt, room, position);
    internal static Action<RWSoundID, RWRoom, Vector2, float, float> NativeHitRequest =
        (id, room, position, volume, pitch) => room.PlaySound(id, position, volume, pitch);

    internal static void PlayLaserHit(RWRoom room, Vector2 position)
    {
        if (room == null) return;
        try { CustomHitRequest(SkillSoundEvent.LaserHit, room, position); }
        catch (Exception ex) { WarnOnce("laser-hit-request", warning, "Optional laser hit sound failed: " + ex.Message); }
    }

    internal static void PlaySpearHit(RWRoom room, Vector2 position)
    {
        if (room == null) return;
        try { NativeHitRequest(RWSoundID.Spear_Stick_In_Creature, room, position, .6f, 1f); }
        catch (Exception ex) { WarnOnce("spear-hit-request", warning, "Optional spear hit sound failed: " + ex.Message); }
    }

    private static bool SoundFileExistsHook(On.SoundLoader.orig_CheckIfFileExistsAsExternal orig, SoundLoader self, string fileName) =>
        FilterNativeExternalFile(name => orig(self, name), fileName, modRoot, OwnedAudioNames, warning);

    internal static bool FilterNativeExternalFile(Func<string, bool> original, string fileName, string root, ISet<string> ownedNames, Action<string> warn)
    {
        if (original == null) return false;
        if (!IsOwnedBasename(fileName)) return original(fileName);
        if (fileName.IndexOf('_') >= 0)
        {
            WarnOnce("unsupported-variant:" + fileName, warn,
                "Unsupported owned skill sound variant name rejected before native import: " + fileName);
            return false;
        }
        if (ownedNames == null || !ownedNames.Contains(fileName)) return original(fileName);
        if (IsWaveReady(root, fileName)) return original(fileName);
        WarnOnce("startup-wav:" + Path.Combine(root ?? string.Empty, "soundeffects", fileName + ".wav"), warn,
            "Owned skill WAV rejected before native import; using existing sound behavior: " + fileName + ".wav");
        return false;
    }

    private static bool EnsureNativeHookInstalled(Action install)
    {
        lock (Gate)
        {
            if (nativeHookInstalled) return false;
            install();
            nativeHookInstalled = true;
            return true;
        }
    }

    internal static bool EnsureNativeHookInstalledForTests(Action install) => EnsureNativeHookInstalled(install);
    internal static RWSoundID SoundIdFor(SkillSoundEvent soundEvent)
    {
        if (!attached || !SoundIds.TryGetValue(soundEvent, out var id))
            throw new InvalidOperationException("SkillAudio.Attach must register sound IDs before use.");
        return id;
    }

    // Production and the isolated runner share mapping, clip readiness, and the two-phase dispatch behavior.
    internal static bool DispatchIfReady(SkillSoundEvent soundEvent, string root, SoundLoader loader, Vector2 position,
        float volume, Action<RWSoundID, Vector2, float, float> dispatch, Action<string> warn,
        Func<AudioClip, AudioDataLoadState> stateReader)
    {
        string diagnosticKey = "preflight:" + soundEvent;
        try
        {
            if (!Definitions.TryGetValue(soundEvent, out var definition) || dispatch == null || string.IsNullOrWhiteSpace(root) || !attached)
                return false;
            if (!TryMappedFiles(root, soundEvent, out string[] mappedFiles, out string mapKey))
            {
                WarnOnce("mapping:" + mapKey, warn, "Optional skill sound mapping is missing or invalid; using existing sound behavior: " + definition.Id);
                return false;
            }
            foreach (string basename in mappedFiles)
                if (!IsWaveReady(root, basename))
                {
                    WarnOnce("wav:" + Path.Combine(root, "soundeffects", basename + ".wav"), warn,
                        "Optional skill WAV is missing or invalid; using existing sound behavior: " + basename + ".wav");
                    return false;
                }
            if (!AreNativeClipsReady(loader, soundEvent, mappedFiles, stateReader, warn)) return false;
        }
        catch (Exception ex)
        {
            WarnOnce(diagnosticKey, warn, "Optional skill sound check failed; using existing sound behavior: " + ex.Message);
            return false;
        }

        // Once Room.PlaySound begins, it may already have routed through earlier microphones. Consume failures
        // rather than asking the caller to replay a fallback that could double-play after a partial native route.
        try
        {
            dispatch(SoundIdFor(soundEvent), position, Math.Max(0f, Math.Min(1f, volume)), 1f);
        }
        catch (Exception ex)
        {
            WarnOnce("dispatch:" + soundEvent, warn, "Optional sound dispatch failed after routing began; no fallback replay was requested: " + ex.Message);
        }
        return true;
    }

    internal static bool AreAllCandidateClipsLoaded(IEnumerable<AudioDataLoadState[]> candidates)
    {
        if (candidates == null) return false;
        bool foundCandidate = false;
        foreach (var candidate in candidates)
        {
            if (candidate == null || candidate.Length == 0) return false;
            foundCandidate = true;
            foreach (var state in candidate)
                if (state != AudioDataLoadState.Loaded) return false;
        }
        return foundCandidate;
    }

    private static bool AreNativeClipsReady(SoundLoader loader, SkillSoundEvent soundEvent, string[] mappedFiles,
        Func<AudioClip, AudioDataLoadState> stateReader, Action<string> warn)
    {
        if (loader == null || !loader.loadingDone) return false;
        var id = SoundIdFor(soundEvent);
        int index = id.Index;
        bool[] working = loader.workingTriggers;
        if (index < 0 || working == null || index >= working.Length || !working[index])
        {
            WarnLoaderOnce(loader, soundEvent, warn, "Native SoundLoader has no working trigger; using existing sound behavior: " + id.value);
            return false;
        }
        if (!Native.IsAvailable || stateReader == null)
        {
            WarnLoaderOnce(loader, soundEvent, warn, "Native SoundLoader fields are unavailable; using existing sound behavior: " + id.value);
            return false;
        }

        var plans = LoaderPlanCache.GetValue(loader, _ => new LoaderPlans());
        NativePlan plan;
        lock (plans)
        {
            if (!plans.Events.TryGetValue(soundEvent, out plan))
            {
                if (!TryBuildPlan(loader, index, mappedFiles, out plan))
                {
                    WarnLoaderOnce(loader, soundEvent, warn, "Native sound instructions do not match sounds.txt; using existing sound behavior: " + id.value);
                    return false;
                }
                plans.Events.Add(soundEvent, plan);
            }
            else if (!plan.Names.SetEquals(mappedFiles))
            {
                WarnLoaderOnce(loader, soundEvent, warn, "Native sound mapping changed after SoundLoader initialization; restart before using it: " + id.value);
                return false;
            }
        }

        var allAudio = Native.AllAudio.GetValue(loader) as Array;
        if (allAudio == null) return false;
        var candidates = new List<AudioDataLoadState[]>();
        foreach (int audioIndex in plan.AudioIndices)
        {
            if (audioIndex < 0 || audioIndex >= allAudio.Length) return false;
            object data = allAudio.GetValue(audioIndex);
            if (data == null) return false;
            var clips = Native.AudioClips.GetValue(data) as Array;
            if (clips == null || clips.Length == 0) return false;
            var states = new AudioDataLoadState[clips.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                var clip = clips.GetValue(i) as AudioClip;
                if (ReferenceEquals(clip, null)) return false;
                states[i] = stateReader(clip);
                if (states[i] == AudioDataLoadState.Failed)
                    WarnLoaderOnce(loader, soundEvent, warn, "Native audio clip failed to load; using existing sound behavior: " + id.value);
            }
            candidates.Add(states);
        }
        return AreAllCandidateClipsLoaded(candidates);
    }

    private static bool TryBuildPlan(SoundLoader loader, int soundIndex, string[] mappedFiles, out NativePlan plan)
    {
        plan = null;
        var triggers = Native.Triggers.GetValue(loader) as Array;
        if (triggers == null || soundIndex < 0 || soundIndex >= triggers.Length) return false;
        object trigger = triggers.GetValue(soundIndex);
        if (trigger == null) return false;
        var instructions = Native.TriggerSounds.GetValue(trigger) as Array;
        var allAudio = Native.AllAudio.GetValue(loader) as Array;
        if (instructions == null || instructions.Length == 0 || allAudio == null) return false;

        var mapped = new HashSet<string>(mappedFiles, StringComparer.OrdinalIgnoreCase);
        var actual = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var audioIndices = new List<int>();
        foreach (object instruction in instructions)
        {
            if (instruction == null) return false;
            int audioIndex = (int)Native.InstructionAudioClip.GetValue(instruction);
            if (audioIndex < 0 || audioIndex >= allAudio.Length) return false;
            object audioData = allAudio.GetValue(audioIndex);
            if (audioData == null) return false;
            string name = Native.AudioName.GetValue(audioData) as string;
            if (string.IsNullOrWhiteSpace(name) || !mapped.Contains(name)) return false;
            actual.Add(name);
            audioIndices.Add(audioIndex);
        }
        if (!mapped.SetEquals(actual)) return false;
        plan = new NativePlan(audioIndices.ToArray(), actual);
        return true;
    }

    private static bool TryMappedFiles(string root, SkillSoundEvent soundEvent, out string[] files, out string cacheKey)
    {
        string fullRoot = Path.GetFullPath(root);
        cacheKey = fullRoot + "|" + soundEvent;
        lock (Gate)
        {
            if (MappingCache.TryGetValue(cacheKey, out files)) return files.Length > 0;
            files = Array.Empty<string>();
            if (!Definitions.TryGetValue(soundEvent, out var definition))
            {
                MappingCache.Add(cacheKey, files);
                return false;
            }

            string path = Path.Combine(fullRoot, "modify", "soundeffects", "sounds.txt");
            if (!File.Exists(path))
            {
                MappingCache.Add(cacheKey, files);
                return false;
            }

            string[] matched = null;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (!line.StartsWith("[ADD]", StringComparison.Ordinal)) continue;
                int separator = line.IndexOf(" : ", StringComparison.Ordinal);
                if (separator < 0 || line.IndexOf(" : ", separator + 3, StringComparison.Ordinal) >= 0) continue;
                string left = line.Substring(5, separator - 5);
                int options = left.IndexOf('/');
                string id = options < 0 ? left : left.Substring(0, options);
                if (!string.Equals(id, definition.Id, StringComparison.OrdinalIgnoreCase)) continue;
                if (matched != null)
                {
                    MappingCache[cacheKey] = Array.Empty<string>();
                    files = Array.Empty<string>();
                    return false;
                }
                var names = new List<string>();
                foreach (string entry in line.Substring(separator + 3).Split(','))
                {
                    string token = entry.Trim();
                    int slash = token.IndexOf('/');
                    string name = slash < 0 ? token : token.Substring(0, slash);
                    if (!IsSafeSoundBasename(name) || !IsOwnedBasename(name))
                    {
                        names.Clear();
                        break;
                    }
                    names.Add(name);
                }
                if (names.Count > 0) matched = names.ToArray();
            }
            files = matched ?? Array.Empty<string>();
            MappingCache[cacheKey] = files;
            return files.Length > 0;
        }
    }

    private static bool IsOwnedBasename(string name) => !string.IsNullOrWhiteSpace(name) && name.StartsWith("theradiance-", StringComparison.OrdinalIgnoreCase);

    private static bool IsSafeSoundBasename(string name) => !string.IsNullOrWhiteSpace(name) &&
        string.Equals(Path.GetFileName(name), name, StringComparison.Ordinal) &&
        name.IndexOf('.') < 0 && name.IndexOf('_') < 0 && name.IndexOf('/') < 0 && name.IndexOf('\\') < 0 && name.IndexOf(':') < 0;

    private static bool IsWaveReady(string root, string basename)
    {
        string path = Path.GetFullPath(Path.Combine(root, "soundeffects", basename + ".wav"));
        lock (Gate)
        {
            if (!WaveCache.TryGetValue(path, out bool valid))
            {
                valid = IsValidPcmWave(path);
                WaveCache.Add(path, valid);
            }
            return valid;
        }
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

    private static void WarnLoaderOnce(SoundLoader loader, SkillSoundEvent soundEvent, Action<string> warn, string message)
    {
        if (loader == null) return;
        var plans = LoaderPlanCache.GetValue(loader, _ => new LoaderPlans());
        lock (plans)
        {
            if (!plans.Warnings.Add(soundEvent)) return;
        }
        SafeWarn(warn, message);
    }

    private static void WarnOnce(string key, Action<string> warn, string message)
    {
        lock (Gate)
        {
            if (!Diagnostics.Add(key)) return;
        }
        SafeWarn(warn, message);
    }

    private static void SafeWarn(Action<string> warn, string message)
    {
        try { warn?.Invoke(message); }
        catch { /* Optional-audio diagnostics never interrupt skill updates. */ }
    }
}
