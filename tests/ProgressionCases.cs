using TheRadiance;

internal static class ProgressionCases
{
    internal static readonly (string, Action)[] Cases =
    {
        ("Learned stages unlock attacks permanently while current tier controls enhancements", () =>
        {
            int stage = 0;
            stage = SkillLearningRules.ObserveTier(stage, 4);
            if (!SkillLearningRules.IsLearned(stage, RadianceSkill.Teleport) || !SkillLearningRules.IsLearned(stage, RadianceSkill.FaceLaser) || !SkillLearningRules.IsLearned(stage, RadianceSkill.Orb)) throw new Exception("tier four unlock group missing");
            if (SkillLearningRules.IsLearned(stage, RadianceSkill.FlyingSword)) throw new Exception("tier four unlocked flying sword");
            stage = SkillLearningRules.ObserveTier(stage, 7);
            stage = SkillLearningRules.ObserveTier(stage, 10);
            if (!SkillLearningRules.IsLearned(stage, RadianceSkill.FlyingSword) || !SkillLearningRules.IsLearned(stage, RadianceSkill.GroundSpikes) || !SkillLearningRules.IsLearned(stage, RadianceSkill.SwordRain)) throw new Exception("later unlock groups missing");
            foreach (var sample in new[] { (1,106.25f,false,1f), (3,106.25f,false,1f), (4,159.375f,false,1f), (6,159.375f,false,1f), (7,212.5f,true,1f), (9,212.5f,true,1f), (10,318.75f,true,1.5f) })
            {
                Near(sample.Item2, SkillLearningRules.MeditationRadius(sample.Item1));
                Equal(sample.Item3, SkillLearningRules.AllowsAirborneMeditation(sample.Item1));
                Near(sample.Item4, SkillLearningRules.TeleportMultiplier(sample.Item1));
            }
            Equal(7, SkillLearningRules.ObserveTier(7, 3));
            if (!SkillLearningRules.IsLearned(7, RadianceSkill.FlyingSword) || SkillLearningRules.IsLearned(7, RadianceSkill.GroundSpikes)) throw new Exception("permanent stage regression");
            Equal(7, SkillLearningRules.ObserveTier(0, 8));
            Equal(10, SkillLearningRules.ObserveTier(0, 10));
            Near(10f, SwordGrowth.ForTier(10, 10f, 20f, .4d).Damage);
        }),
        ("Karma maps to bounded tiers one through ten", () =>
        {
            Equal(1, DivineProgressionRules.TierFromKarma(-50));
            for (int karma = 0; karma <= 9; karma++) Equal(karma + 1, DivineProgressionRules.TierFromKarma(karma));
            Equal(10, DivineProgressionRules.TierFromKarma(50));
        }),
        ("Production session handler exposes only valid hibernation as a native karma gain", () =>
        {
            foreach (bool shelterClosed in new[] { false, true })
            foreach (bool malnourished in new[] { false, true })
            {
                int karma = 4, cap = 4, persisted = -1;
                bool eligible = shelterClosed && !malnourished;
                DivineProgressionSettlement.ApplySessionEnd(ref karma, ref cap, false, true, shelterClosed, malnourished, () =>
                {
                    Equal(malnourished || eligible ? 4 : 3, karma); // Native starvation path increments then death-serializes.
                    Equal(9, cap);
                    karma++; // Native SaveState.SessionEnded survival branch.
                    persisted = karma; // Native SaveState serialization writes the resulting field.
                });
                Equal(malnourished || eligible ? 5 : 4, karma);
                int diskKarma = malnourished ? Math.Max(0, persisted - 1) : persisted;
                Equal(malnourished ? 4 : eligible ? 5 : 4, diskKarma);
                Equal(9, cap);
            }
        }),
        ("Production death handler applies exactly one decrement at native save boundary", () =>
        {
            foreach (int current in new[] { 0, 1, 4, 9 })
            foreach (bool reinforced in new[] { false, true })
            {
                int karma = current, cap = 4, first = -1, second = -1;
                int settled = Math.Max(0, current - 1);
                DivineProgressionSettlement.ApplySessionEnd(ref karma, ref cap, reinforced, false, false, false, () =>
                {
                    Equal(current, karma);
                    Equal(9, cap);
                    first = Math.Max(0, karma - 1);
                    second = Math.Max(0, karma - 1);
                });
                Equal(settled, first);
                Equal(first, second); // Native serializes the same pre-adjusted value on repeated writes.
                Equal(current, karma);
                Equal(9, cap);
            }
        }),
        ("Cap migration preserves valid old karma and clamps only invalid values", () =>
        {
            Equal(6, DivineProgressionRules.MigrateKarma(6, 4));
            Equal(0, DivineProgressionRules.MigrateKarma(-5, 4));
            Equal(9, DivineProgressionRules.MigrateKarma(20, 4));
        }),
        ("Story restore save boundary serializes current rank then restores native in-memory value", () =>
        {
            int karma = 9, cap = 4;
            string saved = DivineProgressionSettlement.SerializePreservedStoryRank(ref karma, ref cap, 4, () =>
            {
                Equal(4, karma);
                Equal(9, cap);
                return "karma=" + karma + ";cap=" + cap;
            });
            Equal("karma=4;cap=9", saved);
            Equal(9, karma);
            Equal(9, cap);        }),
        ("Meditation scream requires divine tier ten", () =>
        {
            for (int tier = 0; tier <= 9; tier++) Equal(false, SkillLearningRules.AllowsMeditationScream(tier));
            for (int tier = 10; tier <= 11; tier++) Equal(true, SkillLearningRules.AllowsMeditationScream(tier));
        }),
        ("Repeated session-end callbacks are rejected", () =>
        {
            var guard = new ProgressionSessionGuard();
            if (!guard.TryBegin()) throw new Exception("first settlement rejected");
            if (guard.TryBegin()) throw new Exception("duplicate settlement accepted");
        })
    };

    private static void Equal(int expected, int actual)
    {
        if (expected != actual) throw new Exception($"expected {expected}, got {actual}");
    }
    private static void Equal(string expected, string actual)
    {
        if (expected != actual) throw new Exception($"expected {expected}, got {actual}");
    }
    private static void Equal(bool expected, bool actual)
    { if (expected != actual) throw new Exception($"expected {expected}, got {actual}"); }
    private static void Near(float expected, float actual)
    { if (Math.Abs(expected-actual) > .001f) throw new Exception($"expected {expected}, got {actual}"); }
}
