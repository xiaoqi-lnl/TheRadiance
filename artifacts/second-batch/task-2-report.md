# Task 2 — tier-scaled flying sword volley

## Status and ancestry

Implemented and tested in the isolated source repository. First-batch commit `f4329c9b0b8ea2568ae90d7cff93c5414c9f5ef6` was integrated with a local three-way merge commit `1b70ffe90a9ef132e0bb1d708ae325fdd9b20c37` on top of Task 1 review head `08bffee`. Task 2 product commit: `361900ee4e404388efde4d0936f9d27210c4aa6a`, based on that merge. The delivered source metadata remains version `0.5.2`.

## Behavior

- `SwordGrowth.ForTier` derives a clamped 1–10 profile from the saved tier. Tiers 1–4 fire one projectile, 5–9 fire two, and 10 fires three. Damage multiplier interpolates linearly from 1.0× to 2.0×, projectile speed from 20 to 30, and cooldown multiplier from 1.0× to 0.5×.
- The production volley boundary reads `DivineProgression.TryGetTier`; if the query cannot provide a saved rank, it uses the old tier-1 sword behavior. The existing `Plugin.PlayerUpdate` Radiance guard remains the only production caller, so other characters do not gain this ability.
- `FlyingSword.TryFireVolley` validates action/target and spends configured FaithCost once before emitting shots, all assigned the same selected target. Multi-shot initial headings fan slightly apart; each projectile independently uses the existing homing, targeting and hit path.
- Configured `Damage` and `CooldownSeconds` remain the base values and are scaled, not replaced. Tier 1 stays at one projectile, configured base damage/cooldown, and speed 20. The original `FlyingSword(Player, Creature, float, Action<string>)` constructor remains available; `BeforeHit`, target policy callbacks, target acquisition and companion protections are unchanged.

## RED → GREEN and verification

Before product edits, the four new pure profile cases failed because `SwordGrowth` was absent; three actual production-boundary regressions failed because `FlyingSword.TryFireVolley` was absent. After implementation, final merged-candidate checks passed:

- `dotnet run --project tests/FaithTests.csproj -c Release --no-restore` — 119/119.
- `dotnet build src/Radiance.csproj -c Release --no-restore -p:RainWorldDir='D:\SteamLibrary\steamapps\common\Rain World'` — 0 warnings, 0 errors.
- `dotnet build tests/Native/PlagueNativeTests.csproj -c Release --no-restore -p:RainWorldDir='D:\SteamLibrary\steamapps\common\Rain World'` — 0 warnings, 0 errors.
- `$env:COMPlus_JitMinOpts='1'; .\tests\RunPlagueNativeTests.ps1` — 35/35, including real production `TryFireVolley` calls at saved tiers 1/5/10, same-target emitted shots, damage/speed, scaled cooldown readiness, exactly one FaithCost debit, no-target rejection and unavailable-action rejection.
- `dotnet build tests/RangeNative/RangeNativeTests.csproj -c Release --no-restore -p:RainWorldDir='D:\SteamLibrary\steamapps\common\Rain World'` — 0 warnings, 0 errors; `RunPlagueRangeTests.ps1` — 20/20.
- `VerifyPlagueIntegration.ps1`, `VerifyPlagueRangeIntegration.ps1` and `VerifyFeatherIntegration.ps1` — all contracts passed.
- All four projects were explicitly restored with `dotnet restore <project> --configfile NuGet.Config --packages p`; cache `p` is ignored inside this repository, avoiding global package-cache writes.
- `git diff --check` — passed.

## Remaining validation

No Rain World process was launched. In-game sword appearance, trajectory spacing and combat feel remain unverified; native tests exercise the production firing/profile boundary and emitted projectile configurations without starting Unity. No live plugin, configuration, or save data was changed.
## Independent review round 1 correction (base `f5e2b113afde8f2813ffacb007c65a8ffed0a750`)

The initial launch offsets were below the 25-degree homing turn limit, so the first `FlyingSword.Update` immediately erased the fan before movement. Added a per-projectile `SwordTrajectory` state that treats the initial fan angle as a temporary steering bias, decaying it by 0.015 radians per active update before converging each blade toward the same selected target. Tier 1 begins with zero bias and retains the previous homing behavior. `FlyingSword.Update` calls this production state directly.

RED was recorded first: both new native cases failed because `SwordTrajectory` did not exist and the compiled `Update` method had no trajectory-state wiring. GREEN verification executes the production steering state across successive tier-5 and tier-10 steps, checks that the first traveled positions are distinct and later headings converge on the common target, and inspects compiled IL to confirm `FlyingSword.Update` calls the tested helper. README's stale statement that rank growth was not implemented was replaced with the accurate statement that infection radius remains fixed and does not scale with tier.

Fix commit `7614bcc166d6d0619c3770d19defb2914e6b3dc7`. Final checks after the fix: pure119/119, native37/37, range20/20; plugin/native/range builds0 warnings/errors; all three integration contract scripts passed; `git diff --check` passed. Direct in-game projectile rendering/feel remains unverified because no game was launched.