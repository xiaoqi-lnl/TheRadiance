using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using HUD;
using UnityEngine;
using Color = UnityEngine.Color;

internal static partial class Program
{
    private const string KarmaUserImage = @"D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\illustrations\karma\karma_01.png";

    private static void KarmaArtworkNative()
    {
        Type artworkType = Plugin.GetType("TheRadiance.KarmaArtwork", true);
        True(artworkType.GetMethod("Attach", Hidden) != null, "component must own its native HUD hooks");
        True(artworkType.GetMethod("AfterDraw", Hidden, null, new[] { typeof(KarmaMeter) }, null) != null,
            "production post-native Draw must replace the glyph after native scale assignment");
        True(artworkType.GetMethod("AfterUpdateGraphic", Hidden, null, new[] { typeof(KarmaMeter) }, null) != null,
            "production UpdateGraphic path must preserve the native fallback element");
        True(artworkType.GetMethod("AfterClearSprites", Hidden, null, new[] { typeof(KarmaMeter) }, null) != null,
            "HUD clear must remove owned frame and meter state");
        True(artworkType.GetMethod("Dispose", Hidden) != null, "component disposal must detach hooks and restore meters");

        if (!File.Exists(KarmaUserImage)) throw new FileNotFoundException("Private user level-1 PNG is required for this focused acceptance case.", KarmaUserImage);
        var attempted = new List<string>();
        var loaded = new List<string>();
        var warnings = new List<string>();
        float iconScale = 1f;
        string modRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(KarmaUserImage), "..", ".."));
        string pluginLocation = Path.Combine(modRoot, "newest", "plugins", "TheRadiance.dll");
        Func<string, bool> exists = path => { attempted.Add(path); return Path.GetFileName(path) == "karma_01.png" && File.Exists(path); };
        Func<string, string, FAtlasElement> load = (path, atlas) => {
            loaded.Add(path);
            using (var bitmap = new Bitmap(path)) return Element(atlas, bitmap.Width, bitmap.Height);
        };
        ConstructorInfo constructor = artworkType.GetConstructor(Hidden, null, new[] {
            typeof(string), typeof(Func<Player,bool>), typeof(Func<float>), typeof(Action<string>),
            typeof(Func<string,bool>), typeof(Func<string,string,FAtlasElement>) }, null);
        True(constructor != null, "component must permit isolated native-art loader injection without changing production path");
        var f = new Fixture();
        object artwork = constructor.Invoke(new object[] { pluginLocation, new Func<Player,bool>(p => p == f.Owner),
            new Func<float>(() => iconScale), new Action<string>(warnings.Add), exists, load });
        string expectedDirectory = Path.Combine(modRoot, "illustrations", "karma");
        Equal(Path.GetFullPath(expectedDirectory), Path.GetFullPath((string)Field(artwork, "directory")));

        HUD.HUD hud = Bare<HUD.HUD>();
        Set(hud, "owner", f.Owner);
        Set(hud, "fContainers", new[] { new FContainer(), new FContainer(), new FContainer() });
        var meter = Bare<KarmaMeter>();
        Set(meter, "hud", hud);
        meter.displayKarma = new RWCustom.IntVector2(0, 9);
        meter.pos = meter.lastPos = new Vector2(82, 61);
        meter.rad = meter.lastRad = 22.5f;
        meter.fade = meter.lastFade = 0.4f;
        meter.karmaSprite = new FSprite("Futile_White") { color = Color.white };
        meter.darkFade = new FSprite("Futile_White");
        meter.glowSprite = new FSprite("Futile_White");
        meter.displayKarma = new RWCustom.IntVector2(0, 9);
meter.karmaSprite.element = Futile.atlasManager.GetElementWithName("smallKarma0");
        FAtlasElement native = meter.karmaSprite.element;
        Call(artwork, "AfterUpdateGraphic", meter);
        meter.Draw(0.5f);
        Call(artwork, "AfterDraw", meter);
        FAtlasElement custom = meter.karmaSprite.element;
        True(custom != native, "Radiance level 1 must use the supplied production-path image");
        Room currentRoom = f.Owner.room;
        f.Owner.room = null; // Native Player HUD remains the same Radiance HUD while the player is in a shortcut.
        meter.Draw(0.5f); // The actual native draw resets geometry before our post-Draw handler.
        Call(artwork, "AfterDraw", meter);
        True(ReferenceEquals(custom, meter.karmaSprite.element), "Radiance custom glyph must remain during a room-null shortcut transition");
        f.Owner.room = currentRoom;
        True(loaded.Count == 1 && loaded[0] == Path.GetFullPath(KarmaUserImage), "image loader must receive the resolved mod illustration path");
        Near(256, custom.sourceSize.x); Near(256, custom.sourceSize.y);
        Near(45f / 256f, meter.karmaSprite.scaleX); Near(45f / 256f, meter.karmaSprite.scaleY);
        Near(82, meter.karmaSprite.x); Near(61, meter.karmaSprite.y); Near(0.4f, meter.karmaSprite.alpha);
        True(meter.karmaSprite.color.r == 1f && meter.karmaSprite.color.g == 1f && meter.karmaSprite.color.b == 1f,
            "custom texture must keep its source colors through native white tint");
        True(((System.Collections.ICollection)Field(hud.fContainers[1], "_childNodes")).Count == 0,
            "custom artwork must not add an ordinary circular HUD frame");
        meter.Draw(0.5f);
        Call(artwork, "AfterDraw", meter);
        Equal(1, attempted.Count); Equal(1, loaded.Count);

        iconScale = 1.6f;
        meter.karmaSprite.scale = 1f;
        Call(artwork, "AfterDraw", meter);
        Near(45f / 256f * 1.6f, meter.karmaSprite.scaleX); Near(45f / 256f * 1.6f, meter.karmaSprite.scaleY);
        Near(0.4f, meter.karmaSprite.alpha);

        meter.showAsReinforced = true;
        meter.ringSprite = new FSprite("Futile_White") { color = new Color(1f, 0.7f, 0.2f), alpha = 0.6f };
        FSprite nativeReinforcement = meter.ringSprite;
        meter.karmaSprite.scale = 1f;
        Call(artwork, "AfterDraw", meter);
        True(ReferenceEquals(nativeReinforcement, meter.ringSprite) && meter.showAsReinforced,
            "removing the reinforced ring visual must not change reinforcement state");
        Near(0, nativeReinforcement.alpha);

        meter.displayKarma = new RWCustom.IntVector2(1, 9);
        FAtlasElement nativeLevel2 = Element("NativeLevel2", 41, 41);
        meter.karmaSprite.element = nativeLevel2;
        meter.karmaSprite.scale = 1f;
        Call(artwork, "AfterUpdateGraphic", meter);
        Call(artwork, "AfterDraw", meter);
        True(ReferenceEquals(nativeLevel2, meter.karmaSprite.element), "unfinished level 2 must retain its native glyph");
        Near(0.6f, nativeReinforcement.alpha); // Missing-art fallback restores the original visual.
        Equal(2, attempted.Count); Equal(1, loaded.Count);
        Call(artwork, "AfterDraw", meter);
        Equal(2, attempted.Count);

        // The continue page owns a distinct native HUD rather than a Player HUD.
        var continuePage = Bare<Menu.SlugcatSelectMenu.SlugcatPageContinue>();
        continuePage.slugcatNumber = new SlugcatStats.Name("Radiance", false);
        True(continuePage.GetOwnerType() == HUD.HUD.OwnerType.CharacterSelect);
        HUD.HUD continueHud = Bare<HUD.HUD>(); Set(continueHud, "owner", continuePage);
        Set(continueHud, "fContainers", new[] { new FContainer(), new FContainer() });
        var continueMeter = Bare<KarmaMeter>(); Set(continueMeter, "hud", continueHud);
        continueMeter.displayKarma = new RWCustom.IntVector2(0, 9);
        continueMeter.pos = continueMeter.lastPos = new Vector2(150, 123);
        continueMeter.rad = continueMeter.lastRad = 22.5f;
        continueMeter.fade = continueMeter.lastFade = 0.4f;
        continueMeter.karmaSprite = new FSprite("smallKarma0") { color = Color.white };
        continueMeter.darkFade = new FSprite("Futile_White");
        continueMeter.glowSprite = new FSprite("Futile_White");
        iconScale = 1f;
        continueMeter.Draw(0.5f); Call(artwork, "AfterDraw", continueMeter);
        True(ReferenceEquals(custom, continueMeter.karmaSprite.element), "Radiance continue-page HUD must use its custom level-1 icon");
        Near(45f / 256f, continueMeter.karmaSprite.scaleX);
        Near(150, continueMeter.karmaSprite.x); Near(123, continueMeter.karmaSprite.y);
        Near(0.4f, continueMeter.karmaSprite.alpha);
        True(((System.Collections.ICollection)Field(continueHud.fContainers[1], "_childNodes")).Count == 0,
            "continue-page artwork must not add a circular frame");
        continuePage.slugcatNumber = new SlugcatStats.Name("White", false);
        continueMeter.Draw(0.5f); Call(artwork, "AfterDraw", continueMeter);
        True(ReferenceEquals(native, continueMeter.karmaSprite.element), "another character's continue-page HUD must keep its native icon");
        Call(artwork, "AfterClearSprites", continueMeter);
        int priorAttempts = attempted.Count;
        var otherOwner = Make<Player>(f.Room, 150, 100);
        otherOwner.SlugCatClass = new SlugcatStats.Name("White", false);
        HUD.HUD otherHud = Bare<HUD.HUD>(); Set(otherHud, "owner", otherOwner);
        Set(otherHud, "fContainers", new[] { new FContainer(), new FContainer(), new FContainer() });
        var otherMeter = Bare<KarmaMeter>(); Set(otherMeter, "hud", otherHud);
        otherMeter.displayKarma = new RWCustom.IntVector2(0, 9);
        otherMeter.karmaSprite = new FSprite("Futile_White"); FAtlasElement otherNative = otherMeter.karmaSprite.element;
        otherMeter.karmaSprite.scale = 1f;
        Call(artwork, "AfterDraw", otherMeter);
        True(ReferenceEquals(otherNative, otherMeter.karmaSprite.element), "non-Radiance HUD must not be modified");
        Equal(priorAttempts, attempted.Count);

        meter.displayKarma = new RWCustom.IntVector2(0, 9);
        meter.karmaSprite.element = native;
        meter.showAsReinforced = false;
        meter.karmaSprite.scale = 1f;
        Call(artwork, "AfterDraw", meter);
        True(ReferenceEquals(custom, meter.karmaSprite.element), "returning to drawn artwork restores the glyph only");
        Call(artwork, "AfterClearSprites", meter);
        True(ReferenceEquals(native, meter.karmaSprite.element), "HUD cleanup must restore the native glyph");
        Near(0.6f, nativeReinforcement.alpha);

        Call(artwork, "AfterDraw", meter);
        Call(artwork, "Dispose");
        True(((System.Collections.ICollection)Field(hud.fContainers[1], "_childNodes")).Count == 0);
        True(ReferenceEquals(native, meter.karmaSprite.element), "component disposal must restore native artwork");
        WriteKarmaPreview(KarmaUserImage, 45f / 256f * 1.6f);

    }

    private static void WriteKarmaPreview(string imagePath, float productionScale)
    {
        string directory = Path.Combine("artifacts", "karma-artwork", "frameless-clarity");
        Directory.CreateDirectory(directory);
        using (var source = new Bitmap(imagePath))
        using (var canvas = new Bitmap(640, 290))
        using (var graphics = System.Drawing.Graphics.FromImage(canvas))
        using (var ring = new Pen(System.Drawing.Color.FromArgb(235, 255, 245, 205), 3f))
        using (var text = new SolidBrush(System.Drawing.Color.White))
        using (var heading = new Font("Arial", 12, FontStyle.Bold))
        using (var body = new Font("Arial", 9, FontStyle.Regular))
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            graphics.Clear(System.Drawing.Color.FromArgb(22, 28, 39));
            const float zoom = 3f;
            float before = 45f / Math.Max(source.Width, source.Height);
            float w = source.Width * before * zoom, h = source.Height * before * zoom;
            graphics.DrawImage(source, 100 - w/2, 135 - h/2, w, h);
            graphics.DrawEllipse(ring, 100 - 22.5f*zoom, 135 - 22.5f*zoom, 45f*zoom, 45f*zoom);
            w = source.Width * productionScale * zoom; h = source.Height * productionScale * zoom;
            graphics.DrawImage(source, 330 - w/2, 135 - h/2, w, h);
            graphics.DrawString("Before: 1x / framed", heading, text, 22, 16);
            graphics.DrawString("After: 1.6x / no frame", heading, text, 232, 16);
            graphics.DrawString("Real user PNG", body, text, 460, 100);
            graphics.DrawString("45px -> 72px canvas", body, text, 460, 122);
            graphics.DrawString("3x viewing zoom", body, text, 460, 144);
            graphics.DrawString("Original image unchanged", body, text, 460, 166);
            graphics.DrawString("Offline software geometry preview; not Unity/GPU capture", body, text, 140, 265);
            canvas.Save(Path.Combine(directory, "frameless-clarity-preview.png"));
        }
    }
    private static void KarmaLadderArtworkNative()
    {
        Type artworkType = Plugin.GetType("TheRadiance.KarmaArtwork", true);
        True(artworkType.GetMethod("AfterKarmaSymbolUpdateDisplayKarma", Hidden, null, new[] { typeof(Menu.KarmaLadder.KarmaSymbol) }, null) != null,
            "menu glyph changes must capture the native fallback before replacement");
        True(artworkType.GetMethod("AfterKarmaSymbolGrafUpdate", Hidden, null, new[] { typeof(Menu.KarmaLadder.KarmaSymbol) }, null) != null,
            "settlement glyph replacement must occur after native layout/scale/color/alpha updates");
        True(artworkType.GetMethod("AfterKarmaSymbolRemoveSprites", Hidden, null, new[] { typeof(Menu.KarmaLadder.KarmaSymbol) }, null) != null,
            "menu symbol removal must restore and release owned state");

        string modRoot = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(KarmaUserImage), "..", ".."));
        string pluginLocation = Path.Combine(modRoot, "newest", "plugins", "TheRadiance.dll");
        int loads = 0;
        var warnings = new List<string>();
        Func<string, bool> exists = path => Path.GetFileName(path) == "karma_01.png" && File.Exists(path);
        Func<string, string, FAtlasElement> loader = (path, name) => {
            loads++;
            using (var bitmap = new Bitmap(path)) return Element(name, bitmap.Width, bitmap.Height);
        };
        ConstructorInfo constructor = artworkType.GetConstructor(Hidden, null, new[] {
            typeof(string), typeof(Func<Player,bool>), typeof(Func<float>), typeof(Action<string>),
            typeof(Func<string,bool>), typeof(Func<string,string,FAtlasElement>) }, null);
        True(constructor != null, "menu and player HUDs must share one per-level artwork cache");
        object artwork = constructor.Invoke(new object[] { pluginLocation, new Func<Player,bool>(_ => false),
            new Func<float>(() => 1f), new Action<string>(warnings.Add), exists, loader });

        var sleep = Bare<Menu.SleepAndDeathScreen>();
        Set(sleep, "ID", ProcessManager.ProcessID.SleepScreen);
        var save = Bare<SaveState>();
        Set(save, "saveStateNumber", new SlugcatStats.Name("Radiance", false));
        Set(sleep, "saveState", save);
        True(sleep.IsSleepScreen, "fixture must represent the native sleep settlement screen");
        var symbol = Bare<Menu.KarmaLadder.KarmaSymbol>();
        Set(symbol, "menu", sleep);
        Set(symbol, "parent", Bare<Menu.KarmaLadder>());
        symbol.displayKarma = new RWCustom.IntVector2(0, 9);
        symbol.rippleMode = false;
        symbol.sprites = new FSprite[5];
        symbol.sprites[0] = new FSprite("Futile_White") { color = Color.white, alpha = 0.65f, x = 321f, y = 247f, scaleX = 1f, scaleY = 0.72f };
        FAtlasElement native = Element("karma0", 90, 84);
        symbol.sprites[0].element = native;
        symbol.sprites[1] = new FSprite("Futile_White") { color = new Color(1f,0.8f,0.3f), alpha = 0.55f, x = 321f, y = 247f, scaleX = 0.8f, scaleY = 0.72f };
        FSprite ring = symbol.sprites[1];

        Call(artwork, "AfterKarmaSymbolUpdateDisplayKarma", symbol);
        Call(artwork, "AfterKarmaSymbolGrafUpdate", symbol);
        FAtlasElement custom = symbol.sprites[0].element;
        True(custom != native, "Radiance settlement level 1 must use its supplied PNG");
        Equal(1, loads);
        float fit = 90f / 256f;
        Near(fit, symbol.sprites[0].scaleX); Near(0.72f * fit, symbol.sprites[0].scaleY);
        Near(321, symbol.sprites[0].x); Near(247, symbol.sprites[0].y); Near(0.65f, symbol.sprites[0].alpha);
        True(ReferenceEquals(ring, symbol.sprites[1]) && ring.color.g == 0.8f,
            "native KarmaLadder ring object remains owned by the native menu");
        Near(0, ring.alpha);

        // A second native GrafUpdate resets vertical squash; replacement must not compound its fit.
        symbol.sprites[0].scaleX = 1f; symbol.sprites[0].scaleY = 0.5f;
        ring.alpha = 0.55f; // Native GrafUpdate redraws the ring before our suppression.
        Call(artwork, "AfterKarmaSymbolGrafUpdate", symbol);
        Near(fit, symbol.sprites[0].scaleX); Near(0.5f * fit, symbol.sprites[0].scaleY);
        Equal(1, loads);

        symbol.displayKarma = new RWCustom.IntVector2(1, 9);
        FAtlasElement nativeLevel2 = Element("karma1", 90, 84);
        symbol.sprites[0].element = nativeLevel2;
        // Native UpdateDisplayKarma changes only the element; non-MSC GrafUpdate resets Y but leaves X as drawn.
        symbol.sprites[0].scaleY = 0.6f;
        Call(artwork, "AfterKarmaSymbolUpdateDisplayKarma", symbol);
        Call(artwork, "AfterKarmaSymbolGrafUpdate", symbol);
        True(ReferenceEquals(nativeLevel2, symbol.sprites[0].element), "missing level 2 PNG must preserve its native KarmaLadder icon");
        Near(1f, symbol.sprites[0].scaleX); Near(0.6f, symbol.sprites[0].scaleY);
        Near(0.55f, ring.alpha);
        Equal(1, loads);

        var otherSleep = Bare<Menu.SleepAndDeathScreen>();
        Set(otherSleep, "ID", ProcessManager.ProcessID.DeathScreen);
        var otherSave = Bare<SaveState>();
        Set(otherSave, "saveStateNumber", new SlugcatStats.Name("White", false));
        Set(otherSleep, "saveState", otherSave);
        var otherSymbol = Bare<Menu.KarmaLadder.KarmaSymbol>();
        Set(otherSymbol, "menu", otherSleep);
        otherSymbol.displayKarma = new RWCustom.IntVector2(0, 9);
        otherSymbol.rippleMode = false;
        otherSymbol.sprites = new FSprite[5];
        FAtlasElement otherNative = Element("other-karma0", 90, 84);
        otherSymbol.sprites[0] = new FSprite("Futile_White") { element = otherNative, scaleX = 1f, scaleY = 1f };
        Call(artwork, "AfterKarmaSymbolGrafUpdate", otherSymbol);
        True(ReferenceEquals(otherNative, otherSymbol.sprites[0].element), "another save's settlement ladder must remain native");

        symbol.displayKarma = new RWCustom.IntVector2(0, 9);
        symbol.sprites[0].element = native;
        ring.alpha = 0.55f;
        Call(artwork, "AfterKarmaSymbolGrafUpdate", symbol);
        Call(artwork, "AfterKarmaSymbolRemoveSprites", symbol);
        True(ReferenceEquals(native, symbol.sprites[0].element), "removing a ladder symbol must restore its native element");
        Near(1f, symbol.sprites[0].scaleX); Near(0.6f, symbol.sprites[0].scaleY);
        Near(0.55f, ring.alpha);
        Call(artwork, "Dispose");
    }
    private static object Field(object target, string name)
    {
        for (Type type = target.GetType(); type != null; type = type.BaseType)
            if (type.GetField(name, Hidden | BindingFlags.DeclaredOnly) is FieldInfo field) return field.GetValue(target);
        throw new Exception("Missing field " + name);
    }

    private static void AssertRingBounds(TriangleMesh mesh, float x, float y, float radius)
    {
        Vector2[] vertices = mesh.vertices;
        float minX=vertices.Min(v=>v.x), maxX=vertices.Max(v=>v.x), minY=vertices.Min(v=>v.y), maxY=vertices.Max(v=>v.y);
        Near(x-radius,minX); Near(x+radius,maxX); Near(y-radius,minY); Near(y+radius,maxY);
    }
}
