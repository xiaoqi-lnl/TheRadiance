using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace TheRadiance;

internal sealed class OracleScript
{
    internal string Key { get; private set; } = "";
    private string marker = "";
    private static readonly int[] Tiers = { 4, 7, 10 };

    // Each speaker owns a separate set of marks in the current world save.
    internal static OracleScript Select(string regular, int tier, bool infected, IList<string> history,
        Func<string, OracleScript> read)
    {
        string folder = regular.Substring(0, regular.IndexOf('/') + 1);
        string Marker(string scene) => "THERADIANCE_DIALOGUE_V1_" + folder.TrimEnd('/') + "_" + scene + "<mwB>1";
        OracleScript Load(string key, string mark)
        {
            var script = read(key);
            script.Key = key;
            script.marker = mark;
            return script;
        }
        if (regular != folder + "first_meeting" && history != null)
        {
            if (infected)
            {
                string first = Marker("infected");
                bool seen = history.Contains(first);
                var infection = Load(folder + (seen ? "infected_revisit" : "infected"), seen ? "" : first);
                if (infection.Lines.Count > 0) return infection;
            }
            foreach (int level in Tiers)
            {
                if (level > tier) break;
                string scene = "tier_" + level;
                string mark = Marker(scene);
                if (history.Contains(mark)) continue;
                var special = Load(folder + scene, mark);
                if (special.Lines.Count > 0) return special;
            }
        }
        return Load(regular, "");
    }

    internal void MarkQueued(IList<string> history)
    {
        if (marker.Length > 0 && !history.Contains(marker)) history.Add(marker);
    }

    internal static string ReturnFile(int encounters) =>
        encounters >= 3 ? "pebbles/revisit" : "pebbles/second_meeting";

    internal static int EvictionClock(int ticks, bool returning, bool here)
    {
        if (returning && (ticks == 250 || (ticks == 249 && here))) return 251;
        return Math.Min(ticks, 600);
    }

    internal readonly List<(string Text, int Wait)> Lines = new();
    private string mode = "replace";
    private int after = -1;
    private static readonly Regex condition = new(@"^\[如果\s*(神格|信仰)\s*(>=|<=|==|!=|>|<|=)\s*(\d+(?:\.\d+)?)\]$");
    private static readonly Regex delay = new(@"^\[等待\s*(\d+(?:\.\d+)?)\]$");

    internal static OracleScript Read(string path, Func<int> tier, Func<double> faith)
    {
        var result = new OracleScript();
        if (!File.Exists(path)) return result;
        bool inIf = false, matches = false, alternate = false, header = true, hasMode = false;
        int wait = 0, number = 0;
        FormatException Error(string why) => new($"第 {number} 行：{why}");
        foreach (var raw in File.ReadAllLines(path, new UTF8Encoding(false, true)))
        {
            number++;
            string s = raw.Trim();
            if (s.Length == 0 || s.StartsWith("//", StringComparison.Ordinal)) continue;
            if (s.StartsWith("#", StringComparison.Ordinal))
            {
                if (!header) throw Error("指令要写在正文前");
                var parts = Regex.Split(s, @"\s+");
                if (parts.Length == 2 && parts[0] == "#mode" && !hasMode &&
                    (parts[1] == "replace" || parts[1] == "append" || parts[1] == "insert"))
                { result.mode = parts[1]; hasMode = true; continue; }
                if (parts.Length == 2 && parts[0] == "#after" && result.after < 0 &&
                    int.TryParse(parts[1], out int n) && n >= 0)
                { result.after = n; continue; }
                throw Error("未知或重复的指令");
            }
            header = false;
            var match = condition.Match(s);
            if (match.Success)
            {
                if (inIf) throw Error("不支持嵌套条件");
                double value = match.Groups[1].Value == "神格" ? tier() : faith();
                double limit = double.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
                matches = match.Groups[2].Value switch {
                    ">=" => value >= limit, "<=" => value <= limit, ">" => value > limit,
                    "<" => value < limit, "!=" => value != limit, _ => value == limit };
                inIf = true; alternate = false; continue;
            }
            if (s == "[否则]")
            {
                if (!inIf || alternate) throw Error("多余的否则");
                alternate = true; continue;
            }
            if (s == "[结束]")
            {
                if (!inIf) throw Error("多余的结束");
                inIf = false; continue;
            }
            var pause = delay.Match(s);
            if (s.StartsWith("[", StringComparison.Ordinal) && !pause.Success) throw Error("无法识别的条件或等待");
            if (inIf && matches == alternate) continue;
            if (pause.Success)
            {
                decimal seconds = decimal.Parse(pause.Groups[1].Value, CultureInfo.InvariantCulture);
                if (seconds > 60 || wait + seconds * 40 > 2400) throw Error("单次等待最多 60 秒");
                wait += (int)Math.Round(seconds * 40); continue;
            }
            result.Lines.Add((s,wait)); wait = 0;
        }
        if (inIf || wait != 0) throw Error("缺少结束或等待后的台词");
        if ((result.mode == "insert") != (result.after >= 0)) throw Error("insert 需要配套 #after N");
        return result;
    }

    // Work on a copy. Preserve non-text events and their order, even during replacement.
    internal List<T> Merge<T>(List<T> original, Predicate<T> isText, Func<string,int,T> create)
    {
        if (Lines.Count == 0) return original;
        var output = new List<T>(original);
        int count = original.FindAll(isText).Count;
        if (after > count) throw new FormatException($"#after {after} 超出原文 {count} 句");
        var custom = Lines.ConvertAll(l => create(l.Text, l.Wait));
        if (mode == "replace")
        {
            output.Clear();
            int next = 0, remaining = count;
            foreach (T item in original)
            {
                if (!isText(item)) { output.Add(item); continue; }
                if (next < custom.Count) output.Add(custom[next++]);
                if (--remaining == 0) while (next < custom.Count) output.Add(custom[next++]);
            }
            if (count == 0) output.AddRange(custom);
        }
        else
        {
            int index = 0, target = mode == "append" ? count : after;
            if (target == 0) index = count == 0 ? output.Count : output.FindIndex(isText);
            else while (target-- > 0) index = output.FindIndex(index, isText) + 1;
            output.InsertRange(index, custom);
        }
        return output;
    }
}

