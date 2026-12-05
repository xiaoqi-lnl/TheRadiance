using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using UnityEngine;
using DrawingGraphics = System.Drawing.Graphics;

/// <summary>Exercises the actual HomingOrb constructor, Futile sprites, and DrawSprites with isolated atlas metadata.</summary>
internal static class HomingOrbArtworkNativeCases
{
    private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private const string GameRoot = @"D:\SteamLibrary\steamapps\common\Rain World";
    private const string ModRoot = @"D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance";
    private static int orbLoaderCalls;

    internal static void Run(Room room,
        Func<FAtlasElement, CosmeticSprite> makeOrb,
        Func<CosmeticSprite, Room, Tuple<RoomCamera.SpriteLeaser, RoomCamera>> makeView)
    {
        string sourcePath = ResolveInstalledOrb();
        using (var pixels = new Bitmap(sourcePath))
        {
            Check(pixels.Width == 64 && pixels.Height == 64, "installed Orb PNG dimensions changed");
            int transparent = 0, visible = 0;
            for (int y = 0; y < pixels.Height; y++)
                for (int x = 0; x < pixels.Width; x++)
                    if (pixels.GetPixel(x, y).A == 0) transparent++; else visible++;
            Check(transparent > 0 && visible > 0, "installed Orb PNG must retain its alpha silhouette and visible pixels");

            FAtlasElement art = RegisterElement("theradiance_skill_orb_art_v1", pixels.Width, pixels.Height);
            FAtlasElement loadedArt = LoadSkillArtworkFromResolvedPng(sourcePath, art);
            Check(ReferenceEquals(loadedArt, art), "SkillArtwork Orb() must return the atlas element for the resolved installed PNG");
            var orb = makeOrb(loadedArt);
            Check(ReferenceEquals(Get(orb, "artwork"), loadedArt), "actual HomingOrb constructor must retain the supplied FAtlasElement");
            Near(10, (float)Get(orb, "damage"), "unchanged projectile damage");
            Near(100, (float)Get(orb, "explosionRadius"), "unchanged collision radius");
            Near(12, (float)Get(orb, "speed"), "unchanged projectile speed");
            Check((int)Get(orb, "lifetimeTicks") == 160, "unchanged projectile lifetime");
            var view = makeView(orb, room);
            var lease = view.Item1; var camera = view.Item2;

            CheckEmissiveLayer(lease, camera);
            var repeated = makeView(orb, room);
            orb.AddToContainer(repeated.Item1, repeated.Item2, null);
            CheckEmissiveLayer(repeated.Item1, repeated.Item2);

            Draw(orb, lease, camera, .5f);
            Check(lease.sprites.Length == 1, "custom-art Orb must not add a circular FlatLight backing layer");
            FSprite halo = null, main = null;
            foreach (var sprite in lease.sprites)
            {
                if (ReferenceEquals(sprite.element, art)) main = sprite;
                if (sprite.shader == camera.game.rainWorld.Shaders["FlatLight"]) halo = sprite;
            }
            Check(main != null, "SpriteLeaser must contain the supplied artwork atlas element");
            Check(halo == null, "custom-art Orb must not contain a FlatLight backing layer");
            Near(0, main.element.uvRect.x, "whole-image UV x"); Near(0, main.element.uvRect.y, "whole-image UV y");
            Near(1, main.element.uvRect.width, "whole-image UV width"); Near(1, main.element.uvRect.height, "whole-image UV height");
            Near(32, main.width, "custom art effective FSprite width"); Near(32, main.height, "custom art effective FSprite height");
            Check(ReferenceEquals(lease.sprites[0], main), "custom art is the only custom-path sprite");
            Check(main.shader != camera.game.rainWorld.Shaders["FlatLight"], "main artwork must not use the halo shader");
            Near(.5f, main.anchorX, "center rotation anchor x"); Near(.5f, main.anchorY, "center rotation anchor y");
            Near(1, main.color.r, "art red tint"); Near(1, main.color.g, "art green tint"); Near(1, main.color.b, "art blue tint"); Near(1, main.alpha, "art sprite alpha");
            Near(13.5f, main.rotation, "half-tick production draw angle");
            orb.lastPos=new Vector2(200,260);orb.pos=new Vector2(210,280);
            orb.DrawSprites(lease,camera,.5f,new Vector2(17,29));
            Near(188,main.x,"emissive Orb retains world-to-camera x");
            Near(241,main.y,"emissive Orb retains world-to-camera y");

            int ageBeforeDraw = (int)Get(orb, "age");
            Vector2 velocityBeforeDraw = (Vector2)Get(orb, "vel");
            int hitCountBeforeDraw = (int)Get(orb, "hit").GetType().GetProperty("Count").GetValue(Get(orb, "hit"));
            var secondCameraView = makeView(orb, room);
            Draw(orb, secondCameraView.Item1, secondCameraView.Item2, .5f);
            CheckEmissiveLayer(secondCameraView.Item1, secondCameraView.Item2);
            Near(main.rotation, secondCameraView.Item1.sprites[0].rotation, "same-tick multiple-camera angle");
            Check((int)Get(orb, "age") == ageBeforeDraw, "sprite draws must not advance orb age");
            Check(((Vector2)Get(orb, "vel")).x == velocityBeforeDraw.x && ((Vector2)Get(orb, "vel")).y == velocityBeforeDraw.y, "sprite draws must not change projectile velocity");
            object currentHits = Get(orb, "hit");
            Check((int)currentHits.GetType().GetProperty("Count").GetValue(currentHits) == hitCountBeforeDraw, "sprite draws must not add hit targets");
            Check(orbLoaderCalls == 1, "orb draw calls must not reload or regenerate the cached artwork");

            room.game.pauseUpdate = true;
            Draw(orb, lease, camera, .9f);
            Near(13.5f, main.rotation, "paused production draw holds the last presented fractional angle");
            Draw(orb, secondCameraView.Item1, secondCameraView.Item2, .1f);
            Near(13.5f, secondCameraView.Item1.sprites[0].rotation, "paused second camera ignores interpolation");
            room.game.pauseUpdate = false;
            Draw(orb, lease, camera, .1f);
            Near(13.5f, main.rotation, "same-age resume with lower interpolation cannot snap backwards");
            Draw(orb, lease, camera, .9f);
            Near(24.3f, main.rotation, "active pose advances after interpolated time catches up");
            Set(orb, "age", 1);
            Draw(orb, lease, camera, 0f);
            Near(27f, main.rotation, "production art advances 27 degrees after one active tick");
            Set(orb, "age", 10);
            Draw(orb, lease, camera, 0f);
            Near(270f, main.rotation, "production art turns 270 degrees after a quarter active second");
            WriteAlphaBackgroundPreview(pixels, "artifacts/orb-fringe-20261203/orb-alpha-on-light-dark.png");
            Set(orb, "age", 40);
            Draw(orb, lease, camera, 0f);
            Near(1080f, main.rotation, "production art turns three revolutions after one active second");

            var landscape = RegisterElement("CNativeLandscapeOrbFixture", 128, 64);
            var rectangular = makeOrb(landscape); var rectangularView = makeView(rectangular, room);
            Draw(rectangular, rectangularView.Item1, rectangularView.Item2, 0f);
            Near(32, rectangularView.Item1.sprites[0].width, "landscape art fitted width");
            Near(16, rectangularView.Item1.sprites[0].height, "landscape art aspect-preserving height");

            var fallback = makeOrb(null); var fallbackView = makeView(fallback, room);
            Draw(fallback, fallbackView.Item1, fallbackView.Item2, 0f);
            Check(fallbackView.Item1.sprites[0].element.name == "Futile_White", "missing art retains procedural main sprite");
            Check(fallbackView.Item2.ReturnFContainer("Midground").GetChildIndex(fallbackView.Item1.sprites[0]) >= 0,
                "missing art retains CosmeticSprite's original Midground container");
            Near(12, fallbackView.Item1.sprites[0].width, "missing art keeps original 12px fallback");
            Check(fallbackView.Item1.sprites[1].shader == fallbackView.Item2.game.rainWorld.Shaders["FlatLight"], "missing art keeps original halo layer");
            Near(26, fallbackView.Item1.sprites[1].width, "missing art keeps original 26px halo");
            Near(.5f, fallbackView.Item1.sprites[1].alpha, "missing art keeps original halo alpha");
            var explicitOrb = makeOrb(loadedArt); var explicitView = makeView(explicitOrb, room);
            FContainer requested = explicitView.Item2.ReturnFContainer("Midground");
            explicitOrb.AddToContainer(explicitView.Item1, explicitView.Item2, requested);
            Check(requested.GetChildIndex(explicitView.Item1.sprites[0]) >= 0,
                "explicit caller container must be respected for custom artwork");
        }
    }

    private static void CheckEmissiveLayer(RoomCamera.SpriteLeaser lease, RoomCamera camera)
    {
        var layers=(FContainer[])typeof(RoomCamera).GetField("SpriteLayers",Hidden).GetValue(camera);
        var indices=(Dictionary<string,int>)typeof(RoomCamera).GetField("SpriteLayerIndex",Hidden).GetValue(camera);
        int actual=Array.IndexOf(layers,lease.sprites[0].container);
        foreach(string earlier in new[]{"Foreground","ForegroundLights","Water"})
            Check(actual>indices[earlier],"emissive Orb must draw after "+earlier+"; later terrain/mask-dependent passes can cover a Foreground Orb");
        Check(actual==indices["GrabShaders"],"Orb uses the last camera-zoomed world layer, not unzoomed UI");
        Check(actual<indices["Bloom"]&&actual<indices["HUD"],"Orb must stay below global bloom and UI");
        // Even lights/fog inserted later must remain below the projectile's stage.
        foreach(string earlier in new[]{"Foreground","ForegroundLights"})
        {
            var overlay=new FSprite("Futile_White");camera.ReturnFContainer(earlier).AddChild(overlay);
            Check(Array.IndexOf(layers,overlay.container)<actual,"late-added scene overlay must stay below Orb");
            overlay.RemoveFromContainer();
        }
    }

    private static FAtlasElement LoadSkillArtworkFromResolvedPng(string expectedPath, FAtlasElement fixtureElement)
    {
        var oldMods = ModManager.ActiveMods;
        var root = typeof(RWCustom.Custom).GetField("rootFolderDirectory", Hidden);
        object oldRoot = root.GetValue(null);
        try
        {
            orbLoaderCalls = 0;
            root.SetValue(null, GameRoot);
            ModManager.ActiveMods = new List<ModManager.Mod>
            {
                new ModManager.Mod { path = ModRoot, hasNewestFolder = Directory.Exists(Path.Combine(ModRoot, "newest")) }
            };
            object artwork = Activator.CreateInstance(typeof(TheRadiance.Plugin).Assembly.GetType("TheRadiance.SkillArtwork", true), Hidden, null,
                new object[]
                {
                    "illustrations/radiance_orb.png", "", "", new Action<string>(_ => { }),
                    new Func<string, string>(AssetManager.ResolveFilePath),
                    new Func<string, string, FAtlasElement>((resolved, atlas) =>
                    {
                        Check(string.Equals(Path.GetFullPath(resolved), Path.GetFullPath(expectedPath), StringComparison.OrdinalIgnoreCase),
                            "SkillArtwork must receive the native AssetManager physical path");
                        Check(atlas == "theradiance_skill_orb_art_v1", "Orb loader must use its unique atlas name");
                        orbLoaderCalls++;
                        return fixtureElement;
                    })
                }, null);
            var method = artwork.GetType().GetMethod("Orb", Hidden);
            var first = (FAtlasElement)method.Invoke(artwork, null);
            var again = (FAtlasElement)method.Invoke(artwork, null);
            Check(orbLoaderCalls == 1, "Orb artwork must load once and use the cached element");
            Check(ReferenceEquals(first, again), "Orb artwork cache must return the original element");
            return first;
        }
        finally
        {
            ModManager.ActiveMods = oldMods;
            root.SetValue(null, oldRoot);
        }
    }

    private static string ResolveInstalledOrb()
    {
        var oldMods = ModManager.ActiveMods;
        var root = typeof(RWCustom.Custom).GetField("rootFolderDirectory", Hidden);
        object oldRoot = root.GetValue(null);
        try
        {
            root.SetValue(null, GameRoot);
            ModManager.ActiveMods = new List<ModManager.Mod>
            {
                new ModManager.Mod { path = ModRoot, hasNewestFolder = Directory.Exists(Path.Combine(ModRoot, "newest")) }
            };
            string resolved = AssetManager.ResolveFilePath("illustrations/radiance_orb.png");
            string expected = Path.GetFullPath(Path.Combine(ModRoot, "illustrations", "radiance_orb.png"));
            Check(string.Equals(Path.GetFullPath(resolved), expected, StringComparison.OrdinalIgnoreCase),
                "native AssetManager resolver returned a path outside the isolated installed-mod fixture: " + resolved);
            Check(File.Exists(resolved), "native AssetManager resolver path must exist");
            return resolved;
        }
        finally
        {
            ModManager.ActiveMods = oldMods;
            root.SetValue(null, oldRoot);
        }
    }

    private static FAtlasElement RegisterElement(string name, int width, int height)
    {
        var element = new FAtlasElement
        {
            name = name,
            sourceSize = new Vector2(width, height),
            sourcePixelSize = new Vector2(width, height),
            sourceRect = new Rect(0, 0, width, height),
            uvRect = new Rect(0, 0, 1, 1),
            uvTopLeft = new Vector2(0, 1), uvTopRight = new Vector2(1, 1),
            uvBottomRight = new Vector2(1, 0), uvBottomLeft = new Vector2(0, 0)
        };
        var all = (Dictionary<string, FAtlasElement>)typeof(FAtlasManager).GetField("_allElementsByName", Hidden).GetValue(Futile.atlasManager);
        all.Add(name, element);
        return element;
    }

    private static void Draw(CosmeticSprite orb, RoomCamera.SpriteLeaser lease, RoomCamera camera, float timeStacker)
        => orb.DrawSprites(lease, camera, timeStacker, Vector2.zero);

    private static object Get(object instance, string field)
        => instance.GetType().GetField(field, Hidden).GetValue(instance);

    private static void Set(object instance, string field, object value)
        => instance.GetType().GetField(field, Hidden).SetValue(instance, value);

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Near(double expected, double actual, string label)
    {
        if (Math.Abs(expected - actual) > .001) throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
    }

    private static void WriteProductionPreview(Bitmap source, FSprite productionSprite, float scale, string path)
    {
        const int panelW = 180, panelH = 160;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using (var sheet = new Bitmap(panelW * 4, panelH))
        using (var graphics = DrawingGraphics.FromImage(sheet))
        using (var header = new Font("Segoe UI", 8))
        using (var note = new Font("Segoe UI", 8))
        using (var text = new SolidBrush(System.Drawing.Color.Gainsboro))
        using (var background = new SolidBrush(System.Drawing.Color.FromArgb(31, 34, 42)))
        using (var oldHalo = new SolidBrush(System.Drawing.Color.FromArgb(128, 255, 170, 30)))
        using (var marker = new SolidBrush(System.Drawing.Color.Cyan))
        using (var centerFormat = new StringFormat { Alignment = StringAlignment.Center })
        {
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            string[] labels = { "Before 12px / glow", "New 32px / 0 deg", "Active .25s / 270 deg", "Paused / same angle" };
            for (int i = 0; i < 4; i++)
            {
                int x = i * panelW; float cx = x + panelW * .5f, cy = 82f;
                graphics.FillRectangle(background, x, 0, panelW, panelH);
                graphics.DrawString(labels[i], header, text, new RectangleF(x, 8, panelW, 16), centerFormat);
                if (i == 0)
                {
                    DrawArtwork(source, graphics, cx, cy, 12f, 12f, 0f, scale);
                    DrawHalo(graphics, cx, cy, 26f, scale, oldHalo);
                }
                else
                {
                    float angle = i >= 2 ? productionSprite.rotation : 0f;
                    DrawArtwork(source, graphics, cx, cy, productionSprite.width, productionSprite.height, angle, scale);
                    if (i >= 2)
                    {
                        var markerState = graphics.Save();
                        graphics.TranslateTransform(cx, cy);
                        graphics.RotateTransform(-angle);
                        graphics.FillEllipse(marker, -1.5f, -14f, 3f, 3f);
                        graphics.Restore(markerState);
                    }
                }
                graphics.DrawString("SpriteLeaser geometry ×3", note, text, new RectangleF(x, panelH - 18, panelW, 14), centerFormat);
            }
            sheet.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    private static void WriteAlphaBackgroundPreview(Bitmap source, string path)
    {
        const int panel = 160;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        using (var sheet = new Bitmap(panel * 2, panel))
        using (var graphics = DrawingGraphics.FromImage(sheet))
        using (var header = new Font("Segoe UI", 9))
        using (var brush = new SolidBrush(System.Drawing.Color.FromArgb(35, 38, 46)))
        using (var format = new StringFormat { Alignment = StringAlignment.Center })
        {
            graphics.Clear(System.Drawing.Color.White);
            graphics.FillRectangle(brush, 0, 0, panel, panel);
            graphics.DrawString("Actual 64px PNG / 32px sprite", header, Brushes.White, new RectangleF(0, 8, panel, 18), format);
            graphics.DrawString("same PNG / pale background", header, Brushes.Black, new RectangleF(panel, 8, panel, 18), format);
            DrawArtwork(source, graphics, panel / 2f, panel / 2f + 8, 32, 32, 0, 3f);
            DrawArtwork(source, graphics, panel + panel / 2f, panel / 2f + 8, 32, 32, 0, 3f);
            sheet.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }
    }

    private static void DrawArtwork(Bitmap source, DrawingGraphics graphics, float cx, float cy, float width, float height, float angle, float scale)
    {
        var state = graphics.Save();
        graphics.TranslateTransform(cx, cy);
        graphics.RotateTransform(-angle);
        using (var attributes = new System.Drawing.Imaging.ImageAttributes())
        {
            var matrix = new System.Drawing.Imaging.ColorMatrix(); matrix.Matrix33 = 1f;
            attributes.SetColorMatrix(matrix);
            graphics.DrawImage(source, new Rectangle((int)Math.Round(-width * scale * .5f), (int)Math.Round(-height * scale * .5f), (int)Math.Round(width * scale), (int)Math.Round(height * scale)),
                0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
        }
        graphics.Restore(state);
    }

    private static void DrawHalo(DrawingGraphics graphics, float cx, float cy, float diameter, float scale, SolidBrush brush)
    {
        graphics.FillEllipse(brush, cx - diameter * scale * .5f, cy - diameter * scale * .5f, diameter * scale, diameter * scale);
    }
}
