using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheRadiance;

public sealed partial class Plugin
{
    private const string DreamBlurAtlasName = "radiance_dream_focus_blur";
    private const int FocusSectors = 48;
    private const int FocusRings = 7;
    private const int SilkRingCount = 6;
    private const int SilkRingSegments = 56;
    private const float FocusFeather = 62f;
    private static readonly float[] FocusRingAlphas =
    {
        0f,
        0f,
        DreamBlend.Smooth(0.28f),
        DreamBlend.Smooth(0.62f),
        1f,
        1f,
        1f
    };
    private static readonly Color[] FocusRingTints =
    {
        Color.white,
        Color.white,
        new Color(1f, 0.98f, 0.95f),
        new Color(0.99f, 0.95f, 0.90f),
        new Color(0.97f, 0.92f, 0.86f),
        new Color(0.91f, 0.84f, 0.76f),
        new Color(0.76f, 0.66f, 0.56f)
    };
    private static readonly float[] SilkRingSpeeds = { 0.58f, -0.44f, 0.36f, -0.64f, 0.30f, -0.50f };
    private static readonly int[] SilkRingLobes = { 2, 3, 2, 3, 2, 1 };

    private FContainer dreamMotesContainer;
    private FContainer dreamFocusContainer;
    private TriangleMesh dreamBlurMesh;
    private FSprite dreamFocusGlow;
    private TriangleMesh[] dreamSilkRings;

    private GameObject dreamCaptureCamObj;
    private Camera dreamCaptureCam;
    private RenderTexture dreamRtQuarter, dreamRtEighth, dreamRtSixteenth, dreamRtTiny, dreamBlurRT;
    private int dreamRtScreenW, dreamRtScreenH;
    private readonly List<MeshRenderer> dreamDisabledRenderers = new(64);
    private bool dreamBlurActive, insideDreamCapture, dreamFocusSignalHooked;

    private Vector2 focusSmoothCenter;
    private float focusSmoothRx, focusSmoothRy, focusSmoothAngle;
    private bool focusSmoothInit;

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

    private static RenderTexture CreateBlurRT(int w, int h)
    {
        var rt = new RenderTexture(Math.Max(16, w), Math.Max(16, h), 0, RenderTextureFormat.ARGB32)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            antiAliasing = 1
        };
        rt.Create();
        return rt;
    }

    private static void DestroyRT(ref RenderTexture rt)
    {
        if (rt == null) return;
        rt.Release();
        UnityEngine.Object.Destroy(rt);
        rt = null;
    }

    private bool EnsureDreamBlurResources()
    {
        int sw = Math.Max(256, Futile.screen.pixelWidth);
        int sh = Math.Max(144, Futile.screen.pixelHeight);
        if (dreamBlurRT != null && dreamRtScreenW == sw && dreamRtScreenH == sh) return true;

        DestroyRT(ref dreamRtQuarter);
        DestroyRT(ref dreamRtEighth);
        DestroyRT(ref dreamRtSixteenth);
        DestroyRT(ref dreamRtTiny);
        DestroyRT(ref dreamBlurRT);
        if (Futile.atlasManager.DoesContainAtlas(DreamBlurAtlasName))
            Futile.atlasManager.ActuallyUnloadAtlasOrImage(DreamBlurAtlasName);

        dreamRtQuarter = CreateBlurRT(sw / 4, sh / 4);
        dreamRtEighth = CreateBlurRT(sw / 8, sh / 8);
        dreamRtSixteenth = CreateBlurRT(sw / 16, sh / 16);
        dreamRtTiny = CreateBlurRT(Math.Max(32, sw / 24), Math.Max(18, sh / 24));
        dreamBlurRT = CreateBlurRT(sw / 4, sh / 4);
        dreamRtScreenW = sw;
        dreamRtScreenH = sh;

        Futile.atlasManager.LoadAtlasFromTexture(DreamBlurAtlasName, dreamBlurRT, false);

        if (dreamCaptureCam == null)
        {
            dreamCaptureCamObj = new GameObject("RadianceDreamBlurCam") { hideFlags = HideFlags.HideAndDontSave };
            if (Futile.instance != null) dreamCaptureCamObj.transform.parent = Futile.instance.gameObject.transform;
            dreamCaptureCam = dreamCaptureCamObj.AddComponent<Camera>();
            dreamCaptureCam.enabled = false;
        }
        if (!dreamFocusSignalHooked && Futile.instance != null)
        {
            Futile.instance.SignalLateUpdate += CaptureDreamFocusBlur;
            dreamFocusSignalHooked = true;
        }
        return dreamBlurRT != null;
    }

    private static TriangleMesh CreateDreamBlurMesh()
    {
        var tris = new TriangleMesh.Triangle[(FocusRings - 1) * FocusSectors * 2];
        int t = 0;
        for (int r = 0; r < FocusRings - 1; r++)
        {
            for (int s = 0; s < FocusSectors; s++)
            {
                int sNext = (s + 1) % FocusSectors;
                int a = r * FocusSectors + s;
                int b = r * FocusSectors + sNext;
                int c = (r + 1) * FocusSectors + s;
                int d = (r + 1) * FocusSectors + sNext;
                tris[t++] = new TriangleMesh.Triangle(a, c, b);
                tris[t++] = new TriangleMesh.Triangle(b, c, d);
            }
        }
        return new TriangleMesh(DreamBlurAtlasName, tris, customColor: true, atlasedImage: false) { isVisible = false };
    }

    private static TriangleMesh CreateSilkRingMesh()
    {
        var tris = new TriangleMesh.Triangle[SilkRingSegments * 2];
        int t = 0;
        for (int s = 0; s < SilkRingSegments; s++)
        {
            int sNext = (s + 1) % SilkRingSegments;
            int a = s * 2;
            int b = s * 2 + 1;
            int c = sNext * 2;
            int d = sNext * 2 + 1;
            tris[t++] = new TriangleMesh.Triangle(a, c, b);
            tris[t++] = new TriangleMesh.Triangle(b, c, d);
        }
        return new TriangleMesh("Futile_White", tris, customColor: true, atlasedImage: true) { isVisible = false };
    }

    private void UpdateDreamFocus(RoomCamera c, Vector2 playerPos, float mix)
    {
        bool show = mix > 0.001f && dreamBlurMesh != null;
        dreamBlurActive = show;
        if (!show)
        {
            if (dreamBlurMesh != null) dreamBlurMesh.isVisible = false;
            if (dreamFocusGlow != null) dreamFocusGlow.isVisible = false;
            if (dreamSilkRings != null)
            {
                for (int i = 0; i < dreamSilkRings.Length; i++)
                    if (dreamSilkRings[i] != null) dreamSilkRings[i].isVisible = false;
            }
            focusSmoothInit = false;
            return;
        }

        int sw = Math.Max(256, Futile.screen.pixelWidth);
        int sh = Math.Max(144, Futile.screen.pixelHeight);
        if (dreamRtScreenW != sw || dreamRtScreenH != sh)
        {
            if (EnsureDreamBlurResources())
                dreamBlurMesh.element = Futile.atlasManager.GetElementWithName(DreamBlurAtlasName);
        }

        bool hasTarget = false;
        Vector2 targetPos = playerPos;
        if (dreamTarget != null && dreamTarget.room == dreamRoom && dreamTarget.firstChunk != null)
        {
            hasTarget = true;
            targetPos = dreamTarget.firstChunk.pos - c.pos;
        }
        else if (dreamRoom != null && Keeper(dreamRoom))
        {
            hasTarget = true;
            targetPos = KeeperPos - c.pos;
        }

        DreamFocusGeometry.Ellipse e = DreamFocusGeometry.ComputeEllipse(playerPos.x, playerPos.y, hasTarget, targetPos.x, targetPos.y);
        if (!focusSmoothInit || age <= 1)
        {
            focusSmoothCenter = new Vector2(e.CenterX, e.CenterY);
            focusSmoothRx = e.Rx;
            focusSmoothRy = e.Ry;
            focusSmoothAngle = e.Angle;
            focusSmoothInit = true;
        }
        else
        {
            const float k = 0.22f;
            focusSmoothCenter = Vector2.Lerp(focusSmoothCenter, new Vector2(e.CenterX, e.CenterY), k);
            focusSmoothRx = Mathf.Lerp(focusSmoothRx, e.Rx, k);
            focusSmoothRy = Mathf.Lerp(focusSmoothRy, e.Ry, k);
            focusSmoothAngle = Mathf.LerpAngle(focusSmoothAngle * Mathf.Rad2Deg, e.Angle * Mathf.Rad2Deg, k) * Mathf.Deg2Rad;
        }

        float smoothMix = DreamBlend.Smooth(Mathf.Clamp01(mix));
        Camera mainCam = Futile.instance?.camera;

        dreamBlurMesh.isVisible = true;
        float outerExtent = Mathf.Max(c.sSize.x, c.sSize.y) * 1.45f;
        float cosA = Mathf.Cos(focusSmoothAngle);
        float sinA = Mathf.Sin(focusSmoothAngle);

        float[] rxs =
        {
            focusSmoothRx * 0.88f,
            focusSmoothRx,
            focusSmoothRx + FocusFeather * 0.28f,
            focusSmoothRx + FocusFeather * 0.62f,
            focusSmoothRx + FocusFeather,
            focusSmoothRx + FocusFeather + 240f,
            outerExtent
        };
        float[] rys =
        {
            focusSmoothRy * 0.88f,
            focusSmoothRy,
            focusSmoothRy + FocusFeather * 0.28f,
            focusSmoothRy + FocusFeather * 0.62f,
            focusSmoothRy + FocusFeather,
            focusSmoothRy + FocusFeather + 220f,
            outerExtent
        };
        for (int r = 0; r < FocusRings; r++)
        {
            float rx = rxs[r];
            float ry = rys[r];
            Color vc = FocusRingTints[r];
            vc.a = FocusRingAlphas[r] * smoothMix;
            for (int s = 0; s < FocusSectors; s++)
            {
                float theta = s * (Mathf.PI * 2f / FocusSectors);
                float lx = rx * Mathf.Cos(theta);
                float ly = ry * Mathf.Sin(theta);
                Vector2 pt = focusSmoothCenter + new Vector2(lx * cosA - ly * sinA, lx * sinA + ly * cosA);
                int v = r * FocusSectors + s;
                dreamBlurMesh.MoveVertice(v, pt);
                if (mainCam != null)
                {
                    Vector3 vp = mainCam.WorldToViewportPoint(new Vector3(pt.x, pt.y, 0f));
                    dreamBlurMesh.UVvertices[v] = new Vector2(vp.x, vp.y);
                }
                else
                {
                    dreamBlurMesh.UVvertices[v] = new Vector2(
                        pt.x / Math.Max(1f, c.sSize.x),
                        pt.y / Math.Max(1f, c.sSize.y));
                }
                dreamBlurMesh.verticeColors[v] = vc;
            }
        }

        if (dreamFocusGlow != null)
        {
            dreamFocusGlow.isVisible = true;
            dreamFocusGlow.SetPosition(focusSmoothCenter);
            dreamFocusGlow.width = focusSmoothRx * 2.7f;
            dreamFocusGlow.height = focusSmoothRy * 2.7f;
            dreamFocusGlow.alpha = 0.17f * smoothMix;
        }

        if (dreamSilkRings != null)
        {
            float time = age / 40f;
            for (int r = 0; r < SilkRingCount && r < dreamSilkRings.Length; r++)
            {
                TriangleMesh mesh = dreamSilkRings[r];
                if (mesh == null) continue;
                mesh.isVisible = true;

                float rx = focusSmoothRx * (0.98f + r * 0.075f) + (r % 2 == 0 ? 5f : -2f);
                float ry = focusSmoothRy * (0.98f + r * 0.085f) + (r % 2 == 1 ? 6f : -2f);
                Vector2 ringCenter = focusSmoothCenter + new Vector2(
                    Mathf.Cos(time * 0.35f + r * 1.4f),
                    Mathf.Sin(time * 0.28f + r * 1.9f)) * (2.5f + r * 0.7f);
                float tilt = focusSmoothAngle + (r - 2.5f) * 0.16f + Mathf.Sin(time * 0.32f + r * 1.1f) * 0.07f;
                float cosT = Mathf.Cos(tilt);
                float sinT = Mathf.Sin(tilt);
                float rotPhase = time * SilkRingSpeeds[r] * SilkRingLobes[r] + r * 1.37f;

                for (int s = 0; s < SilkRingSegments; s++)
                {
                    float theta = s * (Mathf.PI * 2f / SilkRingSegments);
                    float ct = Mathf.Cos(theta);
                    float st = Mathf.Sin(theta);
                    float lx = rx * ct;
                    float ly = ry * st;
                    Vector2 pt = ringCenter + new Vector2(lx * cosT - ly * sinT, lx * sinT + ly * cosT);
                    Vector2 nLocal = new Vector2(ct / Math.Max(1f, rx), st / Math.Max(1f, ry)).normalized;
                    Vector2 normal = new Vector2(nLocal.x * cosT - nLocal.y * sinT, nLocal.x * sinT + nLocal.y * cosT).normalized;
                    float trail = DreamFocusGeometry.StarTrailFactor(theta, rotPhase, SilkRingLobes[r]);
                    float halfW = (0.45f + 0.75f * trail) * (r < 3 ? 1.0f : 0.82f);
                    mesh.MoveVertice(s * 2, pt - normal * halfW);
                    mesh.MoveVertice(s * 2 + 1, pt + normal * halfW);
                    Color col = Color.Lerp(new Color(1f, 0.86f, 0.56f), new Color(1f, 0.98f, 0.92f), trail);
                    col.a = smoothMix * (0.14f + 0.54f * trail) * (r < 3 ? 1.0f : 0.78f);
                    mesh.verticeColors[s * 2] = col;
                    mesh.verticeColors[s * 2 + 1] = col;
                }
            }
        }
    }

    private void CaptureDreamFocusBlur()
    {
        if (insideDreamCapture || !dreamBlurActive || dreamBlurMesh == null || !dreamBlurMesh.isVisible || dreamBlurRT == null || dreamCaptureCam == null)
            return;
        Camera mainCam = Futile.instance?.camera;
        if (mainCam == null) return;

        insideDreamCapture = true;
        RenderTexture prevActive = RenderTexture.active;
        dreamDisabledRenderers.Clear();
        try
        {
            Transform root = Futile.instance.gameObject.transform;
            int blurQueue = int.MaxValue;
            var renderers = root.GetComponentsInChildren<MeshRenderer>(includeInactive: false);
            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr.sharedMaterial != null && ReferenceEquals(mr.sharedMaterial.mainTexture, dreamBlurRT))
                {
                    blurQueue = mr.sharedMaterial.renderQueue;
                    break;
                }
            }
            if (blurQueue == int.MaxValue) return;

            for (int i = 0; i < renderers.Length; i++)
            {
                MeshRenderer mr = renderers[i];
                if (mr.enabled && mr.sharedMaterial != null && mr.sharedMaterial.renderQueue >= blurQueue)
                {
                    mr.enabled = false;
                    dreamDisabledRenderers.Add(mr);
                }
            }

            dreamCaptureCam.CopyFrom(mainCam);
            dreamCaptureCam.enabled = false;
            dreamCaptureCam.targetTexture = dreamRtQuarter;
            dreamCaptureCam.rect = new Rect(0f, 0f, 1f, 1f);
            dreamCaptureCam.aspect = mainCam.aspect;
            dreamCaptureCam.Render();

            for (int i = 0; i < dreamDisabledRenderers.Count; i++)
                if (dreamDisabledRenderers[i] != null) dreamDisabledRenderers[i].enabled = true;
            dreamDisabledRenderers.Clear();

            Graphics.Blit(dreamRtQuarter, dreamRtEighth);
            Graphics.Blit(dreamRtEighth, dreamRtSixteenth);
            Graphics.Blit(dreamRtSixteenth, dreamRtTiny);
            Graphics.Blit(dreamRtTiny, dreamRtEighth);
            Graphics.Blit(dreamRtEighth, dreamBlurRT);
        }
        finally
        {
            for (int i = 0; i < dreamDisabledRenderers.Count; i++)
                if (dreamDisabledRenderers[i] != null) dreamDisabledRenderers[i].enabled = true;
            dreamDisabledRenderers.Clear();
            if (dreamCaptureCam != null) dreamCaptureCam.targetTexture = null;
            RenderTexture.active = prevActive;
            insideDreamCapture = false;
        }
    }

    private void DisposeDreamFocusResources()
    {
        if (dreamFocusSignalHooked && Futile.instance != null)
            Futile.instance.SignalLateUpdate -= CaptureDreamFocusBlur;
        dreamFocusSignalHooked = false;
        dreamBlurActive = false;

        DestroyRT(ref dreamRtQuarter);
        DestroyRT(ref dreamRtEighth);
        DestroyRT(ref dreamRtSixteenth);
        DestroyRT(ref dreamRtTiny);
        DestroyRT(ref dreamBlurRT);
        dreamRtScreenW = dreamRtScreenH = 0;

        if (Futile.atlasManager != null && Futile.atlasManager.DoesContainAtlas(DreamBlurAtlasName))
            Futile.atlasManager.ActuallyUnloadAtlasOrImage(DreamBlurAtlasName);

        if (dreamCaptureCamObj != null)
        {
            UnityEngine.Object.Destroy(dreamCaptureCamObj);
            dreamCaptureCamObj = null;
            dreamCaptureCam = null;
        }
    }
}
