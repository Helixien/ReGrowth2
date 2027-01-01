# ReGrowth 2

## Questions and permission to act

- When the user asks a question, answer it directly and stop. Wait for an explicit request before making changes.
- Questions about why something was done, whether it was necessary, what is possible, or how you would fix it call for an explanation. Criticism, frustration, and disagreement do not authorize a fix or rollback.
- Use read-only inspection when needed to answer accurately. Do not edit files, revert changes, build the mod, or launch the game in response to a question alone.
- For requests to audit, check, or investigate, limit work to read-only inspection, isolated tests, and reporting findings. Only apply fixes or make changes if the user explicitly requests them.
- If the user asks a question and also explicitly requests work, answer the question first and carry out only the requested work.
- If it is unclear whether the user wants an explanation or an action, answer what you can and ask before acting.

## In-game tests && Isolate the game

- Use a disposable copy of the game outside the repository and the player's installation. Give each independent test case a separate profile with `-savedatafolder=<absolute test path>`. Use copies of any required saves and keep the player's files and settings untouched.
- Verify that the game loads the intended build, content and dependencies. Keep temporary test tools and generated files outside the mod.

### Run and verify

1. Define the behavior under test and the expected outcome. Choose the simplest setup that can reproduce it.
2. Prefer headless runs (`-Headless`) for game logic and save checks when supported. Use a graphical session for visual checks, pointer interaction or screenshots. Enable audio when testing sound.
3. Exercise the relevant in-game behavior and verify the resulting state. For comparisons, start from the same baseline and vary one condition at a time.
4. When persistence matters, compare saves before and after the action, then reload in a fresh process. Check that the intended changes persist, unrelated data stays intact and repeated actions do not cause unexpected save growth.
5. Check the logs for errors and confirm the test completed. Treat incomplete runs as inconclusive.
6. Report the setup, expected and observed results, and any simulated or untested steps. Retain the requested evidence, then stop only the processes you started and clean up only the temporary files you created.
