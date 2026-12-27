# Hallowed Path

**0.2.0 · Boss exits playtest**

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

## Testing

Use an isolated BepInExPack profile with Hallowed Concepts enabled in
standard-order Classic or Eclipse. For co-op testing, use matching builds
on all peers. Read the host's `BepInEx/LogOutput.log` for route events.
Set `BossExits` or `TraceProgression` in
`BepInEx/config/com.icejaw.hallowedpath.cfg` and restart to change routing
or logging independently. Both settings default to enabled.
