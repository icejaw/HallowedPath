# Hallowed Path

A BepInEx mod project for an optional Hallowed Concepts route in Risk of Rain 2.

**0.3.0 · Boss exits test build.** Reach Soulbound Threshold through the
existing Stage 4 Shrine of Descent. Defeating the Anima Harvester triggers
the native door sequence. Leave immediately or defeat Echo of Providence
and use the Mortal Portal there. Both routes lead to the Stage 5 scene
the run selected on Stage 4. Moon and loop choices stay on Stage 5.

The new Stage 2 entrance and Hallowed Stage 3/4 rotation are still planned.
The existing shrine placement and Page requirements for entering the
Threshold remain in effect. Earlier visits, unrelated visits to Terminal
Lucidity, nonstandard stage order and unsupported game modes retain their
usual behavior. The plugin supports Classic and Eclipse with DLC4 enabled.

See [the Phase 1 plan](docs/PHASE-1.md) for the full planned route.

## Build locally

Use the .NET 11 SDK for the solution, Python 3 for packaging, and a local
DLC4-era game installation. The plugin targets .NET Standard 2.1. It reads
the installed game's assemblies directly to avoid older DLC3 reference packages.
The checker runs separately on .NET 11.

The default game directory is the standard Linux Steam location under
`~/.local/share/Steam/steamapps/common`. For a different install, set
`ROR2_MANAGED_DIR` to the directory containing `RoR2.dll` before restoring.

```sh
dotnet restore HallowedPath.sln --locked-mode -m:1
python3 scripts/package.py
```

The packaging command builds Release, runs the assembly checks and writes
`dist/HallowedPath-0.3.0.zip`. It does not install or publish the mod.
To run verification alone after restore, use

```sh
dotnet msbuild tests/HallowedPath.Tests -t:Verify -p:Configuration=Release -m:1
```

The checker validates the plugin metadata, event subscriptions and planned
Phase 1 targets against the local game. A mismatch after a game update calls
for inspecting the changed API or IL. These checks cannot verify in-game
behavior.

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

On arrival, look for `scene=champrush cleared=4` and `Boss route=Harvester`
in the host log. Continue at step 2 below. Use step 1 separately to test
the Ritual Portal and the game's own Stage 5 selection.

## Boss exits playtest

Use an isolated r2modman profile with BepInExPack. Import the local ZIP,
start a solo or hosted run and look for `HallowedPath 0.3.0 loaded` with
`Boss exits=True` in `BepInEx/LogOutput.log`. Use the same version on
all peers during multiplayer testing.

1. Start a normal-order run with Hallowed Concepts. Collect enough Pages
   before Stage 4 for the vanilla shrine to spawn. Save the trial for Stage 4.
   Use the shrine, finish the overcharge and take the Ritual Portal.
2. Look for `Boss route=Harvester` and record the saved return scene.
   Defeat both Harvester phases without using Reincarnation. Check that
   the door opens once, the portal becomes interactive, the Mortal Portal
   is present and the Fallen Acolyte can still be revived.
3. Test the Mortal Portal directly. In a second run, take the doorway,
   defeat Providence and claim Echoing Essence. Check for a Mortal Portal
   in place of the final teleporter. Check the log against each run's own
   saved return scene. Expect four stage clears on entering Stage 5 in loop one.
4. Check the ordinary Primordial Teleporter on Stage 5. Repeat with Seekers
   of the Storm disabled, in Eclipse, after looping, and with a second player.
5. Check an earlier Threshold visit and a direct Reincarnation visit to
   Terminal Lucidity for unchanged behavior. Restart the run to check cleanup.

The host reads `BepInEx/config/com.icejaw.hallowedpath.cfg` on startup.
Set `Progression.BossExits` to false for a vanilla control run.
`Diagnostics.TraceProgression` controls logging independently.

## Implementation

- `BossRoute` keeps the original eligible Sky Meadow or Helminth Hatchery
  destination per run. Other scene pools are left to the game's routing.
- A server event after the Harvester's ritual starts the orb and door.
  Normal ritual completion and the Fallen Acolyte remain under game control.
- A HarmonyX prefix changes the exit spawn card on the final Providence
  state instance only. The original reward, victory and cleanup code runs.
  An Addressables handle retains the Mortal Portal card across the scene change.
- The host configures spawned Mortal Portals before exit preloading. Gameplay
  changes stay off if the Providence hook fails. A missing return portal
  asset preserves the original Providence exit.

## Project layout

- `src/HallowedPath` contains the plugin, route logic and host diagnostics.
- `tests/HallowedPath.Tests` tests route transitions and inspects the compiled assemblies.
- `thunderstore` holds local package metadata and the original icon. Regenerate
  the PNG with `rsvg-convert thunderstore/icon.svg -o thunderstore/icon.png`.
- `docs/PHASE-1.md` tracks the planned implementation and in-game tests.
