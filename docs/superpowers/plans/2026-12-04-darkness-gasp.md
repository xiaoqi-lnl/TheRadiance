# Darkness tier3 gasp Implementation Plan
> REQUIRED SUB-SKILL: superpowers:executing-plans; implement inline with one final independent review.
Goal: continuous native-style gasp plus8s/.5s no-drop interruption.
Spec: docs/superpowers/specs/2026-12-04-darkness-gasp-design.md
Base39e4482; no deployment/game/config/save/material changes.
Task1 (one shared state owner):
- [x] Pure RED: tier2 elapsed must not carry into tier3;8s interval,.5s duration,pause and exit.
- [x] Native RED: actual default8/.5, same native body amplitudes/unchanged oxygen, actual graphics Update while running/pause/exit/real exhaustion.
- [x] Implement independent tier3 timer and post-native graphics hook, attach/detach symmetrically; existing timed test fixtures explicitly select accelerated Tier3InterruptInterval.
- [x] Update usage; full build green; one independent review, important fixes RED-to-GREEN; commit candidate only.
Review focus: motion overwritten by running animation; early interrupt on tier entry; real exhaustion double amplitudes; pause/multicamera advancing timers; Jump/Throw release lifetime over .5s.
