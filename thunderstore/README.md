# Hallowed Path

**0.3.0 · Boss exits playtest**

Use the Shrine of Descent on **Stage 4** and take the Ritual Portal. Defeat
the Anima Harvester and watch for the door to open. You can leave by the
Mortal Portal or fight Echo of Providence. After Providence, collect your
reward and take the Mortal Portal to the same Stage 5 destination.

Sky Meadow or Helminth Hatchery retains the normal moon and loop choice.
The door needs no sacrifice, complete book or Reincarnation.

## Scope

This build uses the existing entrance. Collect enough Pages before Stage 4
to spawn the shrine. The new Stage 2 entry and the revised stage rotation
are planned for later. Earlier trips to the Threshold and direct visits to
Providence keep their original behavior.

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
Set `BossExits` or `TraceProgression` in
`BepInEx/config/com.icejaw.hallowedpath.cfg` and restart to change routing
or logging independently. Both settings default to enabled.
