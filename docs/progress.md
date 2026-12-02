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
