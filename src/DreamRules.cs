using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace TheRadiance;

internal static class DreamBlend
{
    internal static float Smooth(float t) => t <= 0 ? 0 : t >= 1 ? 1 : t*t*(3-2*t);
    internal static float Edge(int pos, int size, int feather) =>
        Smooth(Math.Min(pos, size-1-pos)/(float)feather);
    internal static float Voice(int age, int remaining, bool last) =>
        Smooth((age-1)/32f) * (last ? Smooth((remaining-1)/40f) : 1f);
}

internal enum DreamAction { None, Read, Set, Travel }
internal sealed class DreamInput
{
    internal DreamAction Mode;
    internal int Ticks;
    internal bool Locked;
    internal void Cancel(bool down) { Mode = DreamAction.None; Ticks = 0; Locked = down; }
    internal DreamAction Step(bool down, int y, bool valid, bool chargePlaying = false)
    {
        if (!down || !valid) { Cancel(down); return DreamAction.None; }
        if (Locked) return DreamAction.None;
        var intent = y < 0 ? DreamAction.Set : y > 0 ? DreamAction.Travel : DreamAction.Read;
        if (Mode == DreamAction.None || (Mode == DreamAction.Read && Ticks < 18 && y != 0))
        {
            Mode = intent; Ticks = 0;
        }
        // Latch a gate chord until E is released; reversing direction cancels.
        if (Mode != intent && y != 0) { Cancel(true); return DreamAction.None; }
        if (++Ticks < (Mode == DreamAction.Read ? 65 : 60) || (Mode == DreamAction.Read && chargePlaying)) return DreamAction.None;
        var result = Mode; Cancel(true); return result;
    }
}

internal sealed class DreamPoint
{
    private const string Prefix = "THERADIANCE_DREAM_V1<mwB>";
    internal string Region, Room;
    internal int X, Y, Camera;
    internal void Store(List<string> entries)
    {
        string data = FormattableString.Invariant($"{Prefix}{Region}|{Room}|{X}|{Y}|{Camera}");
        entries.RemoveAll(x => x != null && x.StartsWith(Prefix, StringComparison.Ordinal));
        entries.Add(data);
    }
    internal static DreamPoint Read(List<string> entries)
    {
        var s = entries?.FirstOrDefault(x => x != null && x.StartsWith(Prefix, StringComparison.Ordinal));
        if (s == null) return null;
        var a = s.Substring(Prefix.Length).Split('|');
        bool Int(string v, out int n) => int.TryParse(v, NumberStyles.None, CultureInfo.InvariantCulture, out n);
        if (a.Length != 5 || !Regex.IsMatch(a[0], @"^[\w-]+$") || !Regex.IsMatch(a[1], @"^[\w-]+$") ||
           !Int(a[2], out int x) || !Int(a[3], out int y) || !Int(a[4], out int cam)) return null;
        return new DreamPoint { Region = a[0], Room = a[1], X = x, Y = y, Camera = cam };
    }
}

internal static class DreamOracleFile
{
    /// <summary>Selects the dream dialogue file stem for an oracle by infection state, faith tier, and file availability.</summary>
    internal static string Select(string name, int tier, bool infected, Func<string, bool> exists)
    {
        if (infected && exists(name + "_infected")) return name + "_infected";
        if (tier >= 10 && exists(name + "_10")) return name + "_10";
        if (tier >= 7 && exists(name + "_7")) return name + "_7";
        return name;
    }
}

internal static class DreamPaletteRemap
{
    internal static float StrengthForPixel(int x, int y)
    {
        if (y < 0 || y >= 8 || x < 0 || x >= 32) return 0f;
        if (y == 7)
        {
            if (x == 0 || x == 1 || (x >= 4 && x <= 8)) return 0.82f;
            if (x == 2) return 0.35f;
            return 0f;
        }
        return 0.82f;
    }

    internal static void RemapToWarmGold(float r, float g, float b, float strength, out float outR, out float outG, out float outB)
    {
        r = Clamp01(r);
        g = Clamp01(g);
        b = Clamp01(b);
        strength = Clamp01(strength);
        if (strength <= 0f)
        {
            outR = r;
            outG = g;
            outB = b;
            return;
        }

        float lum = 0.2126f * r + 0.7152f * g + 0.0722f * b;
        float maxC = Math.Max(r, Math.Max(g, b));
        float energy = Clamp01(lum * 0.78f + maxC * 0.22f);

        float targetR, targetG, targetB;
        if (energy <= 0.35f)
        {
            float t = energy / 0.35f;
            targetR = Lerp(0.06f, 0.68f, t);
            targetG = Lerp(0.025f, 0.27f, t);
            targetB = Lerp(0.008f, 0.03f, t);
        }
        else if (energy <= 0.70f)
        {
            float t = (energy - 0.35f) / 0.35f;
            targetR = Lerp(0.68f, 0.98f, t);
            targetG = Lerp(0.27f, 0.62f, t);
            targetB = Lerp(0.03f, 0.12f, t);
        }
        else
        {
            float t = (energy - 0.70f) / 0.30f;
            targetR = Lerp(0.98f, 1.00f, t);
            targetG = Lerp(0.62f, 0.90f, t);
            targetB = Lerp(0.12f, 0.48f, t);
        }

        outR = r + (targetR - r) * strength;
        outG = g + (targetG - g) * strength;
        outB = b + (targetB - b) * strength;
    }

    private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    private static float Lerp(float a, float b, float t) => a + (b - a) * t;
}

internal static class DreamFocusGeometry
{
    internal readonly struct Ellipse
    {
        internal readonly float CenterX, CenterY, Rx, Ry, Angle;
        internal Ellipse(float centerX, float centerY, float rx, float ry, float angle)
        {
            CenterX = centerX;
            CenterY = centerY;
            Rx = rx;
            Ry = ry;
            Angle = angle;
        }
    }

    internal static Ellipse ComputeEllipse(float playerX, float playerY, bool hasTarget, float targetX, float targetY)
    {
        if (hasTarget)
        {
            float dx = targetX - playerX;
            float dy = targetY - playerY;
            float dist = (float)Math.Sqrt(dx * dx + dy * dy);
            if (dist <= 360f)
            {
                float cx = (playerX + targetX) * 0.5f;
                float cy = (playerY + targetY) * 0.5f;
                float angle = dist > 1f ? (float)Math.Atan2(dy, dx) : 0f;
                float rx = Math.Max(60f, Math.Min(240f, dist * 0.5f + 46f));
                float ry = Math.Max(52f, Math.Min(82f, 52f + dist * 0.12f));
                return new Ellipse(cx, cy, rx, ry, angle);
            }
        }
        return new Ellipse(playerX, playerY, 62f, 56f, 0f);
    }

    internal static float StarTrailFactor(float theta, float rotPhase, int lobes)
    {
        int n = Math.Max(1, lobes);
        float wave = 0.5f + 0.5f * (float)Math.Cos(theta * n - rotPhase);
        float trail = wave * wave * (float)Math.Sqrt(wave);
        return 0.14f + 0.86f * trail;
    }
}

