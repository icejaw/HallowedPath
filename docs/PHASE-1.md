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
| Either Hallowed Stage 3 | Take the regular teleporter or Ritual Portal | Ordinary Stage 4 or Lurid Basilica, respectively |
| Lurid Basilica | Take the regular teleporter or Ritual Portal | Standard Stage 5 or Soulbound Threshold, respectively |
| Bazaar after Stage 2, 3 or 4 | Ring the gong and take its portal | Stage 3 branch, Basilica or Threshold respectively, until either boss dies |
| Bazaar | Select a Hallowed stage at a Seer | Visit the selected stage. Continue the path only if both bosses are still alive. |
| Anima Harvester defeated | Take the Mortal Portal | Standard Stage 5 |
| Anima Harvester defeated | Enter the broken doorway | Terminal Lucidity |
| Echo of Providence defeated via Basilica | Collect rewards and leave | Same standard Stage 5 |
| Hatchery teleporter boss defeated, Providence alive | Take the workshop portal | Terminal Lucidity with the original final teleporter |
| Solus Heart defeated, Harvester alive | Take the delayed portal beside the Logbook | Soulbound Threshold with a Mortal Portal back to the Solus exit destination |
| Sky Meadow or eligible Helminth Hatchery | Use the Primordial Teleporter | Normal moon or loop choice |

The team can activate the shrine once per run. Each Ritual Portal advances
one step along the Hallowed path. The regular teleporter ends the branch.
A Blue Portal preserves the choice in the Bazaar. Neither Pages nor ringing
the gong commits the party to the path. Keep all earned rewards.

## Build order

### 1. Establish a separate project and a reproducible test run

- [x] Create a separate BepInEx plugin with local DLC4 references, host event tracing, an assembly checker and a package that excludes game assemblies.
- [ ] Validate the target methods, scene definitions and portal components against the installed game before enabling route changes. If the expansion is off or required targets are missing, leave ordinary progression intact and log the reason.
- [ ] Start with standard stage order in Classic and Eclipse. Leave Simulacrum, Prismatic Trials and unsupported stage orders untouched. For initial co-op tests, install the same build on all peers.
- [ ] Record an unmodified control run. Log scene, stage clear count, loop number, chosen exit and destination at each transition.
- [x] Add [the host command](../README.md#skip-to-soulbound-threshold) to start a boss test with a Stage 4 build and either Stage 5 destination (0.3.0).
- [x] Add [host commands](../README.md#test-either-stage-3-branch) to force either Stage 3 roll or skip directly to a chosen branch (0.10.0).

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

- [x] Verify that the Stage 4 Ritual Portal preserves the original Stage 5 destination through the hidden realms. The [online playtest](#online-two-player-playtest-0140) returned the party to Helminth Hatchery.
- [ ] After the final Harvester phase, preserve normal victory bookkeeping, the Fallen Acolyte interaction and the Mortal Portal. Trigger the existing door sequence once. No Page, sacrifice or revival should be required.
- [ ] **0.14.1** — After defeating the Anima Harvester, check that both players see “Return to the Mortal Plane or...” even with no Pages.
- [ ] Verify the collision disappears and the portal is usable on the host and client. Confirm reviving the Fallen Acolyte still works independently.
- [ ] In Terminal Lucidity preserve the victory event, Echoing Essence, arena cleanup and completion flag. Change the exit to continue to the saved Stage 5 destination. Remove misleading moon or loop choices at this exit.
- [x] Count Stage 4 exactly once. The [0.15.0 co-op run](#online-two-player-playtest-0150) kept four clears in the Bazaar, Soulbound Threshold, Terminal Lucidity and Helminth Hatchery.
- [ ] Verify elapsed time and ordinary difficulty scaling through both hidden realms.
- [ ] If the optional door fails, keep a working exit to Stage 5. This is the first playable checkpoint.

### 3. Connect the entrance and the middle stages

**0.4.0 playtest** — The shrine appeared on Pretender's Precipice. The
player took all three Ritual Portals. Regular teleporter targets come from
the host log and still need travel tests.

| Stage cleared | Regular teleporter target | Confirmed Ritual Portal arrival | Clears on arrival |
|---|---|---|---|
| Pretender's Precipice | Iron Alluvium | Damp Caverns | 2 |
| Damp Caverns | Siren's Call | Lurid Basilica | 3 |
| Lurid Basilica | Sky Meadow | Soulbound Threshold | 4 |

Both exits appeared after the teleporter events in Damp Caverns and Lurid
Basilica. After defeating the Anima Harvester, the player took the Mortal
Portal directly to Sky Meadow. The host recorded four clears on arrival,
matching the saved Stage 5 destination and count. This completes the Damp
Caverns route through the Harvester without a debug skip.

The player reported two stacks of Hex of Blindness on Sky Meadow. These
limit normal vision to 50 m, consistent with the dark screenshot. The log
also recorded an index error during the Harvester's second phase spawn.
It occurred in the game's monster cleanup loop and did not block the exit.

- [x] Track the trial and accepted exits per run. A Ritual Portal or an eligible Hallowed Seer destination can start or resume the path.
- [x] Exclude the three Hallowed stages from ordinary rolls. Preserve native Seer offers. Preserve a custom pool if filtering would leave it empty.
- [x] Use the native Stage 2 shrine, major catastrophe and extra boss without a Page prerequisite. Keep the native duplicate and availability checks.
- [x] Use the Conduit Canyon interaction after the overcharge. Keep the teleporter usable if a portal fails.
- [x] Roll the Stage 3 branch once with a separate seeded generator. Preserve the ordinary teleporter destination at each step.
- [x] Use native Page and book pickups at activation when key items are available. Keep the extra boss's own loot. Suppress Page-driven Lesser Catastrophes throughout the run (0.13.0).
- [x] Offer a Ritual Portal to the Basilica on either branch, then another from the Basilica to the Threshold. The ordinary exits always leave the path.
- [ ] Check the extra boss payout separately from the regular teleporter reward. Its native table rolls a Hallowed item with a possible boss item replacement. Verify the per-player pickups in co-op.
- [x] Replace Reincarnation with two optional boss shortcuts (0.9.0).

#### Stage 3 playtests (0.10.0)

- [x] Guarantee The Wake on both Stage 3 branches. Keep a native spawn if present and use the game's altar and spawn points otherwise.
- [x] **0.10.0** — Restricted Concept Reliquaries to Hallowed stages. Version 0.11.0 replaces this restriction with a reduced weight on ordinary stages.
- [x] **Quagmire solo playtest** — `hp_stage3 quagmire` entered Tenebrous Quagmire with two clears. The host logged `Placed The Wake. scene=mire`, confirming the mod supplied the altar. The player saw The Wake and both exits. The teleporter targeted Repurposed Crater. Taking the Ritual Portal reached Lurid Basilica with three clears.
- [x] **Caverns solo playtest** — `hp_stage3 caverns` entered Damp Caverns with two clears. The host logged `Placed The Wake. scene=fungal`. The player saw The Wake and both exits. The Ritual Portal targeted Lurid Basilica. The regular teleporter reached Sundered Grove with three clears and ended the branch.
- [ ] Take the regular teleporter on Quagmire to verify its ordinary Stage 4 exit.
- [ ] On both branches, check for exactly one Ancient Sepulcher and test playing and skipping The Wake.
- [ ] **0.10.1** — Check for a single localized Ritual Portal announcement after each successful Stage 2, 3 and 4 charge on the path.
- [ ] Use `hp_stage2 quagmire` and `hp_stage2 caverns` to test each route through the shrine. Check the chosen destination, ordinary exit and trial rewards.

#### Peace Flowers (0.14.0)

- [x] Advance the shared Wake meter by 10 seconds per Peace Flower accepted at a Soul Conduit. Keep the native healing, blast and completion logic.
- [ ] Check one deposit from the guest and one from the host. On the normal 105-second meter, expect about 9.5 percentage points per flower on both screens. Compare the host's `Wake donation` lines with flowers spent.
- [ ] Verify pickup alone gives no progress, a late donation finishes through normal charging with one payout, and the teleporter remains unaffected.

#### The Wake and Lesser Catastrophes (0.13.0)

- [x] Skip The Wake on non-DLC4 stages. Retain the Stage 3 guarantee and native rules on other DLC4 stages.
- [x] Block Lesser Catastrophe spawns regardless of shrine activation or route.
- [ ] Check ordinary stages before and after leaving the path for stray altars. Confirm exactly one altar per Stage 3 branch.
- [ ] Collect Pages before the shrine, during the branch and after leaving it. Check for no Lesser Catastrophes and a working shrine trial, extra boss and both exits.
- [ ] Confirm vanilla Wake and Lesser Catastrophe behavior with `StageTwoTrial` disabled.

#### Bazaar gong and Seers (0.15.0)

- [x] **0.15.4 solo test** · The Hallowed Path Test log confirmed that `hp_bazaar` entered the Bazaar with two clears, saved Sulfur Pools for the regular exit and opened one Ritual Portal to Tenebrous Quagmire.
- [ ] **0.15.8** · Run `hp_bazaar` on a fresh Stage 1. Check that a weak hit plays the stock sound and leaves the gong ready and a strong skill hit opens the portal. On a separate visit, verify that Interact alone still works.
- [ ] **0.15.8 co-op** · Both players fire continuously at the gong. Listen for one deep strike lasting about six seconds on each PC, and one portal. Check that subsequent hits play the stock impact sounds without restarting the ring. On a later eligible visit, let the guest ring it first.
- [x] Keep Ritual Gongs and their bases off every other map. Reuse the Bazaar gong and the native Ritual Portal. Keep the normal exit available and leave Seer selection to the game.
- [ ] **0.15.1** · Visit after Stage 1 and again after either boss dies. Check on both PCs that the platform, collision, braziers, flames and lights are gone with the gong.
- [ ] **0.15.1** · On an eligible visit, check that both PCs have a solid platform and two lit braziers. Ring the gong and verify that the platform remains under the players and portal.
- [ ] Use a Blue Portal after an ordinary Stage 2, 3 or 4 and confirm one gong opens a single portal to the matching destination without another stage increment.
- [ ] Use `hp_stage2 caverns`, complete the trial and visit the Bazaar. Check that the gong still leads to Damp Caverns. Repeat from Quagmire or Caverns to Basilica.
- [x] Resume the path after Basilica using the Bazaar gong. The [0.15.0 co-op run](#online-two-player-playtest-0150) reached Soulbound Threshold through one Ritual Portal, defeated Providence and returned to the original Stage 5 with four clears.
- [ ] Use an ordinary exit after ringing the gong. Check for no forced detour. On a separate visit, select a Hallowed Seer destination and verify its next Ritual Portal.
- [ ] Check the base, prompt, interaction and portal on both peers, including a late visit after the original trial timer expires.
- [ ] Loop after defeating either boss. Verify no gong, no base and no follow-up boss route from a Hallowed Seer choice. New runs restore eligibility.
- [ ] Confirm vanilla gongs return with `StageTwoTrial` off.

#### Concept Reliquaries

- [x] Replace the provisional green and white loot with eligible N'Tormat Pages. Leave the original opening behavior, drop count and loose Page sources intact.
- [x] **0.15.2** · Reduce the final selection weight from 1 to 0.25 on eligible non-Hallowed stages. Stop offering the card after one successful placement. Preserve the usual weights of 7 on Quagmire and Caverns and 8 on Basilica, along with the native Hallowed stage limit.
- [ ] Check the host log for `Concept Reliquary placed` across consecutive ordinary stages, a Hallowed stage and a loop. Expect zero or one per ordinary stage, even in co-op. Check with Hex removal both enabled and disabled.
- [ ] Compare ordinary stages with both Hallowed branches and Basilica over several runs. Record Reliquary counts separately from loose Pages.
- [ ] Check the English description, Page drop and pickup with and without a book. Verify no Reincarnation drop with `BossShortcuts` enabled and no empty Reliquaries with key items disabled.
- [ ] Verify vanilla placement with `StageTwoTrial` off and vanilla Hex loot with `RemoveHexes` off.

### 4. Remove Hexes

**0.5.0 status** — Implemented for normal-order Classic and Eclipse with
Hallowed Concepts. The run's item mask excludes the Hex tier before loot
tables are built. Direct inventory grants and the Harvester's phase two
Hex attack are blocked. Hallowed items, Pages and the Shrine of Descent
remain available. The free Concept Reliquary now rolls a Page as of 0.11.0.

Pending in-game checks on a fresh run with `removeHexes=True` in the host log

- [x] **0.7.0 playtest** — The player defeated the Anima Harvester after `hp_threshold` and received zero Hexes. The log confirmed ritual completion and a Mortal Portal return to Sky Meadow with four clears.
- [x] **0.8.0 implementation** — The 0.7.0 playtest exposed a missing reward. Only the ordinary Reaper calls `DropCursedItems`. The Harvester uses `ChampRushReaper.DeathState` and the arena calls `SpawnCauldrons`. With Hex removal enabled, the host replaces that call with one independently rolled Hallowed pickup per participant at the upgraded shrine marker, `Rewards/RewardSpawnPoint (2)`.
- [x] **0.8.1 solo playtest** — After `hp_threshold`, the player saw one Hallowed item at the former upgraded shrine location. The host logged one participant and `Harvester reward 1/1 pickup=ItemIndex.RechargeableJump` (Earthbound Vessel).
- [ ] Verify one pickup per participant in co-op, another payout on a later loop and the original upgraded shrine without extra drops when Hex removal is disabled.
- [ ] Verify normal vision on Stage 5 and no Hallowed Shrine after the fight.
- [ ] Play the Stage 2 trial with Pages. Check both exits, no Hex cleanup wave or Hallowed Shrine, and a usable free Concept Reliquary wherever one spawns.
- [ ] Use Dark Alchemy on a Hallowed item and a yellow item. Each should yield two copies of one green item.
- [x] **Railgunner** — The player confirmed that defeating Echo of Providence unlocked Railgunner’s former ten-Hex skin during an earlier playtest.
- [ ] Verify the same unlock for MUL-T, Mercenary, Loader, Void Fiend and False Son.
- [ ] Check in co-op that each player unlocks only their own survivor’s skin. Verify that a win without defeating Providence leaves the challenge locked.
- [ ] Restart with `RemoveHexes` disabled. Verify vanilla Hexes and skin conditions while retaining the route.

### 5. Retire the Shrine of Compulsion

**0.6.0 status** — With the Stage 2 trial enabled, the director skips
both Compulsion cards when calculating weights and rolling interactables.
Each peer uses the installed Compulsion stone and arm meshes at 150%
size on the original Shrine of Descent. The shrine retains its collider,
symbol and activation sequence. A missing visual asset leaves the
original model in place. Other sources of Pages are unchanged.

- [x] Add [the Stage 2 shortcut](../README.md#skip-to-stage-2) for testing normal shrine placement (0.7.0).
- [x] **0.7.0 playtest** — `hp_stage2` took the host from Siphoned Forest to Wetland Aspect. The log recorded one stage clear, one Shrine of Descent placement and the Compulsion model at 150%. The player approved the model. The screenshot shows the base seated on the slope and the Descent symbol clear of the arms.
- [ ] Compare inventory and shrine placement with an ordinary Stage 2 arrival. Verify the interaction highlight and ping on both host and client.
- [ ] Use the shrine once. Verify the symbol disappears, the usual rewards appear and the trial offers both exits. Check that no Compulsion quest starts.
- [ ] Check normal and Hallowed stages for stray Compulsion spawns. Verify free Pages remain obtainable.
- [ ] Restart with `StageTwoTrial` disabled and verify the vanilla model and Compulsion spawns return.

- [ ] Repeat `hp_stage2` after returning to the title screen. The original model returned in a second run during testing. Version 0.9.0 retains the donor until plugin unload and applies the swap on enable.

### 6. Check the boss shortcuts (0.9.0)

- [x] Add [host test commands](../README.md#test-the-workshop-and-logbook-portals) for Hatchery and Solus Heart (0.9.1). Both reuse the Threshold test build.
- [x] **0.9.1 solo playtest** — After `hp_solus hatchery` and a Solus Heart kill, the Ritual Portal appeared by the Logbook and took the player to Soulbound Threshold. The host log showed four clears on both sides and Helminth Hatchery as the saved return.
- [x] **0.9.1 workshop and Moon** — In the same run, the player defeated the Anima Harvester and took the Mortal Portal to Helminth Hatchery with four clears. The workshop portal remained available and led to Terminal Lucidity. After Providence, the original lunar teleporter took the player to Commencement. The host log showed `cleared=5 loop=1` on entry to both Terminal Lucidity and Commencement.
- [x] **0.9.3 workshop after Providence** — With `hp_threshold hatchery`, the host log confirmed the Harvester door led to Providence, then the Mortal Portal returned the player to Helminth Hatchery after defeating Providence with `cleared=4 loop=0`. The player confirmed the workshop portal stayed closed after the Hatchery teleporter boss died.
- [ ] Check that the Reincarnation cauldrons are absent. Disable `BossShortcuts` and verify the original Page and shops return.
- [ ] From an ordinary Hatchery arrival, defeat the teleporter boss. Check the workbench portal and the normal Hatchery exit on separate runs.
- [ ] **0.9.2** — Check that the Logbook portal appears 14 seconds after the ordinary portal opens without a chat announcement. Check Logbook access and compare the normal exit to the Mortal Portal after either boss.
- [ ] Defeat only the Harvester, then loop. Check the Logbook portal stays closed and the workshop portal is available. Reverse the kills and check the opposite. Defeat both to block both. Start a new run to restore both.

### 7. Run the acceptance tests

#### Online two-player playtest (0.15.0)

December 28, 2026 · Hallowed Path End-to-End · Evidence from the host log and the saved run report. Visual checks require player confirmation.

- [x] Host loaded HallowedPath 0.15.0 with progression tracing, trial, Hex removal and boss shortcut hooks. MountainClench 0.2.23 loaded in the same session.
- [x] Both players visited the Bazaar twice, reached both Hallowed boss scenes and damaged Mithrix. They finished the Classic run alive with the main ending at 65m 59s on the run clock.
- [x] On Siphoned Forest, the host registered Mountain Shrine `-49910`, started its clench on purchase and logged completion for the same shrine. The same sequence completed for shrine `-1511152` on Lurid Basilica. These covered the sandy and standard hand meshes. No MountainClench error appeared.
- [ ] Confirm the pedestal, clench, lightning and final pose on both screens.
- [x] After Stage 1, the host logged no gong offer and no Ritual Portal in the Bazaar. The regular exit preserved one clear.
- [x] **0.15.0 issue reproduced** · A player saw the empty platform and both braziers on a Bazaar visit without a gong. The original hook hid only the spawner and its base.
- [x] The Stage 2 trial armed with Page rewards enabled. The host offered Iron Alluvium and Damp Caverns. The Ritual Portal took the party to Caverns with two clears. The mod placed The Wake and selected Basilica as the next Ritual Portal destination.
- [x] Four Peace Flowers advanced The Wake in Caverns. The first three each added 9.52 percentage points. The last raised charge from 90.05% to 99.50%, leaving the final tick to the game.
- [ ] Verify the Wake payout and identify which players donated.
- [x] After The Wake, the host offered Siren’s Call and Lurid Basilica. The Ritual Portal reached Basilica with three clears and selected Soulbound Threshold for the next portal.
- [x] The Blue Portal from Basilica led to the Bazaar with four clears. The host logged one gong and one Ritual Portal to Soulbound Threshold. Taking it kept four clears and preserved Helminth Hatchery as the return destination.
- [ ] Check the gong base, prompt, interaction and portal on both screens.
- [ ] Verify a Hallowed Seer choice and the follow-up Ritual Portal.
- [x] The host spawned Sanguine Chalice and Ritual Helmet from the same reward marker, requested the door sequence and prepared the Mortal Portal for Helminth Hatchery.
- [ ] Confirm one Harvester pickup per player and that the door opened on both screens.
- [x] The party reached Terminal Lucidity and defeated Echo of Providence. The Mortal Portal returned them to Helminth Hatchery with four clears, matching the original Basilica roll.
- [x] No workshop shortcut spawn was logged in Hatchery after Providence. The Primordial Teleporter reached Commencement with five clears.
- [ ] Confirm visually that the workshop stayed closed after the teleporter boss.
- [ ] Confirm both players see “Return to the Mortal Plane or...” after the Harvester.

**Run 1** · The host accepted a remote connection and entered Siphoned Forest with zero clears. All Hallowed Path options were active. The host returned to the title screen on Stage 1 after the clench. No end-of-run report was written.

**Run 2** · After a restart, the party went from Titanic Plains through the Bazaar to Abandoned Aqueduct. The host placed the Shrine of Descent with the 150% Compulsion model. The run report recorded these pickups and no Hex pickups.

| Player | Pages collected | Peace Flowers collected | Pickup matching a Harvester drop |
|---|---:|---:|---|
| Artificer (host) | 8 | 3 | Sanguine Chalice |
| Railgunner (guest) | 6 | 1 | Ritual Helmet |

The totals match four deposits and one reward each. The report does not identify the donor of each flower or the source of individual pickups.

**Diagnostics**

- The same `ArgumentOutOfRangeException` seen in 0.14.0 recurred at `ReaperSpawnSecondPhase.OnEnter` (`IL_008E`). The host subsequently completed the encounter and spawned both rewards.
- During the Stage 2 trial, the host logged a `NullReferenceException` in `ClayBoss.DeathState.AttemptDeathBehavior`. Both exits were offered afterward and travel succeeded.
- The host repeatedly tried to show pickup notifications locally for the remote player. The run report counted 115 items collected by the guest. Neither source can establish whether every pickup displayed correctly.
- A zero-bounds display error for `HelpWake` preceded the first accepted flower. Leaving Basilica triggered an index error in `FadeEmptyChests.FadeObject.OnDestroy` during scene cleanup. The Bazaar and gong loaded successfully.

#### Online two-player playtest (0.14.0)

Three runs on December 27, 2026 in one host session on the Hallowed Path End-to-End profile. No debug skips. The host log records route decisions and meter changes. The game reports record stage visits and total pickups per player.

| Run | Stage 2 | The Wake on Quagmire | Result |
|---|---|---|---|
| 1 | Wetland Aspect | Fallback altar. Four deposits before the exit choice. | Lost at Soulbound Threshold. The host had saved Sky Meadow. |
| 2 | Wetland Aspect | Did not reach Stage 3. | Lost during the trial before either exit was ready. |
| 3 | Pretender’s Precipice | Existing altar. Four deposits after the exit choice. | Returned to Helminth Hatchery after Providence. Both players finished alive at the main ending (66m 44s). |

- [x] The host placed the Shrine of Descent and applied the 150% Compulsion model on all three runs.
- [x] Runs 1 and 3 offered ordinary teleporter destinations alongside Ritual Portals on Stages 2–4. Taking the portals led to Quagmire, Basilica and Threshold with two, three and four clears respectively.
- [x] All eight individual Peace Flower deposits advanced the host meter by 9.52–9.53 percentage points. At 105 seconds per event, that saved 40 seconds per visit.
- [x] Run 3 logged one pair of Harvester drops at a common origin (Stained Scimitar and Vile Censer), one door request and use of the portal to Terminal Lucidity.
- [x] The host retained Basilica’s original Helminth Hatchery roll through both bosses. Threshold, Terminal Lucidity and Hatchery each loaded with four clears.
- [x] The host logged no new workshop portal after Providence. The Primordial Teleporter led to Commencement with five clears. Both players visited every gameplay destination and damaged Mithrix. The game recorded the kill and the main ending.
- [x] Both players used N’Tormat and collected Pages in every run. Neither collected a Hex. In the winning run Huntress collected four Pages and a Vile Censer. Bandit collected six Pages, a Stained Scimitar and an Earthbound Vessel. The totals match one Harvester item apiece, though the report cannot identify individual pickup sources.
- [x] Both players saw the correct Shrine of Descent model and the same Wake progress.
- [x] Both Harvester phases appeared normal and the Providence door opened correctly for both players.
- [x] Neither player noticed issues with items, portals or visibility.
- [ ] Verify the exact Wake payout, Harvester pickup distribution, doorway collision for each player and absence of the workshop portal after Providence.

**Harvester phase transition.** Run 3 logged an `ArgumentOutOfRangeException` in `ReaperSpawnSecondPhase.OnEnter` at `IL_008E`. The installed game iterates from the last team member and increments the index. The Harvester rewards appeared in the trace and the party reached Providence. Neither player noticed a problem during the transition. Keep this as a diagnostic note unless a gameplay issue surfaces.

#### First playtest pass (0.13.0)

- [x] Installed files match the release package in Hallowed Path Test. The installed DLL passed 368 assembly checks and the test runner passed 373 route checks.
- [ ] From a fresh Stage 1, use `hp_stage2 quagmire`. Activate the shrine without Pages, check the book, Page and boss drops, then take the Ritual Portal. Complete The Wake on Quagmire and take the regular teleporter to an ordinary Stage 4. Confirm the branch ends.
- [ ] Return to the title screen without restarting the game. Use `hp_stage2 caverns` in a new run and verify the shrine model persists. Take the Ritual Portal, skip The Wake, continue to Basilica and use its regular teleporter to reach Stage 5.
- [ ] During both runs, check for Pages from Reliquaries, no Ritual Gongs outside the Bazaar or Lesser Catastrophes, and no Ancient Sepulchers on ordinary stages. Record observations separately from logged destinations and clear counts.

#### Full acceptance matrix

| Test | Expected result |
|---|---|
| DLC off, then DLC on with shrine ignored | No route override. Ordinary destinations remain usable. |
| No Pages on Stage 2 | Shrine and trial work. No Page is required to enter. |
| Complete trial, then use normal teleporter | Normal Stage 3 and Stage 4. Keep the Page and trial loot. No extra charge, duplicate rewards or forced Hallowed events. |
| Complete trial, then use Blue Portal | Gong preserves the Stage 3 roll. The regular Bazaar exit stays available. |
| Ritual Portal fails to spawn | Normal teleporter remains usable after the trial. |
| Two players choose different exits at nearly the same time | The server accepts a single exit. Everyone reaches the same Stage 3 with one stage increment. |
| Regular teleporter on Quagmire or Caverns | Ordinary Stage 4 with no Hallowed continuation |
| Regular teleporter on Basilica | Standard Stage 5 without either boss |
| Force Quagmire and take Mortal Portal | Basilica → Threshold → Stage 5 |
| Force Caverns and take Mortal Portal | Basilica → Threshold → Stage 5 |
| Force Quagmire and defeat Providence | Basilica → Threshold → Terminal Lucidity → Stage 5 |
| Force Caverns and defeat Providence | Same progression, exactly one reward sequence |
| Harvester defeated without Pages | Both exits accessible. Acolyte can still be revived. |
| Blue Portal during the branch | Use the gong to resume at the next step, or leave normally. No extra clear. |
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
| `BossDeath.onProvidenceDefeatedServer` | The server event records the kill. The replicated BossDeath state checks the local survivor challenge on each peer. |

## After the route works

Before public release, playtest Hex removal and finish item and event isolation. Playtest The Wake on both Stage 3 maps and verify the reward totals. Keep Lurid Basilica’s existing rewards for Phase 1. Its Scavenger already provides a red item. Keep the optional Mimic changes in a separate task. Leave new cinematics for a future release.

**Stop condition** — All four branch and boss combinations reach a correct Stage 5. Ordinary progression works both when ignoring the shrine and when finishing its trial and taking the normal teleporter. Moon and loop choices remain intact. Record traces for each route before changing the loot economy.
