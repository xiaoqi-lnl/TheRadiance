# A1 implementation report

## Workspace

- Base: `c1d6d187e5d306602b2bc3e40e06fb1d09891473` (`origin/main`).
- Branch: `codex/a1-orb-wall-window-20261210`.
- Worktree: `D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance\gpt\A1-orb-wall-window`.
- The pre-existing checkout at `D:\Rain World Mods\TheRadiance` remained untouched.
- No PR, merge, package, or deployment was made.

## Changes

- Orb default cooldown is 1 second and speed is 14.4 pixels per simulation tick.
- A one-time migration marker updates only legacy values exactly matching the old defaults (1.5 seconds and 12 pixels/tick); customized values are retained. The migration version prevents repeating the change.
- At spawn, `Plugin.ResolveSkill` reads the current divine tier and snapshots the wall window on that orb: tiers 1–6 use 80 active ticks (2 seconds), tiers 7–9 use 160 (4 seconds), and tier 10 uses 240 (6 seconds). Learned Orb access remains independent of a later tier downgrade.
- The projectile skips flight terrain collision only while its active age is within the captured window. It then checks whether its prior position is already in solid terrain, runs the existing exact terrain ray trace, and falls back to checking a solid endpoint. Existing hit, target, damage, infection, explosion line-of-sight, artwork, sound, and tracking paths remain in place.
- Lifetime is unchanged: the default remains 4 seconds. A default tier-10 orb therefore normally expires before its 6-second wall window completes.
- Updated README tuning notes and added pure rule/migration tests plus Native tests for spawn-tier snapshots, downgrade behavior, pauses, 80/160/240 tick boundaries, post-window wall collision, and embedded-wall expiration.

## Verification

- Baseline before edits: `dotnet run --project tests/FaithTests.csproj -c Release` — 201/201 passed; one pre-existing CS8604 warning.
- After edits: `dotnet run --project tests/FaithTests.csproj -c Release` — 202/202 passed; same pre-existing CS8604 warning.
- Product: `dotnet build src/Radiance.csproj -c Release` — succeeded, 0 warnings, 0 errors.
- Native runner: `dotnet build tests/RangeNative/RangeNativeTests.csproj -c Release -p:BuildProjectReferences=false` — succeeded, 0 warnings, 0 errors.
- Each of the following `tests/RunPlagueRangeTests.ps1 -Filter <text>` invocations passed 1/1:
  - `Actual Plugin Orb launch captures`
  - `HomingOrb wall window snapshots`
  - `Native homing orb retarget`
  - `Production HomingOrb body impact`
  - `Native orb explosion cannot pass`
- The broader command `tests/RunPlagueRangeTests.ps1 -Filter Orb` reported 10/13 passing. The coordinating agent independently ran the same filter on the clean main baseline in `gpt/A1-orb-review-baseline-20261210`: baseline 8/11, with the same three failures and reasons below. The candidate's two additional passing tests are the new A1 Native cases.
  - `Darkness actual paid Orb uses its captured cost and damage`: expected 5.5, got 5500000; stack at `Program.Darkness.cs:22`.
  - `Actual Plugin Orb precheck rejects unavailable starts and a held stream repeats paid spawns on cooldown`: `MissingMethodException` for `TheRadiance.SkillInputResult` constructor; stack at `Program.cs:1713`.
  - `Native draw hook observes a true frozen key release and cancels orb charge`: `NullReferenceException` in `Plugin.RainWorldGameUpdate`.
- After the runner finished, SHA-256 confirmed the isolated RangeNative copies were restored: its `TheRadiance.dll` matches the Release product DLL, and its `UnityEngine.CoreModule.dll` matches the game-managed original.

## Review notes

- `git diff --check` passed before this report was added.
- The three broad-filter failures reproduce on the clean main baseline and are not A1 regressions.
- The tests exercise tier selection through the real Plugin resolve path, while rule migration tests cover old-default, partially customized, customized, and already-migrated values.
