# PR #2 plague review fixes

Baseline: PR #2 `43bc686cef0ca7fab7f0e0434e2f1a9d83c012d1`, draft, branch `codex/plague-infection`.
Scope: the two P2 findings supplied by the user; preserve native resistances, kill attribution and unrelated null-source damage. Do not deploy, launch the game, merge or publish without authorization.
Spec: `../specs/2026-12-02-plague-design.md` and the user's review findings.

## Approach
- Use a separate local clone on `codex/plague-review-fixes` because the PR #1 review checkout has uncommitted work.
- Add executable native-boundary regressions against the real game assemblies. Invoke the production handlers with controlled original delegates; do not launch Unity or claim live gameplay coverage.
- Scope null-source electric protection to an infected-owned UnderwaterShock update. Retain that ownership for the shock's remaining lifetime, including after the host dies; restore nested context in finally.
- Pass null physical source for existing infection DOT and retain `SetKillTag(host.Owner)` before native damage. Infection is internal damage, not a new cross-layer attack or spread.

## Tasks
- [x] Add and run failing shock regressions: infected vs healthy/unattributed shock, Radiance vs other targets, ordinary null-source damage, context restoration and lingering shock after source death.
- [x] Implement scoped shock attribution and symmetric hook lifecycle; run the regressions.
- [x] Add and run failing DOT regressions: different layers, abstract owner, HealthState and stateless targets, attribution and reward.
- [x] Decouple DOT physical source; run the regressions.
- [x] Wire tests into build, document corrections and live checks, run the full build/package pipeline.
- [x] Independent diff review and source/patch handoff.

Baseline evidence: `build.ps1`: 65/65 logic tests, 4 native contracts, actual-runtime build 0 warnings / 0 errors.

RED: 4/11 native-boundary tests passed on the unchanged baseline; failures reproduced lost underwater attribution and the layer-rejected DOT. GREEN after both fixes: 11/11. Added a direct-attack preservation case for the full run.
Harness note: `COMPlus_JitMinOpts=1` prevents the desktop CLR from inlining Unity-only particle constructors into an unexecuted visual branch. The runner restores the previous environment value; it does not rewrite production IL. The real `RippleViolenceCheck` and `SetKillTag` execute, while controlled delegates replace the native effect loop and species damage receiver.

Final pipeline: 65/65 logic tests, 12/12 native-boundary tests, 6/6 native contracts, both builds 0 warnings/errors. Package inventory: TheRadiance.dll (49152 bytes), radiance.json, modinfo.json; no game or third-party DLLs. Native visuals and real combat remain live checks, not covered by this harness.

Independent read-only review found no material issues. Source is in this checkout; `artifacts/PR2-review-fixes.patch` is a local handoff artifact against PR #2's original head. The user subsequently authorized committing and pushing to the existing PR #2 branch, retaining draft status; merge, deployment and game launch remain outside this handoff.

## Follow-up: resolve conflicts after PR #1 merged into main
- Merge `origin/main` at `e58ca66` into PR #2 head `f0378ec`; preserve both features, shared 0.4.0 version, all test groups and native hooks. Do not merge PR #2 into main or deploy it.
- Resolve the five conflicts as unions, updating the README's feature inventory and live-check numbering rather than accepting either branch wholesale.
- The two damage hooks share `PlagueSystem.BlocksDamage` so protected infection attacks cannot impose the flight hit lock. Three native-boundary interaction cases went from 1/3 RED to 3/3 GREEN.
- Integrated pipeline passed: 85/85 logic tests, 15/15 native-boundary tests and six native contracts, both builds 0 warnings/errors. Push only to the existing `codex/plague-infection` branch after reviewing the resolved merge.
