# Feather Tail Implementation Plan
> Use superpowers:executing-plans inline, one fresh independent review after implementation.
Goal: Add seven layered feather sprites following the existing tail bones, using a single user-drawn PNG.
Architecture: FeatherLayout pure math; FeatherTailGraphics owns hooks, texture loading, SpriteLeaser mapping and visibility restore; Plugin owns lifecycle/config. Reuse current branch, no unrequested worktree.
Tech: C# net48 actual Rain World/DMS APIs; net10 pure tests; selective PNG deployment.
Spec: docs/superpowers/specs/2026-12-02-feather-tail-design.md
## Risk checks
DMS changes tail[]/index2 mesh; native container puts appended sprites in Foreground; original tail must never disappear without art; pause/camera/room and cleanup; preserve all other owners' files.
## Tasks
- [x] Write failing geometric tests (7 layers, mirrored pairs, bounded angles, arc interpolation and repeated points), implement pure layout and establish GREEN.
- [x] Implement image loading and appended sprites after native init; post-draw layering/tail visibility, per-camera cleanup and pause-aware phase; compile native APIs.
- [x] Add single-PNG deployment helper/guide, update version0.5.0/build; independent review and targeted repairs.
- [x] After user exit, found installed flight/plague updates; integrated main80a90e1, rebuilt/reviewed, backed up current DLL/metadata and deployed0.5.0 only. Config/JSON/skins untouched.
- [ ] User PNG received, inspected and selectively deployed (128x32). Await user-operated actual tail image/animation/DMS and shape checks.
