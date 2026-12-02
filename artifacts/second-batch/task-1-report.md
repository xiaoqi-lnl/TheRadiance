# Task 1 — ten-tier vanilla-like hibernation progression

## Status and scope

Implemented in commit `29deeabfbb8bd7ca080b5bfdfb01c0bd2d28404d` on branch `codex/divine-progression` in the isolated repository `D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\gpt\TheRadiance-second-batch-20261202`, based on `08ec19a6da7dd58ae811bab4d827f3e889031419`. This report covers Task 1 only; it does not claim first-batch integration, user-save migration, deployment, or live game validation.

## Behavior and interfaces

- `internal static bool DivineProgression.TryGetTier(Player player, out int tier)` returns false (tier 0) unless the player belongs to Radiance story. It reads the current `SaveState.deathPersistentSaveData.karma`; `karma 0..9` maps to tiers `1..10`.
- Radiance `karmaCap` is 9 in new-source `mod/slugbase/radiance.json`. `SaveState.SaveToString`, `SessionEnded`, and story-restoration paths migrate old save caps to 9 without replacing the saved rank; saved karma is clamped to 0..9.
- Only a survived session with a recorded ShelterDoor close, `newMalnourished == false`, and no SpinningTop ending gets native `SessionEnded`'s +1. The native increment is offset for unmarked, underfed, or SpinningTop survivals. Ten is the ceiling.
- Death decreases one rank to a floor of tier 1 even when `reinforcedKarma` is true. Pre-adjustment occurs before native death-save calls; no `Player.Die` charge or parallel progression record was added.
- Per-`RainWorldGame` settlement guard rejects duplicate end callbacks. Echo `GhostEncounter`, `IncreaseKarmaCapOneStep`, and `ApplyCustomEndGame` retain their native side effects but preserve the current rank at the save boundary. Other slugcats follow native paths.
- Attach/Detach is paired for all new hooks. The project exposes the actual saved tier, not a constant placeholder; no sword-stat changes or gate-bypass hook were added.

## Evidence

Native source read from `D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\gpt\second-batch-design-20261202\artifacts\native\{SaveState,DeathPersistentSaveData}.cs`:

- `SaveState.SessionEnded` increments karma inside its survived branch, then calls `SaveWorldStateAndProgression` before returning; death calls `SaveProgressionAndDeathPersistentDataOfCurrentState(saveAsDeath:true, ...)` before returning.
- Death serialization writes the supplied `karma` if reinforced, otherwise `karma - 1`, and writes `karmaCap`. The hook pre-adjusts the value for this formula before the native save.
- `GhostEncounter`, `IncreaseKarmaCapOneStep`, and `ApplyCustomEndGame` each assign `karma = karmaCap`; GhostEncounter saves within its method. Their hooks preserve that rank at `DeathPersistentSaveData.SaveToString`/`SaveState.SaveToString` time and restore it after native logic.
- `sessionEndingFromSpinningTopEncounter` is a public `SaveState` field. Missing reflection metadata fails closed for progression eligibility.

Controlled-orig tests invoke the actual private hook handlers through reflection and observe karma, cap, and reinforcement at their save boundaries. The `21/20` intermediate native run exposed that the SpinningTop field lookup ignored its public visibility; the correction made that case pass. A subsequent task-1 native-source audit found EchoEncounter and cap-step rank restoration; targeted RED tests initially failed with `missing hook GhostEncounter`, then passed after adding the required handlers.

A direct attempt to execute the game's `DeathPersistentSaveData.SaveToString(true, false)` outside Unity throws `System.Security.SecurityException: ECall 方法必须打包到系统模块中`, including when `COMPlus_JitMinOpts=1`. The final controlled-orig suite validates the actual production hooks' pre-save values; the native method's output formula is characterized from the supplied decompiled source, not executed in Unity.

## Final commands and results

All projects were restored into repository-local short package cache `p` to avoid Windows MAX_PATH issues after relocation; no shared package cache was used.

- `dotnet restore tests/FaithTests.csproj --configfile NuGet.Config --packages p`
- `dotnet restore src/Radiance.csproj --configfile NuGet.Config --packages p`
- `dotnet restore tests/Native/PlagueNativeTests.csproj --configfile NuGet.Config --packages p`
- `dotnet run --project tests/FaithTests.csproj -c Release --no-restore` — **100/100 passed**.
- `dotnet build src/Radiance.csproj -c Release --no-restore -p:RainWorldDir='D:\SteamLibrary\steamapps\common\Rain World'` — **0 warnings, 0 errors** against installed Rain World API assemblies.
- `dotnet build tests/Native/PlagueNativeTests.csproj -c Release --no-restore -p:RainWorldDir='D:\SteamLibrary\steamapps\common\Rain World'` — **0 warnings, 0 errors**.
- `tests/RunPlagueNativeTests.ps1` — **23/23 native-boundary regressions passed**, including Task 1 actual-hook tests.
- `tests/VerifyPlagueIntegration.ps1` and `tests/VerifyFeatherIntegration.ps1` — both passed.

Logs are in `artifacts/second-batch/task-1-{full-tests,plugin-build,native-build,native-tests,plague-integration,feather-integration}.txt`.

## Remaining validation

No Rain World process was launched, and no installed user saves or configuration were changed. Live shelter closure, cycle reload, death persistence, story ending, and actual Unity native serialization remain unverified. Direct serializer invocation is blocked by the ECall requirement above; the game must be available in Unity for that acceptance.
