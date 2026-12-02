using System;
using System.IO;
using UnityEngine;

namespace TheRadiance;

internal sealed class PlagueRingArt
{
    internal const float DefaultRotation = 15f;
    internal const string DefaultAuraImage = "illustrations/radiance_aura.png";
    internal const string DefaultDeathImage = "illustrations/radiance_death_ring.png";
    internal readonly float RotationDegreesPerSecond;
    private readonly string auraPath, deathPath;
    private readonly Action<string> log;
    private FAtlasElement auraElement, deathElement;
    private bool auraAttempted, deathAttempted;

    internal PlagueRingArt(string auraPath, string deathPath, float rotationDegreesPerSecond, Action<string> log)
    {
        this.auraPath = auraPath;
        this.deathPath = deathPath;
        RotationDegreesPerSecond = rotationDegreesPerSecond;
        this.log = log;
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

    private FAtlasElement Load(string image, string atlasName)
    {
        Texture2D decoded = null;
        try
        {
            string path = AssetManager.ResolveFilePath(image);
            if (!File.Exists(path))
            {
                log?.Invoke($"Ring artwork missing: {image}; keeping the thin range ring. Add a square transparent PNG and restart.");
                return null;
            }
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
            if (atlas.elements.Count != 1 || atlas.elements[0].sourceSize.x <= 0 ||
                atlas.elements[0].sourceSize.x != atlas.elements[0].sourceSize.y)
                throw new InvalidDataException("Expected one square ring image.");
            return atlas.elements[0];
        }
        catch (Exception error)
        {
            log?.Invoke($"Ring artwork unavailable: {image}; keeping the thin range ring. {error.Message}");
            return null;
        }
        finally
        {
            if (decoded != null) UnityEngine.Object.Destroy(decoded);
        }
    }

    internal static bool HasVisiblePixels(Color32[] pixels)
    {
        foreach (Color32 pixel in pixels) if (pixel.a != 0) return true;
        return false;
    }
}
