# Custom Plague Ring Art Implementation Plan
> Execute inline with superpowers:executing-plans; one independent review before deployment.

**Goal:** Support two custom PNG ring images, slow simulation-driven rotation, and preserve exact infection range/opacity.
**Architecture:** A small PlagueRingArt loader/cache holds the two atlas elements and configured rotation speed; PlagueRing selects native sprite or existing mesh. Existing constructor/caller behavior remains available. PlagueSystem receives optional art settings through an explicit configuration method; game mechanics stay unchanged.
**Tech Stack:** C# net48 Unity/Futile, existing net48 native render tests and full build.
**Spec:** docs/superpowers/specs/2026-12-02-plague-ring-art-design.md

## Constraints and review focus
Preserve the currently deployed soft-feather implementation and plague/flight/range behavior. Default15deg/s, aura alpha1/death alpha0.4; scale images to twice the same radius used for gameplay. No tier system now. Pause/fps independence, separate image lookup/caching, safe missing/invalid image fallback, no changed old constructors, no unrelated D: edits. Missing user images remain a visible handoff dependency.

### Task1: custom rotating ring rendering
- [ ] Write and run RED native tests for actual FSprite selection, separate elements, exact diameter/alpha/color, rotation/interpolation/draw purity, pause and blank-art fallback.
- [ ] Implement loader/cache and config wiring, retaining old constructors and mesh fallback; GREEN full regression suites and compile.
- [ ] Inspect native render output with an explicit test-only pattern; document two image paths, restart behavior and deferred god-power growth. Update package version.
- [ ] Independent read-only review and material fixes, then synchronize only own delta into the current owning source, backing up and deploying if game is closed and live/source baseline unchanged.
