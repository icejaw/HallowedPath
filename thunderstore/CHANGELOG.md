# 0.15.14

- Strong hits on the active Bazaar gong have a deeper bronze ring. The light hit and full activation ring are unchanged.
- The gong plays the first impact immediately and suppresses further impact sounds for 150 ms, so simultaneous shotgun pellets no longer stack. The cooldown never blocks activation.

# 0.15.13

- Light and heavy hits on the Bazaar gong now have a sharper strike and a brighter bronze ring. Both clips keep their previous lengths and still play on every hit. The full portal activation sound is unchanged.

# 0.15.12

- Both Bazaar gong hits have a clearer initial strike and ring out longer. Light hits last 0.88 seconds and strong hits after activation last 1.65 seconds. Rapid hits still have no cooldown. The portal activation sound is unchanged.

# 0.15.11

- Light hits on the Bazaar gong now make a short metallic clink. Strong hits after activation play a shorter gong tone. Both sounds play on every hit with no cooldown.
- The full ring still plays once when the portal opens. The damage threshold is unchanged. Use the same version on all players for co-op sound.

# 0.15.10

- Added a soft stereo swell to the Bazaar gong’s ring. The initial strike, 5 dB boost and vanilla hit threshold are unchanged.

# 0.15.9

- Raised the Bazaar gong’s activation sound by 5 dB. Weak hits and hits after activation keep their original volume.

# 0.15.8

- Weak hits and hits after the Bazaar portal opens use the original impact sounds. The deep gong still rings once when the portal opens.

# 0.15.7

- Restored the vanilla damage threshold for the Bazaar gong. The revised sound still plays once per activation.

# 0.15.6

- Lowered the Bazaar gong’s damage threshold so basic attacks can open the Ritual Portal. Interact still works, and the gong still rings once per visit.

# 0.15.5

- The Bazaar gong has a deeper tone and a clearer initial strike. It rings for 5.94 seconds, matching the shrine sound. Further hits stay silent for the rest of the visit.

# 0.15.4

- Added `hp_bazaar` for testing the gong. Run it as host on a fresh Stage 1 to visit the Bazaar with two clears and the usual Stage 3 exits.

# 0.15.3

- The Bazaar gong now rings once when it opens the Ritual Portal. Rapid hits and simultaneous attacks no longer stack metal clinks or restart the sound. The gong uses the game’s sound effects volume.

# 0.15.2

- With `StageTwoTrial` enabled, eligible non-Hallowed stages use a Concept Reliquary weight of 0.25 and allow at most one per stage. Hallowed stages keep their normal weights and limits. Loose Pages and Shrine of Descent rewards are unchanged.
- Progression tracing now logs each successful Concept Reliquary placement on the host.

# 0.15.1

- Hide the Bazaar platform, both braziers and their collision when the Ritual Gong is unavailable. The platform stays in place after the gong rings so the party can use the portal.

# 0.15.0

- The Ritual Gong returns in the Bazaar Between Time after Stage 2, 3 or 4. Ring it to start or resume the Hallowed path without losing the regular exit. The Bazaar preserves the trial’s branch and the Stage 5 roll.
- Seers can offer Tenebrous Quagmire, Damp Caverns and Lurid Basilica again. Ordinary teleporter rolls still exclude those stages.
- Defeating either the Anima Harvester or Providence retires the gong for the run. Seer visits remain available without a follow-up boss route.

# 0.14.1

- Defeating the Anima Harvester now always shows the localized “Return to the Mortal Plane or...” objective with `BossExits` enabled. The team's Pages have no effect on the objective or the portal destination.
- Removed the workaround that counted Reincarnation as collected.

# 0.14.0

- Depositing a Peace Flower at a Soul Conduit advances The Wake by 10 seconds per accepted flower with `StageTwoTrial` enabled. Healing and damage are unchanged.
- Updated the English Peace Flower descriptions and added donation progress to the host trace.

# 0.13.0

- Restricted The Wake to Hallowed Concepts stages. Tenebrous Quagmire and Damp Caverns still guarantee one Ancient Sepulcher on Stage 3.
- Removed Lesser Catastrophes throughout the run. The Shrine of Descent still offers the Soul-binding Trial and extra boss.
- Both changes follow the existing `StageTwoTrial` setting.

# 0.12.0

- Removed Ritual Gongs and their bases from all stages, including the Bazaar Between Time, with `StageTwoTrial` enabled.

# 0.11.0

- Concept Reliquaries now drop random N'Tormat Pages with Hex removal enabled. The director skips them if the book is disabled or the Page pool is empty.
- Restored Concept Reliquaries to eligible ordinary stages at one third of their normal selection weight. Hallowed stages retain their full weight. Existing loose Page pickups are unchanged.
- Updated the English Reliquary description.

# 0.10.1

- Removed the custom teleporter instructions. Stage 2 keeps the game's own Ritual Portal announcement, and Stages 3 and 4 now use the same localized message. Portal failures are logged without a chat prompt.

# 0.10.0

- Guaranteed The Wake on Tenebrous Quagmire and Damp Caverns on Stage 3. Starting the event remains optional.
- Restricted Concept Reliquaries to Hallowed Concepts stages. The ordinary free Page pickups are unchanged.
- Added `hp_stage3 quagmire` and `hp_stage3 caverns` for direct testing with a level 10 build. Use `hp_stage2 quagmire` or `hp_stage2 caverns` to choose the trial portal destination and play through the shrine.

# 0.9.3

- Removed the chat announcements for the Ritual Portal in Providence's workshop and the door after the Anima Harvester fight.

# 0.9.2

- The Ritual Portal beside the Logbook now opens 14 seconds after the ordinary Solus Heart exit and no longer announces itself in chat.

# 0.9.1

- Added `hp_hatchery` and `hp_solus [meadow|hatchery]` for testing both optional portals from a fresh Stage 1. Each uses the same build as `hp_threshold`.
- Use `hp_solus hatchery` to test the Logbook and workshop portals in one run.

# 0.9.0

- Replaced Reincarnation with optional Ritual Portals in Providence's workshop after the Hatchery teleporter boss and beside the Logbook after Solus Heart. The original exits stay open.
- Defeating Providence closes off future workshop shortcuts. Defeating the Anima Harvester closes off future Logbook shortcuts. Both checks last through loops and reset on a new run.
- Removed Reincarnation from Page rewards, dedicated shops and book completion. Disable `BossShortcuts` to restore the Page and remove both portals.
- Kept the enlarged Shrine of Descent model loaded across runs and reapplied it when the shrine is enabled.

# 0.8.1

- Added 10 Crowbars to `hp_threshold`. Each player now receives 12 Crowbars with the test build.

# 0.8.0

- Fixed the missing reward after the Anima Harvester fight. With Hex removal enabled, one random Hallowed item drops per participating player at the former upgraded Hallowed Shrine location.
- Each pickup rolls independently and can be collected by anyone before taking either exit.

# 0.7.0

- Added the host command `hp_stage2` to test the Shrine of Descent on the Stage 2 map already selected by the game.
- Use it from a fresh Stage 1 before starting the teleporter. The command preserves the run's normal shrine placement, inventory, timer and team level.

# 0.6.0

- The Stage 2 Shrine of Descent now uses the Shrine of Compulsion model at 150% size. Its original symbol sits higher, and both the stone and arms use the standard interaction highlight.
- Retired regular and rare Shrines of Compulsion throughout supported runs. Other Page sources are unchanged.
- Both changes follow the StageTwoTrial setting. The mod uses the installed game's visuals at runtime.

# 0.5.0

- Removed Hexes from supported runs, including the Anima Harvester's second phase. The Hallowed Shrine and Hex cleanup wave are disabled. The Shrine of Descent remains available.
- Kept Hallowed drops and free Pages. Dark Alchemy converts Hallowed items into two copies of a green item.
- Replaced the free Concept Reliquary's Hex roll with a green item, falling back to white if needed.
- Changed the six ten-Hex skin challenges to defeating Echo of Providence as the matching survivor. Updated English descriptions.
- Added the RemoveHexes setting. Disable it and restart to restore vanilla Hex behavior.

# 0.4.0

- Moved the Shrine of Descent to Stage 2 and removed its Page prerequisite.
- Kept the regular teleporter usable after the trial. Only the Ritual Portal continues the path at each of stages 2, 3 and 4.
- Added a seeded choice between Tenebrous Quagmire and Damp Caverns. Both lead to Lurid Basilica, then Soulbound Threshold.
- Removed the three Hallowed stages from ordinary rolls and Bazaar Seer offers. Added the StageTwoTrial setting.

# 0.3.0

- Added the host console command `hp_threshold` for testing the Harvester door and both Stage 5 exits from a fresh run.
- Use `hp_threshold hatchery` to test the Helminth Hatchery return. Sky Meadow is the default.

# 0.2.0

- After four stage clears in the current loop, the Harvester opens the Veil of Memory automatically.
- The Mortal Portal and the portal after Providence lead to the same Stage 5 destination.
- Added the BossExits config switch. Progression logging can be disabled independently.

# 0.1.0

- Added host diagnostics for run boundaries, stages, exit choices, overcharge and the two Hallowed boss encounters.
- Established a baseline for the optional Hallowed route. No gameplay changes.
