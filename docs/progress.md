# Implementation record — 2026-12-01 faith slice

- Scope and project directory explicitly authorized in chat. Implement inline; no unrelated repository/worktree needed because this is a new independent project.
- Ruling: use adjustable initial 100 / decay 0.2 per simulation second; refill at next cycle for this partial slice, because recovery skills are out of scope. Clearly document this temporary cycle contract.
- Ruling: no global dependency installation; restore the already-downloaded reference package into a D: local cache.
- Status: tests being established; production not implemented.
- RED: minimal resource interface produced 10 expected failures / 12 tests. GREEN: deterministic decimal resource passed all 12 tests.

- Independent review found one material issue: rejected forced starvation sleep left sleepCounter negative and blocked movement. Reproduced in regression test (13/14), fixed by resetting sleep/force-sleep/curl state on rejection; all 14 tests now pass.

## Delivery checkpoint
- Source: D:\Rain World Mods\TheRadiance.
- Plugin built successfully against installed game assemblies: 0 warnings, 0 errors.
- All 14 behavior/regression tests passed.
- Package contains only TheRadiance.dll, modinfo.json and slugbase/radiance.json.
- Corrected candidate deployed to StreamingAssets\mods\the-radiance; enabled-mod lists were not edited.
- Existing game saves/settings and enabled lists backed up under artifacts\pre-live-20261201-191718 before launching the game.
- Started the game to inspect startup, then gracefully closed only that owned process before updating the plugin. The new plugin was not enabled during that launch, so it is not gameplay validation.
- User offered to operate live testing. Current config intentionally uses InitialFaith=100 / DecayPerSecond=2 (about 50 simulated seconds to zero), to shorten that test; restore DecayPerSecond=0.2 after user reports the result.
- Pending: actual character registration/loading, HUD render, in-game pause/decay/death, room transition and sleep-boundary tests. No live success claimed.

## 0.1.1 loading correction
- User live test reached Radiance player initialization, then stalled during gameplay loading.
- Actual exception: FieldAccessException on private ShelterDoor.closedFac in TheRadiance.Plugin.PlayerUpdate.
- Root cause: compiling against PUBLIC-Assembly-CSharp hid a runtime accessibility violation. The plugin did not establish private-access permissions and does not need them for this slice.
- Regression: changed compile reference to actual RainWorld_Data/Managed/Assembly-CSharp.dll; old source failed on closedFac as expected.
- Fix: use the public ShelterDoor.IsOpening getter, which returns closedFac != 0, preserving the intended fully-open-door condition. Keep the actual runtime assembly as the build reference so similar invalid accesses fail at compile time.
- Verified: 14/14 behavior tests; plugin compiled against real runtime assembly with 0 warnings/errors; 0.1.1 staged and deployed. No other compile-time private accesses found.
- Captured original logs and previous deployed DLL under artifacts/loading-failure-20261201.
- Pending user retry to establish that the character enters gameplay and observe faith/pause/zero-death behavior. Quick test remains 100 initial / 2 per simulated second.

## 0.1.2 localized HUD correction
- User retry loaded 0.1.1 and initialized Radiance. Previous private-field exception is absent; new exception is FutileException: Couldn't find font named 'font', from DrawFoodMeter.
- This run logged exactly the resource depletion death path while rendering stalled; gameplay simulation was advancing behind the failed HUD rendering.
- Actual game language is Chinese. Confirmed Custom.GetFont() resolves Chinese/current-language registered fonts, and native HUD also uses Custom font selection instead of a fixed English atlas name.
- Fix: construct the faith label with RWCustom.Custom.GetFont(); log the selected font only when the label is created.
- Verified: all 14 model/regression tests pass, actual-runtime-API compile succeeds with 0 warnings/errors, 0.1.2 deployed.
- Captured prior logs/DLL under artifacts/loading-failure-0.1.1. Live confirmation of the visible HUD is still pending.

## 0.1.3 faith-rate adjustment
- User confirmed 0.1.2 enters gameplay and the player dies when faith reaches zero. This establishes the live zero-death path; pause/room-change/shelter-boundary checks remain unreported.
- User requested 0.4 faith per simulated second instead of the temporary 2/s fast-test setting.
- Updated both the effective BepInEx configuration and code default to 0.4, keeping initial/max faith at 100. Expected active lifetime is 250 simulated seconds (4m10s).
- Updated active spec, README and rate/duration behavior tests. All 14 tests pass; 0.1.3 builds without warnings/errors and is deployed. Game was not running during replacement.
- Quick-test configuration is now retired; do not restore the earlier 0.2 default.

## Meditation 0.2.0 implementation
- User approved basic stationary held-key recovery and simple light feedback, excluding combat effects.
- RED: 5 new behavior failures / 22 tests; GREEN: all 22 pass after implementing net recovery, cap, pause and no-resurrection semantics.
- User changed default meditation key to F and reaffirmed no pickup. Applied F; CanIPickThisUp denies only Radiance. Vanilla pckp input does not block meditation, because F may map to it.
- Current-frame input is checked after vanilla update; actual position change, rather than residual physics velocity, determines physical movement. Public opening/closing shelter flags freeze resources.
- Light uses confirmed public API, requireUpKeep lifecycle, and noGameplayImpact to keep it cosmetic.
- Review agent previously failed due usage quota; resumed the same reviewer after user requested continuation. Live F/recovery/aura checks pending user operation.
- All 22 behavior/regression tests passed and 0.2.0 compiled against actual runtime API with 0 warnings/errors.
- Verified distribution contains only own DLL, role JSON and modinfo. Deployed 0.2.0 with game closed; preserved old plugin/config under artifacts/pre-meditation-0.1.3.
- Added missing Meditation section with Key=F and RecoveryPerSecond=4. Existing InitialFaith=100 and DecayPerSecond=0.4 remain effective.
- No game launched or active-mod/saved-game files modified during this update. User live test is the remaining visual/control acceptance dependency.

- Independent read-only reviewer found no actionable runtime blockers. Confirmed batfly auto-grab is disabled in role JSON, current-frame movement/F handling, death/shelter semantics and native upkeep cleanup. Remaining live acceptance: stationary movement tolerance, F start/stop and actual aura appearance.
- Ready for user live test: allow some faith decay, hold F without movement to observe net +3.6/s / MEDITATING / gold aura, release or move to stop.

## 0.2.1 recovery/brightness tuning
- User confirmed held-F meditation recovery works in game. Requested net recovery 2 faith/s; interpreted the wording '每秒净回复改为2秒' as 2 points/s and stated that interpretation in chat.
- New default and actual RecoveryPerSecond=2.4, unchanged DecayPerSecond=0.4 => net +2/s. Two default-rate regression tests failed on old default, then passed on new default; all 24 tests pass.
- Latest user clarification: only increase brightness, do not enlarge aura. Kept radius 85 ± 5; changed alpha from .35 ± .04 to .65 ± .06.
- User explicitly closed game; checked before deployment. 0.2.1 built with 0 warnings/errors and deployed, preserving old config/DLL under artifacts/pre-meditation-0.2.1.
- Added base-attribute editing guide; no running/jumping/tunnel stat changed. Strengthened aura appearance still needs user visual acceptance.

## 0.2.2 normal jump trial and direct launch shortcut
- User asked to try raising jump height. Implemented adjustable Movement.JumpMultiplier default1.2 on ordinary standing jump only, vertical launch velocities/held boost; horizontal and special jumps unchanged. 1 restores vanilla.
- RED: normal-jump test failed with no-op transform; GREEN: all28 tests pass after implementation. True runtime assembly build0warnings/errors.
- Native Jump branch read in full; callback is character-scoped and uses pre-orig branch state. Post-orig modifies successful positive ordinary launch only.
- Detected separate user edits: source role JSON speeds1.8/1.8/2.1, live2/2/2.3. Kept both unchanged; deployed DLL/modinfo only, backed up previous DLL/config under artifacts/pre-jump-0.2.2.
- Created C:\Users\Hp\Desktop\雨世界（直接启动）.lnk -> D:\SteamLibrary\steamapps\common\Rain World\RainWorld.exe with correct working directory; verified shortcut properties, not tested with Steam exited. No DRM/auth or game binary changed.
- Latest startup loads23 plugins. No timing evidence isolates the slow stage; direct shortcut removes Steam-library clicks, not MOD initialization.
- Jump height/feel remains pending live user acceptance; no game launched in this update.

- Independent jump review found no concrete blockers: pre-orig branch selection excludes special jumps, only vertical velocities/boost are changed, multiplier1 preserves vanilla, and registration/removal are paired. Ready for user jump-feel testing.

## 0.2.2 installed configuration tuning (2026-12-01)
- User clarified JumpMultiplier should be set directly to 1.3, not 1.2 multiplied by 1.3. Effective JumpMultiplier=1.3.
- Effective DecayPerSecond=0.8, giving 125 simulated seconds from 100 faith without recovery.
- Preserve the existing player-facing meditation net recovery of +2/s: extra RecoveryPerSecond=2.8 offsets the new 0.8/s decay.
- Configuration-only update after user exited the game; source defaults, DLL, package, role JSON and art unchanged. No redeployment required. Takes effect on next launch.
- Read-back checks passed for all three values and confirmed the rest of the configuration text is unchanged. No new live gameplay test performed.
- Previous effective configuration backed up at D:\Rain World Mods\TheRadiance\artifacts\pre-tuning-20261201-205125\local.theradiance.cfg.

## 0.3.0 homing sword implementation (in progress)
- User chose auto-targeting homing swords instead of mouse-aimed straight shots. Native implementation uses AI hostility and visibility, protected Player/slugpup exclusion, native terrain-clipped body sweeps plus close-overlap handling, owner kill attribution, simulation-time cooldown and capped steering.
- Default hold Mouse0, cost2, damage1, interval0.4s. Procedural gold blade/hilt/trail; no external sword texture needed.
- RED: new cases produced33/46 passes against stubs; GREEN:46/46 tests after resource spending/controller/steering rules. Built against actual game runtime with0warnings/errors; Unity.Mathematics is referenced privately=false solely for actual overloaded math APIs.
- Existing installed decay0.8, extra recovery2.8(net2), jump1.3 and per-install role/skin files must remain unchanged.
- Review raised old full-deploy overwrite risk. Added explicit -Deploy -PluginOnly to update DLL/metadata safely; original -Deploy retains full source-sync contract with explicit README warning.
- Independent runtime review and live appearance/combat checks pending. No game plugin replacement performed yet.

- Independent review found and corrected: approximate Room.VisualContact wall-corner misses (combine with exact tile DDA), through-corner body hits (verify contact-to-chunk-center for overlap and sweep), pre-perception tamed-lizard safety (FriendTracker plus existing like/tempLike >0.5), dialog-freeze movement (GamePaused/pauseUpdate), and map/sleep/scripted-control input bypass.
- New regression cases showed47/51 passes before the rule fixes; post-fix logic run and runtime build recorded below. Precise collision call sites checked directly against native current-version implementations, beyond the pure predicate tests.

- GREEN after review fixes:51/51 tests, runtime build0warnings/errors. Safe -Deploy -PluginOnly entry exercised successfully; final ZIP contains only own28160-byte DLL, role JSON and metadata (no game/third-party DLLs).
- Deployed0.3.0; prior plugin/config/full saves captured under artifacts/pre-swords-live-20261201-214225, with restore-plugin.ps1 restoring only the old plugin/metadata.
- Actual startup logged Loading [The Radiance0.3.0]; no Error/Exception entries in BepInEx log. User confirmed manually closing this startup run; no unexpected crash established.
- Config read-back after runtime initialization: Faith100/decay0.8, meditationF/extra2.8, jump1.3, FlyingSword Mouse0/cost2/interval0.4/damage1. Installed role JSON remained byte-for-text identical across deployment; skin paths were not deployment targets.
- Live combat/visual acceptance remains with user: enter Radiance story near a visible hostile lizard, hold left mouse, inspect gold blade and trail, pursuit,2-faith shots and hit response; then check no-target/blocked-wall cases. No screenshot of an actual sword or combat hit was obtained in the root's startup-only run.

## 0.3.1 sword damage and game-action binding
- User live-tested0.3.0 and confirmed homing works, requested damage10 and firing bound to the game's Throw action.
- Before change: compiled PlayerUpdate did not read InputPackage.thrw and did read swordKey. New default-damage regression failed (51/52 passed) with old value1.
- Source now reads self.input[0].thrw after vanilla's current-frame input processing; removes the independent FlyingSword.Key binding, preserves held-repeat, cooldown, pause/map/sleep/script controller guards and meditation exclusion.
- Damage default10; installed configuration must also be migrated from1 to10. Other installed tuning and all JSON/skin files remain unchanged. Test/build/deployment results follow.

- GREEN52/52; runtime build0warnings/errors. Actual compiled PlayerUpdate reads Player.InputPackage.thrw; independent swordKey field absent.0.3.1 packaged and deployed DLL/metadata only, migrated installed Damage=10 and removed only obsolete FlyingSword.Key (F meditation preserved). All other parsed config values unchanged; user role/skin files not touched.
- Previous live DLL/config/metadata backed up at D:\Rain World Mods\TheRadiance\artifacts\pre-sword-0.3.1-live-20261201-215453. No game launched in this update; throw remapping and10-damage feel pending user live confirmation.


## 0.4.0 toggle-flight implementation (PR source)
- Airborne fresh Jump presses toggle flight on/off. The ground-jump frame is ignored so ordinary takeoff does not accidentally enable flight.
- Ground contact cancels flight. Positive-damage or positive-stun `Creature.Violence` events cancel flight and suppress re-toggle until Jump is released, matching the requested "hit closes flight" rule rather than only listening for `Player.Stun`.
- Flight retains gravity by default. Defaults: `GravityScale=0.22`, `MaxSpeed=6`, `Steering=0.22`, `IdleDrag=0.92`; the allowed scale `0` removes flight gravity. Steering/drag and compensation for the removed gravity fraction now run before native body-chunk integration (see the P2 correction below).
- Directional input is normalized so diagonals do not gain extra speed. Flight and meditation are mutually exclusive.
- Light wings remain part of the existing Radiance arm artwork; this change adds no independent wing sprite, atlas or render layer.
- Added pure flight state/math regression cases and bumped source/mod/package version to 0.4.0.
- The original PR authoring environment lacked the .NET SDK and Rain World runtime assemblies. The Windows review-fix verification is recorded below; README live checks remain pending.


## 0.4.0 P1 grounding correction
- Review against head 7dfc010 found that `player.standing` is a posture flag, not a reliable ground-contact signal. This could block flight after an ordinary jump and cancel flight when upward input makes vanilla set `standing=true`.
- Removed `player.standing` from flight grounding. Flight now treats the player as grounded only when a body chunk reports downward contact (`ContactPoint.y < 0`).
- Added regression coverage for post-jump activation after contact clears and for upward flight remaining active with no body contact.
- Previous reviewer reported 61/61 tests and 0-warning/0-error compile on 7dfc010 before this correction. The original authoring environment did not compile this correction; the Windows review-fix verification below includes it.

## 0.4.0 P2 input-release and integration corrections (2026-12-02)
- Scope: PR #1, based on `00095d3`, updating `feature/flight-mode`; no merge or game deployment.
- Input RED: a held-Jump trace through synthetic zero input during stun cleared the lock (64/65 passed). `FlightState.UpdateToggle` now takes an explicit `jumpReleased` observation instead of interpreting processed `jmp=false` as release. Its caller uses the current player's public `Options.ControlSetup.GetButton(0)`, the same remapped Jump action used by native `RWInput.PlayerInputLogic`; inactive controls are not treated as release. A real release during stun or while grounded still clears the lock. Input GREEN: 67/67.
- Physics RED: continuous native-order integration tests caught nonzero displacement at scale 0, a full-gravity mismatch, and an extra gravity step during upward steering (67/70 passed).
- Flight toggles now run immediately after native `Player.checkInput`, before body physics. Steering/drag and gravity compensation run before each native `BodyChunk.Update`. Native gravity subtraction, air/water friction, position integration and collision resolution remain in place; no position rewind or shared gravity mutation is used. Grounded takeoff is still excluded, and post-update contact still cancels flight.
- Continuous-frame checks: zero gravity from rest has exactly 0 vertical displacement over 100 ticks; scale 1 with idle drag 1 matches native falling displacement; default scale yields approximately -216.6841 units and full upward steering approximately +579.6198 units over 100 ticks in the isolated gravity/friction model (`g=0.9`, air friction `0.999`). These are model results, not live gameplay measurements.
- Local verification: 72/72 behavior/regression tests pass; plugin builds against the installed non-publicized runtime assembly with 0 warnings and 0 errors. Direct `RWInput` access failed compilation because its class is internal; using its public control-setup source resolved the access issue without reflection or publicized assemblies.
- Full `.\build.ps1` passed and produced `artifacts/TheRadiance-0.4.0.zip`; its inventory contains only `TheRadiance.dll`, `modinfo.json` and `slugbase/radiance.json`. Independent read-only review checked native control mappings and update order, paired hooks, and the complete candidate diff; no actionable findings.
- No game launched. Live held-Jump hit recovery, flight feel and terrain collision remain for user testing using the updated README checks.
