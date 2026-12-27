# Hallowed Path

**0.4.0 · Optional Ritual Portals**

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
teleporter event intact. Leaving through another exit keeps your rewards
and ends the branch. The later Ritual Portals require no further trials.

Defeat the Anima Harvester to open the door to Echo of Providence.
The Mortal Portal before or after Providence leads to the same Stage 5
that the Basilica teleporter offered. No sacrifice or complete book is
required. The Primordial Teleporter still offers the moon or a loop.

## Skip to Soulbound Threshold

Start a fresh solo or hosted Classic or Eclipse run with normal stage order,
Hallowed Concepts and `BossExits` enabled. Wait for everyone to spawn on
Stage 1. Before activating the teleporter, open the console with **Left Ctrl +
Left Alt + backtick** and enter one command as host.

| Command | Stage 5 return from either boss |
| --- | --- |
| `hp_threshold` or `hp_threshold meadow` | Sky Meadow |
| `hp_threshold hatchery` | Helminth Hatchery (requires Seekers of the Storm) |

The host sets the timer to 25 minutes and the player team to level 16.
Each connected player gets 25 white items, 10 greens and an Alien Head.
The build includes movement, a Hopoo Feather, healing, missiles and both
bands. It preserves existing items and equipment. Use a fresh run for each
test. The command skips shrine entry and leaves both boss fights intact.

## Testing

Use an isolated BepInExPack profile with Hallowed Concepts enabled in
standard-order Classic or Eclipse. For co-op testing, use matching builds
on all peers. Read the host's `BepInEx/LogOutput.log` for route events.
Change `BepInEx/config/com.icejaw.hallowedpath.cfg` and restart to apply.
`StageTwoTrial` controls the shrine, portals and stage pools. `BossExits`
is the master progression switch. `TraceProgression` controls host logging.
All three default to enabled. Use matching settings on all peers.
