# Darkness control revision Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Body-local tremor without dropping flight/poles, tier2/3 movement slowdown, and paid flight beyond free budget.
**Architecture:** Extend existing per-player darkness simulation and budget; gate voluntary movement and cast eligibility independently of stun. Native locomotion hooks temporarily scale per-player movement factors with finally restoration; flight scales its target speed. Body animation uses graphics body parts, not whole sprite translations.
**Tech Stack:** C#/net48, BepInEx, existing pure/native test harnesses.
**Spec:** docs/superpowers/specs/2026-12-04-darkness-control-design.md

## Global Constraints
- Base0c1382d; keep latest audio and .8/s configured natural drain. No game deployment/launch/config/save writes.
- Old callers retain original contracts; tier3 must not detach poles or cancel paid flight, and must consume held skill gestures.
- Native hooks attach/detach symmetrically; pause freezes timers/fees; no new whole-sprite offset.

## Review Focus
- Other mods/native code overwrite locomotion coefficients: scope/restore modifications, do not mutate shared SlugcatStats.
- Tier3 interrupts at the cast-completion frame: cancel before cost/damage; no queued cast after release.
- Pole jump synthetic input masking and flight remain stable; flight budget/fees continue during temporary interruption.
- Exact last free-budget fraction is not billed twice; insufficient faith cannot buy partial unpaid frames.
- Graphics missing/dead/multiple cameras or tier switches: no accumulated position offsets or stale control locks.

### Task 1: Simulation, physical integration and regressions
**Files:** src/DarknessRules.cs, src/DarknessSystem.cs, src/DarknessShiver.cs, src/Plugin.cs, src/TeleportSystem.cs; tests/DarknessPure/Program.cs, tests/RangeNative/Program.DarknessRecovery.cs, new tests/RangeNative/Program.DarknessControl.cs, tests/Native/FaceLaserPluginTests.cs.
**Interfaces:** Consume FaithState.TrySpend, FlightState, existing preparation/cast eligibility. Produce optional paid-flight Tick overload, per-player MovementMultiplier/Interrupted/Tremor offset and per-player teleport cancel. Existing Tick/CanFly usages remain compatible; production uses the new paid route.
- [x] Add pure overtime fractional billing, no charging during pause/support/nonflight, movement tier and tremor timing tests; watch RED.
- [x] Implement pure budget and interruption timing, optional rates/config; watch GREEN.
- [x] Read installed native movement/graphics consumers. Add native fee/exhaustion tests, body-local graphics/no global sprite mutation, scoped locomotion restoration and actual PlayerUpdate interruption tests; watch RED.
- [x] Wire supported native movement factor hooks and flight target speed, local body animation, no-drop interrupt/cast cancellation, then run targeted native GREEN.
- [x] Update old budget-exhaustion test to use explicit legacy route while new tests assert paid production path; do not silently reinterpret old contracts.
- [x] Update usage doc and run build.ps1; expect all suites and integration checks green. One fresh independent review; fix important findings RED-to-GREEN and affected suites. Commit own candidate only, report in artifacts/darkness-v2.
