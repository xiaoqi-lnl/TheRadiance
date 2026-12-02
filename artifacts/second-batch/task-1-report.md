# Task 1 — ten-tier vanilla-like hibernation progression

## Status and scope

Implemented on `codex/divine-progression`, based on `08ec19a6da7dd58ae811bab4d827f3e889031419`. Task 1 only. No first-batch integration, save deployment, game launch, or live user-save validation is claimed.

## Behavior and interfaces

- `DivineProgression.TryGetTier(Player player, out int tier)` reports the effective Radiance story rank from saved karma; karma 0..9 maps to tiers 1..10. No combat-stat score or gate bypass was added.
- New Radiance saves use karma cap 9. Old saved ranks migrate without resetting valid karma; invalid values clamp to 0..9.
- Radiance can hibernate only with Faith ≥ 60 and while not malnourished. Shelter close refuses low-faith/malnourished sleep and restores forced-sleep controls. Native `RainWorldGame.Win` also rejects direct/forced normal and starvation wins that violate these conditions. Warp and other campaigns retain their native path.
- Only a native accepted shelter close (the door close transition actually advances), a non-malnourished survival, and no SpinningTop ending earns native `SessionEnded`'s +1. Unmarked and SpinningTop survivals offset native increment. Karma is capped at 9.
- Death loses exactly one rank to a floor of tier 1, even when reinforcement was set. The native pre-death karma stays in memory with reinforcement cleared, so the map and ladder show one loss. A weak in-memory context makes repeated death/ordinary serializer flags write the same bounded terminal outcome; `StoryGameSession` normalizes a reused save to that outcome and clears the context. No second persistent rank or `Player.Die` charge was added.
- Echo/story restoration preserves the rank at the native save boundary while retaining the other native side effects. Other slugcats use native paths.

## Native evidence and test approach

Read supplied decompiled `SaveState.cs` and `DeathPersistentSaveData.cs`: `SessionEnded` increments karma on survival; malnourishment clears reinforcement and routes through `SaveWorldStateAndProgression(true)`, which saves DP as death. Native death serialization writes karma-1 unless reinforced. `RainWorldGame.CommunicateWithUpcomingProcess` also subtracts one for the death map when unreinforced; `SleepAndDeathScreen.FoodCountDownDone` targets karma.x-1. `ShelterDoor.Close` only sets positive `closeSpeed` after its native acceptance checks. The installed API decompilation confirms the Win path calls `RainWorldGame.Win(malnourished, fromWarpPoint)`.

Controlled-orig tests call actual private production hook handlers, inspect the death save boundary during and after `SessionEnded`, perform the malnourished increment/reinforcement-reset/death-serialization route, check native transition values, exercise save reuse through `StoryGameSession` construction, and call the actual `Plugin.RainWorldGameWin` handler for low-faith and malnourished refusals. Other-campaign/warp eligibility is covered by the shared predicate suite.

Direct invocation of the native game's `DeathPersistentSaveData.SaveToString(true, false)` outside Unity throws `System.Security.SecurityException: ECall 方法必须打包到系统模块中`, including with `COMPlus_JitMinOpts=1`. Native output formula is therefore characterized from decompiled source; production hooks are behaviorally tested with controlled orig delegates at the actual boundary.

## Final commands and results

Projects were restored using repository-local short cache `p` to avoid Windows MAX_PATH after relocation:

- `dotnet restore tests/FaithTests.csproj --configfile NuGet.Config --packages p`
- `dotnet restore src/Radiance.csproj --configfile NuGet.Config --packages p`
- `dotnet restore tests/Native/PlagueNativeTests.csproj --configfile NuGet.Config --packages p`
- `dotnet build src/Radiance.csproj -c Release --no-restore -p:RainWorldDir='D:\SteamLibrary\steamapps\common\Rain World'` — 0 warnings, 0 errors.
- `dotnet build tests/Native/PlagueNativeTests.csproj -c Release --no-restore -p:RainWorldDir='D:\SteamLibrary\steamapps\common\Rain World'` — 0 warnings, 0 errors.
- `dotnet run --project tests/FaithTests.csproj -c Release --no-restore` — 102/102 passed.
- `$env:COMPlus_JitMinOpts='1'; .\tests\RunPlagueNativeTests.ps1` — 29/29 passed.
- `./tests/VerifyPlagueIntegration.ps1` and `./tests/VerifyFeatherIntegration.ps1` — passed.
- `git diff --check` — passed.

## Remaining validation

No Rain World process was launched and no installed saves/configuration were changed. Live shelter close, cycle reload, death persistence, actual Unity serializer output, and menu animation remain unverified because the native serializer requires Unity's ECall runtime.

## Review round 1 and round 2 corrections; latest user rule

The three review findings are addressed in this candidate: repeated post-handler saves are idempotent and bounded; malnourished legacy callbacks preserve the on-disk rank despite native death routing; and death map/ladder consume native pre-death karma rather than a pre-settled field. The latest user rule is implemented at both shelter close and `RainWorldGame.Win`: malnourishment blocks sleep at any faith, and faith below 60 blocks sleep at normal and forced/starvation paths.
Round 2 fix commit `68c9b76eea5306b497a1d960c20a1baca09abf1c` (base `97601dc05f8cd8c499ae233b86496e41cd6682f6`): `StoryGameSession` post-orig normalization keys from its own Radiance `SaveState`, not `game.session`, which native assigns only after the constructor hook returns. The regression keeps `game.session` null during the constructor and an internal `saveAsDeath=true, saveAsQuit=true` serializer call, assigns the new session only after hook return, then verifies the next-cycle death decrements from normalized karma. A weak ownership marker registered by the Radiance `SaveState` serializer and constructor now applies bounded Radiance output after terminal context expires; it does not infer ownership from karma and leaves other slugcats native. Orig stubs use the exact unbounded native `karma - 1` formula. These new actual-handler cases initially failed (ctor observed old rank; floor serialized -1), then passed in the final 29/29 run.
## Review round 3 corrections (base `68c9b76eea5306b497a1d960c20a1baca09abf1`)

Fresh Radiance `DeathPersistentSaveData` is now marked as Radiance-owned in its native constructor hook, before the native load-time `SaveDeathPersistentDataOfCurrentState(true, true)` boundary. The actual-handler regression models old loaded karma/cap at the first internal serialization and observes `KARMA=0;CAP=9` for a fresh floor-rank save, without a prior `SaveState.SaveToString` registration. `StoryGameSession` still performs post-orig migration/normalization for reused loaded data. Owned ordinary DP saves now preserve `reinforcedKarma`; death serialization alone temporarily clears it while native output is produced. The ordinary save actual-handler test asserts the saved reinforcement flag and restored memory remain true. Both round3 cases were verified RED before fixes (the missing ctor handler failed the fresh-save case; temporarily reproducing the old unconditional reinforcement clear failed with `REINFORCED=0` instead of `1`).

Final round3 validation on this candidate:
- `dotnet build src/Radiance.csproj -c Release --no-restore -p:RainWorldDir='D:\SteamLibrary\steamapps\common\Rain World'` — passed, 0 warnings/errors.
- `dotnet build tests/Native/PlagueNativeTests.csproj -c Release --no-restore -p:RainWorldDir='D:\SteamLibrary\steamapps\common\Rain World'` — passed, 0 warnings/errors.
- `$env:COMPlus_JitMinOpts='1'; .\tests\RunPlagueNativeTests.ps1` — 31/31 actual production-handler boundary cases passed.
- `dotnet run --project tests/FaithTests.csproj -c Release --no-restore` — 102/102 passed.
- `git diff --check` — passed.

The Unity ECall direct serializer limitation and no-live-game/save validation noted above remain unchanged.