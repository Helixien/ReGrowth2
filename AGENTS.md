# ReGrowth 2

## Questions and permission to act

- When the user asks a question, answer it directly and stop. Wait for an explicit request before making changes.
- Questions about why something was done, whether it was necessary, what is possible, or how you would fix it call for an explanation. Criticism, frustration, and disagreement do not authorize a fix or rollback.
- Use read-only inspection when needed to answer accurately. Do not edit files, revert changes, build the mod, or launch the game in response to a question alone.
- For requests to audit, check, or investigate, limit work to read-only inspection, isolated tests, and reporting findings. Only apply fixes or make changes if the user explicitly requests them.
- If the user asks a question and also explicitly requests work, answer the question first and carry out only the requested work.
- If it is unclear whether the user wants an explanation or an action, answer what you can and ask before acting.

## In-game tests && Isolate the game

- Copy RimWorld and its Data folder into a disposable directory outside Steam and the repository. Exclude the installed Mods folder. Put a copy of ReGrowth 2 and the required mods in the copy's Mods folder. Verify the staged DLL hash matches the build under test. For 1.7, `loadFolders.xml` loads `1.6/Assemblies/ReGrowthCore.dll`.
- Give each case a fresh save-data folder with its own `Config/ModsConfig.xml`, preferences and saves. Leave the player's installation, profile and campaigns untouched.
- Load Harmony, Core, the relevant DLCs, dependencies, ReGrowth 2 and the test harness last. For Chapter 1 compatibility, run once with Vanilla Expanded Framework and Vanilla Gravship Expanded - Chapter 1, then again without both. Exclude Directly Abandon Settlement from these controls.

### Run and verify

1. Create a temporary test mod in the disposable copy. Compile it against that game's assemblies and Harmony. Keep its source and DLL out of ReGrowth 2. The previous harness used a custom `-SiteTest` flag, hooked `Game.InitNewGame` and `Game.LoadGame`, then paused and ran assertions via `LongEventHandler.ExecuteWhenFinished`.
2. Launch the copied executable from its own directory. Use an absolute scratch path for `-savedatafolder`. The previous new-game command used these arguments.

   ```text
   -Headless -quicktest -SiteTest -NoCrashDialog -NoFileLog -NoAudio -Verbose -savedatafolder=C:/Temp/ReGrowthTest/Case01
   ```

3. Capture stdout and stderr. Require an explicit completion line from the harness, check individual assertions and inspect logs for exceptions, XML errors and unresolved references. Treat timeouts or early exits as inconclusive. Stop only the process started for this test.
4. For save checks, save while paused before and after the action. Compare the XML for expected changes, preserved IDs and unexpected persistent data. Copy the result into a fresh profile as `Saves/autostart.rws`, enable dev mode in that profile and restart with the same mods and harness flags, omitting `-quicktest`. Confirm the load callback ran and recheck world state. Keep a short results log before cleaning up the test directory.

### What the checks covered

- The harness invoked gizmo and confirmation callbacks directly and checked icon texture and color. Use a graphical run for screenshots, layout or pointer interaction, and enable audio for sound checks.
- Gravship tests generated real maps from a simulated ship footprint. After initialization and the relay signal, the harness cleared the simulated landing preview and invoked Chapter 1's Keep and Discard actions. It compared these with `GravshipUtility.AbandonMap` and manual abandonment. Count marker and crater creation calls as well as surviving objects to distinguish prevention from later cleanup. Flights and animations were skipped.
