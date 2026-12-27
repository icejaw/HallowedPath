# Hallowed Path

This is a private development build for testing the Hallowed Concepts route.
Version 0.1.0 records the game's existing progression. All stages, bosses, loot
and portals retain their original behavior.

## Collect a baseline

Install in a separate r2modman profile with BepInEx. Start a solo or hosted
run. Look for HallowedPath in the profile's `BepInEx/LogOutput.log`. Each
exit logs its candidate destination. The next stage entry shows where the
team actually arrived.

Change `TraceProgression` in `BepInEx/config/com.icejaw.hallowedpath.cfg`
and restart the game to turn logging off.
