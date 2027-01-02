# Hallowed Path

> **In testing · 0.15.14** — This pre-release may contain bugs. Use a separate profile and [report issues on GitHub](https://github.com/icejaw/HallowedPath/issues) with your mod list and steps to reproduce.

**0.15.14 · Deeper gong strikes and shotgun feedback**

Start a normal-order Classic or Eclipse run with Hallowed Concepts enabled.
On Stage 2, activate the Shrine of Descent before starting the teleporter.
No Pages are required. With key items enabled, look for a Page pickup per
eligible player and N'Tormat for anyone who needs it. Finish the Soul-binding
Trial and defeat the extra boss.

At each step the **teleporter** continues the regular run. Take the
**Ritual Portal** to continue the Hallowed path.

| After charging | Teleporter | Ritual Portal |
|---|---|---|
| Stage 2 with trial | Ordinary Stage 3 | Tenebrous Quagmire or Damp Caverns (50/50) |
| Either Hallowed Stage 3 | Ordinary Stage 4 | Lurid Basilica |
| Lurid Basilica | Sky Meadow or Helminth Hatchery | Soulbound Threshold |

The shrine can be activated once per run. Ignoring it leaves the normal
teleporter event intact. You keep your rewards whichever exit you take.
A Blue Portal lets you visit the Bazaar and choose whether to continue.

Defeat the Anima Harvester to open the door to Echo of Providence.
The Mortal Portal before or after Providence leads to the same Stage 5
that the Basilica teleporter offered. The objective reads “Return to the
Mortal Plane or...” regardless of which Pages the team has. No sacrifice
is required. The Primordial Teleporter still offers the moon or a loop.

## Bazaar Between Time

Ring the Ritual Gong to open an optional Ritual Portal. The regular exit
remains available. The gong works after ordinary and Hallowed stages alike,
even if you skipped the Shrine of Descent. It grants no trial rewards.

| Last stage cleared this loop | Ritual Portal |
|---|---|
| Stage 2 | Tenebrous Quagmire or Damp Caverns (50/50). If the trial already offered a branch, the gong keeps it. |
| Stage 3 | Lurid Basilica |
| Stage 4 | Soulbound Threshold. The Mortal Portal returns to the original Stage 5. |

Seers can also offer Quagmire, Caverns or Basilica at their normal stage
number. Taking the Bazaar exit to one of these stages lets you follow the
path from there. Ordinary teleporter rolls still exclude those stages.

Defeating **either** the Anima Harvester or Providence retires the gong for
the rest of the run, including later loops. Seers can still offer those
stages, but visiting one no longer opens a route to the bosses. With
`StageTwoTrial` enabled, gongs are absent everywhere else. On Bazaar visits
without a gong, the platform and both braziers are absent too.
Hit the gong with a strong attack or press Interact to open the portal.
The deep gong rings once for the party. Light hits give a quick metallic tap with
a 0.88-second ring. Strong hits after activation give a deeper 1.65-second ring.
The first impact plays immediately. The gong ignores further impact sounds
for 150 ms so a shotgun blast produces a single sound. The portal can
still open and play its full ring during that interval.

## The Wake and Concept Reliquaries

With `StageTwoTrial` enabled, The Wake appears only on Hallowed Concepts
stages. Tenebrous Quagmire and Damp Caverns each guarantee it on Stage 3.
Other Hallowed Concepts stages keep their normal spawn rules.
Start the event at the Ancient Sepulcher or skip it. Both stage exits
remain available after the teleporter event.

Each Peace Flower deposited at a Soul Conduit advances The Wake by
**10 seconds** at the current charge rate. The normal heal and damage
still apply. The host advances the shared meter once per deposit. The
game handles the final tick and rewards. Picking flowers up gives no
progress. This bonus follows `StageTwoTrial`.

Collecting Pages no longer triggers Lesser Catastrophes on any stage
with `StageTwoTrial` enabled. The Shrine of Descent still starts the
Soul-binding Trial and summons the extra boss.

With `StageTwoTrial` enabled, eligible non-Hallowed stages can have **at
most one Concept Reliquary**. Its selection weight is 0.25. The director
can still roll a stage with none. Hallowed Concepts stages keep their
normal weights and limits. Loose Pages and Shrine of Descent rewards
are unchanged.

## Boss shortcuts

Reincarnation no longer drops and its dedicated cauldrons are hidden.
Two optional Ritual Portals now open
without a Page or sacrifice. The regular exits stay available.
Both shortcuts and the Harvester door open without chat announcements.

| Location | When to look | Destination and exit |
|---|---|---|
| Helminth Hatchery, in front of the workbench in Providence's workshop | Defeat the teleporter boss | Terminal Lucidity. Defeat Providence to use the original final teleporter. |
| Solus Web, beside the Logbook | 14 seconds after the Solus Heart exit opens | Soulbound Threshold. The Mortal Portal returns to the ordinary Solus destination, including after the optional Providence fight. |

Defeating Providence disables the workshop portal for the rest of that run.
Defeating the Anima Harvester does the same for the Logbook portal.
Each defeat counts independently across loops. A fresh run restores both.

## Shrine of Descent

Look for the bound stone and arms of the former Shrine of Compulsion at
150% size, with the Descent symbol overhead. Aim at the shrine to see the
normal interaction highlight. The interaction distance stays the same.

With `StageTwoTrial` enabled, both regular and rare Shrines of Compulsion
are retired throughout the run. Their challenges no longer offer Pages.
The Stage 2 trial, free Page pickups and other existing Page sources remain.

## Hex removal

With `RemoveHexes` enabled (the default), Hexes are disabled throughout
the run, even if you skip the shrine. The Hallowed Shrines that spend
Hexes no longer appear after teleporters or the Harvester. The Shrine of
Descent and free Pages remain.

After the final Anima Harvester phase, collect **one random Hallowed
item per participating player** where the upgraded Hallowed Shrine used
to appear. These are shared ground pickups. Each item rolls independently,
so duplicates are possible. You can collect them before taking either exit.

- Dark Alchemy treats a Hallowed item like a yellow item and produces
  two copies of a random green.
- A free Concept Reliquary rolls a random Page from the run's available
  pool. If N'Tormat is disabled or the pool is empty, the director skips
  the Reliquary. The normal opening sequence and drop count are unchanged.
- For MUL-T, Mercenary, Loader, Railgunner, Void Fiend and False Son,
  defeat Echo of Providence as the corresponding survivor to earn the
  former ten-Hex skin. You can leave through the Mortal Portal afterward.
  The challenge, Reliquary and Peace Flower text changes are English only.

## Host test commands

Start a fresh solo or hosted Classic or Eclipse run with normal stage order,
Hallowed Concepts and `BossExits` enabled. Wait for everyone to spawn on
Stage 1. Before activating the teleporter, open the console with **Left Ctrl +
Left Alt + backtick** and enter one command as host.

### Test the Bazaar gong

With `StageTwoTrial` enabled, enter `hp_bazaar` to visit the Bazaar Between
Time with two stage clears. The command leaves gear, level and time alone.
Try a weak hit first, then a strong attack. Listen for a light tap,
then one full ring without an extra impact. Alternate weak and strong hits
after activation and try rapid fire. Fire a shotgun at close range and
check that both players hear just one impact per blast. On another visit,
try Interact for the same single activation ring.
The regular exit and Seers offer Stage 3 as usual. The Ritual Portal
leads to Quagmire or Caverns.

### Skip to Stage 2

With `StageTwoTrial` enabled, enter `hp_stage2` to travel to the Stage 2
map already chosen by the teleporter. The game counts one stage clear
and places the Shrine of Descent as usual. This command grants no gear
or Pages and makes no changes to your level or timer.

Look for the enlarged bound stone, the Descent symbol and the standard
interaction highlight. Activate the shrine to test its rewards and trial.

### Test either Stage 3 branch

Use one command per fresh run with `StageTwoTrial` enabled.

| Command | Where you arrive | What to test |
|---|---|---|
| `hp_stage3 quagmire` | Tenebrous Quagmire | The Wake and both exits |
| `hp_stage3 caverns` | Damp Caverns | The Wake and both exits |
| `hp_stage2 quagmire` | Ordinary Stage 2 | The trial's Ritual Portal goes to Quagmire |
| `hp_stage2 caverns` | Ordinary Stage 2 | The trial's Ritual Portal goes to Caverns |

The direct Stage 3 skip sets the clock to 12 minutes and the team to
level 10. Each connected player receives 17 white items and five greens.
It skips the shrine and grants no Page or book. After charging the
teleporter, take the normal exit to Stage 4 or the Ritual Portal to Lurid
Basilica. The Stage 2 commands leave the shrine optional and give no
gear. Plain `hp_stage2` keeps the normal 50/50 roll.

### Test the workshop and Logbook portals

Enable `BossShortcuts` and use one command on a fresh Stage 1. Both commands
give everyone the same level 16 build as `hp_threshold` and set the clock to
25 minutes. The fights and portal triggers play out normally.

| Command | Where to test |
|---|---|
| `hp_hatchery` | Defeat the Helminth Hatchery teleporter boss and check the workbench in Providence's workshop. Requires Seekers of the Storm. |
| `hp_solus` or `hp_solus meadow` | Fight Solus Heart in Neural Sanctum. Look beside the Logbook 14 seconds after the normal exit opens. The return destination is Sky Meadow. Requires Alloyed Collective. |
| `hp_solus hatchery` | Same Solus Heart fight, with Helminth Hatchery as the return destination. Requires both expansions. |

To check both portals in one run, use `hp_solus hatchery`. Take the Logbook
portal, defeat the Harvester and use the Mortal Portal before fighting
Providence. Then defeat the Hatchery teleporter boss and check the workshop.
Fighting and defeating Providence first should keep the workshop portal closed.

### Skip to Soulbound Threshold

| Command | Stage 5 return from either boss |
| --- | --- |
| `hp_threshold` or `hp_threshold meadow` | Sky Meadow |
| `hp_threshold hatchery` | Helminth Hatchery (requires Seekers of the Storm) |

The host sets the timer to 25 minutes and the player team to level 16.
Each connected player gets 35 white items (including 12 Crowbars),
10 greens and an Alien Head.
The build includes movement, a Hopoo Feather, healing, missiles and both
bands. It preserves existing items and equipment. Use a fresh run for each
test. The command skips shrine entry and leaves both boss fights intact.

## Installation and testing

Install **HallowedPath** with r2modman or Thunderstore Mod Manager, accept the dependencies and launch the game modded.

Use an isolated BepInExPack profile with Hallowed Concepts enabled in
standard-order Classic or Eclipse. For co-op testing, use matching builds
on all peers. Read the host's `BepInEx/LogOutput.log` for route events.
Change `BepInEx/config/com.icejaw.hallowedpath.cfg` and restart to apply.
`StageTwoTrial` controls the shrine changes, the Bazaar gong, trial portals, stage pools,
Lesser Catastrophes, The Wake and Concept Reliquary placement.
Set `BossShortcuts` to false to restore Reincarnation and disable both shortcuts.
Set `RemoveHexes` to false to restore vanilla Hexes and challenges. `BossExits`
is the master progression switch. `TraceProgression` controls host logging.
All settings default to enabled. Use matching settings on all peers.
