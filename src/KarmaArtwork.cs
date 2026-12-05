using System;
using System.Collections.Generic;
using System.IO;
using HUD;
using UnityEngine;

namespace TheRadiance;

/// <summary>Optional custom Radiance Karma glyphs attached only to live player HUDs.</summary>
internal sealed class KarmaArtwork : IDisposable
{
    internal const string DefaultDirectory = "illustrations/karma";
    private const float NativeDiameter = 45f;
    private const int FrameSegments = 48;
    private static readonly string[] AtlasNames = {
        "theradiance_karma_art_01_v1", "theradiance_karma_art_02_v1", "theradiance_karma_art_03_v1",
        "theradiance_karma_art_04_v1", "theradiance_karma_art_05_v1", "theradiance_karma_art_06_v1",
        "theradiance_karma_art_07_v1", "theradiance_karma_art_08_v1", "theradiance_karma_art_09_v1",
        "theradiance_karma_art_10_v1"
    };

    private readonly string directory;
    private readonly Func<Player, bool> isRadiance;
    private readonly Func<float> iconScale;
    private readonly Action<string> log;
    private readonly Func<string, bool> fileExists;
    private readonly Func<string, string, FAtlasElement> loadElement;
    private readonly FAtlasElement[] elements = new FAtlasElement[10];
    private readonly bool[] attempted = new bool[10];
    private readonly Dictionary<KarmaMeter, MeterState> meters = new Dictionary<KarmaMeter, MeterState>();
    private readonly Dictionary<Menu.KarmaLadder.KarmaSymbol, LadderState> ladderSymbols = new Dictionary<Menu.KarmaLadder.KarmaSymbol, LadderState>();
    private bool attached;

    internal KarmaArtwork(string pluginLocation, Func<Player, bool> isRadiance, Func<float> iconScale,
        Action<string> log, Func<string, bool> fileExists = null,
        Func<string, string, FAtlasElement> loadElement = null)
    {
        string modRoot = SkillAudio.ModRootFromPluginLocation(pluginLocation);
        directory = string.IsNullOrWhiteSpace(modRoot) ? null : Path.Combine(modRoot, "illustrations", "karma");
        this.isRadiance = isRadiance ?? throw new ArgumentNullException(nameof(isRadiance));
        this.iconScale = iconScale ?? throw new ArgumentNullException(nameof(iconScale));
        this.log = log;
        this.fileExists = fileExists ?? File.Exists;
        this.loadElement = loadElement ?? LoadElement;
    }

    internal void Attach()
    {
        if (attached) return;
        On.HUD.KarmaMeter.Draw += DrawHook;
        On.HUD.KarmaMeter.UpdateGraphic += UpdateGraphicHook;
        On.HUD.KarmaMeter.ClearSprites += ClearSpritesHook;
        On.Menu.KarmaLadder.KarmaSymbol.UpdateDisplayKarma += KarmaSymbolUpdateDisplayKarmaHook;
        On.Menu.KarmaLadder.KarmaSymbol.GrafUpdate += KarmaSymbolGrafUpdateHook;
        On.Menu.KarmaLadder.KarmaSymbol.RemoveSprites += KarmaSymbolRemoveSpritesHook;
        attached = true;
    }

    private void DrawHook(On.HUD.KarmaMeter.orig_Draw orig, KarmaMeter self, float timeStacker)
    {
        orig(self, timeStacker);
        AfterDraw(self);
    }

    private void UpdateGraphicHook(On.HUD.KarmaMeter.orig_UpdateGraphic orig, KarmaMeter self)
    {
        orig(self);
        AfterUpdateGraphic(self);
    }

    private void ClearSpritesHook(On.HUD.KarmaMeter.orig_ClearSprites orig, KarmaMeter self)
    {
        orig(self);
        AfterClearSprites(self);
    }

    private void KarmaSymbolUpdateDisplayKarmaHook(On.Menu.KarmaLadder.KarmaSymbol.orig_UpdateDisplayKarma orig,
        Menu.KarmaLadder.KarmaSymbol self, RWCustom.IntVector2 dpKarma)
    {
        orig(self, dpKarma);
        AfterKarmaSymbolUpdateDisplayKarma(self);
    }

    private void KarmaSymbolGrafUpdateHook(On.Menu.KarmaLadder.KarmaSymbol.orig_GrafUpdate orig,
        Menu.KarmaLadder.KarmaSymbol self, float timeStacker)
    {
        orig(self, timeStacker);
        AfterKarmaSymbolGrafUpdate(self);
    }

    private void KarmaSymbolRemoveSpritesHook(On.Menu.KarmaLadder.KarmaSymbol.orig_RemoveSprites orig,
        Menu.KarmaLadder.KarmaSymbol self)
    {
        orig(self);
        AfterKarmaSymbolRemoveSprites(self);
    }
    internal void AfterUpdateGraphic(KarmaMeter meter)
    {
        if (meter == null || meter.karmaSprite == null || !IsTargetMeter(meter)) return;
        MeterState state = StateFor(meter);
        CaptureNativeElement(meter, state);
    }

    /// <summary>Called after native Draw because native code resets the glyph's element, scale, position and alpha.</summary>
    internal void AfterDraw(KarmaMeter meter)
    {
        if (meter == null) return;
        if (!IsTargetMeter(meter) || meter.karmaSprite == null || meter.displayKarma.x < 0 || meter.displayKarma.x >= elements.Length)
        {
            if (meters.TryGetValue(meter, out MeterState existing)) Restore(meter, existing);
            return;
        }

        MeterState state = StateFor(meter);
        CaptureNativeElement(meter, state);
        int levelIndex = meter.displayKarma.x;
        FAtlasElement element = GetElement(levelIndex);
        if (element == null)
        {
            Restore(meter, state);
            return;
        }

        FSprite sprite = meter.karmaSprite;
        state.CustomElement = element;
        float nativeScale = sprite.scale;
        float maxDimension = Mathf.Max(element.sourceSize.x, element.sourceSize.y);
        if (maxDimension <= 0f)
        {
            Restore(meter, state);
            return;
        }
        float fit = NativeDiameter / maxDimension * Mathf.Clamp(iconScale(), 0.25f, 3f);
        sprite.element = element;
        sprite.scaleX = nativeScale * fit;
        sprite.scaleY = nativeScale * fit;

        UpdateFrame(meter, state, nativeScale);
    }

    internal void AfterClearSprites(KarmaMeter meter)
    {
        if (meter == null || !meters.TryGetValue(meter, out MeterState state)) return;
        Restore(meter, state);
        if (state.Frame != null) state.Frame.RemoveFromContainer();
        meters.Remove(meter);
    }

    internal void AfterKarmaSymbolUpdateDisplayKarma(Menu.KarmaLadder.KarmaSymbol symbol)
    {
        if (!IsRadianceSettlementSymbol(symbol) || symbol.sprites == null || symbol.sprites.Length <= symbol.KarmaSprite) return;
        LadderState state = LadderStateFor(symbol);
        CaptureNativeElement(symbol, state);
    }

    internal void AfterKarmaSymbolGrafUpdate(Menu.KarmaLadder.KarmaSymbol symbol)
    {
        if (symbol == null) return;
        if (!IsRadianceSettlementSymbol(symbol) || symbol.rippleMode || symbol.displayKarma.x < 0 || symbol.displayKarma.x >= elements.Length ||
            symbol.sprites == null || symbol.sprites.Length <= symbol.KarmaSprite)
        {
            if (ladderSymbols.TryGetValue(symbol, out LadderState existing)) Restore(symbol, existing);
            return;
        }
        FSprite sprite = symbol.sprites[symbol.KarmaSprite];
        if (sprite == null || !sprite.isVisible) return;
        LadderState state = LadderStateFor(symbol);
        CaptureNativeElement(symbol, state);
        FAtlasElement custom = GetElement(symbol.displayKarma.x);
        if (custom == null || state.NativeElement == null) { Restore(symbol, state); return; }
        float sourceMax = Mathf.Max(custom.sourceSize.x, custom.sourceSize.y);
        float nativeMax = Mathf.Max(state.NativeElement.sourceSize.x, state.NativeElement.sourceSize.y);
        if (sourceMax <= 0f || nativeMax <= 0f) { Restore(symbol, state); return; }
        float nativeScaleX = ModManager.MSC ? sprite.scaleX : state.NativeScaleX;
        float fit = nativeMax / sourceMax * Mathf.Clamp(iconScale(), 0.25f, 3f);
        state.CustomElement = custom;
        sprite.element = custom;
        sprite.scaleX = nativeScaleX * fit;
        sprite.scaleY *= fit;
    }

    internal void AfterKarmaSymbolRemoveSprites(Menu.KarmaLadder.KarmaSymbol symbol)
    {
        if (symbol == null || !ladderSymbols.TryGetValue(symbol, out LadderState state)) return;
        Restore(symbol, state);
        ladderSymbols.Remove(symbol);
    }

    private static bool IsRadianceSettlementSymbol(Menu.KarmaLadder.KarmaSymbol symbol)
    {
        if (symbol?.menu is not Menu.SleepAndDeathScreen screen || screen.saveState == null) return false;
        return (screen.IsSleepScreen || screen.IsDeathScreen) && Plugin.IsRadianceSave(screen.saveState);
    }

    private LadderState LadderStateFor(Menu.KarmaLadder.KarmaSymbol symbol)
    {
        if (!ladderSymbols.TryGetValue(symbol, out LadderState state))
        {
            state = new LadderState();
            ladderSymbols.Add(symbol, state);
        }
        return state;
    }

    private static void CaptureNativeElement(Menu.KarmaLadder.KarmaSymbol symbol, LadderState state)
    {
        FSprite sprite = symbol.sprites[symbol.KarmaSprite];
        FAtlasElement current = sprite.element;
        if (current != null && !ReferenceEquals(current, state.CustomElement))
        {
            state.NativeElement = current;
            if (!state.NativeScaleXCaptured || ModManager.MSC)
            {
                state.NativeScaleX = sprite.scaleX;
                state.NativeScaleXCaptured = true;
            }
            state.NativeScaleY = sprite.scaleY;
        }
        else if (ReferenceEquals(current, state.CustomElement))
        {
            // Native GrafUpdate always recomputes Y; it recomputes X when MSC's pulse branch is active.
            state.NativeScaleY = sprite.scaleY;
            if (ModManager.MSC)
            {
                state.NativeScaleX = sprite.scaleX;
                state.NativeScaleXCaptured = true;
            }
        }
    }

    private static void Restore(Menu.KarmaLadder.KarmaSymbol symbol, LadderState state)
    {
        if (symbol.sprites == null || symbol.sprites.Length <= symbol.KarmaSprite || state.NativeElement == null) return;
        FSprite sprite = symbol.sprites[symbol.KarmaSprite];
        if (state.CustomElement == null) return;
        if (ReferenceEquals(sprite.element, state.CustomElement))
        {
            sprite.element = state.NativeElement;
            sprite.scaleY = state.NativeScaleY;
        }
        // Native UpdateDisplayKarma may have changed the element without resetting the old custom X scale.
        if (state.NativeScaleXCaptured) sprite.scaleX = state.NativeScaleX;
        state.CustomElement = null;
    }
    private bool IsTargetMeter(KarmaMeter meter)
    {
        if (meter.hud?.owner == null) return false;
        if (meter.hud.owner is Player player)
            return meter.hud.owner.GetOwnerType() == HUD.HUD.OwnerType.Player && isRadiance(player);
        return meter.hud.owner is Menu.SlugcatSelectMenu.SlugcatPageContinue page &&
            page.GetOwnerType() == HUD.HUD.OwnerType.CharacterSelect && page.slugcatNumber?.value == "Radiance";
    }

    private MeterState StateFor(KarmaMeter meter)
    {
        if (!meters.TryGetValue(meter, out MeterState state))
        {
            state = new MeterState();
            meters.Add(meter, state);
        }
        return state;
    }

    private static void CaptureNativeElement(KarmaMeter meter, MeterState state)
    {
        FAtlasElement current = meter.karmaSprite.element;
        if (current != null && !ReferenceEquals(current, state.CustomElement)) state.NativeElement = current;
    }

    private void Restore(KarmaMeter meter, MeterState state)
    {
        if (meter.karmaSprite != null && state.NativeElement != null &&
            ReferenceEquals(meter.karmaSprite.element, state.CustomElement)) meter.karmaSprite.element = state.NativeElement;
        if (state.Frame != null) state.Frame.isVisible = false;
    }

    private void UpdateFrame(KarmaMeter meter, MeterState state, float nativeScale)
    {
        if (meter.showAsReinforced)
        {
            if (state.Frame != null) state.Frame.isVisible = false;
            return; // The native reinforced ring remains owned and drawn by KarmaMeter.
        }
        if (state.Frame == null)
        {
            state.Frame = CreateFrame();
            meter.hud.fContainers[1].AddChild(state.Frame);
        }
        float radius = 22.5f * nativeScale;
        float thickness = Mathf.Min(1.1f * nativeScale, radius * 0.4f);
        Vector2 center = new Vector2(meter.karmaSprite.x, meter.karmaSprite.y);
        for (int i = 0; i < FrameSegments; i++)
        {
            float a0 = Mathf.PI * 2f * i / FrameSegments;
            float a1 = Mathf.PI * 2f * (i + 1) / FrameSegments;
            state.Frame.MoveVertice(i * 4, center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * radius);
            state.Frame.MoveVertice(i * 4 + 1, center + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * (radius - thickness));
            state.Frame.MoveVertice(i * 4 + 2, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * radius);
            state.Frame.MoveVertice(i * 4 + 3, center + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * (radius - thickness));
        }
        state.Frame.color = meter.karmaSprite.color;
        state.Frame.alpha = meter.karmaSprite.alpha;
        state.Frame.isVisible = true;
    }

    private static TriangleMesh CreateFrame()
    {
        var triangles = new TriangleMesh.Triangle[FrameSegments * 2];
        for (int i = 0; i < FrameSegments; i++)
        {
            int v = i * 4;
            triangles[i * 2] = new TriangleMesh.Triangle(v, v + 1, v + 2);
            triangles[i * 2 + 1] = new TriangleMesh.Triangle(v + 2, v + 1, v + 3);
        }
        return new TriangleMesh("Futile_White", triangles, false, false);
    }

    private FAtlasElement GetElement(int index)
    {
        if (attempted[index]) return elements[index];
        attempted[index] = true;
        string path = directory == null ? null : Path.Combine(directory, $"karma_{index + 1:00}.png");
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !fileExists(path))
            {
                log?.Invoke($"Karma level {index + 1} artwork missing; keeping the native icon.");
                return null;
            }
            elements[index] = loadElement(path, AtlasNames[index]);
            if (elements[index] == null || elements[index].sourceSize.x <= 0f || elements[index].sourceSize.y <= 0f)
                throw new InvalidDataException("PNG did not produce a nonempty image.");
            return elements[index];
        }
        catch (Exception error)
        {
            elements[index] = null;
            log?.Invoke($"Karma level {index + 1} artwork unavailable; keeping the native icon. {error.Message}");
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
                if (decoded.width <= 0 || decoded.height <= 0 || !PlagueRingArt.HasVisiblePixels(decoded.GetPixels32()))
                    throw new InvalidDataException("PNG has no visible pixels.");
                decoded.filterMode = FilterMode.Bilinear;
                decoded.wrapMode = TextureWrapMode.Clamp;
                atlas = Futile.atlasManager.LoadAtlasFromTexture(atlasName, decoded, false);
                decoded = null;
            }
            if (atlas.elements.Count != 1) throw new InvalidDataException("Expected one image in the Karma artwork atlas.");
            return atlas.elements[0];
        }
        finally { if (decoded != null) UnityEngine.Object.Destroy(decoded); }
    }

    public void Dispose()
    {
        if (attached)
        {
            On.HUD.KarmaMeter.Draw -= DrawHook;
            On.HUD.KarmaMeter.UpdateGraphic -= UpdateGraphicHook;
            On.HUD.KarmaMeter.ClearSprites -= ClearSpritesHook;
            On.Menu.KarmaLadder.KarmaSymbol.UpdateDisplayKarma -= KarmaSymbolUpdateDisplayKarmaHook;
            On.Menu.KarmaLadder.KarmaSymbol.GrafUpdate -= KarmaSymbolGrafUpdateHook;
            On.Menu.KarmaLadder.KarmaSymbol.RemoveSprites -= KarmaSymbolRemoveSpritesHook;
            attached = false;
        }
        foreach (KeyValuePair<KarmaMeter, MeterState> entry in meters)
        {
            Restore(entry.Key, entry.Value);
            entry.Value.Frame?.RemoveFromContainer();
        }
        meters.Clear();
        foreach (KeyValuePair<Menu.KarmaLadder.KarmaSymbol, LadderState> entry in ladderSymbols)
            Restore(entry.Key, entry.Value);
        ladderSymbols.Clear();
    }

    private sealed class LadderState
    {
        internal FAtlasElement NativeElement;
        internal FAtlasElement CustomElement;
        internal float NativeScaleX;
        internal float NativeScaleY;
        internal bool NativeScaleXCaptured;
    }
    private sealed class MeterState
    {
        internal FAtlasElement NativeElement;
        internal FAtlasElement CustomElement;
        internal TriangleMesh Frame;
    }
}
