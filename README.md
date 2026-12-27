# Hallowed Path

A BepInEx mod project for an optional Hallowed Concepts route in Risk of Rain 2.

**0.1.0 · Diagnostic build.** The plugin logs a baseline for the existing game.
It does not change gameplay. The first planned change is to preserve the exit
to Stage 5 while opening Providence's door after the Anima Harvester dies.

See [the Phase 1 plan](docs/PHASE-1.md) for the intended route, inspection
notes and playtest checklist. The Stage 2 design keeps the normal teleporter
usable after the trial. Only entering the Ritual Portal opts into the path.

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
`dist/HallowedPath-0.1.0.zip`. It does not install or publish the mod.
To run verification alone after restore, use

```sh
dotnet msbuild tests/HallowedPath.Tests -t:Verify -p:Configuration=Release -m:1
```

The checker validates the plugin metadata, event subscriptions and planned
Phase 1 targets against the local game. A mismatch after a game update calls
for inspecting the changed API or IL. These checks cannot verify in-game
behavior.

## Baseline playtest

1. Import the ZIP into an isolated r2modman profile with BepInExPack.
2. Start a solo run. Check the profile's `BepInEx/LogOutput.log` for
   `HallowedPath 0.1.0 loaded` and the run seed, DLC4 flag, stage and loop.
3. Take an ordinary exit. Compare the exit candidate to the next stage
   entered. Other portals can change the destination.
4. With the expansion enabled, record the Soul-binding Trial, Harvester and
   Providence in a separate run. Confirm each encounter logs once on the host.
5. Restart a run and check for duplicate messages. Switch off
   `Diagnostics.TraceProgression` in `BepInEx/config/com.icejaw.hallowedpath.cfg`
   and restart to confirm only the startup message remains.

## Project layout

- `src/HallowedPath` contains the plugin and host diagnostics.
- `tests/HallowedPath.Tests` inspects compiled assemblies using Mono.Cecil.
- `thunderstore` holds local package metadata and the original icon. Regenerate
  the PNG with `rsvg-convert thunderstore/icon.svg -o thunderstore/icon.png`.
- `docs/PHASE-1.md` tracks the planned implementation and in-game tests.
