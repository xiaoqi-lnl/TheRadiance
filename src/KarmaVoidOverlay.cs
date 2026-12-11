using System;
using System.Collections.Generic;
using System.IO;
using HUD;
using UnityEngine;

namespace TheRadiance;

// A live-HUD decoration only. Never replaces the Karma glyph or writes progression.
internal sealed class KarmaVoidOverlay : IDisposable
{
    private readonly string directory;
    private readonly Func<Player,bool> isRadiance;
    private readonly Func<Player,int> environmentTier;
    private readonly Action<string> log;
    private readonly Func<string,bool> fileExists;
    private readonly Func<string,string,FAtlasElement> loadElement;
    private readonly FAtlasElement[] elements = new FAtlasElement[4];
    private readonly bool[] attempted = new bool[4];
    private readonly Dictionary<KarmaMeter,FSprite> sprites = new();

    internal KarmaVoidOverlay(string pluginLocation, Func<Player,bool> isRadiance,
        Func<Player,int> environmentTier, Action<string> log,
        Func<string,bool> fileExists = null, Func<string,string,FAtlasElement> loadElement = null)
    {
        string root=SkillAudio.ModRootFromPluginLocation(pluginLocation);
        directory=string.IsNullOrWhiteSpace(root)?null:Path.Combine(root,"illustrations","karma");
        this.isRadiance=isRadiance;
        this.environmentTier=environmentTier;
        this.log=log;
        this.fileExists=fileExists??File.Exists;
        this.loadElement=loadElement??KarmaArtwork.LoadElement;
    }

    // This is the visual count table, not DarknessRules.EffectiveTier's penalty table.
    internal static int Count(int divineTier,int darknessTier)
        => divineTier<1||divineTier>10?0:Math.Max(0,Math.Min(3,darknessTier)-(divineTier-1)/3);

    internal void AfterDraw(KarmaMeter meter)
    {
        FSprite icon=meter?.karmaSprite;
        if (meter?.hud?.owner is not Player player || meter.hud.owner.GetOwnerType()!=HUD.HUD.OwnerType.Player
            || !isRadiance(player) || player.dead || icon?.element==null || icon.container==null || !icon.isVisible
            || !DivineProgression.TryGetTier(player,out int divineTier))
        {
            Clear(meter);
            return;
        }
        int count=Count(divineTier,environmentTier(player));
        if (count==0) { Clear(meter); return; }
        FAtlasElement image=GetElement(count);
        if (image==null) { Clear(meter); return; }

        if (!sprites.TryGetValue(meter,out FSprite overlay))
        {
            overlay=new FSprite("Futile_White");
            sprites.Add(meter,overlay);
        }
        overlay.element=image;
        overlay.SetPosition(icon.x,icon.y);
        overlay.anchorX=icon.anchorX;overlay.anchorY=icon.anchorY;
        overlay.scaleX=icon.scaleX*icon.element.sourceSize.x/image.sourceSize.x;
        overlay.scaleY=icon.scaleY*icon.element.sourceSize.y/image.sourceSize.y;
        overlay.rotation=icon.rotation;
        overlay.alpha=icon.alpha;
        overlay.color=Color.white;
        if (overlay.container!=icon.container) icon.container.AddChild(overlay);
        overlay.MoveInFrontOfOtherNode(icon);
    }

    private FAtlasElement GetElement(int count)
    {
        if (attempted[count]) return elements[count];
        attempted[count]=true;
        string path=directory==null?null:Path.Combine(directory,$"void_tentacles_{count}.png");
        try
        {
            if (path==null||!fileExists(path))
            {
                log?.Invoke($"Karma void overlay ({count}) missing; keeping the existing icon without an overlay.");
                return null;
            }
            FAtlasElement image=loadElement(path,$"theradiance_karma_void_{count}_v1");
            if (image==null||image.sourceSize.x<=0||image.sourceSize.y<=0)
                throw new InvalidDataException("PNG did not produce a nonempty image.");
            elements[count]=image;
            return image;
        }
        catch(Exception error)
        {
            log?.Invoke($"Karma void overlay ({count}) unavailable; keeping the existing icon without an overlay. {error.Message}");
            return null;
        }
    }

    internal void Clear(KarmaMeter meter)
    {
        if (meter==null||!sprites.TryGetValue(meter,out FSprite overlay))return;
        overlay.RemoveFromContainer();
        sprites.Remove(meter);
    }

    public void Dispose()
    {
        foreach(FSprite overlay in sprites.Values) overlay.RemoveFromContainer();
        sprites.Clear();
    }
}
