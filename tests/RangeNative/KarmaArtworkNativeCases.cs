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
        Func<string, bool> exists = path => { attempted.Add(path); return File.Exists(path); };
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
        True(loaded.Count == 1 && loaded[0] == Path.GetFullPath(KarmaUserImage), "image loader must receive the resolved mod illustration path");
        Near(256, custom.sourceSize.x); Near(256, custom.sourceSize.y);
        Near(45f / 256f, meter.karmaSprite.scaleX); Near(45f / 256f, meter.karmaSprite.scaleY);
        Near(82, meter.karmaSprite.x); Near(61, meter.karmaSprite.y); Near(0.4f, meter.karmaSprite.alpha);
        True(meter.karmaSprite.color.r == 1f && meter.karmaSprite.color.g == 1f && meter.karmaSprite.color.b == 1f,
            "custom texture must keep its source colors through native white tint");
        object state = ((System.Collections.IDictionary)Field(artwork, "meters"))[meter];
        var frame = (TriangleMesh)Field(state, "Frame");
        True(frame != null && frame.isVisible, "ordinary native-style outer frame must be visible for unreinforced Karma");
        AssertRingBounds(frame, 82, 61, 22.5f);
        meter.Draw(0.5f);
        Call(artwork, "AfterDraw", meter);
        Equal(1, attempted.Count); Equal(1, loaded.Count);

        iconScale = 1.5f;
        meter.karmaSprite.scale = 1f;
        Call(artwork, "AfterDraw", meter);
        Near(45f / 256f * 1.5f, meter.karmaSprite.scaleX); Near(45f / 256f * 1.5f, meter.karmaSprite.scaleY);
        Near(0.4f, meter.karmaSprite.alpha);

        meter.showAsReinforced = true;
        meter.ringSprite = new FSprite("Futile_White") { color = new Color(1f, 0.7f, 0.2f), alpha = 0.6f };
        FSprite nativeReinforcement = meter.ringSprite;
        meter.karmaSprite.scale = 1f;
        Call(artwork, "AfterDraw", meter);
        True(ReferenceEquals(nativeReinforcement, meter.ringSprite) && nativeReinforcement.isVisible,
            "native reinforcement ring must remain untouched");
        True(!frame.isVisible, "ordinary frame must not cover the native reinforced ring");

        meter.displayKarma = new RWCustom.IntVector2(1, 9);
        FAtlasElement nativeLevel2 = Element("NativeLevel2", 41, 41);
        meter.karmaSprite.element = nativeLevel2;
        meter.karmaSprite.scale = 1f;
        Call(artwork, "AfterUpdateGraphic", meter);
        Call(artwork, "AfterDraw", meter);
        True(ReferenceEquals(nativeLevel2, meter.karmaSprite.element), "unfinished level 2 must retain its native glyph");
        True(!frame.isVisible, "native fallback must not retain the custom ordinary frame");
        Equal(2, attempted.Count); Equal(1, loaded.Count);
        Call(artwork, "AfterDraw", meter);
        Equal(2, attempted.Count);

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
        True(frame.isVisible, "returning to a level with artwork must restore its owned frame");
        Call(artwork, "AfterClearSprites", meter);
        True(ReferenceEquals(native, meter.karmaSprite.element), "HUD cleanup must restore the native glyph");
        True(frame.container == null, "HUD cleanup must remove the owned frame from its Futile container");

        Call(artwork, "AfterDraw", meter);
        state = ((System.Collections.IDictionary)Field(artwork, "meters"))[meter];
        frame = (TriangleMesh)Field(state, "Frame");
        Call(artwork, "Dispose");
        True(frame == null || frame.container == null, "component disposal must remove any surviving owned frame");
        True(ReferenceEquals(native, meter.karmaSprite.element), "component disposal must restore native artwork");
        WriteKarmaPreview(KarmaUserImage, 45f / 256f);

    }

    private static void WriteKarmaPreview(string imagePath, float productionScale)
    {
        Directory.CreateDirectory(Path.Combine("artifacts", "karma-artwork"));
        using (var source = new Bitmap(imagePath))
        using (var canvas = new Bitmap(500, 190))
        using (var graphics = System.Drawing.Graphics.FromImage(canvas))
        using (var backgroundA = new SolidBrush(System.Drawing.Color.FromArgb(30, 37, 49)))
        using (var backgroundB = new SolidBrush(System.Drawing.Color.FromArgb(40, 48, 62)))
        using (var ring = new Pen(System.Drawing.Color.FromArgb(235, 255, 245, 205), 3f))
        using (var text = new SolidBrush(System.Drawing.Color.White))
        using (var heading = new Font("Arial", 12, FontStyle.Bold))
        using (var body = new Font("Arial", 9, FontStyle.Regular))
        {
            graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            graphics.Clear(System.Drawing.Color.FromArgb(22, 28, 39));
            for (int y = 25; y < 170; y += 15)
                for (int x = 25; x < 170; x += 15)
                    graphics.FillRectangle(((x / 15 + y / 15) & 1) == 0 ? backgroundA : backgroundB, x, y, 15, 15);
            const float previewScale = 3f;
            float iconWidth = source.Width * productionScale * previewScale;
            float iconHeight = source.Height * productionScale * previewScale;
            float centerX = 97.5f, centerY = 97.5f;
            graphics.DrawImage(source, centerX - iconWidth / 2, centerY - iconHeight / 2, iconWidth, iconHeight);
            float radius = 22.5f * previewScale;
            graphics.DrawEllipse(ring, centerX - radius, centerY - radius, radius * 2, radius * 2);
            graphics.DrawString("Radiance Karma · level 1", heading, text, 190, 48);
            graphics.DrawString($"Real user PNG: {source.Width} × {source.Height}", body, text, 190, 76);
            graphics.DrawString($"Native fit: {45f / Math.Max(source.Width, source.Height):0.0000} × 45px", body, text, 190, 96);
            graphics.DrawString("Original alpha; native position and fade", body, text, 190, 116);
            graphics.DrawString("Rebuilt thin frame; native reinforce ring stays", body, text, 190, 136);
            graphics.DrawString("Offline software preview — not Unity/GPU capture", body, text, 190, 158);
            canvas.Save(Path.Combine("artifacts", "karma-artwork", "karma-01-native-footprint-preview.png"));
        }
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
