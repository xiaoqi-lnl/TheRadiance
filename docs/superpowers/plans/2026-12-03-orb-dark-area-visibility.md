# Orb dark-area visibility implementation plan

> **For agentic workers:** Use superpowers:executing-plans for this single rendering correction.

## Design

Custom artwork is a small emissive, world-positioned overlay. Keep its Basic shader, source PNG, 32px fit, alpha, rotation and collision. Default placement moves from Foreground (after LevelColor but before terrain/mask-dependent foreground lights and fog) to GrabShaders, after those scene passes and before Bloom and HUD. This layer is among the world layers transformed by the installed SBCameraScroll 3.3.1 (indices 0 through 10), unlike HUD/Bloom. Preserve explicit containers and the no-art Midground fallback. The existing accepted foreground/wall-edge overlap tradeoff remains.

The full screenshot excludes water at the orb position. Vanilla LightSource/Fog read terrain and the pre-level object mask, which excludes the current foreground orb; their later alpha blending can cover it. The precise active covering pass is not identified by the screenshot. This correction closes that ordering gap; GPU acceptance requires the user's same-scene check.

## Task

- [x] Expand the native camera fixture to the actual 15-layer ordering. Require custom Orb after Foreground/Fog, ForegroundLights and Water, before Bloom/HUD; test repeated placement, multiple cameras, world/camera coordinates, white tint and alpha. Observe failure on current source.
- [x] Change only HomingOrb default custom-art placement to GrabShaders. Preserve explicit containers and procedural fallback.
- [x] Run the native rendering regression and complete build. Record actual evidence; do not call CPU/native fixtures a Unity GPU render.
- [ ] Stage candidate. Game is running: do not replace DLL or stop it. Recheck installed state and create a fresh guarded rollback before any later deployment.

## Evidence and ledger

- RED: `artifacts/orb-fringe-20261203/orb-dark-red.log`: old Foreground implementation fails the custom Orb ordering assertion (0/1). The changed fixture uses RoomCamera's actual 15-layer mapping.
- GREEN: one complete `build.ps1` invocation; `artifacts/orb-fringe-20261203/orb-dark-full-build.log` contains 170/170 pure, 66/66 native-boundary, 77/77 native range/render and 15/15 SkillAudio passing, integration contracts passing, and zero-warning/error builds. The previously failing actual-HomingOrb native case passes, including repeat placement, multiple cameras, offset world coordinates, fallback and explicit-container checks.
- Ruling: use GrabShaders rather than Bloom/HUD — installed SBCameraScroll 3.3.1 transforms world indices 0..10 only. Moving the sprite into unzoomed UI would misalign it when zoomed. No hooks or dependency on the camera MOD were added.
- Ruling: leave global bloom/ghost distortion above the orb — preserve whole-scene presentation. The native order test does not run Unity shaders; same-scene visual acceptance remains pending.
- Scope: product diff changes only `HomingOrb.AddToContainer`. No art, shader, physics, damage, input or audio edits.
- Pre-deployment readback: game now closed; installed DLL is byte-identical to the previous recorded deployed candidate. Independent Sol 6.1 review found no actionable P1/P2; scoped deployment is ready.

- Final review: independent read-only Sol 6.1 review; no P1/P2. Exact active covering pass and GPU appearance remain unverified.
- Integration ruling: retain the isolated local branch/worktree for deployment source and recovery. No merge, push or PR operation is part of this follow-up.


## Integrated candidate and deployment gate

- First deployment attempt stopped before writing: installed DLL changed after backup. The completed teleport/appearance-audio deployment receipt identifies its clean source as 7a22252. Installed DLL matched that source's build byte-for-byte (162,816 bytes).
- Rebased the unchanged reviewed Orb patch onto 7a22252. Candidate product commit: 2cf35c2; only the same rendering method and tests change relative to that baseline. The other owner's worktree was not modified.
- Integrated full build: artifacts/orb-fringe-20261203/orb-dark-integrated-full-build.log. 170/170 pure, 66/66 native-boundary, 83/83 range/render and 17/17 audio passed; integration contracts and zero-warning/error builds passed. This includes the newly deployed teleport/appearance lifecycle regressions.
- Candidate: mod/newest/plugins/TheRadiance.dll, 162,816 bytes, assembly 0.6.5.0. No product changes after this build.
- Current status: NOT DEPLOYED. A second deployment attempt stopped at its initial game-running guard, before creating a new backup or writing any game file. User has been asked to close the game. Resume: recheck installed DLL still matches 7a22252, take fresh actual-current scoped DLL backup plus guarded Restore.ps1, deploy candidate only, then user checks the same dark scene after restart.

