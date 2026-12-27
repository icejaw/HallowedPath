# Hallowed path · Phase 1 implementation plan

**Deliverable** — A private BepInEx test build that proves the optional route from Stage 2 through Stage 5. The player can finish the run at Mithrix or loop normally. The same build supports a control run that ignores the shrine.

**Scope** — Prioritize the route and its exits. Keep combat, timing and reward tuning separate. No new environments, encounters, networked prefabs or cinematic assets are required for this milestone.

## Route contract

| At this point | Player action | Destination or result |
|---|---|---|
| Eligible ordinary Stage 2 | Ignore the Shrine of Descent | Ordinary progression |
| Stage 2 | Activate the shrine | Arm the Soul-binding Trial. If key items are enabled, grant one Page per player and the book to anyone missing it. |
| Stage 2 | Finish the overcharge and defeat the extra boss | Award the trial loot once. The charged teleporter and Ritual Portal are both usable. |
| Stage 2 after the trial | Use the normal teleporter | Continue to the ordinary Stage 3 destination with the trial rewards |
| Stage 2 after the trial | Take the Ritual Portal | Tenebrous Quagmire or Damp Caverns, 50/50 |
| Either Hallowed Stage 3 | Complete the teleporter and continue | Lurid Basilica, Stage 4 |
| Lurid Basilica | Complete the teleporter and continue | Soulbound Threshold |
| Anima Harvester defeated | Take the Mortal Portal | Standard Stage 5 |
| Anima Harvester defeated | Enter the broken doorway | Terminal Lucidity |
| Echo of Providence defeated | Collect rewards and leave | Same standard Stage 5 |
| Sky Meadow or eligible Helminth Hatchery | Use the Primordial Teleporter | Normal moon or loop choice |

The team can activate the shrine once per run. Only taking the Ritual Portal commits the team to the Hallowed path. Choosing the normal teleporter or another portal on Stage 2 leaves the original destination rules intact, even if the player already holds Pages. The trial remains spent either way. Once on the Hallowed path, a Bazaar visit preserves the pending destination. An exit that permanently leaves the path clears the pending override.

## Build order

### 1. Establish a separate project and a reproducible test run

- [x] Create a separate BepInEx plugin with local DLC4 references, host event tracing, an assembly checker and a package that excludes game assemblies.
- [ ] Validate the target methods, scene definitions and portal components against the installed game before enabling route changes. If the expansion is off or required targets are missing, leave ordinary progression intact and log the reason.
- [ ] Start with standard stage order in Classic and Eclipse. Leave Simulacrum, Prismatic Trials and unsupported stage orders untouched. For initial co-op tests, install the same build on all peers.
- [ ] Record an unmodified control run. Log scene, stage clear count, loop number, chosen exit and destination at each transition.
- [x] Add [the host command](../README.md#skip-to-soulbound-threshold) to start a boss test with a Stage 4 build and either Stage 5 destination (0.3.0).
- [ ] Add development shortcuts to force either Stage 3 roll.

### 2. Prove the two exits first

**0.2.0 status** — Implemented the two boss exits using the existing Stage 4
Ritual Portal for entry. The server saves the original Stage 5 selection,
starts the door sequence after the Harvester and replaces the final teleporter
in Terminal Lucidity with a Mortal Portal. Route and assembly checks pass.

**0.3.0 solo playtests** — Both exits passed. The host logs recorded
`cleared=4 loop=0` on entry to each hidden realm and both Stage 5 destinations.

| Command | Observed route after the Anima Harvester |
|---|---|
| `hp_threshold` | The door opened automatically. The player defeated Echo of Providence in Terminal Lucidity and took the Mortal Portal to Sky Meadow. |
| `hp_threshold hatchery` | The player took the Mortal Portal directly from Soulbound Threshold to Helminth Hatchery, skipping Providence. |

Both shortcuts bypassed the Stage 4 Ritual Portal and the game's Stage 5 roll.
See the [playtest steps](../README.md#boss-exits-playtest) for the remaining checks.

- [ ] Use a test route from a cleared Stage 4 into Soulbound Threshold. Resolve the ordinary Stage 5 destination once from the run's eligible pool and save it before entering the hidden realms.
- [ ] After the final Harvester phase, preserve normal victory bookkeeping, the Fallen Acolyte interaction and the Mortal Portal. Trigger the existing door sequence once. No Page, sacrifice, revival or complete book should be required.
- [ ] Verify the collision disappears and the portal is usable on the host and client. Confirm reviving the Fallen Acolyte still works independently.
- [ ] In Terminal Lucidity preserve the victory event, Echoing Essence, arena cleanup and completion flag. Change the exit to continue to the saved Stage 5 destination. Remove misleading moon or loop choices at this exit.
- [ ] Count Stage 4 exactly once. Keep the stage clear count at four on the first loop through both hidden realms and on arrival in Stage 5. Preserve elapsed time and ordinary difficulty scaling.
- [ ] If the optional door fails, keep a working exit to Stage 5. This is the first playable checkpoint.

### 3. Connect the entrance and the middle stages

- [ ] Store route state per run on the server. Track the trial activation, selected branch, next ordinary destination and whether the door has already opened. Clear the state on run end or restart.
- [ ] Exclude the three Hallowed stages from ordinary stage rolls and Bazaar Seer offers. Keep them in the scene catalog for explicit routing.
- [ ] Spawn one Shrine of Descent on eligible Stage 2 maps without the Page prerequisite. Reuse the existing major catastrophe and extra boss. Prevent duplicate vanilla shrine placement.
- [ ] Keep the normal exit locked while the trial is in progress. On success, preserve the fully charged teleporter and its ordinary destination. Suppress the post-trial lockout on this teleporter only. If the Ritual Portal fails to spawn, the team must still be able to leave.
- [ ] Resolve the 50/50 choice once on the server with a seeded roll for the Ritual Portal alone. Preserve the ordinary Stage 3 roll. Mark the route active only when the server accepts travel through the Ritual Portal. Both exits must advance the stage count exactly once.
- [ ] Keep the trial reward independent of the chosen exit. The target is one extra conventional teleporter drop per player, with the book and Page granted at shrine activation. Leaving by another exit must not trigger Hallowed routing or Page-driven Catastrophes on ordinary stages.
- [ ] Route both Stage 3 environments to the Basilica. Route the Basilica's completed teleporter to the Threshold. A temporary side trip must not reroll the branch or redirect an unrelated portal.
- [ ] Suppress alternate early routes into the two boss realms, including Reincarnation shortcuts. Block competing stage-changing offers on the path when they would bypass its progression. Check for stranded exits before disabling any vanilla fallback.

### 4. Run the acceptance tests

| Test | Expected result |
|---|---|
| DLC off, then DLC on with shrine ignored | No route override. Ordinary destinations remain usable. |
| No Pages on Stage 2 | Shrine and trial work. No Page is required to enter. |
| Complete trial, then use normal teleporter | Normal Stage 3 and Stage 4. Keep the Page and trial loot. No extra charge, duplicate rewards or forced Hallowed events. |
| Complete trial, then use Blue Portal | Normal Bazaar and Seer rules apply. No Hallowed destination is queued. |
| Ritual Portal fails to spawn | Normal teleporter remains usable after the trial. |
| Two players choose different exits at nearly the same time | The server accepts a single exit. Everyone reaches the same Stage 3 with one stage increment. |
| Force Quagmire and take Mortal Portal | Basilica → Threshold → Stage 5 |
| Force Caverns and take Mortal Portal | Basilica → Threshold → Stage 5 |
| Force Quagmire and defeat Providence | Basilica → Threshold → Terminal Lucidity → Stage 5 |
| Force Caverns and defeat Providence | Same progression, exactly one reward sequence |
| Harvester dies with incomplete book | Both exits accessible. Acolyte can still be revived. |
| Blue Portal during the branch | Bazaar visit resumes the correct destination. No stale Seer choices. |
| Seekers of the Storm disabled | Helminth Hatchery never selected |
| Two-player host and client | Same choice, visible door state, functional exits, no duplicate spawn or reward |
| Eclipse, loop, death and new run | Correct stage count, no forced early ending, no stale state |
| Stage 5 completion | Verify both a Mithrix win and a normal loop in separate runs |

## Code inspection notes

These are investigation points from the locally installed game, Steam build 27247517. Runtime behavior and mod compatibility still need playtesting.

| Game code | What to check |
|---|---|
| `DLC4CatastropheProvider.TrySpawnShrineCatastrophe` | The Page requirement is checked when trying to place the shrine. Keep duplicate and once-per-run safeguards. |
| `OverchargingState.OnExit` | Inspect the `isOverCharged` assignment and the Ritual Portal's explicit `champrush` destination separately. Preserve trial completion, effects and rewards. Verify the normal teleporter is visibly charged, interactable and still points to its ordinary destination. |
| `SceneExitController.TryDetermineDestinationScene` and `Run.AdvanceStage` | Verify the destination and whether exiting the current scene increments the counter. Check both preload and actual travel. |
| `ChampRushMissionController.CompleteReaperFight` | Preserves completion events and the normal exit. Avoid calling this a second time to force the door. |
| `ChampRushOrbController.OpenPortal(true)` and `ChampRushDoorState` | Existing path for the moving orb, explosion, collision removal and portal activation. Verify its timing in the live scene. |
| `ProvidenceBossEncounter.EncounterFinished.OnEnter` | Rewards, exit, completion flag and cleanup share a method. Change only the exit behavior. |
| `BossDeath.onProvidenceDefeatedServer` | Preserve this event for the planned survivor skin unlock changes. |

## After the route works

Before public release, finish Hex removal, item and event isolation, Dark Alchemy's two-green conversion, and the Providence-based skin unlocks. Guarantee The Wake on both Stage 3 maps, implement the Basilica rewards, and verify the reward totals. Keep the optional Mimic changes in a separate task. Leave the Three Gongs and new cinematics for a future release.

**Stop condition** — All four branch and boss combinations reach a correct Stage 5. Ordinary progression works both when ignoring the shrine and when finishing its trial and taking the normal teleporter. Moon and loop choices remain intact. Record traces for each route before changing the loot economy.
