using System;
using System.Reflection;
using System.Collections.Generic;
using TheRadiance;

internal static class ProgressionBoundaryCases
{
    private static readonly BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
    private static readonly Type Hooks = typeof(Plugin).Assembly.GetType("TheRadiance.DivineProgression", true);

    internal static readonly (string Name, Action Test)[] Cases = {
        ("Skill learning marker migrates, survives death serialization, and never learns from temporary karma", () => {
            var f = Story(6, false, true); // effective tier 7; native Radiance DP identity
            var loaded = Program.Bare<StoryGameSession>();
            On.StoryGameSession.orig_ctor loadedCtor = (session, slugcat, game) => session.saveState = f.Save;
            CallHook("StorySessionCtor", loadedCtor, loaded, new SlugcatStats.Name("Radiance", false), f.Game);
            Type learning = typeof(Plugin).Assembly.GetType("TheRadiance.SkillLearning", true)!;
            MethodInfo stageMethod = learning.GetMethod("Stage", PrivateStatic)!;
            Equal(7, (int)stageMethod.Invoke(null, new object[] { f.Data })!); // Old unmarked tier-7 file migrates once.
            f.Data.unrecognizedSaveStrings.Add("OTHERMOD<dpB>keep-me");
            f.Data.karma = 2; // Current tier 3 after the durable tier-7 unlock.
            On.SaveState.orig_SessionEnded death = (save, game, survived, malnourished) => { };
            CallHook("SessionEnded", death, f.Save, f.Game, false, false); // Stable death terminal tier falls further; learned 7 remains.
            On.DeathPersistentSaveData.orig_SaveToString saveOrig = (data, died, quit) => data.SaveToString(died, quit);
            string serialized = (string)CallHook("DeathPersistentDataToString", saveOrig, f.Data, true, false)!;
            if (!serialized.Contains("THERADIANCE_SKILL_LEARNING_V1<dpB>7")) throw new Exception("serialized death save omitted learned stage 7");
            if (!serialized.Contains("OTHERMOD<dpB>keep-me")) throw new Exception("unknown MOD extension was not preserved");
            var roundTrip = new DeathPersistentSaveData(new SlugcatStats.Name("Radiance", false));
            roundTrip.FromString(serialized);
            Equal(7, (int)stageMethod.Invoke(null, new object[] { roundTrip })!);
            if (serialized.Contains("THERADIANCE_SKILL_LEARNING_V1<dpB>10")) throw new Exception("tier-3 death save incorrectly learned stage 10");
            if (!roundTrip.unrecognizedSaveStrings.Contains("OTHERMOD<dpB>keep-me")) throw new Exception("native parse dropped the other MOD extension");
            Equal(2, f.Data.karma); // Death serialization does not leave its terminal karma in memory.

            var exit = Story(2, false, true); // current tier 3 after stage 7 was learned on this save.
            exit.Data.unrecognizedSaveStrings.Add("THERADIANCE_SKILL_LEARNING_V1<dpB>7");
            exit.Data.unrecognizedSaveStrings.Add("OTHERMOD<dpB>exit-preserved");
            var exitSession = Program.Bare<StoryGameSession>();
            On.StoryGameSession.orig_ctor exitCtor = (session, slugcat, game) => session.saveState = exit.Save;
            CallHook("StorySessionCtor", exitCtor, exitSession, new SlugcatStats.Name("Radiance", false), exit.Game);
            string lowExit = (string)CallHook("DeathPersistentDataToString", saveOrig, exit.Data, false, true)!;
            var exitRoundTrip = new DeathPersistentSaveData(new SlugcatStats.Name("Radiance", false));
            exitRoundTrip.FromString(lowExit);
            Equal(7, (int)stageMethod.Invoke(null, new object[] { exitRoundTrip })!);
            if (lowExit.Contains("THERADIANCE_SKILL_LEARNING_V1<dpB>10")) throw new Exception("tier-3 exit save incorrectly learned stage 10");
            if (!exitRoundTrip.unrecognizedSaveStrings.Contains("OTHERMOD<dpB>exit-preserved")) throw new Exception("ordinary exit dropped another MOD extension");

            var low = Story(2, false, true); // distinct new Radiance save at effective tier 3.
            var lowSession = Program.Bare<StoryGameSession>();
            On.StoryGameSession.orig_ctor lowCtor = (session, slugcat, game) => session.saveState = low.Save;
            CallHook("StorySessionCtor", lowCtor, lowSession, new SlugcatStats.Name("Radiance", false), low.Game);
            string lowDeath = (string)CallHook("DeathPersistentDataToString", saveOrig, low.Data, true, false)!;
            var lowRoundTrip = new DeathPersistentSaveData(new SlugcatStats.Name("Radiance", false));
            lowRoundTrip.FromString(lowDeath);
            Equal(0, (int)stageMethod.Invoke(null, new object[] { lowRoundTrip })!); // temporary serialization karma does not unlock tier 4.
            if (lowDeath.Contains("THERADIANCE_SKILL_LEARNING_V1<dpB>4")) throw new Exception("temporary death serialization karma falsely unlocked tier 4");
            var other = new DeathPersistentSaveData(SlugcatStats.Name.White);
            other.unrecognizedSaveStrings.Add("OTHERMOD<dpB>same");
            int otherCalls = 0;
            On.DeathPersistentSaveData.orig_SaveToString otherOrig = (data, died, quit) => { otherCalls++; return string.Join("<dpA>", data.unrecognizedSaveStrings); };
            Equal("OTHERMOD<dpB>same", (string)CallHook("DeathPersistentDataToString", otherOrig, other, false, false)!);
            Equal(1, otherCalls);
        }),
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
                    Equal(mode == 1 ? 4 : 3, self.deathPersistentSaveData.karma);
                    self.deathPersistentSaveData.karma++;
                    persisted = self.deathPersistentSaveData.karma;
                };
                CallHook("SessionEnded", orig, f.Save, f.Game, true, mode == 1);
                Equal(mode == 1 ? 5 : 4, persisted); Equal(4, f.Data.karma); Equal(9, f.Data.karmaCap);
            }
        }),
        ("Radiance death hook exposes adjusted values before repeated native save calls", () => {
            foreach (int current in new[] { 0, 1, 4, 9 }) foreach (bool reinforced in new[] { false, true }) {
                var f = Story(current, reinforced);
                int settled = Math.Max(0, current - 1), first = -1, second = -1, calls = 0;
                On.SaveState.orig_SessionEnded orig = (self, game, survived, malnourished) => {
                    calls++;
                    Equal(false, self.deathPersistentSaveData.reinforcedKarma);
                    Equal(current, self.deathPersistentSaveData.karma);
                    Equal(9, self.deathPersistentSaveData.karmaCap);
                    first = Math.Max(0, DeathOutput(self.deathPersistentSaveData.karma, false));
                    second = Math.Max(0, DeathOutput(self.deathPersistentSaveData.karma, false));
                };
                CallHook("SessionEnded", orig, f.Save, f.Game, false, false);
                Equal(1, calls); Equal(settled, first); Equal(first, second); Equal(current, f.Data.karma); Equal(9, f.Data.karmaCap);
                CallHook("SessionEnded", orig, f.Save, f.Game, false, false);
                Equal(1, calls); Equal(current, f.Data.karma);
            }
        }),
        ("Repeated Radiance death serialization after SessionEnded persists one bounded loss", () => {
            foreach (int karma in new[] { 0, 4 }) {
                var f = Story(karma, false); string during = null;
                On.SaveState.orig_SessionEnded orig = (self, game, survived, malnourished) => {
                    On.DeathPersistentSaveData.orig_SaveToString saveOrig = (data, died, quit) => "KARMA=" + (died ? data.karma - 1 : data.karma);
                    during = (string)CallHook("DeathPersistentDataToString", saveOrig, self.deathPersistentSaveData, true, false);
                };
                CallHook("SessionEnded", orig, f.Save, f.Game, false, false);
                Equal(karma == 0 ? "KARMA=0" : "KARMA=3", during);
                Equal(karma, f.Data.karma);
                On.DeathPersistentSaveData.orig_SaveToString laterOrig = (data, died, quit) => "KARMA=" + (died ? data.karma - 1 : data.karma);
                Equal(during, (string)CallHook("DeathPersistentDataToString", laterOrig, f.Data, true, false));
                var next = Story(0, false);
                StoryGameSession reused = Program.Bare<StoryGameSession>();
                On.StoryGameSession.orig_ctor ctorOrig = (session, slugcat, game) => { session.saveState = f.Save; };
                CallHook("StorySessionCtor", ctorOrig, reused, new SlugcatStats.Name("Radiance", false), next.Game);
                Equal(karma == 0 ? 0 : 3, f.Data.karma);
                string nextDeath = (string)CallHook("DeathPersistentDataToString", laterOrig, f.Data, true, false);
                Equal(karma == 0 ? "KARMA=0" : "KARMA=2", nextDeath);
            }
        }),
        ("Radiance story-session normalization runs before game.session is assigned", () => {
            var f = Story(4, false);
            On.SaveState.orig_SessionEnded deathOrig = (self, game, survived, malnourished) => {
                On.DeathPersistentSaveData.orig_SaveToString saveOrig = (data, died, quit) => "KARMA=" + (died ? data.karma - 1 : data.karma);
                Equal("KARMA=3", (string)CallHook("DeathPersistentDataToString", saveOrig, self.deathPersistentSaveData, true, true));
            };
            CallHook("SessionEnded", deathOrig, f.Save, f.Game, false, false);
            RainWorldGame nextGame = Program.Bare<RainWorldGame>();
            FieldInfo sessionField = typeof(RainWorldGame).GetField("session", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            sessionField.SetValue(nextGame, null);
            StoryGameSession nextSession = Program.Bare<StoryGameSession>();
            On.StoryGameSession.orig_ctor ctorOrig = (self, slugcat, game) => {
                if (sessionField.GetValue(game) != null) throw new Exception("game.session was assigned before ctor hook returned");
                self.saveState = f.Save;
                On.DeathPersistentSaveData.orig_SaveToString saveOrig = (data, died, quit) => "KARMA=" + (died ? data.karma - 1 : data.karma);
                Equal("KARMA=3", (string)CallHook("DeathPersistentDataToString", saveOrig, f.Data, true, true));
            };
            CallHook("StorySessionCtor", ctorOrig, nextSession, new SlugcatStats.Name("Radiance", false), nextGame);
            sessionField.SetValue(nextGame, nextSession);
            Equal(3, f.Data.karma);
            var next = Story(0, false);
            On.SaveState.orig_SessionEnded nextDeathOrig = (self, game, survived, malnourished) => {
                On.DeathPersistentSaveData.orig_SaveToString saveOrig = (data, died, quit) => "KARMA=" + (died ? data.karma - 1 : data.karma);
                Equal("KARMA=2", (string)CallHook("DeathPersistentDataToString", saveOrig, self.deathPersistentSaveData, true, false));
            };
            CallHook("SessionEnded", nextDeathOrig, f.Save, next.Game, false, false);
            On.DeathPersistentSaveData.orig_SaveToString later = (data, died, quit) => "KARMA=" + (died ? data.karma - 1 : data.karma);
            Equal("KARMA=2", (string)CallHook("DeathPersistentDataToString", later, f.Data, true, false));
        }),
        ("Radiance-owned karma zero is bounded outside an active death context", () => {
            var f = Story(0, false);
            On.SaveState.orig_SaveToString saveOrig = self => "SAVE";
            CallHook("SaveToString", saveOrig, f.Save);
            On.DeathPersistentSaveData.orig_SaveToString dpOrig = (data, died, quit) => "KARMA=" + (died ? data.karma - 1 : data.karma);
            Equal("KARMA=0", (string)CallHook("DeathPersistentDataToString", dpOrig, f.Data, true, false));
        }),
        ("Fresh Radiance DP is owned before first load-time death save", () => {
            var data = Program.Bare<DeathPersistentSaveData>();
            On.DeathPersistentSaveData.orig_ctor dpCtorOrig = (self, slugcat) => { self.karma = 0; self.karmaCap = 4; };
            CallHook("DeathPersistentDataCtor", dpCtorOrig, data, new SlugcatStats.Name("Radiance", false));
            var freshSave = Program.Bare<SaveState>();
            freshSave.saveStateNumber = new SlugcatStats.Name("Radiance", false);
            freshSave.deathPersistentSaveData = data;
            RainWorldGame loadingGame = Program.Bare<RainWorldGame>();
            FieldInfo sessionField = typeof(RainWorldGame).GetField("session", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
            sessionField.SetValue(loadingGame, null);
            StoryGameSession loadingSession = Program.Bare<StoryGameSession>();
            On.StoryGameSession.orig_ctor sessionCtorOrig = (self, slugcat, game) => {
                data.karma = 0; data.karmaCap = 4; // LoadGame/FromString of an old file.
                self.saveState = freshSave;
                On.DeathPersistentSaveData.orig_SaveToString saveOrig = (dp, died, quit) => $"KARMA={dp.karma - (died ? 1 : 0)};CAP={dp.karmaCap}";
                Equal("KARMA=0;CAP=9", (string)CallHook("DeathPersistentDataToString", saveOrig, data, true, true));
            };
            CallHook("StorySessionCtor", sessionCtorOrig, loadingSession, new SlugcatStats.Name("Radiance", false), loadingGame);
            sessionField.SetValue(loadingGame, loadingSession);
            Equal(0, data.karma); Equal(9, data.karmaCap);
        }),
        ("Radiance-owned ordinary save preserves native reinforcement", () => {
            var f = Story(4, true);
            On.SaveState.orig_SaveToString stateOrig = self => "SAVE";
            CallHook("SaveToString", stateOrig, f.Save); // Establish ownership through the production save hook.
            f.Data.karma = 4; f.Data.karmaCap = 4; f.Data.reinforcedKarma = true;
            On.DeathPersistentSaveData.orig_SaveToString saveOrig = (self, died, quit) => $"KARMA={self.karma};CAP={self.karmaCap};REINFORCED={(self.reinforcedKarma ? 1 : 0)}";
            Equal("KARMA=4;CAP=9;REINFORCED=1", (string)CallHook("DeathPersistentDataToString", saveOrig, f.Data, false, false));
        }),        ("Malnourished Radiance hibernation routes native death save and preserves disk rank", () => {
            foreach (int karma in new[] { 0, 4 }) {
                var f = Story(karma, true); RecordShelterClose(f.Game); string serialized = null; int routing = 0;
                On.SaveState.orig_SessionEnded orig = (self, game, survived, malnourished) => {
                    Equal(true, survived); Equal(true, malnourished); self.deathPersistentSaveData.karma++; self.deathPersistentSaveData.reinforcedKarma = false;
                    routing++;
                    On.DeathPersistentSaveData.orig_SaveToString saveOrig = (data, died, quit) => "KARMA=" + (died ? data.karma - 1 : data.karma);
                    serialized = (string)CallHook("DeathPersistentDataToString", saveOrig, self.deathPersistentSaveData, true, false);
                };
                CallHook("SessionEnded", orig, f.Save, f.Game, true, true);
                Equal(1, routing); Equal("KARMA=" + karma, serialized); Equal(karma, f.Data.karma); Equal(false, f.Data.reinforcedKarma);
            }
        }),
        ("Radiance death transition package and ladder target the persisted loss", () => {
            var f = Story(4, true);
            On.SaveState.orig_SessionEnded orig = (self, game, survived, malnourished) => {
                int packageKarma = self.deathPersistentSaveData.karma; bool reinforced = self.deathPersistentSaveData.reinforcedKarma;
                int mapTarget = reinforced ? packageKarma : Math.Max(0, Math.Min(packageKarma - 1, self.deathPersistentSaveData.karmaCap));
                int ladderTarget = packageKarma - (reinforced ? 0 : 1);
                Equal(4, packageKarma); Equal(false, reinforced); Equal(3, mapTarget); Equal(3, ladderTarget);
                On.DeathPersistentSaveData.orig_SaveToString saveOrig = (data, died, quit) => "KARMA=" + (died ? data.karma - 1 : data.karma);
                Equal("KARMA=3", (string)CallHook("DeathPersistentDataToString", saveOrig, self.deathPersistentSaveData, true, false));
            };
            CallHook("SessionEnded", orig, f.Save, f.Game, false, false); Equal(4, f.Data.karma);
        }),
        ("Radiance RainWorldGame.Win blocks both normal and starvation sleep below 60 faith", () => {
            foreach (var attempt in new[] { (Faith: 59d, Malnourished: false), (Faith: 100d, Malnourished: true) }) {
                var f = Story(4, false);
                var abstractPlayer = Program.Bare<AbstractCreature>();
                var session = (StoryGameSession)typeof(RainWorldGame).GetField("session", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(f.Game);
                session.Players = new List<AbstractCreature> { abstractPlayer };
                Type faithType = typeof(Plugin).Assembly.GetType("TheRadiance.FaithState", true);
                object lowFaith = Activator.CreateInstance(faithType, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { attempt.Faith, 0d }, null);
                Type tableType = typeof(System.Runtime.CompilerServices.ConditionalWeakTable<,>).MakeGenericType(typeof(AbstractCreature), faithType);
                object states = Activator.CreateInstance(tableType);
                tableType.GetMethod("Add").Invoke(states, new[] { abstractPlayer, lowFaith });
                var plugin = Program.Bare<Plugin>();
                typeof(Plugin).GetField("states", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(plugin, states);
                int calls = 0;
                On.RainWorldGame.orig_Win orig = (game, starved, warp) => calls++;
                CallInstanceHook("RainWorldGameWin", plugin, orig, f.Game, attempt.Malnourished, false);
                Equal(0, calls);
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
        }),
        ("Ordinary Radiance saves migrate cap without changing karma; other cats remain native", () => {
            var f = Story(4, false);
            On.SaveState.orig_SaveToString orig = self => $"karma={self.deathPersistentSaveData.karma};cap={self.deathPersistentSaveData.karmaCap}";
            string serialized = (string)CallHook("SaveToString", orig, f.Save);
            Equal("karma=4;cap=9", serialized); Equal(4, f.Data.karma); Equal(9, f.Data.karmaCap);
            var other = Program.Bare<SaveState>();
            other.saveStateNumber = new SlugcatStats.Name("Other", false);
            other.deathPersistentSaveData = new DeathPersistentSaveData(SlugcatStats.Name.White) { karma = 2, karmaCap = 4 };
            string untouched = (string)CallHook("SaveToString", orig, other);
            Equal("karma=2;cap=4", untouched); Equal(2, other.deathPersistentSaveData.karma); Equal(4, other.deathPersistentSaveData.karmaCap);
        }),
        ("Radiance endgame hook serializes unchanged karma and migrated cap", () => {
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

    private static (SaveState Save, RainWorldGame Game, DeathPersistentSaveData Data) Story(int karma, bool reinforced, bool radianceData = false)
    {
        var save = Program.Bare<SaveState>();
        var name = new SlugcatStats.Name("Radiance", false);
        save.saveStateNumber = name;
        var data = new DeathPersistentSaveData(radianceData ? name : SlugcatStats.Name.White) { karma = karma, karmaCap = 4, reinforcedKarma = reinforced };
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
        On.ShelterDoor.orig_Close orig = door => typeof(ShelterDoor).GetField("closeSpeed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(door, 0.003125f);
        CallHook("ShelterClose", orig, door);
    }

    private static object CallInstanceHook(string name, object instance, Delegate orig, params object[] args)
    {
        var method = typeof(Plugin).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new Exception($"missing instance hook {name}");
        var all = new object[args.Length + 1]; all[0] = orig; Array.Copy(args, 0, all, 1, args.Length);
        return method.Invoke(instance, all);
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
