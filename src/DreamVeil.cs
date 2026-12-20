using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace TheRadiance;

public sealed partial class Plugin
{
    private FContainer veil;
    private FSprite shade, upper, lower, panel;
    private FLabel text, tip;
    private FSprite[] motes;
    private readonly Vector2[] origins = new Vector2[48];
    private Vector2 burstCenter;
    private FAtlasElement[] dust;
    private int age;
    private AudioLowPassFilter low;
    private AudioEchoFilter echo;
    private bool audioTried;
    private static readonly FieldInfo dreamPaletteTextureField = typeof(RoomCamera).GetField("paletteTexture", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly MethodInfo dreamApplyFadeMethod = typeof(RoomCamera).GetMethod("ApplyFade", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
    private RoomCamera dreamPaletteCamera;
    private float dreamPaletteMix;
    private bool insideDreamApplyFade;

    private void DreamApplyFade(On.RoomCamera.orig_ApplyFade orig, RoomCamera self)
    {
        bool prev = insideDreamApplyFade;
        insideDreamApplyFade = true;
        try { orig(self); }
        finally { insideDreamApplyFade = prev; }
    }

    private void DreamApplyPalette(On.RoomCamera.orig_ApplyPalette orig, RoomCamera self)
    {
        if (insideDreamApplyFade && self != null && ReferenceEquals(self, dreamPaletteCamera) && dreamPaletteMix > 0.001f)
            ApplyDreamWarmPalette(self, dreamPaletteMix);
        orig(self);
    }

    private static void ApplyDreamWarmPalette(RoomCamera camera, float mix)
    {
        Texture2D tex = dreamPaletteTextureField?.GetValue(camera) as Texture2D;
        if (tex == null || tex.width < 32 || tex.height < 8) return;
        Color[] pixels = tex.GetPixels();
        int width = tex.width;
        for (int y = 0; y < 8; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                float factor = DreamPaletteRemap.StrengthForPixel(x, y);
                if (factor <= 0f) continue;
                int idx = y * width + x;
                Color p = pixels[idx];
                DreamPaletteRemap.RemapToWarmGold(p.r, p.g, p.b, mix * factor, out float nr, out float ng, out float nb);
                pixels[idx] = new Color(nr, ng, nb, p.a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(updateMipmaps: false);
        Shader.SetGlobalTexture(RainWorld.ShadPropPalTex, tex);
    }

    private void RestoreDreamPalette()
    {
        RoomCamera prev = dreamPaletteCamera;
        bool hadMix = dreamPaletteMix > 0f;
        dreamPaletteCamera = null;
        dreamPaletteMix = 0f;
        if (hadMix && prev != null && prev.room != null && prev.currentPalette.texture != null)
        {
            try { dreamApplyFadeMethod?.Invoke(prev, null); }
            catch { }
        }
    }

    private void SyncDreamPalette(RoomCamera c, float mix)
    {
        float target = DreamBlend.Smooth(Mathf.Clamp01(mix));
        if (dreamPaletteCamera != null && !ReferenceEquals(dreamPaletteCamera, c))
            RestoreDreamPalette();
        if (c == null || c.room == null || c.currentPalette.texture == null)
            return;
        if (target <= 0.001f)
        {
            if (dreamPaletteMix > 0f) RestoreDreamPalette();
            return;
        }
        bool changed = !ReferenceEquals(dreamPaletteCamera, c)
            || Mathf.Abs(target - dreamPaletteMix) > 0.005f
            || (target >= 0.999f && dreamPaletteMix < 0.999f);
        if (!changed) return;
        dreamPaletteCamera = c;
        dreamPaletteMix = target;
        try { dreamApplyFadeMethod?.Invoke(c, null); }
        catch { }
    }
    private void ReleaseAudio()
    {
        if (low != null) { low.enabled = false; UnityEngine.Object.Destroy(low); }
        if (echo != null) { echo.enabled = false; UnityEngine.Object.Destroy(echo); }
        low = null; echo = null; audioTried = false;
    }
    private void Atmosphere(float mix)
    {
        if (!audioTried)
        {
            audioTried = true;
            var listener = UnityEngine.Object.FindObjectOfType<AudioListener>();
            if (listener == null) return;
            var go = listener.gameObject;
            if (!go.GetComponent<AudioLowPassFilter>())
            {
                low = go.AddComponent<AudioLowPassFilter>(); low.lowpassResonanceQ = 1;
            }
            if (!go.GetComponent<AudioEchoFilter>())
            {
                echo = go.AddComponent<AudioEchoFilter>(); echo.delay = 108; echo.decayRatio = .19f; echo.dryMix = 1;
            }
        }
        if (low != null) low.cutoffFrequency = 22000 * Mathf.Pow(.17f, mix);
        if (echo != null) echo.wetMix = .105f * mix;
    }
    private void ClearVeil()
    {
        dreamBlurActive = false;
        focusSmoothInit = false;
        dreamFocusContainer?.RemoveFromContainer();
        dreamFocusContainer = null;
        dreamBlurMesh = null;
        dreamFocusGlow = null;
        dreamSilkRings = null;
        dreamMotesContainer?.RemoveFromContainer();
        dreamMotesContainer = null;
        RestoreDreamPalette(); ReleaseAudio(); veil?.RemoveFromContainer(); veil = null; age = 0;
    }
    private static FAtlasElement Band(FAtlasElement source, float start, float height)
    {
        var f = source.Clone();
        float y = 1 - (start + height) / source.sourcePixelSize.y, h = height / source.sourcePixelSize.y;
        f.uvRect = new Rect(0, y, 1, h);
        f.uvBottomLeft = new Vector2(0, y); f.uvBottomRight = new Vector2(1, y);
        f.uvTopLeft = new Vector2(0, y + h); f.uvTopRight = new Vector2(1, y + h);
        f.sourceSize = f.sourcePixelSize = new Vector2(source.sourcePixelSize.x, height);
        f.sourceRect = new Rect(0, 0, source.sourcePixelSize.x, height);
        return f;
    }
    private void MakeVeil(RoomCamera c)
    {
        dust ??= RadianceDeathArtwork.Frames(radianceDeathArtwork.Get());
        var art = SkillArtwork.LoadElement(Path.Combine(dialogueRoot, "..", "illustrations", "radiance_dream.png"), "radiance_dream_frame");
        bool blurReady = EnsureDreamBlurResources();
        FContainer bloom = c.ReturnFContainer("Bloom");
        dreamMotesContainer = new FContainer();
        bloom.AddChild(dreamMotesContainer);
        motes = new FSprite[origins.Length];
        for (int i = 0; i < motes.Length; i++)
        {
            motes[i] = dust == null ? new FSprite("Futile_White") : new FSprite(dust[i % 6]);
            dreamMotesContainer.AddChild(motes[i]);
        }

        dreamFocusContainer = new FContainer();
        bloom.AddChild(dreamFocusContainer);
        if (blurReady)
        {
            dreamBlurMesh = CreateDreamBlurMesh();
            dreamFocusContainer.AddChild(dreamBlurMesh);
        }
        shade = new FSprite("pixel") { color = new Color32(255, 148, 36, 255) };
        dreamFocusContainer.AddChild(shade);
        dreamFocusGlow = new FSprite("Futile_White")
        {
            shader = c.game.rainWorld.Shaders["FlatLight"],
            color = new Color32(255, 170, 62, 255),
            isVisible = false
        };
        dreamFocusContainer.AddChild(dreamFocusGlow);
        dreamSilkRings = new TriangleMesh[SilkRingCount];
        for (int i = 0; i < SilkRingCount; i++)
        {
            dreamSilkRings[i] = CreateSilkRingMesh();
            dreamFocusContainer.AddChild(dreamSilkRings[i]);
        }

        veil = new FContainer(); c.ReturnFContainer("HUD2").AddChild(veil);
        FSprite Add(FSprite s) { veil.AddChild(s); return s; }
        panel = Add(DreamSurface("radiance_dream_soft_panel", 192, 48, out _));
        panel.color = new Color(.012f, .015f, .032f);
        upper = Add(new FSprite(Band(art, 0, 112)));
        lower = Add(new FSprite(Band(art, 388, 156)));
        text = new FLabel(RWCustom.Custom.GetFont(), ""); veil.AddChild(text);
        tip = new FLabel(RWCustom.Custom.GetFont(), ""); veil.AddChild(tip);
    }
    private static void Put(FSprite s, Vector2 pos, float scale, float alpha)
    { s.x = pos.x; s.y = pos.y; s.scale = scale; s.alpha = alpha; s.isVisible = alpha > .001f; }
    private void DrawVeil(RoomCamera c)
    {
        bool reading = words != null;
        bool charging = dreamInput.Mode != DreamAction.None;
        bool gate = point != null && point.Room == dreamRoom.abstractRoom.name;
        if (c.room != dreamRoom || (!reading && !charging && !gate && noticeTime == 0 && journey == null))
        {
            if (veil != null) ClearVeil(); return;
        }
        if (veil == null) MakeVeil(c);
        age++;
        Vector2 center = c.sSize * .5f, player = dreamPlayer.mainBodyChunk.pos - c.pos;
        float progress = dreamInput.Ticks / (dreamInput.Mode == DreamAction.Read ? 65f : 60f);
        float mix = reading ? Mathf.Min(1, age / 14f, page == words.Length - 1 ? remaining / 16f : 1) : 0;
        if (reading)
        {
            if (dreamVoice && dreamVoice.loop) dreamVoice.volume = DreamGain(true) * DreamBlend.Voice(age, remaining, page == words.Length-1);
            if (age==1) {burstCenter=DreamOrigin; Array.Clear(origins,0,origins.Length);}
            try { Atmosphere(mix); }
            catch (Exception ex) { ReleaseAudio(); audioTried = true; Logger.LogWarning(ex); }
        }
        SyncDreamPalette(c, mix);
        UpdateDreamFocus(c, player, mix);
        Put(shade, center, 1, .06f * mix); shade.scaleX = c.sSize.x; shade.scaleY = c.sSize.y;
        for (int i = 0; i < motes.Length; i++)
        {
            float t = age * .025f + i * 2.4f;
            Vector2 circle = new(Mathf.Cos(t), Mathf.Sin(t));
            var dot = motes[i];
            dot.rotation = age * (i % 2 == 0 ? 1.7f : -1.2f) + i * 73;
            if (reading)
            {
                // One radial pulse, followed by staggered emissions in room space.
                bool burst=i<24;
                int start=burst ? 1 : 2+(i-24)*3;
                int elapsed=age-start;
                if(elapsed<0) {dot.isVisible=false;continue;}
                int life=burst ? 86+i%6*6 : 72;
                int frame=burst ? elapsed : elapsed%life;
                if(frame>=life){dot.isVisible=false;continue;}
                if(frame==0) origins[i]=burst ? burstCenter : DreamOrigin;
                float u=frame/(float)life;
                float angle=i*2.39996f+(elapsed/life)*1.81f;
                float speed=.55f+Mathf.Repeat(i*.38197f,1)*.75f;
                Vector2 dir=new(Mathf.Cos(angle),Mathf.Sin(angle));
                float distance=(burst ? 244f : 94f)*speed*(1-Mathf.Exp(-u*(burst ? 6 : 3)));
                var offset=dir*distance+new Vector2(14*Mathf.Sin(7*u+angle)*u,
                    (burst ? 100 : 236)*speed*u);
                float alpha=Mathf.Clamp01((1-u)*3)*Mathf.Clamp01((frame+1)/(burst ? 2f : 6f));
                if(page==words.Length-1) alpha*=Mathf.Clamp01(remaining/12f);
                dot.rotation=angle*57.3f+frame*(i%2==0 ? 2.1f : -1.6f);
                Put(dot,origins[i]-c.pos+offset,(.14f+.09f*(i%6))*(1+.5f*u),alpha*(burst ? .88f : .73f));
            }
            else if (i < 7 && gate)
            {
                Put(dot, Anchor(point) - c.pos + Vector2.up * 24 + new Vector2(circle.x * 17, circle.y * 30), .14f, .53f);
            }
            else if (charging && i >= 7 && i < 23)
            {
                Put(dot, player + circle * (18 + 65 * (1 - progress)) * (.7f + i % 4 * .1f), .12f + .03f * (i % 3), .7f * progress);
            }
            else dot.isVisible = false;
        }
        // P2: y=85..305 at 1440p. Fit both ornaments inside the band.
        float width=c.sSize.x*.54f;
        float scale=Mathf.Min(width/upper.element.sourceSize.x,c.sSize.y*.00028f);
        var mid=new Vector2(center.x,c.sSize.y*.865f);
        Put(panel,mid,1,.78f*DreamBlend.Smooth(mix));
        panel.scaleX=width/panel.element.sourceSize.x;
        panel.scaleY=c.sSize.y*.088f/panel.element.sourceSize.y;
        Put(upper,mid+Vector2.up*c.sSize.y*.052f,scale,mix);
        Put(lower,mid-Vector2.up*c.sSize.y*.052f,scale,mix);
        text.isVisible = reading; text.alpha = mix; text.x = mid.x; text.y = mid.y;
        if (reading)
        {
            text.text = words[page];
            text.scale = Mathf.Min(1.35f, width * .76f / Mathf.Max(1, text.textRect.width), c.sSize.y*.065f / Mathf.Max(1, text.textRect.height));
        }
        tip.isVisible = !reading && (noticeTime > 0 || charging || journey != null);
        if (tip.isVisible)
        {
            tip.x = center.x; tip.y = 84;
            tip.text = charging ? (dreamInput.Mode == DreamAction.Set ? "设置梦门  ·  5" : dreamInput.Mode == DreamAction.Travel ? "返回梦门  ·  10" : "倾听梦语") : notice;
        }
    }
}

