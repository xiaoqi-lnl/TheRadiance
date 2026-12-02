# Meditation Implementation Plan

> **For agentic workers:** Use superpowers:executing-plans for inline execution.

**Goal:** Add the approved held-key stationary faith recovery with a gentle golden aura.
**Architecture:** Extend the existing deterministic FaithState; character-scoped current-frame input checks and native LightSource feedback.
**Tech Stack:** C# net48, installed Unity InputLegacyModule/BepInEx/SlugBase, existing net10 behavioral tests.
**Spec:** ../specs/2026-12-01-meditation-design.md

## Global Constraints
- Keep passive drain 0.4/s, maximum 100, sleep threshold 60.
- Default F held; recovery 4/s extra (net 3.6/s); both configurable.
- No knockback, infection, invulnerability, flying or other character effects.
- Do not modify existing saves/active-mod lists or replace a running DLL.

## Review Focus
- Holding the key while moving or traversing shortcuts must not recover.
- Pause/death/crossing zero cannot regenerate or revive.
- Shelter closure freezes the resource on the very frame of closing.
- Aura must be destroyed on interruption, room transition, death or disabled updates.
- Use actual public game members and current-language HUD font.

## Task 1: Resource, controls and feedback
Files: src/FaithState.cs, src/Plugin.cs, src/Radiance.csproj, tests/Program.cs, README.md, mod metadata and role description.
Interface: FaithState.Tick(double seconds, bool active, bool meditating=false, double recoveryPerSecond=0) keeps existing callers; IsMeditating exposes effective state.
- [x] Add behavior tests, extend only the interface, observe meaningful new-test failures.
- [x] Implement minimum net recovery and state transitions; all tests green.
- [x] Wire current-frame input/config, native aura and HUD state without combat changes.
- [x] Build against actual assemblies, review the candidate, address material findings.
- [x] Deploy when game is closed, preserve actual config values, document defaults and remaining live checks.