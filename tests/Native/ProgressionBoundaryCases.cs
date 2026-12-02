using System;
using System.Reflection;
using TheRadiance;

internal static class ProgressionBoundaryCases
{
    private static readonly BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly Type Hooks = typeof(Plugin).Assembly.GetType("TheRadiance.DivineProgression", true);

    internal static readonly (string Name, Action Test)[] Cases = {
        ("Radiance SessionEnded hook awards one marked hibernation through native orig", () => {
            var f = Story(4, false);
            RecordShelterClose(f.Game);
            int calls = 0, atNativeSave = -1, saved = -1, capAtSave = -1;
            On.SaveState.orig_SessionEnded orig = (self, game, survived, malnourished) => {
                calls++;
                Equal(4, self.deathPersistentSaveData.karma);
                capAtSave = self.deathPersistentSaveData.karmaCap;
                self.deathPersistentSaveData.karma++; // Native survived branch.
                atNativeSave = self.deathPersistentSaveData.karma;
                saved = atNativeSave;
            };
            CallHook("SessionEnded", orig, f.Save, f.Game, true, false);
            Equal(1, calls); Equal(9, capAtSave); Equal(5, saved); Equal(5, f.Data.karma); Equal(9, f.Data.karmaCap);
            CallHook("SessionEnded", orig, f.Save, f.Game, true, false); // duplicate lifecycle callback
            Equal(1, calls); Equal(5, f.Data.karma);
        }),
        ("Radiance SessionEnded hook rejects unmarked, malnourished, and spinning-top endings", () => {
            foreach (int mode in new[] { 0, 1, 2 }) {
                var f = Story(4, false);
                if (mode != 0) RecordShelterClose(f.Game);
                if (mode == 2) typeof(SaveState).GetField("sessionEndingFromSpinningTopEncounter", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(f.Save, true);
                int persisted = -1;
                On.SaveState.orig_SessionEnded orig = (self, game, survived, malnourished) => {
                    Equal(3, self.deathPersistentSaveData.karma);
                    self.deathPersistentSaveData.karma++;
                    persisted = self.deathPersistentSaveData.karma;
                };
                CallHook("SessionEnded", orig, f.Save, f.Game, true, mode == 1);
                Equal(4, persisted); Equal(4, f.Data.karma); Equal(9, f.Data.karmaCap);
            }
        }),
        ("Radiance death hook exposes adjusted values before repeated native save calls", () => {
            foreach (int current in new[] { 0, 1, 4, 9 }) foreach (bool reinforced in new[] { false, true }) {
                var f = Story(current, reinforced);
                int settled = Math.Max(0, current - 1), first = -1, second = -1, calls = 0;
                On.SaveState.orig_SessionEnded orig = (self, game, survived, malnourished) => {
                    calls++;
                    Equal(reinforced, self.deathPersistentSaveData.reinforcedKarma);
                    Equal(reinforced ? settled : settled + 1, self.deathPersistentSaveData.karma);
                    Equal(9, self.deathPersistentSaveData.karmaCap);
                    first = DeathOutput(self.deathPersistentSaveData.karma, reinforced);
                    second = DeathOutput(self.deathPersistentSaveData.karma, reinforced);
                };
                CallHook("SessionEnded", orig, f.Save, f.Game, false, false);
                Equal(1, calls); Equal(settled, first); Equal(first, second); Equal(settled, f.Data.karma); Equal(9, f.Data.karmaCap);
                CallHook("SessionEnded", orig, f.Save, f.Game, false, false);
                Equal(1, calls); Equal(settled, f.Data.karma);
            }
        }),
        ("Echo encounter restores its native side effects without raising Radiance karma", () => {
            var f = Story(4, false);
            string saved = null;
            On.SaveState.orig_GhostEncounter orig = (self, ghost, rainWorld) => {
                self.deathPersistentSaveData.deaths++;
                self.deathPersistentSaveData.karma = self.deathPersistentSaveData.karmaCap;
                On.DeathPersistentSaveData.orig_SaveToString saveOrig = (data, died, quit) => $"karma={data.karma};cap={data.karmaCap}";
                saved = (string)CallHook("DeathPersistentDataToString", saveOrig, self.deathPersistentSaveData, false, false);
            };
            CallHook("GhostEncounter", orig, f.Save, null, null);
            Equal("karma=4;cap=9", saved); Equal(4, f.Data.karma); Equal(9, f.Data.karmaCap); Equal(1, f.Data.deaths);
        }),
        ("Karma-cap reward preserves current Radiance rank", () => {
            var f = Story(3, false);
            On.SaveState.orig_IncreaseKarmaCapOneStep orig = self => {
                self.deathPersistentSaveData.karmaCap = 9;
                self.deathPersistentSaveData.karma = self.deathPersistentSaveData.karmaCap;
            };
            CallHook("IncreaseKarmaCapOneStep", orig, f.Save);
            Equal(3, f.Data.karma); Equal(9, f.Data.karmaCap);
        }),        ("Ordinary Radiance saves migrate cap without changing karma; other cats remain native", () => {
            var f = Story(4, false);
            On.SaveState.orig_SaveToString orig = self => $"karma={self.deathPersistentSaveData.karma};cap={self.deathPersistentSaveData.karmaCap}";
            string serialized = (string)CallHook("SaveToString", orig, f.Save);
            Equal("karma=4;cap=9", serialized); Equal(4, f.Data.karma); Equal(9, f.Data.karmaCap);
            var other = Program.Bare<SaveState>();
            other.saveStateNumber = new SlugcatStats.Name("Other", false);
            other.deathPersistentSaveData = new DeathPersistentSaveData(SlugcatStats.Name.White) { karma = 2, karmaCap = 4 };
            string untouched = (string)CallHook("SaveToString", orig, other);
            Equal("karma=2;cap=4", untouched); Equal(2, other.deathPersistentSaveData.karma); Equal(4, other.deathPersistentSaveData.karmaCap);
        }),        ("Radiance endgame hook serializes unchanged karma and migrated cap", () => {
            var f = Story(4, false);
            string saved = null;
            On.SaveState.orig_ApplyCustomEndGame orig = (self, game, addFiveCycles) => {
                self.deathPersistentSaveData.karma = self.deathPersistentSaveData.karmaCap; // Native restore to cap.
                On.SaveState.orig_SaveToString saveOrig = state => {
                    saved = $"karma={state.deathPersistentSaveData.karma};cap={state.deathPersistentSaveData.karmaCap}";
                    return saved;
                };
                saved = (string)CallHook("SaveToString", saveOrig, self);
            };
            CallHook("ApplyCustomEndGame", orig, f.Save, f.Game, false);
            Equal("karma=4;cap=9", saved); Equal(4, f.Data.karma); Equal(9, f.Data.karmaCap);
        })
    };

    private static (SaveState Save, RainWorldGame Game, DeathPersistentSaveData Data) Story(int karma, bool reinforced)
    {
        var save = Program.Bare<SaveState>();
        var name = new SlugcatStats.Name("Radiance", false);
        save.saveStateNumber = name;
        var data = new DeathPersistentSaveData(SlugcatStats.Name.White) { karma = karma, karmaCap = 4, reinforcedKarma = reinforced };
        save.deathPersistentSaveData = data;
        var session = Program.Bare<StoryGameSession>();
        session.saveState = save;
        session.saveStateNumber = name;
        var game = Program.Bare<RainWorldGame>();
        typeof(RainWorldGame).GetField("session", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(game, session);
        if (!game.IsStorySession || game.StoryCharacter.value != "Radiance") throw new Exception("story fixture not recognized as Radiance");
        return (save, game, data);
    }

    private static void RecordShelterClose(RainWorldGame game)
    {
        Room room = Program.Bare<Room>(); room.game = game;
        ShelterDoor door = Program.Bare<ShelterDoor>(); door.room = room;
        On.ShelterDoor.orig_Close orig = _ => { };
        CallHook("ShelterClose", orig, door);
    }

    private static object CallHook(string name, Delegate orig, params object[] args)
    {
        var method = Hooks.GetMethod(name, PrivateStatic) ?? throw new Exception($"missing hook {name}");
        var all = new object[args.Length + 1]; all[0] = orig; Array.Copy(args, 0, all, 1, args.Length);
        return method.Invoke(null, all);
    }

    private static int DeathOutput(int karma, bool reinforced) => reinforced ? karma : karma - 1;

    private static void Equal(int expected, int actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Equal(bool expected, bool actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Equal(string expected, string actual) { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
}
