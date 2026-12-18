using System;
using System.IO;
using UnityEngine;

namespace TheRadiance;

internal sealed class PlagueRingArt
{
    internal const float DefaultRotation = 15f;
    internal const string DefaultAuraImage = "illustrations/radiance_aura.png";
    internal const string DefaultDeathImage = "illustrations/radiance_death_ring.png";
    internal const string DefaultMeditationScreamImage = "illustrations/radiance_meditation_scream.png";
    internal readonly float RotationDegreesPerSecond;
    private readonly string auraPath, deathPath, screamPath;
    private readonly Action<string> log;
    private readonly Func<string, string> resolve;
    private readonly Func<string, string, FAtlasElement> loadElement;
    private FAtlasElement auraElement, deathElement;
    private bool auraAttempted, deathAttempted;
    private FAtlasElement screamElement;
    private bool screamAttempted;

    internal PlagueRingArt(string auraPath, string deathPath, float rotationDegreesPerSecond, Action<string> log)
        : this(auraPath, deathPath, rotationDegreesPerSecond, log, DefaultMeditationScreamImage) { }

    internal PlagueRingArt(string auraPath, string deathPath, float rotationDegreesPerSecond, Action<string> log,
        string screamPath)
        : this(auraPath, deathPath, rotationDegreesPerSecond, log, screamPath, null, null) { }

    internal PlagueRingArt(string auraPath, string deathPath, float rotationDegreesPerSecond, Action<string> log,
        string screamPath, Func<string, string> resolve, Func<string, string, FAtlasElement> loadElement)
    {
        this.auraPath = auraPath;
        this.deathPath = deathPath;
        RotationDegreesPerSecond = rotationDegreesPerSecond;
        this.log = log;
        this.screamPath = screamPath;
        this.resolve = resolve ?? AssetManager.ResolveFilePath;
        this.loadElement = loadElement ?? LoadElement;
    }

    internal FAtlasElement GetScreamElement()
    {
        if (!screamAttempted)
        {
            screamAttempted = true;
            if (!string.IsNullOrWhiteSpace(screamPath))
                screamElement = Load(screamPath, "theradiance_meditation_scream_v1", "expanding program ring");
        }
        return screamElement;
    }

    internal FAtlasElement GetElement(bool death)
    {
        if (death)
        {
            if (!deathAttempted)
            {
                deathAttempted = true;
                if (!string.IsNullOrWhiteSpace(deathPath)) deathElement = Load(deathPath, "theradiance_death_ring_art_v1");
            }
            return deathElement;
        }
        if (!auraAttempted)
        {
            auraAttempted = true;
            if (!string.IsNullOrWhiteSpace(auraPath)) auraElement = Load(auraPath, "theradiance_aura_art_v1");
        }
        return auraElement;
    }

    private FAtlasElement Load(string image, string atlasName, string fallback = "thin range ring")
    {
        try
        {
            string path = resolve(image);
            if (!File.Exists(path))
            {
                log?.Invoke($"Ring artwork missing: {image}; using the {fallback} fallback. Add a square transparent PNG and restart.");
                return null;
            }
            FAtlasElement element = loadElement(path, atlasName);
            if (element == null || element.sourceSize.x <= 0 || element.sourceSize.x != element.sourceSize.y)
                throw new InvalidDataException("Expected one square ring image.");
            return element;
        }
        catch (Exception error)
        {
            log?.Invoke($"Ring artwork unavailable: {image}; using the {fallback} fallback. {error.Message}");
            return null;
        }
    }

    private static FAtlasElement LoadElement(string path, string atlasName)
    {
        Texture2D decoded = null;
        try
        {
            FAtlas atlas;
            if (Futile.atlasManager.DoesContainAtlas(atlasName)) atlas = Futile.atlasManager.GetAtlasWithName(atlasName);
            else
            {
                decoded = new Texture2D(1, 1, TextureFormat.ARGB32, false);
                if (!ImageConversion.LoadImage(decoded, File.ReadAllBytes(path))) throw new InvalidDataException("PNG decoding failed.");
                if (decoded.width != decoded.height) throw new InvalidDataException("Ring PNG must use a square canvas.");
                if (!HasVisiblePixels(decoded.GetPixels32())) throw new InvalidDataException("Ring PNG has no visible pixels.");
                decoded.filterMode = FilterMode.Bilinear;
                decoded.wrapMode = TextureWrapMode.Clamp;
                atlas = Futile.atlasManager.LoadAtlasFromTexture(atlasName, decoded, false);
                decoded = null; // Atlas owns the uploaded texture; reuse it until the game exits.
            }
            if (atlas.elements.Count != 1) throw new InvalidDataException("Expected one image in the ring atlas.");
            return atlas.elements[0];
        }
        finally { if (decoded != null) UnityEngine.Object.Destroy(decoded); }
    }

    internal static bool HasVisiblePixels(Color32[] pixels)
    {
        foreach (Color32 pixel in pixels) if (pixel.a != 0) return true;
        return false;
    }
}
