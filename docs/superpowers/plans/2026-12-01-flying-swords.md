# Flying Swords Implementation Plan
> Use superpowers:executing-plans; one independent whole-feature review.
Goal: Deliver homing swords for the existing Radiance slugcat.
Architecture: Pure FaithState spending, SwordAttackState cooldown/input gating and SwordMath steering; FlyingSword uses native Room/Creature collision and procedural rendering; Plugin owns config and input.
Tech Stack: C# net48, BepInEx, actual Rain World 1.11.8 runtime assemblies; net10 logic tests.
Spec: docs/superpowers/specs/2026-12-01-flying-swords-design.md
## Constraints / review focus
Protect Player and friendly creatures; wall hit precedes targets behind it; preserve current configuration/JSON/skins; no same-frame meditation exploit; pause/death/room transitions cleanly stop effects.
## Tasks
- [x] Add tests for spending (success/insufficient/exact-zero/zero cost/dead), controller gating/free no-target/cooldown pause, angular steering and target safety. Run stubs to observe behavioral failures.
- [x] Implement pure logic and confirm all tests pass.
- [x] Implement FlyingSword target selection, native terrain-clipped sweep + overlap check, hit attribution, cleanup and mesh/trail rendering; integrate Plugin without changing existing controls/stats.
- [x] Update version0.3.0/build/README; compile runtime APIs, inspect package; independent review with relevant original requirements. Review findings repaired and regression checks passed.
- [x] Back up live plugin/config/saves; deploy DLL/metadata only with game closed. Confirm0.3.0 loads and existing tuning remains0.8/2.8/1.3.
- [ ] User live acceptance: inspect gold sword/trail and exercise pursuit, damage, collision with walls, protected companions and pause/room changes. Root startup inspection ended when user manually closed the game; do not treat this as a crash or claim combat visuals validated.
No git metadata exists here; do not create a worktree or commit unrelated workspace. Source snapshot kept in artifacts/pre-swords-source-*.
