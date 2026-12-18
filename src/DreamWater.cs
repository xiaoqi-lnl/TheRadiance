using UnityEngine;

namespace TheRadiance;

public sealed partial class Plugin
{
    private const int WaterW = 192, WaterH = 108;
    private readonly Color32[] waterPixels = new Color32[WaterW * WaterH];
    private Texture2D waterTexture;

    // Keep two small atlases for the lifetime of Futile, including mod reloads.
    private static FSprite DreamSurface(string name, int width, int height, out Texture2D texture)
    {
        var manager = Futile.atlasManager;
        if (manager.DoesContainAtlas(name))
        {
            var existing = manager.GetAtlasWithName(name);
            texture = (Texture2D)existing.texture;
            return new FSprite(existing.elements[0]);
        }
        texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[width * height];
        if (name == "radiance_dream_soft_panel")
        {
            for (int y=0; y<height; y++)
            for (int x=0; x<width; x++)
            {
                float edge = DreamBlend.Edge(x, width, 32) * DreamBlend.Edge(y, height, 12);
                pixels[y*width+x] = new Color32(255,255,255,(byte)(255*edge));
            }
        }
        texture.SetPixels32(pixels);
        texture.Apply(false);
        return new FSprite(manager.LoadAtlasFromTexture(name, texture, false).elements[0]);
    }

    private void DrawWater(Vector2 size, Vector2 player, float mix)
    {
        wave.isVisible = mix > 0;
        if (!wave.isVisible) return;
        DivineProgression.TryGetTier(dreamPlayer, out int tier);
        float radius = SelfGlowRules.RadiusForTier(tier, selfGlowTier1To3Radius.Value,
            selfGlowTier4To6Radius.Value, selfGlowTier7To9Radius.Value, selfGlowTier10Radius.Value);
        float dx = size.x/WaterW, dy = size.y/WaterH;
        // Keep the entire bilinear sampling footprint out of the clear circle.
        float clear = radius + Mathf.Sqrt(dx*dx+dy*dy);
        float time = age*.022f;
        for (int y=0; y<WaterH; y++)
        {
            float py = (y+.5f)*dy;
            float sway = Mathf.Sin(py*.021f+time*.7f);
            for (int x=0; x<WaterW; x++)
            {
                float px = (x+.5f)*dx;
                float d2 = (px-player.x)*(px-player.x)+(py-player.y)*(py-player.y);
                int i=y*WaterW+x;
                if (d2<=clear*clear) { waterPixels[i]=default; continue; }
                float mask=DreamBlend.Smooth((Mathf.Sqrt(d2)-clear)/90f);
                float bend=Mathf.Sin(px*.019f+sway+time*.56f);
                float ripple=Mathf.Sin(py*.068f+1.6f*bend-time)
                           +.55f*Mathf.Sin(px*.026f+py*.046f+time*.74f+sway);
                float crest=Mathf.Max(0, ripple-.38f);
                waterPixels[i]=new Color32(255,242,177,(byte)(mask*crest*crest*9));
            }
        }
        waterTexture.SetPixels32(waterPixels);
        waterTexture.Apply(false);
        Put(wave, size*.5f, 1, mix);
        wave.scaleX=size.x/wave.element.sourceSize.x;
        wave.scaleY=size.y/wave.element.sourceSize.y;
    }
}
