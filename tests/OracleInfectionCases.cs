using System;
using System.Collections.Generic;
using TheRadiance;

internal static class OracleInfectionCases
{
    private const float Dt = 1f / 40f;

    internal static readonly (string Name, Action Test)[] Cases =
    {
        ("Oracle infection requires tier 10 eligibility and advances 1->2->3 at 3s per stage with single completion", () =>
        {
            var progress = new OracleInfectionProgress();

            // Below tier 10 (not eligible): no progress even while meditating in range.
            for (int i = 0; i < 160; i++)
            {
                var r = progress.Step(Dt, frozen: false, eligible: false, meditatingInRange: true, 3.0f, 8.0f);
                if (r.EnteredStage != 0 || r.CompletedNow) throw new Exception("Ineligible meditation should not advance.");
            }
            if (progress.StageCount != 0 || Math.Abs(progress.StageProgress) > 1e-6f)
                throw new Exception("Progress should remain 0 when ineligible.");

            // Eligible & meditating in range: 3.0s = 120 ticks per stage -> stages 1, 2, 3.
            int entered1 = 0, entered2 = 0, entered3 = 0, completed = 0;
            for (int tick = 0; tick < 400; tick++)
            {
                var r = progress.Step(Dt, frozen: false, eligible: true, meditatingInRange: true, 3.0f, 8.0f);
                if (r.EnteredStage == 1) entered1++;
                else if (r.EnteredStage == 2) entered2++;
                else if (r.EnteredStage == 3) entered3++;
                if (r.CompletedNow) completed++;
            }

            if (entered1 != 1 || entered2 != 1 || entered3 != 1 || completed != 1)
                throw new Exception($"Unexpected transitions: {entered1},{entered2},{entered3}, completed={completed}");
            if (!progress.IsComplete || progress.StageCount != 3)
                throw new Exception("Should be complete at stage 3.");

            // Further ticks remain complete without re-triggering.
            var extra = progress.Step(Dt, frozen: false, eligible: true, meditatingInRange: true, 3.0f, 8.0f);
            if (extra.EnteredStage != 0 || extra.CompletedNow || extra.HealedNow)
                throw new Exception("Completed infection must not re-trigger.");
        }),

        ("Oracle infection heals current stage progress first then regresses StageCount at 8s per point", () =>
        {
            var progress = new OracleInfectionProgress();

            // Reach stage 2, plus 1.5s (halfway through stage 3).
            for (int i = 0; i < 120 * 2 + 60; i++)
                progress.Step(Dt, frozen: false, eligible: true, meditatingInRange: true, 3.0f, 8.0f);
            if (progress.StageCount != 2 || Math.Abs(progress.StageProgress - 0.5f) > 0.02f)
                throw new Exception($"Expected stage 2 + 0.5, got {progress.StageCount} + {progress.StageProgress}");

            // Stop meditating: 4s should drain the 0.5 StageProgress back to 0 without losing StageCount yet.
            for (int i = 0; i < 160; i++)
            {
                var r = progress.Step(Dt, frozen: false, eligible: true, meditatingInRange: false, 3.0f, 8.0f);
                if (r.HealedNow) throw new Exception("Should drain StageProgress before healing StageCount.");
            }
            if (progress.StageCount != 2 || progress.StageProgress > 1e-5f)
                throw new Exception($"Expected stage 2 + 0, got {progress.StageCount} + {progress.StageProgress}");

            // Next 8s (320 ticks): StageCount drops 2 -> 1 with HealedStage == 1.
            int healedTo1 = 0;
            for (int i = 0; i < 320; i++)
            {
                var r = progress.Step(Dt, frozen: false, eligible: true, meditatingInRange: false, 3.0f, 8.0f);
                if (r.HealedNow)
                {
                    if (r.HealedStage != 1) throw new Exception($"Expected HealedStage 1, got {r.HealedStage}");
                    healedTo1++;
                }
            }
            if (healedTo1 != 1 || progress.StageCount != 1)
                throw new Exception($"Expected heal to stage 1 once, got count={healedTo1}, stage={progress.StageCount}");

            // Even if player becomes ineligible (e.g. leaves/tier drops), incomplete progress continues healing 1 -> 0.
            int healedTo0 = 0;
            for (int i = 0; i < 320; i++)
            {
                var r = progress.Step(Dt, frozen: false, eligible: false, meditatingInRange: false, 3.0f, 8.0f);
                if (r.HealedNow)
                {
                    if (r.HealedStage != 0) throw new Exception($"Expected HealedStage 0, got {r.HealedStage}");
                    healedTo0++;
                }
            }
            if (healedTo0 != 1 || progress.StageCount != 0)
                throw new Exception($"Expected heal to stage 0 once, got count={healedTo0}, stage={progress.StageCount}");
        }),

        ("Oracle infection pause freezes both progression and healing", () =>
        {
            var progress = new OracleInfectionProgress();
            for (int i = 0; i < 150; i++) // 1 stage + 0.25
                progress.Step(Dt, frozen: false, eligible: true, meditatingInRange: true, 3.0f, 8.0f);

            int stageBefore = progress.StageCount;
            float progBefore = progress.StageProgress;

            for (int i = 0; i < 200; i++)
            {
                var r1 = progress.Step(Dt, frozen: true, eligible: true, meditatingInRange: true, 3.0f, 8.0f);
                var r2 = progress.Step(Dt, frozen: true, eligible: true, meditatingInRange: false, 3.0f, 8.0f);
                if (r1.EnteredStage != 0 || r1.CompletedNow || r2.HealedNow)
                    throw new Exception("Frozen step must produce no transitions.");
            }
            if (progress.StageCount != stageBefore || Math.Abs(progress.StageProgress - progBefore) > 1e-6f)
                throw new Exception("Frozen step mutated progress.");
        }),

        ("OracleInfectionSave persists idempotently per speaker and gates overgrowth to next cycle", () =>
        {
            var entries = new List<string> { "unrelated<mwB>1" };
            if (OracleInfectionSave.IsInfected(entries, "moon") || OracleInfectionSave.IsInfected(entries, "pebbles"))
                throw new Exception("Fresh save should not be infected.");

            if (!OracleInfectionSave.MarkInfected(entries, "moon", 5))
                throw new Exception("First mark should return true.");
            if (OracleInfectionSave.MarkInfected(entries, "moon", 9))
                throw new Exception("Repeat mark should be idempotent and return false.");

            if (!OracleInfectionSave.TryReadInfectedCycle(entries, "moon", out int moonCycle) || moonCycle != 5)
                throw new Exception($"Expected earliest cycle 5, got {moonCycle}");

            if (OracleInfectionSave.IsInfected(entries, "pebbles"))
                throw new Exception("Speakers must be isolated.");

            // Same cycle: no overgrowth yet; next cycle: overgrowth active.
            if (OracleInfectionSave.HasRoomOvergrowth(entries, "moon", 5))
                throw new Exception("Same-cycle overgrowth must be false.");
            if (!OracleInfectionSave.HasRoomOvergrowth(entries, "moon", 6))
                throw new Exception("Next-cycle overgrowth must be true.");
            if (OracleInfectionSave.HasRoomOvergrowth(entries, "pebbles", 10))
                throw new Exception("Uninfected pebbles must not have overgrowth.");
        }),

        ("Passive faith delta recovers in active infected room and returns zero when paused or uninfected", () =>
        {
            double gain = OracleInfectionRules.PassiveFaithDelta(Dt, active: true, infectedRoom: true, ratePerSecond: 3.0f);
            if (Math.Abs(gain - 0.075d) > 1e-7d)
                throw new Exception($"Expected 0.075 per tick at 3/s, got {gain}");

            if (OracleInfectionRules.PassiveFaithDelta(Dt, active: false, infectedRoom: true, ratePerSecond: 3.0f) != 0d)
                throw new Exception("Inactive/paused state must yield 0 passive faith.");
            if (OracleInfectionRules.PassiveFaithDelta(Dt, active: true, infectedRoom: false, ratePerSecond: 3.0f) != 0d)
                throw new Exception("Uninfected room must yield 0 passive faith.");
            if (OracleInfectionRules.PassiveFaithDelta(0f, active: true, infectedRoom: true, ratePerSecond: 3.0f) != 0d)
                throw new Exception("Zero dt must yield 0 passive faith.");
        })
    };
}
