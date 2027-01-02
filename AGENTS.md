# ReGrowth 2

## Questions and permission to act

- When the user asks a question, answer it directly and stop. Wait for an explicit request before making changes.
- Questions about why something was done, whether it was necessary, what is possible, or how you would fix it call for an explanation. Criticism, frustration, and disagreement do not authorize a fix or rollback.
- Use read-only inspection when needed to answer accurately. Do not edit files, revert changes, build the mod, or launch the game in response to a question alone.
- For requests to audit, check, or investigate, limit work to read-only inspection, isolated tests, and reporting findings. Only apply fixes or make changes if the user explicitly requests them.
- If the user asks a question and also explicitly requests work, answer the question first and carry out only the requested work.
- If it is unclear whether the user wants an explanation or an action, answer what you can and ask before acting.

## Wiki entries

- Wiki entries serve only to explain what each field is and what it does. Include a short XML example when it helps show how to use the fields.
- Follow the [Vanilla Expanded Framework wiki](https://github.com/Vanilla-Expanded/VanillaExpandedFramework/wiki) for structure and wording. Keep the language neutral and focused on usage.
- Never include audit reports, findings, known issues, troubleshooting, workarounds, recommendations or notes about anything the user chose to leave unchanged. Keep those discussions in chat.

## Developer gizmos

- When the user asks for a "pink square", use RimWorld's vanilla pink square with a red X, as on `DEV: Toggle power on`. Leave `Command_Action.icon` unset and keep the default tint so RimWorld draws `BaseContent.BadTex`. Show these gizmos only when `Prefs.DevMode` is enabled.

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

### Testing Realistic Shadows performance

Follow the isolation and `-Headless` rules above for every case. Use the existing build for an audit. For 1.7, check the root, `1.6` and `1.7` entries in `loadFolders.xml` and record hashes for both `ReGrowthCore.dll` and `ReGrowthShadows.dll`. Use Harmony, Core, ReGrowth and the temporary test mod last. Add other dependencies only for a named compatibility case.

1. **Freeze one representative map.** Include exposed natural rock and ore edges, boulders, mature trees, unroofed humanlike pawns, ancient wrecks and wire, walls, linked wooden fences and doors. Record counts, map size, biome and save hash. Copy this same paused save to each fresh profile. Verify `Game.LoadGame` ran, the tick stayed fixed, `DebugViewSettings.drawShadows` is true and the biome permits shadows.
2. **Verify the scene before timing.** Use the same camera centre, two zooms and resolution for each comparison. Headless UI dimensions can be zero. If necessary supply a fixed viewport in the harness, for example 1920 × 1080 with camera sizes 24 and 50. Assert that `CurrentViewRect` contains the target objects and that both map and dynamic draw calls ran. Check generated mesh vertices, nonempty alpha masks and eligible object counts. A rectangular wall can legitimately fall back to vanilla. An empty headless texture read cannot establish custom outline cost. Label fallback results and keep any simulated texture reads separate.
3. **Pair each setting with its control.** Use `ShadowRenderer.Configure` from the external harness and verify `ShadowRenderer.Active` after switching. Keep game shadows enabled throughout. With all custom options and profiling off, check that the shadow patch manager has no installed groups. Run these pairs in both orders, keeping unrelated options fixed.

   | Control | Comparison |
   |---|---|
   | All ReGrowth shadows off | Each of Rocks, Boulders, Trees, Pawns, Ancients and Buildings alone, then all six together |
   | All ReGrowth shadows off | Walls and fences alone, then Doors alone to diagnose Buildings |
   | Trees alone, fade off | Trees alone, fade on |
   | All six, profiler off | All six, profiler enabled and idle |

4. **Separate warm and cold costs.** Time fresh-process loads with the selected configuration applied before the measured load. Record the start and end callbacks. Measure patch switching separately. For warm tests, exercise both states until rebuild timings settle, then run A B B A and repeat in fresh processes. Rebuild both layers after each change outside the frame timer. Let queued work settle, discard warm-up frames and collect at least 100 frames per view per pass. Record the frame cap, tick, mean, median, P95 and between-run variation. Headless timings measure game-thread work and loop intervals. Leave displayed FPS, GPU cost and visual accuracy unverified.
5. **Measure rebuilds separately.** Time repeated `MapDrawer.RegenerateLayerNow` calls for `SectionLayer_ThingsGeneral` and `SectionLayer_SunShadows` separately and together. Also time the same fixed group of sections with `RegenerateSingleLayer` and divide by the number of sections. Record main-thread allocation deltas separately from retained memory. For live frequency, start the counter after settling and advance an equal number of ticks from the same save and view. Report Things and Sun section counts and the workload. Never charge a forced whole-map rebuild to every frame.
6. **Check the built-in profiler when relevant.** In development mode, `Enable shadow profiler` exposes ReGrowth → Shadow profiler on a loaded map. Exercise its code through the headless harness. `Compare all` tests configured modes and splits Walls and fences from Doors. Test `ShadowSystem.Buildings` as a pair too. `Compare on and off` compares the configured set to baseline. `Choose mode` and reloading the same save supply load data. `Count live rebuilds` stops on reopening the profiler and includes paused time. Capture `ShadowProfiler.Report(map)` for the same text as `Copy report`. If testing the benchmark itself, verify that completion and cancellation restore the previous mode, frame cap and supported VSync setting.

Keep the raw samples, configuration pairs, coverage checks and compact results log outside the repository. State which timings were simulated or too variable to interpret. Include the measured all-on comparison since shared patches make individual costs non-additive.

### Report and clean up

Keep a short results log with the game version, build, active mods, launch arguments, expected and observed results, and any simulated or untested steps. Preserve requested evidence before cleanup. Stop only processes started for the test and remove only the temporary files and directories created for it.
