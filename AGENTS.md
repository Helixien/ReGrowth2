# ReGrowth 2

## Questions and permission to act

- When the user asks a question, answer it directly and stop. Wait for an explicit request before making changes.
- Questions about why something was done, whether it was necessary, what is possible, or how you would fix it call for an explanation. Criticism, frustration, and disagreement do not authorize a fix or rollback.
- Use read-only inspection when needed to answer accurately. Do not edit files, revert changes, build the mod, or launch the game in response to a question alone.
- For requests to audit, check, or investigate, limit work to read-only inspection, isolated tests, and reporting findings. Only apply fixes or make changes if the user explicitly requests them.
- If the user asks a question and also explicitly requests work, answer the question first and carry out only the requested work.
- If it is unclear whether the user wants an explanation or an action, answer what you can and ask before acting.

## In-game tests && Isolate the game

**Always run every in-game test headlessly.** Pass `-Headless` on every launch, including new games, compatibility checks, reloads and retries. Never fall back to a graphical session. If headless mode is unavailable or cannot verify a particular behavior, report that limitation and leave the affected check unverified.

- Define the action to test, the expected result and what should stay unchanged. Choose the smallest setup that exercises the real behavior.
- Copy RimWorld and its `Data` folder into a disposable directory outside Steam and the repository. Exclude the installed `Mods` folder. Stage the build under test and only the mods needed for the case. Check `loadFolders.xml` for the target game version and verify that the staged DLL hash matches the intended build.
- Give each case a fresh profile with its own `Config/ModsConfig.xml`, preferences and saves. Use copies of any required saves. Leave the player's installation, settings and campaigns untouched.
- For compatibility checks, run a baseline and repeat with the optional mod and its dependencies enabled. Keep the starting conditions and other settings consistent. Verify the active mods and load order in each run.

### Run and verify

1. Verify that the launch arguments include `-Headless` before starting the game. For UI and sound checks, use programmatic assertions where possible and state exactly what they verified.
2. When automation is useful, build a temporary test mod against the copied game's assemblies and Harmony. Load it last and keep its source and DLL outside the project. Hook `Game.InitNewGame` or `Game.LoadGame` as appropriate. Use `LongEventHandler.ExecuteWhenFinished` to wait for initialization, then pause and check the starting state.
3. Launch the copied executable from its own directory. For a new game, use the following launch arguments. Replace `<profile>` with the absolute path to the disposable profile and add any flags required by the harness.

   ```text
   -Headless -quicktest -NoCrashDialog -NoAudio -Verbose -savedatafolder="<profile>"
   ```

4. Capture stdout and stderr. If using `-NoFileLog`, verify that the redirected output includes game diagnostics. Exercise the action through the game and wait for queued work to finish before checking the result. For actions that can be cancelled, verify both outcomes.
5. Check each assertion and require an explicit completion line from automated tests. Inspect the logs for exceptions, XML or patch errors and unresolved references. A timeout, early exit or missing completion line leaves the run unverified.

### Save and reload checks

1. Save while paused before and after the action, using separate save names. Compare the XML for expected changes, preserved IDs and unexpected persistent data. Check that unrelated records and references remain intact.
2. Copy the resulting save into a fresh profile as `Saves/autostart.rws`. Enable dev mode in that profile's `Config/Prefs.xml`. Restart in a new process with `-Headless` and the same mods, load order and harness flags. Point `-savedatafolder` at the new profile and omit `-quicktest`.
3. Confirm that the load callback ran and that the intended save loaded. Recheck the world state, object IDs and references against the expected result. Inspect the load log for missing references and errors.
4. When checking for save bloat, repeat the action and save/reload cycle under comparable conditions. Compare record counts and XML contents across cycles. Look for duplicate entries, stale references or data that grows after the action has finished.

### Report and clean up

Keep a short results log with the game version, build, active mods, launch arguments, expected and observed results, and any simulated or untested steps. Preserve requested evidence before cleanup. Stop only processes started for the test and remove only the temporary files and directories created for it.
