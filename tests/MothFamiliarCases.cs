using System;
using System.Collections.Generic;
using TheRadiance;

internal static class MothFamiliarCases
{
    private static void Check(bool condition, string message = "Moth familiar assertion failed")
    {
        if (!condition) throw new Exception(message);
    }

    private static void Equal(int expected, int actual)
    {
        if (expected != actual) throw new Exception($"expected {expected}, got {actual}");
    }

    private static void DecimalEqual(decimal expected, decimal actual)
    {
        if (expected != actual) throw new Exception($"expected {expected}, got {actual}");
    }

    internal static readonly (string Name, Action Test)[] Cases =
    {
        ("Moth egg spawn filters allowed regions, exclusions, cap, and deterministic 2% chance", () =>
        {
            Check(MothFamiliarRules.IsAllowedRegion("SI"));
            Check(MothFamiliarRules.IsAllowedRegion("cc"));
            Check(MothFamiliarRules.IsAllowedRegion("Uw"));
            Check(!MothFamiliarRules.IsAllowedRegion("SU"));
            Check(!MothFamiliarRules.IsAllowedRegion("SL"));
            Check(!MothFamiliarRules.IsAllowedRegion(null));

            // Exclusions: shelters, gates, offscreen dens, collected rooms, cap >= 5, spawnChance <= 0.
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("SI", "SI_S01", true, false, 1, 1f, 0, 0, false));
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("SI", "GATE_SI_CC", false, true, 1, 1f, 0, 0, false));
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("CC", "CC_OFFSCREEN", false, false, true, 1, 1f, 0, 0, false));
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("UW", "UW_A01", false, false, 1, 1f, 0, 0, true));
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("UW", "UW_A01", false, false, 1, 1f, 3, 2, false));
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("UW", "UW_A01", false, false, 1, 0f, 0, 0, false));
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("SU", "SU_A01", false, false, 1, 1f, 0, 0, false));

            // Determinism within the same cycle + room, plus empirical 2% rate across synthetic rooms.
            int hits = 0;
            int total = 2000;
            string[] regions = { "SI", "CC", "UW" };
            for (int i = 0; i < total; i++)
            {
                string region = regions[i % 3];
                string room = $"{region}_ROOM_{i:D4}";
                bool first = MothFamiliarRules.ShouldSpawnEggInRoom(region, room, false, false, 7, 0.02f, 1, 1, false);
                bool repeat = MothFamiliarRules.ShouldSpawnEggInRoom(region, room, false, false, 7, 0.02f, 1, 1, false);
                Check(first == repeat, "Deterministic spawn changed on room re-entry in the same cycle");
                if (first) hits++;
            }
            Check(hits >= 20 && hits <= 65, $"Expected ~2% spawn rate over {total} rooms, got {hits}");
        }),

        ("MothFamiliarSave round-trips counts/cycles and rejects malformed records safely", () =>
        {
            var entries = new List<string> { "unrelated-1", "THERADIANCE_MOTH_FAMILIARS_V1<mwB>1|1" };
            var data = new MothFamiliarData { LivingCount = 2 };
            data.EggCycles.Add(0);
            data.EggCycles.Add(2);
            Check(MothFamiliarSave.CanAddEgg(data));

            MothFamiliarSave.Write(entries, data);
            Check(entries.Count == 2 && entries[0] == "unrelated-1", "Unrelated save entry was disturbed");
            Check(entries[1] == "THERADIANCE_MOTH_FAMILIARS_V1<mwB>2|0,2", $"Unexpected serialized format: {entries[1]}");

            MothFamiliarData restored = MothFamiliarSave.Read(entries);
            Equal(2, restored.LivingCount);
            Equal(2, restored.EggCycles.Count);
            Equal(0, restored.EggCycles[0]);
            Equal(2, restored.EggCycles[1]);

            // Empty-egg serialization.
            var noEggs = new MothFamiliarData { LivingCount = 5 };
            Check(!MothFamiliarSave.CanAddEgg(noEggs));
            MothFamiliarSave.Write(entries, noEggs);
            Check(entries[1] == "THERADIANCE_MOTH_FAMILIARS_V1<mwB>5|");
            MothFamiliarData restoredFull = MothFamiliarSave.Read(entries);
            Equal(5, restoredFull.LivingCount);
            Equal(0, restoredFull.EggCycles.Count);

            // Empty and malformed inputs fall back cleanly.
            MothFamiliarData emptyRead = MothFamiliarSave.Read(new List<string>());
            Equal(0, emptyRead.LivingCount);
            Equal(0, emptyRead.EggCycles.Count);

            var malformed = new List<string>
            {
                "THERADIANCE_MOTH_FAMILIARS_V1<mwB>-1|0",
                "THERADIANCE_MOTH_FAMILIARS_V1<mwB>6|0",
                "THERADIANCE_MOTH_FAMILIARS_V1<mwB>2|bad",
                "THERADIANCE_MOTH_FAMILIARS_V1<mwB>2|-3",
                "THERADIANCE_MOTH_FAMILIARS_V1<mwB>2|1|2|3",
                "THERADIANCE_MOTH_FAMILIARS_V1<mwB>no-separator"
            };
            MothFamiliarData fallback = MothFamiliarSave.Read(malformed);
            Equal(0, fallback.LivingCount);
            Equal(0, fallback.EggCycles.Count);
        }),

        ("Hibernation settlement advances incubation, hatches FIFO above 100 faith, and caps carryover <= 100", () =>
        {
            // Case A: 2 eggs at cycle 2 (-> 3 on hibernation), faith 130 -> hatches 1 (-25 -> 105), 1 remains, carryover clamped to 100.
            var partial = new MothFamiliarData { LivingCount = 1 };
            partial.EggCycles.Add(2);
            partial.EggCycles.Add(2);
            MothHibernationResult resPartial = MothFamiliarRules.SettleHibernation(partial, 130m, 25m);
            Equal(1, resPartial.HatchedCount);
            Equal(2, partial.LivingCount);
            Equal(1, partial.EggCycles.Count);
            Equal(3, partial.EggCycles[0]);
            DecimalEqual(100m, resPartial.PostHatchFaithForCarryover);
            Check(FaithCarryoverRules.TryCalculateNextFaith(resPartial.PostHatchFaithForCarryover, out decimal nextPartial));
            DecimalEqual(40m, nextPartial);

            // Case B: 2 eggs at cycle 2 (-> 3), faith 150 -> hatches both FIFO (-50 -> 100), 0 remain, carryover 100.
            var both = new MothFamiliarData { LivingCount = 0 };
            both.EggCycles.Add(2);
            both.EggCycles.Add(2);
            MothHibernationResult resBoth = MothFamiliarRules.SettleHibernation(both, 150m, 25m);
            Equal(2, resBoth.HatchedCount);
            Equal(2, both.LivingCount);
            Equal(0, both.EggCycles.Count);
            DecimalEqual(100m, resBoth.PostHatchFaithForCarryover);

            // Case C: FIFO order check (first egg cycle 1->2 unready, second egg cycle 2->3 ready, faith 125 -> only second hatches).
            var mixed = new MothFamiliarData { LivingCount = 0 };
            mixed.EggCycles.Add(1);
            mixed.EggCycles.Add(2);
            MothHibernationResult resMixed = MothFamiliarRules.SettleHibernation(mixed, 125m, 25m);
            Equal(1, resMixed.HatchedCount);
            Equal(1, mixed.LivingCount);
            Equal(1, mixed.EggCycles.Count);
            Equal(2, mixed.EggCycles[0]);
            DecimalEqual(100m, resMixed.PostHatchFaithForCarryover);

            // Case D: Unready egg with full 150 faith still does not hatch and clamps carryover <= 100.
            var unready = new MothFamiliarData { LivingCount = 0 };
            unready.EggCycles.Add(1);
            MothHibernationResult resUnready = MothFamiliarRules.SettleHibernation(unready, 150m, 25m);
            Equal(0, resUnready.HatchedCount);
            Equal(0, unready.LivingCount);
            Equal(1, unready.EggCycles.Count);
            Equal(2, unready.EggCycles[0]);
            DecimalEqual(100m, resUnready.PostHatchFaithForCarryover);
        }),

        ("FaithState bonus maximum extends Recover/Tick above 100 while food mirror stays capped at 10 pips", () =>
        {
            var faith = new FaithState(100, 0.4);
            DecimalEqual(0m, faith.BonusMaximum);
            DecimalEqual(100m, faith.EffectiveMaximum);

            faith.SetBonusMaximum(50m);
            DecimalEqual(50m, faith.BonusMaximum);
            DecimalEqual(150m, faith.EffectiveMaximum);

            double gained = faith.Recover(40);
            Check(Math.Abs(gained - 40d) < 1e-8);
            DecimalEqual(140m, faith.ExactRemaining);
            Equal(10, faith.WholeFood);
            Equal(0, faith.QuarterFood);

            // Meditation can recover up to 150.
            faith.Tick(10, true, true, 4.4);
            DecimalEqual(150m, faith.ExactRemaining);
            Equal(10, faith.WholeFood);
            Equal(0, faith.QuarterFood);

            // Spending and reducing bonus clamps cleanly without breaking zero-death contract.
            Check(faith.TrySpend(20));
            DecimalEqual(130m, faith.ExactRemaining);
            faith.SetBonusMaximum(0m);
            DecimalEqual(100m, faith.EffectiveMaximum);
            DecimalEqual(100m, faith.ExactRemaining);

            faith.ApplyHibernationSettlement(85m, 25m);
            DecimalEqual(85m, faith.ExactRemaining);
            DecimalEqual(25m, faith.BonusMaximum);
            Equal(8, faith.WholeFood);
            Equal(2, faith.QuarterFood);
        }),

        ("FaithState.FillToMaximum fills to EffectiveMaximum including BonusMaximum and never revives dead state", () =>
        {
            var faith = new FaithState(12.5, 0.4);
            faith.SetBonusMaximum(75m);
            faith.FillToMaximum();
            DecimalEqual(175m, faith.EffectiveMaximum);
            DecimalEqual(175m, faith.ExactRemaining);

            var depleted = new FaithState(0.1, 0.4);
            depleted.SetBonusMaximum(50m);
            Check(depleted.Tick(1, true));
            DecimalEqual(0m, depleted.ExactRemaining);
            depleted.FillToMaximum();
            DecimalEqual(0m, depleted.ExactRemaining);

            var zeroInit = new FaithState(0, 0.4);
            zeroInit.SetBonusMaximum(25m);
            zeroInit.FillToMaximum();
            DecimalEqual(0m, zeroInit.ExactRemaining);
        }),

        ("MothFamiliarRules.ShouldSkipFriendlyCollision skips Radiance-familiar and familiar-familiar only", () =>
        {
            // Radiance <-> Familiar (both directions) -> skip
            Check(MothFamiliarRules.ShouldSkipFriendlyCollision(true, false, false, true));
            Check(MothFamiliarRules.ShouldSkipFriendlyCollision(false, true, true, false));

            // Familiar <-> Familiar -> skip
            Check(MothFamiliarRules.ShouldSkipFriendlyCollision(false, true, false, true));

            // Familiar <-> Hostile, Radiance <-> Hostile, Radiance <-> Radiance, Hostile <-> Hostile -> collide
            Check(!MothFamiliarRules.ShouldSkipFriendlyCollision(false, true, false, false));
            Check(!MothFamiliarRules.ShouldSkipFriendlyCollision(false, false, false, true));
            Check(!MothFamiliarRules.ShouldSkipFriendlyCollision(true, false, false, false));
            Check(!MothFamiliarRules.ShouldSkipFriendlyCollision(false, false, true, false));
            Check(!MothFamiliarRules.ShouldSkipFriendlyCollision(true, false, true, false));
            Check(!MothFamiliarRules.ShouldSkipFriendlyCollision(false, false, false, false));
        }),

        ("MothFamiliarRules.ShouldReturnToOwner applies 300px leash and 200px hysteresis release", () =>
        {
            // Not currently returning: triggers only strictly above 300 px.
            Check(!MothFamiliarRules.ShouldReturnToOwner(false, 0f));
            Check(!MothFamiliarRules.ShouldReturnToOwner(false, 299f));
            Check(!MothFamiliarRules.ShouldReturnToOwner(false, 300f));
            Check(MothFamiliarRules.ShouldReturnToOwner(false, 301f));

            // Currently returning: keeps returning until <= 200 px.
            Check(MothFamiliarRules.ShouldReturnToOwner(true, 301f));
            Check(MothFamiliarRules.ShouldReturnToOwner(true, 250f));
            Check(MothFamiliarRules.ShouldReturnToOwner(true, 201f));
            Check(!MothFamiliarRules.ShouldReturnToOwner(true, 200f));
            Check(!MothFamiliarRules.ShouldReturnToOwner(true, 100f));

            // Invalid distances stay safe.
            Check(!MothFamiliarRules.ShouldReturnToOwner(true, -5f));
            Check(!MothFamiliarRules.ShouldReturnToOwner(false, float.NaN));
        }),

        ("PlagueRules.RageTarget excludes protected familiars alongside Radiance", () =>
        {
            Check(PlagueRules.RageTarget(false, false, false, false));
            Check(!PlagueRules.RageTarget(true, false, false, false));
            Check(!PlagueRules.RageTarget(false, true, false, false));
            Check(!PlagueRules.RageTarget(false, false, true, false));
            Check(!PlagueRules.RageTarget(false, false, false, true));
        }),

        ("Locked InvestedFaith persists across decay and hatches all 5 mature eggs even near sleep threshold", () =>
        {
            var data = new MothFamiliarData { LivingCount = 0 };
            for (int i = 0; i < 5; i++)
                data.EggCycles.Add(2);

            decimal cost = 25m;
            var faith = FaithState.FromExact(100m, 0.4);
            faith.SetBonusMaximum(5 * cost);
            faith.FillToMaximum();
            DecimalEqual(225m, faith.ExactRemaining);

            decimal deposited = faith.DepositOverflow(5 * cost);
            DecimalEqual(125m, deposited);
            DecimalEqual(100m, faith.ExactRemaining);
            data.InvestedFaith += deposited;
            faith.SetBonusMaximum(0m);

            // Simulate heavy decay / skill spend dropping Radiance down to 61 faith before hibernating.
            Check(faith.TrySpend(39));
            DecimalEqual(61m, faith.ExactRemaining);
            Check(faith.CanHibernate);

            MothHibernationResult res = MothFamiliarRules.SettleHibernation(data, faith.ExactRemaining, cost);
            Equal(5, res.HatchedCount);
            Equal(5, data.LivingCount);
            Equal(0, data.EggCycles.Count);
            DecimalEqual(0m, data.InvestedFaith);
            DecimalEqual(61m, res.PostHatchFaithForCarryover);

            // Partial investment (e.g., 35m across 2 immature eggs, below 50m total) carries across cycles without loss.
            var partial = new MothFamiliarData { LivingCount = 1, InvestedFaith = 35m };
            partial.EggCycles.Add(0);
            partial.EggCycles.Add(1);
            MothHibernationResult partialRes = MothFamiliarRules.SettleHibernation(partial, 75m, cost);
            Equal(0, partialRes.HatchedCount);
            Equal(2, partial.EggCycles.Count);
            DecimalEqual(35m, partial.InvestedFaith);
            DecimalEqual(75m, partialRes.PostHatchFaithForCarryover);
        }),

        ("MothFamiliarSave round-trips legacy and InvestedFaith formats cleanly", () =>
        {
            // Zero investment keeps legacy format.
            var noInvest = new MothFamiliarData { LivingCount = 1, InvestedFaith = 0m };
            noInvest.EggCycles.Add(2);
            string legacyEntry = MothFamiliarSave.FormatEntry(noInvest);
            Check(legacyEntry == "THERADIANCE_MOTH_FAMILIARS_V1<mwB>1|2", $"Unexpected legacy format: {legacyEntry}");
            Check(MothFamiliarSave.TryParseEntry(legacyEntry, out MothFamiliarData parsedLegacy));
            DecimalEqual(0m, parsedLegacy.InvestedFaith);

            // Decimal investment round-trips accurately.
            var withInvest = new MothFamiliarData { LivingCount = 2, InvestedFaith = 37.5m };
            withInvest.EggCycles.Add(1);
            withInvest.EggCycles.Add(2);
            string v2Entry = MothFamiliarSave.FormatEntry(withInvest);
            Check(v2Entry == "THERADIANCE_MOTH_FAMILIARS_V1<mwB>2|1,2|37.5", $"Unexpected invested format: {v2Entry}");
            Check(MothFamiliarSave.TryParseEntry(v2Entry, out MothFamiliarData parsedInvest));
            Equal(2, parsedInvest.LivingCount);
            Equal(2, parsedInvest.EggCycles.Count);
            DecimalEqual(37.5m, parsedInvest.InvestedFaith);

            // Reject negative investment, empty third segment, and extra separators.
            Check(!MothFamiliarSave.TryParseEntry("THERADIANCE_MOTH_FAMILIARS_V1<mwB>1|2|-5", out _));
            Check(!MothFamiliarSave.TryParseEntry("THERADIANCE_MOTH_FAMILIARS_V1<mwB>1|2|", out _));
            Check(!MothFamiliarSave.TryParseEntry("THERADIANCE_MOTH_FAMILIARS_V1<mwB>1|2|37.5|0|extra", out _));
        }),

        ("5-cycle familiar growth scales babyness, size, health, adulthood, and ages living familiars on hibernation", () =>
        {
            float[] expectedBabyness = { 1.0f, 0.8f, 0.6f, 0.4f, 0.2f, 0.0f, 0.0f };
            float[] expectedScale = { 0.40f, 0.52f, 0.64f, 0.76f, 0.88f, 1.00f, 1.00f };
            float[] expectedHealth = { 2.0f, 2.8f, 3.6f, 4.4f, 5.2f, 6.0f, 6.0f };
            for (int age = 0; age <= 6; age++)
            {
                Check(Math.Abs(MothFamiliarRules.ComputeBabyness(age) - expectedBabyness[age]) < 1e-5f,
                    $"Unexpected babyness at age {age}");
                Check(Math.Abs(MothFamiliarRules.ComputeGrowthScale(age) - expectedScale[age]) < 1e-5f,
                    $"Unexpected scale at age {age}");
                Check(Math.Abs(MothFamiliarRules.ComputeFamiliarHealth(age) - expectedHealth[age]) < 1e-5f,
                    $"Unexpected health at age {age}");
                Check(MothFamiliarRules.IsAdultFamiliar(age) == (age >= 5),
                    $"Unexpected IsAdultFamiliar at age {age}");
            }

            // Negative age clamps cleanly to baby values.
            Check(Math.Abs(MothFamiliarRules.ComputeBabyness(-2) - 1.0f) < 1e-5f);
            Check(Math.Abs(MothFamiliarRules.ComputeFamiliarHealth(-2) - 2.0f) < 1e-5f);
            Check(!MothFamiliarRules.IsAdultFamiliar(-2));

            // SettleHibernation ages existing familiars by +1 while newly hatched familiars start at age 0.
            var data = new MothFamiliarData { InvestedFaith = 25m };
            data.LivingAges.Add(0);
            data.LivingAges.Add(4);
            data.EggCycles.Add(2);
            MothHibernationResult res = MothFamiliarRules.SettleHibernation(data, 80m, 25m);
            Equal(1, res.HatchedCount);
            Equal(3, data.LivingCount);
            Equal(3, data.LivingAges.Count);
            Equal(1, data.LivingAges[0]);
            Equal(5, data.LivingAges[1]);
            Equal(0, data.LivingAges[2]);
            Check(!MothFamiliarRules.IsAdultFamiliar(data.LivingAges[0]));
            Check(MothFamiliarRules.IsAdultFamiliar(data.LivingAges[1]));
            Check(!MothFamiliarRules.IsAdultFamiliar(data.LivingAges[2]));
        }),

        ("MothFamiliarSave round-trips 4-segment LivingAges and validates malformed age segments", () =>
        {
            var data = new MothFamiliarData { InvestedFaith = 12.5m };
            data.LivingAges.Add(0);
            data.LivingAges.Add(3);
            data.LivingAges.Add(5);
            data.EggCycles.Add(1);

            string entry = MothFamiliarSave.FormatEntry(data);
            Check(entry == "THERADIANCE_MOTH_FAMILIARS_V1<mwB>3|1|12.5|0,3,5", $"Unexpected 4-segment entry: {entry}");
            Check(MothFamiliarSave.TryParseEntry(entry, out MothFamiliarData parsed));
            Equal(3, parsed.LivingCount);
            Equal(3, parsed.LivingAges.Count);
            Equal(0, parsed.LivingAges[0]);
            Equal(3, parsed.LivingAges[1]);
            Equal(5, parsed.LivingAges[2]);
            Equal(1, parsed.EggCycles.Count);
            DecimalEqual(12.5m, parsed.InvestedFaith);

            // 4-segment with zero invested faith uses "0" placeholder.
            var noInvest = new MothFamiliarData();
            noInvest.LivingAges.Add(2);
            string noInvestEntry = MothFamiliarSave.FormatEntry(noInvest);
            Check(noInvestEntry == "THERADIANCE_MOTH_FAMILIARS_V1<mwB>1||0|2", $"Unexpected 4-segment zero-invest entry: {noInvestEntry}");
            Check(MothFamiliarSave.TryParseEntry(noInvestEntry, out MothFamiliarData parsedNoInvest));
            Equal(1, parsedNoInvest.LivingCount);
            Equal(2, parsedNoInvest.LivingAges[0]);
            DecimalEqual(0m, parsedNoInvest.InvestedFaith);

            // Legacy 2-segment / 3-segment entries still populate LivingAges with 0s.
            Check(MothFamiliarSave.TryParseEntry("THERADIANCE_MOTH_FAMILIARS_V1<mwB>2|1", out MothFamiliarData legacy2));
            Equal(2, legacy2.LivingAges.Count);
            Equal(0, legacy2.LivingAges[0]);
            Equal(0, legacy2.LivingAges[1]);

            // Reject mismatched LivingAges count, negative ages, and non-empty ages when living == 0.
            Check(!MothFamiliarSave.TryParseEntry("THERADIANCE_MOTH_FAMILIARS_V1<mwB>2||0|1", out _));
            Check(!MothFamiliarSave.TryParseEntry("THERADIANCE_MOTH_FAMILIARS_V1<mwB>2||0|1,-1", out _));
            Check(!MothFamiliarSave.TryParseEntry("THERADIANCE_MOTH_FAMILIARS_V1<mwB>0|1|10|0", out _));
            Check(!MothFamiliarSave.TryParseEntry("THERADIANCE_MOTH_FAMILIARS_V1<mwB>1||0|", out _));
        }),

        ("ComputeRoomDistance and ShouldTeleportAcrossRooms enforce 2-room threshold within same world", () =>
        {
            // Graph: 0 -- 1 -- 2 -- 3; 4 is disconnected; -1 entries are invalid exits.
            int[] GetConns(int room) => room switch
            {
                0 => new[] { -1, 1 },
                1 => new[] { 0, 2 },
                2 => new[] { 1, 3 },
                3 => new[] { 2 },
                4 => Array.Empty<int>(),
                _ => null
            };

            Equal(0, MothFamiliarRules.ComputeRoomDistance(0, 0, GetConns));
            Equal(1, MothFamiliarRules.ComputeRoomDistance(0, 1, GetConns));
            Equal(2, MothFamiliarRules.ComputeRoomDistance(0, 2, GetConns));
            Equal(int.MaxValue, MothFamiliarRules.ComputeRoomDistance(0, 3, GetConns));
            Equal(3, MothFamiliarRules.ComputeRoomDistance(0, 3, GetConns, maxDepth: 4));
            Equal(int.MaxValue, MothFamiliarRules.ComputeRoomDistance(0, 4, GetConns));
            Equal(int.MaxValue, MothFamiliarRules.ComputeRoomDistance(0, 1, null));

            Check(!MothFamiliarRules.ShouldTeleportAcrossRooms(true, 0));
            Check(!MothFamiliarRules.ShouldTeleportAcrossRooms(true, 1));
            Check(MothFamiliarRules.ShouldTeleportAcrossRooms(true, 2));
            Check(MothFamiliarRules.ShouldTeleportAcrossRooms(true, 3));
            Check(MothFamiliarRules.ShouldTeleportAcrossRooms(true, int.MaxValue));
            Check(MothFamiliarRules.ShouldTeleportAcrossRooms(false, 0));
            Check(MothFamiliarRules.ShouldTeleportAcrossRooms(false, 1));
        }),

        ("Familiar R tap, hold once and cancellation", () =>
        {
            var b = new FamiliarButton();
            for (int i=0; i<39; i++) Check(b.Step(true,true)==FamiliarCommand.None);
            Check(b.Step(false,true)==FamiliarCommand.Call);
            for (int i=0; i<39; i++) Check(b.Step(true,true)==FamiliarCommand.None);
            Check(b.Step(true,true)==FamiliarCommand.Rest);
            for (int i=0; i<80; i++) Check(b.Step(true,true)==FamiliarCommand.None);
            Check(b.Step(false,true)==FamiliarCommand.None);
            b.Step(true,true); b.Step(true,false);
            Check(b.Step(false,true)==FamiliarCommand.None);
        }),
        ("Familiar rest preserves mixed ages, health, incubation and cap", () =>
        {
            var d = new MothFamiliarData();
            d.LivingAges.AddRange(new[]{2,4,7});
            d.Rest(2,.95f); d.Rest(0,.4f);
            Check(d.ActiveCount==1 && d.LivingAges[0]==4 && d.TotalCount==3);
            for(int i=0;i<400;i++) d.HealResting();
            Check(Math.Abs(d.RestHealth[0]-.5f)<.001f && d.RestHealth[1]==1f);
            d.EggCycles.Add(3);
            MothFamiliarRules.SettleHibernation(d,150m,10m);
            var entries=new List<string>{"other"};
            MothFamiliarSave.Write(entries,d.Clone());
            var read=MothFamiliarSave.Read(entries);
            Check(read.ActiveCount==2 && read.LivingAges[1]==0);
            Check(read.LivingAges[2]==3 && read.LivingAges[3]==8);
            Check(read.RestHealth.Count==2 && read.RestHealth[0]==d.RestHealth[0]);
            read.RestHealth.Clear();
            MothFamiliarSave.Write(entries,read);
            Check(entries.Count==2 && MothFamiliarSave.Read(entries).ActiveCount==4);
        }),

        ("MothFamiliarRules foraging filters prey, centipedes, heavy-infected, corpses, exclusions, and guard priority", () =>
        {
            // Spiders
            Check(MothFamiliarRules.IsForagePreyType("Spider"));
            Check(MothFamiliarRules.IsForagePreyType("BigSpider"));
            Check(MothFamiliarRules.IsForagePreyType("SpitterSpider"));
            Check(MothFamiliarRules.IsForagePreyType("MotherSpider"));
            // Squidcadas / Squids
            Check(MothFamiliarRules.IsForagePreyType("CicadaA"));
            Check(MothFamiliarRules.IsForagePreyType("CicadaB"));
            Check(MothFamiliarRules.IsForagePreyType("Hazer"));
            // Centipedes
            Check(MothFamiliarRules.IsForagePreyType("Centipede"));
            Check(MothFamiliarRules.IsForagePreyType("SmallCentipede"));
            Check(MothFamiliarRules.IsForagePreyType("Centiwing"));
            Check(MothFamiliarRules.IsForagePreyType("RedCentipede"));
            Check(MothFamiliarRules.IsForagePreyType("AquaCenti"));
            // Case-insensitive and non-prey checks
            Check(MothFamiliarRules.IsForagePreyType("centiwing"));
            Check(!MothFamiliarRules.IsForagePreyType("GreenLizard"));
            Check(!MothFamiliarRules.IsForagePreyType(null));
            Check(!MothFamiliarRules.IsForagePreyType("   "));

            // CanForageCandidate
            Check(MothFamiliarRules.CanForageCandidate("Spider", false, 0, false, false, false));
            Check(MothFamiliarRules.CanForageCandidate("CicadaA", false, 0, false, false, false));
            Check(MothFamiliarRules.CanForageCandidate("Centipede", false, 0, false, false, false));
            Check(MothFamiliarRules.CanForageCandidate("GreenLizard", false, 0, true, false, false));
            Check(!MothFamiliarRules.CanForageCandidate("GreenLizard", false, 0, false, false, false));
            Check(MothFamiliarRules.CanForageCandidate("GreenLizard", true, 3, false, false, false));
            Check(!MothFamiliarRules.CanForageCandidate("GreenLizard", true, 0, false, false, false));
            Check(!MothFamiliarRules.CanForageCandidate("Spider", false, 0, false, true, false));
            Check(!MothFamiliarRules.CanForageCandidate("GreenLizard", true, 3, false, true, false));
            Check(!MothFamiliarRules.CanForageCandidate("Spider", false, 0, false, false, true));

            // Excluded types
            Check(!MothFamiliarRules.CanForageCandidate("Slugcat", true, 5, true, false, false));
            Check(!MothFamiliarRules.CanForageCandidate("BigMoth", true, 5, true, false, false));
            Check(!MothFamiliarRules.CanForageCandidate("MothGrub", true, 5, true, false, false));
            Check(!MothFamiliarRules.CanForageCandidate("Overseer", true, 5, true, false, false));
            Check(!MothFamiliarRules.CanForageCandidate("PoleMimic", true, 5, true, false, false));

            // ShouldContinueForaging
            Check(!MothFamiliarRules.ShouldContinueForaging(true, 0f));
            Check(!MothFamiliarRules.ShouldContinueForaging(true, 100f));
            Check(MothFamiliarRules.ShouldContinueForaging(false, 0f));
            Check(MothFamiliarRules.ShouldContinueForaging(false, MothFamiliarRules.DefaultForageAbandonRadius));
            Check(!MothFamiliarRules.ShouldContinueForaging(false, MothFamiliarRules.DefaultForageAbandonRadius + 1f));
            Check(!MothFamiliarRules.ShouldContinueForaging(false, -1f));
            Check(!MothFamiliarRules.ShouldContinueForaging(false, float.NaN));
        }),

        ("MothFamiliarRules tier-gated familiar cap enforces 0 (<4), 1 (4-6), 3 (7-9), 5 (10+)", () =>
        {
            Equal(0, MothFamiliarRules.MaxFamiliarsForTier(-1));
            Equal(0, MothFamiliarRules.MaxFamiliarsForTier(0));
            Equal(0, MothFamiliarRules.MaxFamiliarsForTier(1));
            Equal(0, MothFamiliarRules.MaxFamiliarsForTier(2));
            Equal(0, MothFamiliarRules.MaxFamiliarsForTier(3));
            Equal(1, MothFamiliarRules.MaxFamiliarsForTier(4));
            Equal(1, MothFamiliarRules.MaxFamiliarsForTier(5));
            Equal(1, MothFamiliarRules.MaxFamiliarsForTier(6));
            Equal(3, MothFamiliarRules.MaxFamiliarsForTier(7));
            Equal(3, MothFamiliarRules.MaxFamiliarsForTier(8));
            Equal(3, MothFamiliarRules.MaxFamiliarsForTier(9));
            Equal(5, MothFamiliarRules.MaxFamiliarsForTier(10));
            Equal(5, MothFamiliarRules.MaxFamiliarsForTier(11));

            // ShouldSpawnEggInRoom respects maxFamiliars = 0, 1, 3, 5.
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("SI", "SI_A01", false, false, false, 1, 1f, 0, 0, false, 0));
            Check(MothFamiliarRules.ShouldSpawnEggInRoom("SI", "SI_A01", false, false, false, 1, 1f, 0, 0, false, 1));
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("SI", "SI_A01", false, false, false, 1, 1f, 1, 0, false, 1));
            Check(MothFamiliarRules.ShouldSpawnEggInRoom("SI", "SI_A01", false, false, false, 1, 1f, 1, 1, false, 3));
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("SI", "SI_A01", false, false, false, 1, 1f, 2, 1, false, 3));
            Check(MothFamiliarRules.ShouldSpawnEggInRoom("SI", "SI_A01", false, false, false, 1, 1f, 3, 1, false, 5));
            Check(!MothFamiliarRules.ShouldSpawnEggInRoom("SI", "SI_A01", false, false, false, 1, 1f, 3, 2, false, 5));

            // CanAddEgg respects tier cap across 0, 1, 3, 5.
            var empty = new MothFamiliarData();
            Check(!MothFamiliarSave.CanAddEgg(empty, 0));
            Check(MothFamiliarSave.CanAddEgg(empty, 1));

            var one = new MothFamiliarData { LivingCount = 1 };
            Check(!MothFamiliarSave.CanAddEgg(one, 1));
            Check(MothFamiliarSave.CanAddEgg(one, 3));

            var three = new MothFamiliarData { LivingCount = 2 };
            three.EggCycles.Add(0);
            Check(!MothFamiliarSave.CanAddEgg(three, 3));
            Check(MothFamiliarSave.CanAddEgg(three, 5));

            var five = new MothFamiliarData { LivingCount = 5 };
            Check(!MothFamiliarSave.CanAddEgg(five, 5));
        }),

        ("MothFamiliarRules.ClassifyFamiliarLifecycle separates Dead from NeedsRecovery on slatedForDeletion", () =>
        {
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(false, true, true, false, false) == FamiliarLifecycleState.Alive);
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(false, true, true, false, true) == FamiliarLifecycleState.NeedsRecovery);
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(false, true, false, false, false) == FamiliarLifecycleState.Dead);
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(false, true, false, false, true) == FamiliarLifecycleState.Dead);
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(false, true, true, true, false) == FamiliarLifecycleState.Dead);
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(false, true, true, true, true) == FamiliarLifecycleState.Dead);
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(false, false, false, false, false) == FamiliarLifecycleState.Dead);
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(false, false, true, false, true) == FamiliarLifecycleState.Dead);
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(true, false, false, false, false) == FamiliarLifecycleState.Dead);
            Check(MothFamiliarRules.ClassifyFamiliarLifecycle(true, true, true, false, true) == FamiliarLifecycleState.Dead);
        }),

        ("MothFamiliarRules dream visual curves and batch intensity are monotonic and bounded", () =>
        {
            Check(MothFamiliarRules.ComputeDreamBatchIntensity(0) == 1f);
            Check(MothFamiliarRules.ComputeDreamBatchIntensity(1) == 1f);
            float prevBatch = 1f;
            for (int count = 2; count <= 5; count++)
            {
                float current = MothFamiliarRules.ComputeDreamBatchIntensity(count);
                Check(current < prevBatch, $"Batch intensity did not decrease at count={count}: {current} >= {prevBatch}");
                Check(current >= 0.60f, $"Batch intensity fell below floor at count={count}: {current}");
                prevBatch = current;
            }

            Check(MothFamiliarRules.ComputeDreamRecallTravel(-0.5f) == 0f);
            Check(MothFamiliarRules.ComputeDreamRecallTravel(0f) == 0f);
            Check(MothFamiliarRules.ComputeDreamRecallTravel(1f) == 1f);
            Check(MothFamiliarRules.ComputeDreamRecallTravel(1.5f) == 1f);
            Check(MothFamiliarRules.ComputeDreamRecallTravel(0.5f) < 0.5f, "Recall curve must ease in");

            Check(MothFamiliarRules.ComputeDreamWakeTravel(-0.5f) == 0f);
            Check(MothFamiliarRules.ComputeDreamWakeTravel(0f) == 0f);
            Check(MothFamiliarRules.ComputeDreamWakeTravel(1f) == 1f);
            Check(MothFamiliarRules.ComputeDreamWakeTravel(1.5f) == 1f);
            Check(MothFamiliarRules.ComputeDreamWakeTravel(0.5f) > 0.5f, "Wake curve must ease out");

            float prevRecall = -1f;
            float prevWake = -1f;
            for (int i = 0; i <= 20; i++)
            {
                float t = i / 20f;
                float r = MothFamiliarRules.ComputeDreamRecallTravel(t);
                float w = MothFamiliarRules.ComputeDreamWakeTravel(t);
                Check(r >= prevRecall, $"Recall curve not monotonic at t={t}");
                Check(w >= prevWake, $"Wake curve not monotonic at t={t}");
                prevRecall = r;
                prevWake = w;
            }
        })
    };
}
