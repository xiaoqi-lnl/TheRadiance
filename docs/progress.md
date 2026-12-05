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

## 0.4.0 plague implementation (2026-12-02, in progress)
- Verified local main cd7f790 equals provided GitHub HEAD; used only one-off git -c http.proxy= -c https.proxy= for the read request because configured local proxy was unavailable. No global proxy configuration change and no remote write.
- User supplied full core mechanics brief and explicitly requested all infection effects; copy retained in docs/reference. Scope is infection/rage/DOT/faith/death spores plus meditation knockback, not divine tiers/flight/teleport.
- Branch codex/plague-infection. RED53/63 against no-op rules; GREEN63/63 after resource recovery, deterministic pulses, death-once and targeting rules. True runtime build0warnings/errors.
- Added compiled integration regression for skill-before-virtual-damage: observed FAIL before explicit FlyingSword.BeforeHit, then PASS after attaching it. This covers creature overrides that can kill before calling base Violence. Native lifecycle hookup contract also passes.
- Registry is per plugin/game session; pause/dialog and inactive/unrealized rooms do not advance; abstract death fallback handles a lost realized corpse, with cached position and abstract ripple layer.
- AI retains native species relationship-state updates; only relationship policy/module routing is overridden. Visible nearby rivals are introduced to native trackers; unarmed species receive no invented attack animation.
- Damage/faith defaults0.25/s,1/tick,5/death, burst120; aura85/.5s. Skill-first infection, weak/cumulative stateless poison, player exclusion, geometry/ripple barriers and original sword-hostility snapshot implemented.
- Independent review and live visual/behavior acceptance pending. Existing game tuning and DMS files not modified.
- Independent review (candidate NOT accepted yet) found: static DoesntTrack gates; ScavengerTrackState.taggedViolenceType suppressing conspecific throws; direct template-based Leech/Spider attacks; BigEel direct Die and Daddy private swallow queues/tentacle grabs; cached old-room abstract death settlement; quantified small-host identity loss; old Eyes strong references; and missing full-faith motes.
- Chosen repair: create an isolated per-host CreatureTemplate copy (native copy constructor copies84 fields; explicitly retain the3 omitted fields, clone relationships, set only this copy quantified=false). This preserves individual identity and changes direct/static predation without touching shared/global templates. Restore on removal/shutdown/disable. Add narrow Leech schooling, Scav lethal-state and BigEel/Daddy attacker-side adapters; never hook Player.Die or grant generic invulnerability. Remove cached old-room death replay, release visual/Leech references during abstraction, render motes independently of capped resource gain.

- Review repair evidence: RED63/65 plus compiled-policy FAIL; GREEN65/65 and actual-runtime build0warnings/errors after per-host copied template, native Scav lethal intent, Leech/BigEel/Daddy adapters, live-only deaths, full-cap motes and abstraction cleanup.
- Preserved all native template fields: provided copy constructor assigns84 fields; retained ghostSedationImmune/isTooCloseToTerrain/defaultRelationship explicitly. Relationship array is cloned and only the infected AbstractCreature receives it; quantified=false prevents lossy native small-creature reconstruction. Shared/global templates unchanged; originals restored on death/shutdown/detach.
- Daddy private swallow-list/chunk layout is intentionally inspected via cached reflection (not illegal compiled field access), verified against current1.11.8 by the build contract test. No Player.Die interception or global player invulnerability.
- User agreed to operate the post-deployment live test. Do not start the campaign or replace the user's role/art files.

- Final release pipeline:65/65 logic tests,4 native integration contracts passed; actual game-runtime build0warnings/errors. Package TheRadiance-0.4.0.zip has own47616-byte DLL, role JSON and metadata only.
- Deployed DLL/metadata only after verifying game closed; previous plugin/config/full local saves at artifacts/pre-plague-live-20261202-133137, restore-plugin.ps1 restores old code only. Config text and role JSON unchanged; DMS files not deployment targets.
- User is the live operator and agreed to test after deployment. Sent F-near-two-creatures, release-and-watch-faith, then sword/death-spore test sequence; actual visual/AI/propagation results pending, not claimed complete.
- Local branch codex/plague-infection remains unpublished; no remote push/merge was performed.

## Feather-tail code checkpoint — 2026-12-02
- User authorized implementation of overlapping feather tail; user owns final artwork. New local branch codex/feather-tail based on43bc686; existing plague PR#2 remains unchanged.
- Seven appended cosmetic sprites (three mirrored pairs and central feather) follow the current native/DMS tail[] by arc length; native tail physics and existing sprite indices unchanged. Original tail visible until a PNG is available and the render path is valid.
- New FeatherTail Enabled/Scale/WidthScale/SpreadDegrees settings; asset illustrations/radiance_feather.png. Recommended128x32, rootleftcenter and tipright. Artist instructions retained in mod/illustrations/README.txt.
- RED65/74 with layout stubs; GREEN74/74 after pure layout implementation. Actual runtime net48 build0warnings/errors. Existing4 plague and new4 feather compiled contracts pass.
- Single-image deploy helper tested with isolated synthetic fixture (not installed as game art): missing and malformed PNG cause no destination mutation; valid PNG copies selectively; replacement backs up old image. Fixture temp/radiance-feather-deploy-test-a852ab0010064109beaf16d77e2199f0. Synthetic replacement backup artifacts/feather-art-20261202-144620-316 is test data, not a real user-art backup.
- Final user featherPNG absent; actual layering/rotation/animation, DMS runtime compatibility and missing-art live path await in-game verification. No campaign launched by agent. Independent review and safe DLL-only deployment pending at this checkpoint.
- Independent review found two P2 issues: native convenience PNG loader discards decode failure; native tail draw order is in front of body without DMS. Reproduced compiled regression failure, then fixed via checked ImageConversion.LoadImage + failed texture cleanup and backmost tail/body/hips ordering anchor. Reviewer confirmed both resolved; no further findings.
- Final code package0.5.0:74/74 logic tests,4 plague and5 feather contracts passed; actual game API build0warnings/errors. Single-PNG helper tested independently, final artwork still user-owned and absent.
- Deployment attempt stopped at initial game-process gate (RainWorld running); no installed file changed and no backup created by that attempt. User asked to exit game or defer deployment. Resume: recheck process, back up current DLL+metadata with restore script, then copy only candidate DLL+metadata. No full build/deploy or PNG sync needed for that update.
## PR #2 review fixes (2026-12-02)
- Read GitHub PR #2 before editing: draft, head `codex/plague-infection`, commit `43bc686cef0ca7fab7f0e0434e2f1a9d83c012d1`. Work is based exactly on that commit in a separate clone, branch `codex/plague-review-fixes`; the PR #1 review checkout's uncommitted work is not part of this fix.
- Water shock: record infected ownership at the native PhysicalObject constructor overload (also reached by the Creature overload), retain a weak per-effect marker after source death, and scope null-source Electric protection to that effect's update. Nested/throwing updates restore the previous context. Healthy/unattributed shocks, other damage types, and unrelated physical attackers remain effective.
- Existing DOT: keep `SetKillTag(host.Owner)` but pass no physical BodyChunk to native Violence. Owner position, room, ripple layer and realization no longer gate existing internal infection damage. New infections still use the original room/visibility/ripple checks.
- RED on the unchanged baseline: 4/11 native-boundary cases passed. Expected failures included Radiance receiving infected water shock, health remaining 1 instead of 0.75 across layers, and stateless hosts accepting 0 instead of 2 pulses. GREEN after fixes: all 11; a direct-attack preservation control brings the final set to 12.
- Full `build.ps1` passed: 65/65 logic tests, 12/12 native-boundary regressions, 6 compiled/native integration contracts; plugin and regression builds both 0 warnings / 0 errors. The ZIP contains only this plugin DLL, role JSON and metadata.
- Native-boundary tests run the actual production handlers plus the installed game's `RippleViolenceCheck` and `SetKillTag`; controlled delegates replace the effect loop and species damage receiver. Unity gameplay, visuals and real species resistance/combat outcomes still require the two new README live checks.
- User authorized committing and pushing this repair to PR #2's existing `codex/plague-infection` branch, retaining its draft status. No merge, deployment, game or campaign launch is included. Build evidence: `artifacts/build-review-fixes.txt`; original failing regression output: `artifacts/native-regressions-red.txt`.
- Independent read-only review of the candidate, native owning code, tests and build evidence found no material issues. Actual hook execution and underwater/species gameplay remain live acceptance checks.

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

## PR #2 synchronization with main (2026-12-02)
- GitHub reported PR #2 head `f0378ec` conflicting with `main` at `e58ca66`, which merged PR #1's flight implementation and review fixes. Integrated that main commit into the PR branch without rebasing or force-pushing.
- Resolved README, progress log, mod metadata, Plugin and test-project conflicts by preserving both flight and plague. Retained the native pre-integration flight physics and physical Jump-release correction, the plague lifecycle/configuration, and the water-shock/cross-layer DOT fixes. README and metadata now describe both features; shared version remains 0.4.0.
- Interaction RED: composing the real Plugin flight-hit handler outside the infection filter incorrectly set the hit lock on protected direct attacks and protected water shocks (1/3 passing). Extracted the existing protection rule into `PlagueSystem.BlocksDamage`, used by both damage hooks, so flight behavior no longer depends on their subscription order. The unprotected-damage control still sets the hit lock.
- Full `build.ps1` after integration passed: 85/85 logic tests, 15/15 native-boundary regressions, 6/6 integration contracts; both builds 0 warnings/errors. Evidence: `artifacts/build-main-merge.txt` and `artifacts/merge-flight-hit-red.txt`.
- Independent read-only merge review found no material issues; both parents' functionality and the shared damage guard were preserved. The interaction fixture verifies the hit-lock state with flight initially inactive, not live active-flight gameplay.
- This synchronization updates only the existing PR #2 branch. No PR merge, deployment or game launch; live flight/infection gameplay acceptance remains as listed in README.

## Feather-tail integration and deployment — 2026-12-02
- User exited game and authorized completing the pending update. Live DLL inspection found flight types and newer plague fixes (53760bytes, installed14:46:21), whereas the original feather candidate lacked them. Stopped before overwriting and integrated main80a90e1 into codex/feather-tail from local feather checkpoint04f9ae1.
- Resolved only Plugin field/config union, test-project includes/native exclusion and progress-record additions; kept flight input/physics, shared plague damage protection and water-shock/cross-layer DOT fixes. Feather renderer/layout/helper unchanged. No other worktree, unrelated untracked docs or remote refs modified.
- Integrated build log artifacts/build-feather-main-integration.txt:94/94 logic cases,15/15 native-boundary regressions,6 plague and5 feather contracts; plugin/regression builds both0warnings/errors. Independent integration review found no actionable defects and confirmed both parents' functionality.
- Deployed0.5.0 after fresh process/installed-baseline check: only installed TheRadiance.dll (62464bytes) and modinfo.json replaced. Installed assembly/version and FlightState/FlightMath/PlagueSystem/FeatherTailGraphics/FeatherLayout presence checked. No game launched by agent.
- Recovery: artifacts/pre-feather-code-20261202-145839/restore-plugin.ps1 restores the previous flight+plague DLL/metadata with game closed. User config, role JSON, DMS skin files and saves were not deployment targets.
- User featherPNG still absent. User supplies mod/illustrations/radiance_feather.png, then runs deploy-feather-art.ps1 with game closed and restarts. Live feather appearance/animation/DMS acceptance remains pending that asset; original tail retained without it. No remote push or PR update performed for feather work.

## 0.5.0 second-batch task 1: divine progression (2026-12-02, isolated candidate)
- Added `DivineProgression.TryGetTier(Player, out int)` backed solely by story-save `DeathPersistentSaveData.karma`; karma 0..9 maps to tiers 1..10. New-source SlugBase cap is 9. Existing karma is retained while old-save caps migrate during Radiance SaveState serialization/session settlement; karma is clamped before saved output.
- `ShelterDoor.Close` marks the current SaveState only after native close. Native `SessionEnded` grants its ordinary +1 only for a marked, non-malnourished hibernation that is not the SpinningTop ending. Unmarked/invalid survivals offset the native increment; death pre-adjusts karma for native death serialization so reinforced karma still loses one, with karma 0 as the floor. A per-game guard rejects repeated settlement callbacks. No Player.Die hook or second rank record was added.
- `GhostEncounter`, `IncreaseKarmaCapOneStep`, and `ApplyCustomEndGame` preserve the current tier at native saves while retaining their other native effects. Both `SaveState.SaveToString` and `DeathPersistentSaveData.SaveToString` see the old rank and cap 9 before serialization; ordinary other-slugcat saves remain unchanged.
- Native decompiled evidence is under sibling `../second-batch-design-20261202/artifacts/native/`: `SessionEnded` increments karma inside the survived branch and saves before returning; death output writes `karma - 1` unless reinforced and persists the cap; ghost encounters restore karma to cap and save; cap-step and custom ending also assign karma to cap. The SpinningTop flag is a public SaveState field.
- TDD/behavior evidence: missing-rule/API RED; actual hook RED exposed the public SpinningTop field lookup; EchoEncounter RED exposed the unhooked echo restoration path. Final pure suite: 100/100; actual hook controlled-orig native-boundary suite: 23/23. Plugin and native test builds: 0 warnings/errors. Plague/feather integration scripts passed. Logs: `artifacts/second-batch/task-1-{full-tests,plugin-build,native-build,native-tests,plague-integration,feather-integration}.txt`.
- Direct execution of the game's `DeathPersistentSaveData.SaveToString(true,false)` outside Unity throws `SecurityException: ECall 方法必须打包到系统模块中`, even with `COMPlus_JitMinOpts=1`; actual disk serialization, game launch, cycle reload, and live shelter/death behavior remain unverified. The controlled orig delegates test actual hook values before native save calls; serializer behavior is supported by the supplied native source.
- Task 1 remains an offline-tested local candidate; no game saves were touched. The delivered 0.5.2 first-batch features are now integrated by the local three-way merge.
## 0.5.1 plague range rings and through-wall infection — 2026-12-02
- Exact hollow markers: meditation radius85 at alpha1 (0% transparent), death configured/default120 at alpha0.4 (60% transparent), fixed radius for22 active ticks. Aura/death infection now passes terrain; same-room/layer/radius/player/dead filters remain. Physical repulsion/stun and sword/rage terrain behavior remain blocked by walls.
- This update started against the installed43bc686, then preserved separately deployed cad33dd and17fa996 by comparing installed complete method IL with their source artifacts and merging those local sources. Final base17fa996 retains flight, plague protection/DOT fixes and feather-tail support. Other worktrees were not edited during implementation.
- Independent read-only review identified two lifecycle defects: a natively removed ring loses room/game identity, and death markers were not owned for Detach. Both were reproduced (10/12 RED) and repaired with game-owned marker tracking, shared teardown and expired-marker pruning. Final native range/render suite12/12 GREEN.
- Full build:94/94 pure cases,15/15 existing native-boundary cases,12/12 range/render cases,15 compiled/native contracts; all builds0warnings/errors. Actual Futile DrawSprites mesh previews were inspected outside Unity; game rendering/gameplay remains user live acceptance.
- User supplied final feather PNG at mod/illustrations/radiance_feather.png. Inspected actual image:128x32,2539bytes, transparent background, artwork points right. Native tail renderer can consume it without changing the bitmap.
- With game closed, ran deploy-feather-art.ps1; installed only this PNG under the live mod illustrations directory and verified installed dimensions/size. No previous live feather image existed, so no art replacement backup was needed. DLL/config/role/DMS files unchanged by art deployment.
- User next: launch Radiance and check7feather overlap while standing/running/turning/crawling, then send screenshot/video if size/layering needs adjustment. Actual in-game appearance and dynamic/DMS behavior remain pending user test; asset delivery is complete.

## Soft feather dynamics — 2026-12-02
- User confirmed PNG itself works, requested less rigid running motion and suggested WatcherDLC. Inspected actual1.11.8 Watcher.PrinceGraphics.Feather/Update: independent pos/lastPos/vel, drag/return forces and length constraint. Reused that principle; no DLC art/private class dependency.
- Kept seven-feather layout and original user PNG. Added FeatherDynamics spring tip, supported quadratic shaft and8-section TriangleMesh/explicit full-image mirrored UV. Physics runs once per PlayerGraphics.Update, cameras only interpolate. No native tail/player physics writes or gameplay tuning changes.
- Pure RED98/105 with no-op dynamics→GREEN105/105. Concrete first-draw warp RED105/106 (expected2020 got1520)→GREEN106/106. Review caught interpolated180-degree turn fold and near-coordinate room-history reuse; added reversal RED106/107→GREEN107/107, draw-tip constraint and room-identity straight fallback. The exact-interpolation test now uses the coherent interpolated root at stacker0.5, retaining exact-tip assertions in that valid case.
- Native factory/render fixture verifies18vertices/16triangles, full PNG UV/mirror, anchored root, shaft curvature, width/camera offset, monotone reversal and room-identity fallback. Final16/16 native cases passed; actualAPI builds0warnings/errors and6 feather contracts passed. Existing unchanged range/plague checks passed during the full build (12 range cases,6 plague+4 range contracts); no unrelated suite rerun after cosmetic-only repairs.
- Inspected software raster preview of actual production Futile vertices/UVs with user PNG: artifacts/soft-feather-preview.png (rest/moving/settled). Preview preserves feather silhouette/color and demonstrates shaft bending, not a Unity gameplay screenshot. Independent reviewer confirmed both reported defects repaired, no additional issues.
- After fresh game-closed and installed-baseline checks, deployed ONLY TheRadiance.dll (67584bytes), retaining existing0.5.1 metadata/version and flight/plague/range changes from the shared source. PNG/config/roleJSON/skins/saves untouched. Recovery: artifacts/pre-soft-feathers-20261202-152826/restore-plugin.ps1 with game closed. Package TheRadiance-0.5.1.zip refreshed from final staged DLL. No remote changes or game launch.
- User next: run/stop/reverse/crawl and assess softness/rebound. Visual feel in real gameplay remains user acceptance, not established by software mesh preview.
- User live acceptance: replied “没问题” after the deployed soft-feather update. Current feather dynamics accepted; retain this implementation and tuning.

## 0.5.2 custom rotating ring artwork — 2026-12-02
- Added independent optional AuraImage/DeathImage PNG assets and15deg/s clockwise rotation in PlagueVisuals configuration. Square artwork retains its own colors and pixel transparency; native sprites scale to the exact infection diameter and retain aura alpha1 / death alpha0.4. Missing, invalid or blank art keeps the existing hollow range mesh.
- Both native render paths use update-only angle state, interpolated drawing, and a fixed phase while paused. Existing constructors remain callable; no growth/tier system or infection rule changed.
- Started from a snapshot of the actual installed soft-feather source (06e0837 in the isolated branch), including current jump/flight/plague/range fixes. Fresh baseline build matched installed full method IL. No other working directory edits were needed for implementation.
- RED:12/19 native range/render cases passed before custom-art support. Independent review found a fully transparent PNG would hide the fallback marker; an added pixel-validation case failed19/20 before repair. The loader now rejects it before atlas upload, with a compiled-boundary contract and20/20 native render cases GREEN. Full suite107pure +16existing native +20range/render; builds0warnings/errors. Tests use actual FSprite/TriangleMesh classes with explicit in-memory atlas fixtures replacing Unity-only upload; inspected pattern previews are test-only and not shipped.
- No user ring images supplied yet. Real PNG decoding/upload and final Unity appearance stay pending user artwork and live acceptance. Documented expected paths, square/transparent canvas, restart and fixed-radius behavior. God-power-based range growth remains deferred until the rank system exists.

## Second-batch Task 3: graded infection (isolated candidate, 2026-12-02)
- Candidate builds on first-batch 0.5.2 art/ranges and progression/sword work. First skill/aura/spore infection is Light; a second independent skill hit promotes Heavy; only Heavy death spreads Light. Ordinary contact and normal weapons do not infect. Existing ownership, native damage resistance, reward and active-room rules remain.
- Light uses native AI/grasp/damage; Heavy ignores Radiance, preserves other enemy choices and doubles DOT. AIs using native static Eats/Attacks relationships gain up to 10% intensity. Heavy lizards gain 10% on the per-call native ActAnimation movement output; Heavy big spiders temporarily gain 10% runSpeed inside native MoveTowards, bounded at 1 and restored in finally. Other species have no claimed movement boost.
- Light and Heavy eyes and particles retain the original orange; Heavy eyes are larger and particles more frequent. Rendering is checked in native sprite fixtures and software preview, not live Unity.
- Movement/visual tests first failed against candidate 0093a15 (missing two handlers, eye size unchanged); Light-state restoration regression also failed before its fix. Current native boundary and range/render results, full commands and outstanding real-game/fatal-burst gaps are recorded in artifacts/second-batch/task-3-report.md. No game, installed files, config or saves touched in this isolated continuation.

- Task 3 review correction: Heavy small spiders filter Radiance in the native prey selector. If a shared native spider group already targets Radiance or acquires her during group update, only Heavy members and their body parts leave the group; healthy spiders retain their target and other prey selection stays native. The original orange is used for both levels; only eye size and particle frequency differ. Live spider grouping and visuals remain unverified.

## Second-batch Task 4: directional Grab teleport (isolated candidate, 2026-12-02)
- Player-specific active physical Grab action 3 arms only on a directional press; holding updates a safe endpoint, real release revalidates the last actually drawn world position, and blocked/paused/room-changed or directionless sessions cancel. No extra hotkey or synthetic release cast.
- Native two-chunk circle/tile clearance and bounded nearest-point search preserve room, layer, body offset and velocity; successful cast synchronizes chunk/graphics histories and resets feather interpolation. Preview is a white-gold thin ring and direction line, or a grey-red X when unavailable.
- Teleport source and configuration are isolated; no game launch or live config/save/deployment. Actual controller behavior, dynamic native collision and Unity appearance remain for live acceptance. Test evidence and exact coverage are in artifacts/second-batch/task-4-report.md.

- Task 4 review fix: a rendered-candidate acknowledgment prevents catch-up simulation updates or a press/release before the first draw from casting an unseen destination. Successful casts disconnect native deer-antler state; failed casts leave it intact. The standard local build runs the teleport integration contract and uses the repository-local `p` package cache. Live game input, deer behavior and rendering remain unverified.
## 0.5.1 release consolidation and private friend package — 2026-12-02
- Consolidated the accepted local feather tail, soft dynamics, infection range rings and terrain-piercing infection onto isolated codex/release-0.5.1, retaining main80a90e1 flight/plague fixes. Original development workspace and live game files were not changed by this consolidation.
- User authorized public code only, explicitly prohibiting public skins. Complete DMS radiance skin (19 files, original ssln metadata) and tail feather PNG remain local and ignored by Git; no private artwork is in this branch's staged public source or committed ancestry. Friend ZIPs and previews remain ignored artifacts and must not be uploaded publicly.
- Added a repeatable package-friends.ps1 entry: existing full build first, then a rooted the-radiance directory plus Chinese instructions in TheRadiance-0.5.1-Friends.zip. Existing build.ps1/legacy ZIP/PluginOnly contracts are preserved. Friends obtain SlugBase and DMS separately, choose the skin through Get Fancy, and do not receive the author's config, saves or enabled-mod list.
- Full candidate build passed once:107/107 pure cases,16/16 native cases (15 plague/flight plus1 curved-feather mesh case),12/12 range/render cases,16 integration contracts (6 plague/4 range/6 feather); plugin build0warnings/errors. Packaging-only repairs reused this same validated DLL; no gameplay rebuild was needed.
- Release review caught stale ZIP instructions after a text edit and a count-only skin-manifest guard that could accept a renamed atlas/config file. Final package uses frozen instructions and a fixed19-file manifest; both source and ZIP reject missing/renamed/extra files. Final private ZIP has24 files plus2 directory entries, exactly1 own DLL; all24 file bytes match their intended source inputs, including original DMS assets.
- Friends' clean-machine installation/gameplay is not claimed tested. Soft-feather feel was already accepted by the user before consolidation; new packaging checks do not replace recipient-side installation validation. No game launch or deployment was part of this task.

## DMS默认皮肤绑定与朋友包刷新 — 2026-12-02
- 用户选择DMS默认外观方案。新增运行时反射桥接和BepInEx软依赖，在DMS实际图集加载后的主菜单阶段为Radiance玩家槽0–3注册local.theradiance.skin；超过3的玩家由DMS沿用槽0。不引入DMS硬程序集引用，不改私有图片或用户预设。
- 已存DMS部位、颜色、Enforce与自定义尾巴形状/尺寸/颜色继续优先。原生回归使用安装DLL的内存副本，只隔离SaveManager的Unity持久目录静态初始化和CustomTail.Color的Unity调用，For/Copy与合并逻辑不变；不读写用户预设文件。未装DMS的核心构建和测试入口仍可用。
- SOL核实Chainloader软依赖顺序与MonoMod hook链，确认首次绑定在DMS图集加载之后。审查发现重载后错误保留失效默认，Luna已以RED→GREEN修复：缺图集清自有项，部分记录丢失整组替换，恢复图集后重新注册，保留其他猫默认；局部复审通过。
- 最终package-friends.ps1完整构建通过：107/107纯逻辑、17/17原生、12/12范围渲染、16集成契约；编译0警告/错误。没有DMS的条件编译亦已单独验证。
- 新TheRadiance-0.5.1-Friends.zip包含24文件/19皮肤/1自身DLL，逐项字节比对当前输入一致，皮肤与用户原素材一致。说明更新为新外观自动绑定、已有选择保留、重载图集后回主菜单重新检查。
- 新玩家实际王冠/光翼画面及真实菜单重载仍需用户或朋友开游戏确认。本任务未部署或启动游戏；皮肤/尾羽/朋友ZIP只供本地私用，不公开上传。
- 飞剑中立目标需求只交付2026-12-02-sword-neutral-targets-handoff.md，由另一对话实现，本次未修改飞剑目标规则。

## 0.6.0 face laser candidate — 2026-12-02
- Based on local integrated source `856f2d4` on `codex/face-laser-20261202`, preserving the 0.5.2 ring/beam-flight fixes, accepted feather dynamics, DMS default binding and neutral sword targets. The main development workspace's existing uncommitted changes were not overwritten.
- Direction + a fresh L press locks one of eight directions, warns in gold, then fires a terrain-piercing platinum beam to the current room boundary. Defaults: cost 4, Blunt damage 10, warning 0.2s, cooldown 1s, width 8px, flash 0.15s. No divine-tier gate is introduced. Damage occurs once; native resistances, target protection and infection-before-damage ordering remain active.
- Independent GPT-6.1-Sol/high review identified a diagonal rendering sign error and six input/lifecycle/bounds defects. Corrections have regression coverage for delayed Throw presses, physical release locks, real paused-game input observation, moving shelter doors, session cleanup, remapped-key conflicts and out-of-room corner targets. See `docs/superpowers/plans/2026-12-02-face-laser-implementation.md` for the complete methods and evidence boundaries.
- Final `build.ps1` passed: 114/114 logic, 28/28 native-boundary and 28/28 native range/render tests; all existing plague/range/feather/flight integration checks passed. All three builds reported 0 warnings and 0 errors. Evidence: `artifacts/face-laser-build.log`, `artifacts/face-laser-red-evidence.txt`, `artifacts/face-laser-red-green.txt`.
- Actual production Futile sprite software preview inspected at `artifacts/face-laser-native-preview.png`. The native damage fixture temporarily substitutes only the Unity random getter in its isolated test-output assembly and restores original bytes in finally; installed game assemblies and native damage arithmetic are unchanged.
- Candidate package `artifacts/TheRadiance-0.6.0.zip` contains four files: one own DLL, metadata, role JSON and the illustration README. It contains no private PNG, DMS skin or user configuration. No friend package was generated or published.
- No remote push, merge, game deployment or game launch. Unity gameplay remains unverified: brow alignment, fast movement/flight readability and full species combat require a later authorized live test.

## 0.6.0 pre-deployment source alignment — 2026-12-02
- The face-laser implementation began from `856f2d4`. Before any deployment, installed state was rechecked: DLL 79,872 bytes, assembly version 0.5.2.0, already containing the separately accepted meditation closed-eye feature. No installed file or user config was changed by this work.
- Preserved the already deployed, reviewed closed-eye implementation from `29390e8` (receipt: `gpt/meditation-eyes-20261202/artifacts/meditation-eyes-deployment.json`) in this candidate: paired `PlayerGraphics.DrawSprites` attach/detach, temporary native `eyesClosedTime` selection with `finally` restoration, complete `MeditationEyesTests` fixture and native test registration. This is the same accepted source behavior; no AntennaGraphics or withdrawn shader route was carried over.
- The face-laser lifecycle, input locks, native damage and visuals remain intact. Final build after alignment is recorded in `artifacts/face-laser-build.log`; the pre-alignment successful build log is retained as `artifacts/face-laser-build-pre-eyes-integration.log`.
- Deployment remains pending the owner’s installed-file backup/recovery procedure. This integration did not launch the game, touch installed files/config, publish, or merge branches.
- Post-alignment verification: the final `build.ps1` passed with the meditation-eyes regression included: 114/114 logic, 29/29 Native (including real `Plugin.PlayerUpdate` laser coverage and `PlayerGraphics.DrawSprites` eye-state restoration), 28/28 RangeNative, all integration contracts, and 0 warnings/errors. Refreshed `artifacts/TheRadiance-0.6.0.zip` and `artifacts/face-laser-build.log`. No install/deploy action was taken.

## 0.6.0 deployed — 2026-12-02
- User accepted the candidate and authorized deployment. Fresh installed-baseline inspection found the separately deployed meditation closed-eye update (29390e8, DLL 79872 bytes), which was first integrated without restoring the withdrawn antenna/shader route.
- Deployed candidate 442d820 after its full build passed 114 logic + 29 native-boundary + 28 range/render cases and all integration checks, with 0 warnings/errors. Installed assembly and metadata now read 0.6.0; installed DLL is 91136 bytes and matches the validated candidate bytes.
- Only TheRadiance.dll and modinfo.json were replaced. All installed non-Plugin method bodies and the meditation closed-eye draw method were checked before deployment; skins, ring/feather PNGs, config, role JSON and saves were not deployment targets.
- Recovery and actual deployment receipt: gpt/pre-face-laser-live-20261202-225254/Restore.ps1 and deployment.json under the live mod. The script restores the previous 0.5.2 DLL/metadata with the game closed and refuses to overwrite a version other than this 0.6.0 release.
- No game launched. Next live acceptance is user-operated: direction + tap L, inspect the warning/beam, then check flight movement, held Throw arbitration and meditation eyes after a restart.

## Combined 0.6.1 deployment candidate (isolated integration)
- Merged the reviewed second-batch branch with the committed source of the 0.6.0 face-laser installation. Growth, tiered sword volleys, graded original-orange infection and teleport coexist with DMS default binding, neutral-target protection, beam-aware flight, meditation eyes, masked rotating rings and the existing L/Throw laser arbitration.
- FaceLaser now calls the shared explicit skill-hit entry before native damage. The integrated native laser regression failed against the committed live-parent DLL because it lacked infection severity, then passed on the merged candidate: first fatal hit sees Light; a second independent fatal hit sees Heavy before native Die.
- Standard non-deploy build uses the repository-local package cache and runs both teleport and flight-beam integration contracts. The combined build passed 133 pure, 66 native boundary and 51 native room/render cases, with real-runtime API builds; private art was not added or packaged. The actual game, save migration and user interactions remain pending live validation.

## 0.6.1 face-laser reach and moving origin — 2026-12-02
- Responds to the user's live feedback on the deployed 0.6.0: both the warning line and fired beam are now three times the prior visible length. The beam keeps its firing-time direction and length while its entire rendered origin follows the player's head during the flash; hit resolution still runs once at fire, not while the beam moves.
- Default `[FaceLaser] FaithCost` is now 6. The user's existing installed config retains its previous explicit value until the separately authorized deployment/config migration; this source change does not touch live files.
- RED is preserved in `artifacts/face-laser-0.6.1-red.txt`: the real FSprite warning produced 48px instead of the requested 144px, and the Native `Plugin.PlayerUpdate` fixture rejected the missing six-faith production default. After the minimal fix, Native and RangeNative each pass 29/29; RangeNative asserts 144px warning, 3x fired ray, actual Futile endpoint alignment, head-follow translation, pause freeze and one-shot damage.
- The software preview `artifacts/face-laser-native-preview.png` draws production `FaceLaser.DrawSprites` before and after `AdvanceVisual` moves the same beam origin; the 8-way warning, wall and targets are included. The final preview-generation check is `artifacts/face-laser-0.6.1-preview-check.log` (29/29 RangeNative).
- Version metadata/package naming is 0.6.1. Full `build.ps1` output: `artifacts/face-laser-0.6.1-build.log` (114/114 logic, 29/29 Native, 29/29 RangeNative, all plague/range/feather/flight contracts, 0 warnings/errors). `artifacts/TheRadiance-0.6.1.zip` contains the four regular files only: the plugin DLL, modinfo, role JSON and illustration README; no private images or friend package.
- The installed 0.6.0 and its config remained unchanged and the game was not launched; live configuration migration/deployment and in-game feel remain with the deployment owner.

## 0.6.1 deployed — 2026-12-02
- Applied user live feedback: warning length 48 to 144 and fired beam length x3; the Flash origin now follows the current head position while its direction and snapshotted length remain fixed. Damage and payment still happen only once at Fire.
- Candidate 64836c1 passed the full build (114 logic, 29 native-boundary, 29 range/render cases, existing integration checks; 0 warnings/errors). SOL found no blocking product defect; its before/after preview finding was corrected and the production-sprite preview regenerated and inspected.
- Deployed with Rain World closed. Installed assembly and metadata read 0.6.1; DLL matches the validated candidate bytes. Updated only the existing [FaceLaser] FaithCost from 4 to 6, preserving every other configuration character/value. No skins, ring/feather artwork, role JSON or saves were deployment targets; no game launched.
- Backup/receipt/recovery: live mod gpt/pre-face-laser-061-20261202-232945, including Restore.ps1. Recovery restores the 0.6.0 DLL/metadata and only the prior laser cost, retaining other current settings. Live movement/readability acceptance remains user-operated after restart.

## Combined 0.6.2: live laser hotfix integration (isolated candidate)
- Merged committed 0.6.1 live laser hotfix into the reviewed combined candidate without changing the active installation or its config. Warning remains 144 pixels, fired length remains 3× the firing-time room ray, the flash origin follows the head while direction/length remain fixed, and damage remains once per fire. Default laser faith cost is 6; existing configuration is not migrated.
- Retained the prior graded explicit skill-hit callback, progression, neutral targeting, teleport, original-orange infection, DMS, beam-aware flight and closed meditation eyes. Standard local build: 133 pure, 66 native-boundary, 52 native room/render cases and all contracts passed. The actual game and live settings remain under the deployment owner's control.

## 0.6.2 second-batch deployed — 2026-12-03
- User authorized deployment and confirmed the other deployment owner had finished. Fresh installed baseline was0.6.1, matching the committed face-hotfix sourceef4dc87. Preserved144pxwarning/3xbeam/head-follow/cost6 and all existing cosmetic/input changes with the second-batch features.
- Deployed reviewed product0c7019c: assembly0.6.2.0,113152bytes. OnlyDLL andmetadata replaced; directbytechecks verified configuration,22art/role/skinfiles and254savefiles unchanged. No game launched.
- Recovery: D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\gpt\pre-second-batch-live-20261203-a6d21c\Restore.ps1. The script restores prior0.6.1 plugin/metadata only with game closed and rejects later changed installations. Actual pre-deployment save snapshot is alongside it in user-save.
- Existing133pure/66native/52range-render andfivecontract-script evidence applies to this unchanged product. Gameplay controls/collisions/species/realpersistentload remain user live checks, not claimed complete by deployment.

## 0.6.3 three-skill integration — 2026-12-03
- Integration base is installed-source `0c7019c2373ed9fe08dfe6af823de1662ce7d310` (docs HEAD `d997b3a0b0cd92f4b03ab2a6ee728b8fa017ff06`), assembly `0.6.2.0`, DLL 113,152 bytes; parent prepared a current-version backup under `gpt/pre-three-skills-live-20261203-005458`. The old 0.6.0 package is not a deployment candidate.
- Preserves the deployed karma tiering, growth sword volleys, teleport, graded light/heavy infection, DMS binding, meditation eyes, and the 0.6.2 laser behavior: 144-pixel warning, three-times-room-ray shot, head-following flash origin, and cost 6. Adds Orb, GroundSpikes, SwordRain and the reviewed shared L/I/Throw arbiter. Laser lifecycle remains one consumer behind the shared physical-input arbiter; all skill hits call `PlagueSystem.ExplicitSkillHit` before native damage.
- New casts retain independent, non-tier-gated prototype costs and geometry: Orb 6/10, radius 100, speed 12, 4 s, cooldown 1.5; spikes 8/10, 0.3 s, cooldown 2, up to 24 anchors / 40 px / 100 px, active 0.2 s; rain 10/10, 0.4 s, cooldown 3, 20 lanes / 8 px / 0.6 s. Laser default remains 6; existing config is not rewritten.
- Final `build.ps1` pipeline: 163/163 pure, 66/66 native-boundary, 62/62 native range/render, runtime/API builds, and all existing integration contracts passed with 0 compiler warnings/errors. Complete stdout is `artifacts/five-skills/deploy-integration-build.log`; the code-only `artifacts/TheRadiance-0.6.3.zip` contains only `TheRadiance.dll`, `modinfo.json`, `radiance.json` and `README.txt`. ZIP DLL was read directly and matched the staged 134,656-byte DLL byte-for-byte; its metadata reads 0.6.3.
- Recursive Mono.Cecil signature inventory compared the actual backed-up 0.6.2 DLL with the staged 0.6.3 DLL, including nested types; report: `artifacts/five-skills/baseline-0.6.2-to-candidate-0.6.3-cecil-signature-diff.txt`. It records 392 identical method signatures plus the complete added/removed signatures; removed FaceLaser-only input arbitration is replaced by the single shared `SkillInputState`. Native cases preserve full `Creature.Violence` resistance and infection-before-death validation.
- No game launch, live install, save/config, remote branch or private artwork was changed by this integration. Live gameplay and GPU rendering remain user-operated checks; parent owns the authorized deployment step.
- Post-review packaging correction (product commit `c0c95f6` remains unchanged): `build.ps1` now stages exactly those four code-only files in an isolated archive root so `newest/plugins`, `slugbase` and `illustrations` paths are preserved. Refreshed ZIP inventory is exactly `newest/plugins/TheRadiance.dll`, `modinfo.json`, `slugbase/radiance.json`, `illustrations/README.txt`; its embedded DLL again matches the staged DLL byte-for-byte. This packaging-only repair did not rerun the accepted product test matrix.

## 0.6.4 B checkpoint — Orb repeat and L input (2026-12-03)
- B implementation is isolated at `gpt/feedback-B-l-input-orb-repeat-20261203`, local product commit `6319f83` (current follow-up documentation commit records the synchronized contract). It is based on 0.6.4 and does not bump version, deploy, package, merge, or launch the game.
- Preserved the authoritative older cross-skill input plan at `docs/superpowers/plans/2026-12-02-skill-input-implementation.md` from `D:\Rain World Mods\TheRadiance\docs\superpowers\plans\2026-12-02-skill-input-implementation.md`. The source was untracked and left untouched. Updated only its L/Orb operation table, §2 repeat/wait/low-faith and I-charge behavior, and acceptance item for repeated cooldowns, missing-target recovery, interruption and visible refusal feedback.
- Current contract: directionless L locks Orb; valid directional L starts Laser without a target. Held Orb emits one per completed cooldown, waits without cost/cooldown while no target is available, and stops on insufficient faith until true release/re-press. Initial unprimed Orb charge is not interrupted/queued by I and reports BUSY. Room transition cancels the held Orb gesture; it cannot auto-resume in the new room.
- Evidence and limitations: Native test/build, actual repeated PlayerUpdate spawns, cooldown/faith timeline, two real `HomingOrb.Update` → explosion → `Creature.Violence` hits, recovery and interruption traces are recorded in `gpt/feedback-B-l-input-orb-repeat-20261203/artifacts/feedback-B-report.md` and linked logs. Original product RED was the no-target L gesture loss; additional newly observed 2P2 issues were fixed and covered by GREEN assertions but no separate preserved pre-fix logs exist, so the report does not invent them. The SOL review identified those follow-up findings; this checkpoint does not claim a separate final-candidate SOL review.

## 0.6.5 B integration on deployed artwork/rain base — 2026-12-03
- Integration base `a8d9fe0e2e78d0bd7494abd0304cc2086f36e89b` is the deployed 0.6.5 source; the B worktree adds only the accepted B input product and synchronized contract. D's 1.5-second rain travel is already in this base, so no D commit was reapplied. A/E features were not included.
- Preserved the deployed C artwork behavior and rain geometry/visuals: original-aspect-ratio Orb art and active-time rotation, full-image rain-sword UV, multi-lane spacing and pause-aware 1.5-second travel. README conflict resolution retained these 0.6.5 details and merged B's held-Orb/no-target/low-faith/BUSY behavior. Installed settings were not written; version stays 0.6.5.
- One complete `build.ps1` run passed: 170/170 pure tests, 66/66 native-boundary, 66/66 Native range/render, B's actual Plugin Orb-repeat regression, configured rain interpolation/pause regression and all integration contracts; product and test builds had 0 warnings/errors. Transcript: `artifacts/feedback-B-deploy-build.log`. Candidate DLL: 144,896 bytes. No game launch or live-file change was made in this worktree.
- Root-verified effective config at integration time remains `[SwordRain] TravelSeconds = 1.5` and `[SkillArtwork] RainSwordRotate180 = true`; neither key was written by B. README states both values are preserved during integration.

## A jellyfish fix deployed on final 0.6.5 — 2026-12-03
- Product54fa948 preserves final installed a972 B/C/D features and adds reviewed A496f522, with Native fixture compatibility fixes1b13d0b. Installed DLL146432 bytes, assembly0.6.5.0; version metadata is unchanged.
- Standard build passed170 pure,66 native-boundary,71 range/render and five integration scripts with0 warnings/errors. Sol6.1 production and integration reviews passed.
- After user confirmed other deployments ended and RainWorld exited, replaced only the DLL under an exclusive write lock. Installed bytes match candidate; configuration, metadata and25 role/art/skin files byte-verified unchanged; no save writes or game launch.
- Deployment receipt: artifacts/feedback-A-deployment-receipt.json. Recovery: D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\gpt\pre-feedback-A-live-20261203-181121\Restore.ps1. Guard refuses to overwrite a later different DLL.
- Screenshot-location type and visible jellyfish hit remain user live acceptance; ordinary item JellyFish gets physical impulse, not Creature damage/death/infection/reward.
# Orb fringe repair checkpoint — 2026-12-03

- Candidate branch `codex/orb-black-fringe-20261203`, base `5f69ea578a09d23e336f1d3098e70bf1a5be9ed2`. Scope is a render-order fix for custom-art `HomingOrb` only. The installed 64×64 `radiance_orb.png` was inspected; original pixels and player/antenna/ring pipelines remain untouched.
- Default custom artwork now uses `Foreground` and is moved ahead of `camera.levelGraphic`, so its transparent-edge RGB is not sampled by `LevelColor`'s earlier shadow GrabPass. Existing RGB/alpha, aspect fit, 32px sprite size, rotation, and hit geometry remain unchanged. Procedural no-art 12px orb + 26px halo retains base `CosmeticSprite` container. Caller-supplied containers are honored.
- Evidence: new actual `HomingOrb`/native-Futile node-order tests failed against the original implementation at the levelGraphic-order assertion. After fix, `dotnet build tests/RangeNative/RangeNativeTests.csproj -c Release --no-restore` succeeded with 0 warnings/errors; standard isolated runner `tests/RunPlagueRangeTests.ps1 -Filter 'Native HomingOrb leaser displays installed PNG'` passed 1/1. Test covers initial/re-added container order, second camera, procedural Midground fallback, and explicit-container preservation; existing PNG color/alpha, 64×64 source, 32×32 aspect fit, 1080° rotation, and paused pose assertions also passed.
- Private visual check `artifacts/orb-fringe-20261203/orb-alpha-on-light-dark.png` composites the actual installed PNG at its production 32px size over dark and pale backgrounds. It is a software preview, not Unity/GPU or in-game validation.
- Remaining acceptance: no real game/GPU run, so visual improvement is source/mechanism + native-node-order supported, not live-verified. Root owns final review, integration/deployment decision and user live confirmation. No deployment, game launch, config or save write occurred.
- Note on runner: an initial direct `RangeNativeTests.exe` invocation bypassed the project's required isolated runner and emitted unrelated host ECall/audio/GDI failures. These are not baseline product failures and are excluded from acceptance; the supported filtered `RunPlagueRangeTests.ps1` invocation above is the valid evidence.
- Review decision: the custom-art Orb's Foreground placement can also render over wall edges/characters. Root accepted this localized presentation tradeoff for the glowing projectile; terrain collision and destroy-on-wall behavior remain unchanged. No mask/shader or global layer changes were introduced.
- Final gate after the local fix commit `a5cc1c30aa00833b4d46e731fed98eae089ed1bd`: one complete `build.ps1` passed, including the standard Native range runner (77/77), native-boundary (66/66), SkillAudio (15/15), and integration contracts. The product candidate is `mod/newest/plugins/TheRadiance.dll` (160,768 bytes; metadata stays 0.6.5). `build.ps1` also produced the normal code-only ZIP; it was not deployed. No game launch/live GPU check.
- The full-build stdout was not persisted to a log file; the command output was returned in-session. Observed output included all three suite counts above, passed integration-contract messages, a 0-warning/0-error RangeNative build, and final code-only package generation. No rerun was needed or performed for this bookkeeping correction.

## Orb fringe rendering update deployed — 2026-12-03 22:05 (Asia/Shanghai)
- User explicitly chose direct deployment. Installed baseline matched the complete E audio/ABCD/Orb-body-hit release 5f69ea5; only this custom-Orb render override was added. Product a5cc1c3 and documentation f6d25f1 were verified as the same built candidate, with only docs changing after the build.
- With Rain World closed, replaced only TheRadiance.dll. Installed bytes equal the validated candidate; metadata/version remain0.6.5/0.6.5.0, DLL160768bytes. User Orb PNG, effective configuration and metadata were directly byte-checked unchanged. Audio data, other artwork, role files and saves were not deployment targets. All installed old methods were preserved except the expected dispatch to HomingOrb's new AddToContainer override.
- Actual receipt and independently runnable recovery: live mod gpt/pre-orb-black-fringe-20261203-220140/deployment.json and Restore.ps1. Recovery restores the previous complete plugin only and refuses to overwrite a different/newer installed DLL.
- No game launched. Native placement and API/build checks passed, and SOL found no blocking defect; shallow/deep-background software alpha composites are not GPU evidence. User must restart to confirm the reported black silhouette is gone and accept the documented wall/character-edge overlap of the small foreground emissive sprite.
