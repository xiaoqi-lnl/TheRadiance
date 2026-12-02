# Soft Feather Tail Implementation Plan
> Execute inline with superpowers:executing-plans; independent read-only review before delivery.
Goal: Keep user artwork/layout, replace rigid feather rotation with supported curved mesh and damped tip inertia.
Architecture: pure FeatherDynamics owns deterministic tip state/curve; FeatherTailGraphics owns simulation update + interpolated textured triangle strips. Native tail physics unchanged.
Tech: existing C# net48 game API; net10 linked pure tests; native Futile preview fixture.
Spec: ../specs/2026-12-02-soft-feathers-design.md
- [x] RED/GREEN dynamics tests: anchored roots, lag, bounded curvature, settle, pause, teleport reset, draw purity.
- [x] Replace seven FSprite instances with eight-section meshes; preserve UV/mirroring/PNG, update-only physics, interpolated draw and existing lifecycle.
- [x] Build real runtime plus existing regressions; inspect rendered mesh preview and repair independent review findings.
- [x] After game closes, back up current DLL and deploy only verified DLL; user checks running/turning softness.
No changes to artwork, existing gameplay/config values, other owners' code or remote PRs.

- [x] User accepted the deployed soft-feather dynamics (reply: 没问题). Artwork/layout were already accepted.
