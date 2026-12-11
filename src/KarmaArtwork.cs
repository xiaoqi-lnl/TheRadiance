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
    internal KarmaVoidOverlay VoidOverlay { get; set; }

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
        if (meters.TryGetValue(self, out MeterState state)) state.Ring.Restore();
        orig(self, timeStacker);
        AfterDraw(self);
        VoidOverlay?.AfterDraw(self);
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
        if (ladderSymbols.TryGetValue(self, out LadderState state)) state.Ring.Restore();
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

        state.Ring.Hide(meter.ringSprite);
    }

    internal void AfterClearSprites(KarmaMeter meter)
    {
        VoidOverlay?.Clear(meter);
        if (meter == null || !meters.TryGetValue(meter, out MeterState state)) return;
        Restore(meter, state);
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
        state.Ring.Hide(symbol.sprites[symbol.RingSprite]);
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
        state.Ring.Restore();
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
        state.Ring.Restore();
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

    internal static FAtlasElement LoadElement(string path, string atlasName)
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
        VoidOverlay?.Dispose();
        VoidOverlay = null;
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
        }
        meters.Clear();
        foreach (KeyValuePair<Menu.KarmaLadder.KarmaSymbol, LadderState> entry in ladderSymbols)
            Restore(entry.Key, entry.Value);
        ladderSymbols.Clear();
    }

    // Hide only the local icon border; keep all native ring objects and game state intact.
    private sealed class RingState
    {
        private FSprite sprite;
        private float nativeAlpha;

        internal void Hide(FSprite current)
        {
            if (current == null) { Restore(); return; }
            if (!ReferenceEquals(sprite, current))
            {
                Restore();
                sprite = current;
                nativeAlpha = current.alpha;
            }
            else if (current.alpha != 0f) nativeAlpha = current.alpha;
            current.alpha = 0f;
        }

        internal void Restore()
        {
            if (sprite != null && sprite.alpha == 0f) sprite.alpha = nativeAlpha;
            sprite = null;
        }
    }

    private sealed class LadderState
    {
        internal FAtlasElement NativeElement;
        internal FAtlasElement CustomElement;
        internal float NativeScaleX;
        internal float NativeScaleY;
        internal bool NativeScaleXCaptured;
        internal readonly RingState Ring = new RingState();
    }
    private sealed class MeterState
    {
        internal FAtlasElement NativeElement;
        internal FAtlasElement CustomElement;
        internal readonly RingState Ring = new RingState();
    }
}
