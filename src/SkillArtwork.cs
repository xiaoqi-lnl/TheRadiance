using System;
using System.IO;
using UnityEngine;

namespace TheRadiance;

/// <summary>Optional skill artwork. Each image is decoded once; a bad/missing image leaves the production mesh visible.</summary>
internal sealed class SkillArtwork
{
    internal const string DefaultOrbImage = "illustrations/radiance_orb.png";
    internal const string DefaultSpikeImage = "illustrations/radiance_spike.png";
    internal const string DefaultRainImage = "illustrations/radiance_rain_sword.png";
    private readonly string[] paths;
    private readonly Action<string> log;
    private readonly Func<string,string> resolve;
    private readonly Func<string,string,FAtlasElement> loadElement;
    private readonly FAtlasElement[] elements = new FAtlasElement[3];
    private readonly bool[] attempted = new bool[3];
    private static readonly string[] AtlasNames = { "theradiance_skill_orb_art_v1", "theradiance_skill_spike_art_v1", "theradiance_skill_rain_art_v1" };
    private static readonly string[] Labels = { "Orb", "Spike", "Rain sword" };

    internal SkillArtwork(string orbPath, string spikePath, string rainPath, Action<string> log,
        Func<string,string> resolve = null, Func<string,string,FAtlasElement> loadElement = null)
    { paths=new[]{orbPath,spikePath,rainPath};this.log=log;this.resolve=resolve??AssetManager.ResolveFilePath;this.loadElement=loadElement??LoadElement; }
    internal FAtlasElement Orb() => Get(0);
    internal FAtlasElement Spike() => Get(1);
    internal FAtlasElement RainSword() => Get(2);
    private FAtlasElement Get(int index)
    {
        if (!attempted[index]) { attempted[index]=true; if(!string.IsNullOrWhiteSpace(paths[index])) elements[index]=Load(index); }
        return elements[index];
    }
    private FAtlasElement Load(int index)
    {
        try
        {
            string path=resolve(paths[index]);
            if(!File.Exists(path)){log?.Invoke($"{Labels[index]} artwork missing: {paths[index]}; using procedural visuals.");return null;}
            FAtlasElement element=loadElement(path,AtlasNames[index]);
            if(element.sourceSize.x<=0||element.sourceSize.y<=0)throw new InvalidDataException("PNG did not produce a nonempty image.");
            return element;
        }
        catch(Exception error){log?.Invoke($"{Labels[index]} artwork unavailable: {paths[index]}; using procedural visuals. {error.Message}");return null;}
    }
    internal static FAtlasElement LoadElement(string path,string atlasName)
    {
        Texture2D decoded=null;
        try
        {
            FAtlas atlas;
            if(Futile.atlasManager.DoesContainAtlas(atlasName)) atlas=Futile.atlasManager.GetAtlasWithName(atlasName);
            else
            {
                decoded=new Texture2D(1,1,TextureFormat.ARGB32,false);
                if(!ImageConversion.LoadImage(decoded,File.ReadAllBytes(path)))throw new InvalidDataException("PNG decoding failed.");
                if(decoded.width<=0||decoded.height<=0||!PlagueRingArt.HasVisiblePixels(decoded.GetPixels32()))throw new InvalidDataException("PNG has no visible pixels.");
                decoded.filterMode=FilterMode.Bilinear;decoded.wrapMode=TextureWrapMode.Clamp;
                atlas=Futile.atlasManager.LoadAtlasFromTexture(atlasName,decoded,false);decoded=null;
            }
            if(atlas.elements.Count!=1)throw new InvalidDataException("Expected one image in the skill atlas.");
            return atlas.elements[0];
        }
        finally{if(!ReferenceEquals(decoded,null))UnityEngine.Object.Destroy(decoded);}
    }
}
