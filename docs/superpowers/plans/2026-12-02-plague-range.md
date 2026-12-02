# Plague Range Implementation Plan

> Execute inline with superpowers:executing-plans; one independent review before deployment.

**Goal:** Show hollow precise infection rings and allow infection through terrain, without through-wall knockback.
**Architecture:** Retain existing PlagueSystem lifecycle. Separate infection range/layer filtering from knockback ClearPath. Reuse CosmeticSprite/TriangleMesh for ring rendering, with a single shared geometry/radius source.
**Tech Stack:** C# net48 Rain World/Futile; net10 pure tests; net48 native-boundary tests.
**Spec:** docs/superpowers/specs/2026-12-02-plague-range-design.md

## Global constraints
Final base 17fa996 matches newly installed method IL (earlier installed bases were 43bc686/cad33dd). Preserve its flight, shock/DOT fixes and feather-tail support. Aura radius 85, opacity 1. Burst radius configured/default 120, opacity 0.4, duration 22 ticks. No shared D: source edits, config/skin/JSON changes or remote writes.

## Review focus
1. Thin wall infection must not imply knockback/stun through walls.
2. Dead/player/cross-room/cross-layer/out-of-range exclusions stay intact.
3. Render radius stays fixed and the circle interior stays clear at alpha 1/0.4.
4. Stop, death, room change, pause, shutdown and Detach clean up/preserve the right ring state.
5. A concurrent live-plugin update must stop deployment, not overwrite it.

### Task 1: Range behavior and hollow-ring visuals
- [x] Write behavioral/native-boundary tests for wall infection, exclusions and ring lifecycle, plus render geometry/alpha and 22-tick expiration; observe RED.
- [x] Separate infection from ClearPath knockback; change death spreading only; implement shared hollow ring drawing and meditation lifecycle; establish GREEN.
- [x] Inspect a render generated from actual mesh data, update usage docs and package metadata to 0.4.1; build/package using established entry point.
- [x] Independent read-only review, resolve material findings with focused regression tests, record evidence and local commit.
- [x] Recheck live plugin against original IL; if unchanged and game closed, back up DLL/metadata and deploy only these two files; inspect effective DLL and preservation of config/JSON/skins. If another update/game is active, retain package and report the specific dependency.
- [ ] Write behavioral/native-boundary tests for wall infection, exclusions and ring lifecycle, plus render geometry/alpha and 22-tick expiration; observe RED.
- [ ] Separate infection from ClearPath knockback; change death spreading only; implement shared hollow ring drawing and meditation lifecycle; establish GREEN.
- [ ] Inspect a render generated from actual mesh data, update usage docs and package metadata to 0.4.1; build/package using established entry point.
- [ ] Independent read-only review, resolve material findings with focused regression tests, record evidence and local commit.
- [ ] Recheck live plugin against original IL; if unchanged and game closed, back up DLL/metadata and deploy only these two files; inspect effective DLL and preservation of config/JSON/skins. If another update/game is active, retain package and report the specific dependency.
