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

