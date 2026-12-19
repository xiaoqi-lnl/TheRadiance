using System;
using System.Collections.Generic;
using System.IO;
using TheRadiance;

internal static class OracleDialogueCases
{
    static readonly List<string> native = new() { "@intro","A","@pause","B","C","@exit" };
    static string Run(string script, int tier = 3, double faith = 35)
    {
        var dir = Directory.CreateTempSubdirectory("oracle-");
        var path = Path.Combine(dir.FullName, "test.txt");
        try {
            string Load(string s) {
                File.WriteAllText(path, s);
                var d = OracleScript.Read(path, () => tier, () => faith);
                return string.Join("/", d.Merge(native, x => x[0] != '@', (line, delay) => delay + line));
            }
            if (Load("// off") != "@intro/A/@pause/B/C/@exit") throw new Exception("not vanilla");
            return Load(script);
        } finally { File.Delete(path); dir.Delete(); }
    }
    internal static readonly (string Name, Action Test)[] Cases = {
        ("Oracle high tier visits unlock in ascending order per speaker and save", () => {
            var save = new List<string> { "other" };
            OracleScript Filled(string key) { var s = new OracleScript(); s.Lines.Add(("ok",0)); return s; }
            void Expect(string regular, int tier, string expected) {
                var s = OracleScript.Select(regular,tier,false,save,Filled);
                if (s.Key != expected) throw new Exception(s.Key);
                s.MarkQueued(save);
            }
            Expect("moon/first_meeting",10,"moon/first_meeting");
            Expect("moon/second_meeting",3,"moon/second_meeting");
            Expect("moon/revisit",10,"moon/tier_4");
            save = new List<string>(save);
            Expect("moon/revisit",6,"moon/revisit");
            Expect("moon/revisit",10,"moon/tier_7");
            Expect("pebbles/second_meeting",4,"pebbles/tier_4");
            Expect("moon/revisit",10,"moon/tier_10");
            Expect("moon/revisit",10,"moon/revisit");
            if (save.Count != 5 || save[0] != "other") throw new Exception("save");
        }),
        ("Oracle skips empty files and unqueued choices; infection requires opt-in", () => {
            var save = new List<string>();
            var available = new HashSet<string>{"moon/infected","moon/infected_revisit","moon/revisit"};
            OracleScript Read(string key) {
                var s = new OracleScript();
                if (available.Contains(key)) s.Lines.Add(("ok",0));
                return s;
            }
            OracleScript Pick(bool infected=false) => OracleScript.Select("moon/revisit",10,infected,save,Read);
            if (Pick().Key != "moon/revisit" || Pick(true).Key != "moon/infected") throw new Exception("default");
            available.Add("moon/tier_7");
            if (Pick().Key != "moon/tier_7") throw new Exception("skip");
            Pick().MarkQueued(save);
            available.Add("moon/tier_4");
            if (Pick().Key != "moon/tier_4" || Pick(true).Key != "moon/infected") throw new Exception("retry");
            Pick(true).MarkQueued(save);
            if (Pick(true).Key != "moon/infected_revisit" || Pick().Key != "moon/tier_4") throw new Exception("repeat");
        }),
        ("Infected oracle never falls back to tier or regular dialogue even when infection files are empty", () => {
            var save = new List<string>();
            var nonEmpty = new HashSet<string> {
                "pebbles/tier_4", "pebbles/tier_7", "pebbles/tier_10",
                "pebbles/second_meeting", "pebbles/revisit",
                "moon/tier_7", "moon/tier_10", "moon/revisit"
            };
            OracleScript Read(string key) {
                var s = new OracleScript();
                if (nonEmpty.Contains(key)) s.Lines.Add(("ok", 0));
                return s;
            }

            var fpFirst = OracleScript.Select("pebbles/revisit", 10, true, save, Read);
            if (fpFirst.Key != "pebbles/infected" || fpFirst.Lines.Count != 0)
                throw new Exception($"Expected empty pebbles/infected, got {fpFirst.Key} ({fpFirst.Lines.Count})");

            var fpSecond = OracleScript.Select("pebbles/second_meeting", 10, true, save, Read);
            if (fpSecond.Key != "pebbles/infected" || fpSecond.Lines.Count != 0)
                throw new Exception($"Expected empty pebbles/infected on second_meeting, got {fpSecond.Key} ({fpSecond.Lines.Count})");

            fpFirst.MarkQueued(save);
            var fpRevisit = OracleScript.Select("pebbles/revisit", 10, true, save, Read);
            if (fpRevisit.Key != "pebbles/infected_revisit" || fpRevisit.Lines.Count != 0)
                throw new Exception($"Expected empty pebbles/infected_revisit, got {fpRevisit.Key} ({fpRevisit.Lines.Count})");

            var moonFirst = OracleScript.Select("moon/revisit", 10, true, save, Read);
            if (moonFirst.Key != "moon/infected" || moonFirst.Lines.Count != 0)
                throw new Exception($"Expected empty moon/infected, got {moonFirst.Key} ({moonFirst.Lines.Count})");
        }),
        ("Oracle repeat visits keep the push and avoid escalation", () => {
            for (int visit = 1; visit <= 5; visit++) {
                if (visit > 1 && OracleScript.ReturnFile(visit) != (visit == 2 ? "pebbles/second_meeting" : "pebbles/revisit"))
                    throw new Exception("visit");
                int clock = 0, greetings = 0;
                for (int i = 0; i < 4000; i++) {
                    clock = OracleScript.EvictionClock(clock, visit > 1, true) + 1;
                    if (clock == 50) greetings++;
                    if (clock >= 700 || (visit > 1 && clock == 250)) throw new Exception("escalation");
                }
                if (greetings != 1 || OracleScript.EvictionClock(clock, visit > 1, false) <= 400)
                    throw new Exception("reset");
            }
        }),
        ("Oracle replacement preserves control events and reloads", () => {
            if (Run("#mode replace\n甲\n[等待 2]\n乙") != "@intro/0甲/@pause/80乙/@exit") throw new Exception();
        }),
        ("Oracle inserts by spoken line, appends before exit", () => {
            if (Run("#mode insert\n#after 0\n甲") != "@intro/0甲/A/@pause/B/C/@exit" ||
                Run("#mode insert\n#after 2\n甲") != "@intro/A/@pause/B/0甲/C/@exit" ||
                Run("#mode append\n甲") != "@intro/A/@pause/B/C/0甲/@exit") throw new Exception();
        }),
        ("Oracle evaluates tier and faith on each trigger", () => {
            string txt = "[如果 神格 >= 3]\n甲\n[否则]\n乙\n[结束]\n[如果 信仰 < 35.5]\n丙\n[结束]";
            if (Run(txt) != "@intro/0甲/@pause/0丙/@exit" || Run(txt,2,36) != "@intro/0乙/@pause/@exit") throw new Exception();
        }),
        ("Oracle rejects malformed or out of range edits", () => {
            foreach (string bad in new[]{"#mode insert\n字", "#mode insert\n#after 4\n字", "[等待 61]\n字", "[否则]", "[如果 神格 = 1]\n字", "#mode bad"})
            {
                try { Run(bad); } catch (FormatException) { continue; }
                throw new Exception(bad);
            }
        })
    };
}
