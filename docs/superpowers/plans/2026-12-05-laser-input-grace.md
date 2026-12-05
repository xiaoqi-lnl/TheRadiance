# Laser/Orb combo input grace implementation plan

> **For agentic workers:** One coherent implementation owner; subagent-driven-development with one independent final review. Keep this a narrow input-state correction, not a skill redesign.

## Approved behavior

Direction held before pressing L starts the laser immediately, without new delay. Pressing L without direction gives a 0.1 active-simulation-second window to add direction while L is still held; a direction supplied within that window selects one laser and locks its quantized eight-way direction. If the window expires without direction, the gesture remains Orb and later movement cannot turn it into Laser. Orb's first shot still uses the existing total 0.35-second hold measured from the original press (do not add0.1), with the same long-held repeat/cost/target semantics. Release before a completed gesture cancels; no deferred cast on a later release/press.

Only input tolerance changes. Both original and delayed laser choices must honor actual learned status, cooldown, funds, conflict, action eligibility and busy state at resolution; no queued spell across rejected/cooldown/busy/frozen input. A rejected/consumed press must still require real release, not spring into a spell later. No new damage/cost/safety/teleport/meditation/flight/graphics/audio changes. I > L > Throw priority, initial charge exclusivity, real throw release suppression, pause observing actual release, per-player state and room/cast cancellation remain coherent.

## Baseline and authority

Base is the currently installed complete60b7c90 source; game DLL was byte-identical to the source build at preflight. The newly created worktree is under the MOD gpt directory; other chats/worktrees are not edited. Implement and produce a tested local candidate. Game deployment requires separate confirmation and fresh baseline/closed-game/guarded-backup checks. No game launch, live settings/save/art changes or remote publishing.

A separate historical log contains a real FaceLaserInput.ThrowConflictReader null-reference; it is not evidence that this timing issue caused every missed input. Do not silently fold that separate issue into this approved gesture correction or claim the grace window fixes it.

## Task

- [ ] Read SkillInputState, actual Plugin precheck/dispatch/feedback timing and direct input tests. Design the minimal pending gesture/age state needed without a second input framework.
- [ ] RED focused boundary cases: direction-first immediate; L-first direction inside/at/after0.1; release before direction; Orb total0.35 and locked movement; denied/cooldown laser cannot bypass while the alternative is available; pause/release and I/Throw priority. Use existing pure/native fixtures and filtered runners, not all unrelated gameplay tests.
- [ ] Implement state and actual Plugin availability/dispatch wiring as needed. A delayed selection must check permission at that time, not use default-true precheck parameters computed only on the first L edge. Keep failure feedback informative but avoid falsely showing an Orb-only rejection before the selection window resolves.
- [ ] GREEN same focused cases and one representative actual PlayerUpdate L-first late-direction laser start/cost check; compile the affected API. Use the existing official isolated runners. No full build.ps1/species/maps/graphics matrices.
- [ ] Update existing user-facing input explanation, create local focused commit/report and give one independent read-only review actual code+evidence. Repair material findings through the same owner with only directly affected checks. Final handoff includes exact candidate/base/commands and separate deployment state.

## Decisions to retain

Simulation is40Hz. Specify boundary treatment in tests (inclusive0.1-second tolerance, expired afterwards) and preserve original0.35 hold accounting. Do not add general input buffering, change cooldown behavior, allow global Orb-to-Laser switching after the initial window, or alter head-follow beam/target/damage logic. Native/GPU gameplay is not automatically authorized.
