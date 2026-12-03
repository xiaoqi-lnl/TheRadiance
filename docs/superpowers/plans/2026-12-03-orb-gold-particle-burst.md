# Orb gold-particle impact implementation plan

> **For agentic workers:** Use superpowers:executing-plans for this single cosmetic feature.

**Goal:** Replace the Orb impact ring with a dense golden particle cloud that bursts outward and fades in about 0.6 seconds.

**Architecture:** Retain the OrbBurstEffect constructor and lifecycle ownership. One cosmetic actor owns a bounded set of small Basic-shader sprites in the already validated camera-transformed GrabShaders world layer. Analytic damped expansion and a latched render age keep pause, interpolation and multiple cameras coherent without spawning gameplay objects or changing Unity's physics RNG.

**Tech stack:** C# net48, Rain World/Futile, existing isolated native test runner.

## Approved design

User approved: remove the expanding circle; white-gold core and warm-gold outer particles, fast outward burst followed by slowing/fade, about 0.6 seconds; remain bright in darkness. No new textures. Damage, radius, faith costs, impact triggers and audio remain unchanged. User separately authorized direct DLL-only deployment after tests and game exit, without touching art/config/audio or launching the game.

## Implementation choices

Use 48 tiny sprites, per-particle size/reach variation and staggered 17..24-tick lifetimes (40Hz). A slower bright core keeps the center dense while warmer outer particles scatter. No halo/backing disk, ring mesh, trail or extra gameplay damage. Extract OrbBurstEffect into its own small file; leave HomingOrb.Explode and all callers intact. Retain current owner-death/room/shortcut teardown.

## Review focus

- Continuous flight/impact loop and one-shot explosion sound/damage remain unchanged.
- Paused rendering and multiple cameras do not advance or jump the burst.
- Effect stays in world coordinates and is readable in dark scenes, preserving the accepted small-VFX overlap tradeoff.
- Bursts clean up after 24 active ticks and on owner teardown; no per-frame object accumulation.
- Configured explosion radii scale visual spread only; particle size/count remain bounded.

## Task and verification

- [x] Replace the old mesh-specific native case with actual-particle geometry, color/density/spread, damping/fade, camera, pause, lifetime and teardown checks; observe RED on current source.
- [x] Implement one bounded OrbBurstEffect and remove its old ring body. Keep callers and audio/physics unchanged.
- [x] Run the complete build and inspect a software render of actual production sprite poses on dark/light backgrounds. Label it as geometry/color preview, not Unity GPU proof.
- [x] Obtain one independent final review and address material findings. Keep the isolated local branch; no push or merge requested.
- [x] Once the game closes, recheck deployed baseline, create fresh guarded rollback, replace only DLL and read it back. Same-scene GPU acceptance belongs to the user's next game session.

## Ledger

Base: e5b1237, the deployed dark-area fix integrating teleport/appearance audio. Workspace is the existing linked worktree; other worktrees are not modified. Game was running at task start, so runtime replacement is gated.

- RED: old ring failed the 48-particle requirement (red.log). Initial particle layout then failed the dense-center requirement (dense-core-red.log); the software preview exposed a dotted-core ring, corrected with stratified central reaches.
- GREEN: full-build.log: 170/170 pure, 66/66 native-boundary, 83/83 range/render, 17/17 audio; integration contracts and zero-warning/error builds passed.
- Visual acceptance: inspected actual SpriteLeaser poses on dark/pale backgrounds; compact white-gold core, varied warm scatter, damped expansion and fade. Software preview, not a Unity GPU screenshot.
- Final review: independent Sol6.1 found no P1/P2. Shortcut guard remains verbatim; its unexercised branch is not a new defect because shared owner-teardown behavior is exercised for death and room departure.
- Integration ruling: another completed deployment removed startup appearance sound (clean cd3fafc, installed DLL matches its build). Rebase this unchanged cosmetic patch onto that source and run the integrated suite, preserving the user's newer audio choice. Do not modify the other worktree.


## Integrated delivery — 2026-12-03 22:55:46 +08:00

- Retained the completed cd3fafc startup-audio removal. Reviewed particle implementation is unchanged by integration; product source b9e41fdd3270b2ca39e263f86542a368e65ab0b4.
- Final integrated build: integrated-full-build.log; 170/170 pure, 66/66 native-boundary, 81/81 native range/render, 17/17 audio (334 total), integration contracts passing, zero build warnings/errors. Range count differs from the earlier run because the newer baseline removed startup-appearance cases; all remaining and particle cases pass.
- Deployed only newest/plugins/TheRadiance.dll after game exit, fresh baseline readback and backup. Installed bytes match candidate (162304 bytes; assembly 0.6.5.0). Artwork, config, metadata, sounds mapping and audio bytes are unchanged. No game launch.
- Guarded rollback: D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\gpt\pre-orb-particles-20261203-225545\Restore.ps1; deployment.json sits beside it. It restores the immediately preceding DLL, preserving the current startup-audio choice and dark-area fix.
- Local source branch/worktree retained; no merge or remote publication. Same-scene Unity particle appearance is for the user's next game session; software production-pose inspection is complete.

