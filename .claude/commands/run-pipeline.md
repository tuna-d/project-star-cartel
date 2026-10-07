---
description: Start the autonomous ticket pipeline (spec #177) from a session in the pipeline working copy
argument-hint: "[--dry-run] [--issue <number>] [--max-tickets <number>]"
disable-model-invocation: true
---

The repo owner typed `/run-pipeline $ARGUMENTS`. That is their explicit request to run
the `star-cartel-pipeline` workflow: the orchestrator run that "Autonomous ticket
pipeline" in `CLAUDE.md` describes. Only this command, typed by the owner, starts it.

1. **Check the folder.** With the Bash tool (not PowerShell), run
   `test -f .git/star-cartel-pipeline && git rev-parse --show-toplevel` in the session's
   folder. If the marker is missing, this session is not in the
   pipeline working copy (most likely it is the owner's own checkout): stop and tell the
   owner, in Turkish, that `/run-pipeline` only runs from a session started in the
   working copy (`tools/pipeline/README.md`, default `..\star-cartel-pipeline`), and that
   `setup-working-copy.ps1` creates one. Do not start the workflow.

2. **Read the arguments** from `$ARGUMENTS`:
   - `--dry-run` sets `dryRun: true`. Without it, `dryRun: false` (a real run).
   - `--issue <number>` sets `issue` to that number.
   - `--max-tickets <number>` sets `maxTickets` to that number.
   - Anything else, or a flag without a positive whole number: stop, name the
     argument and show the usage above. Do not guess what the owner meant.

3. **Start the workflow** with the Workflow tool, `name: "star-cartel-pipeline"` and
   `args` an object with exactly the values from step 2, for example
   `{"dryRun": true}` or `{"dryRun": false, "maxTickets": 2}`. Pass numbers as numbers.
   Send nothing else as args. If it refuses because merge rights are off, tell the owner
   in Turkish that real runs are switched on by the pilot (#186) and that
   `/run-pipeline --dry-run` works now; do not change `MERGE_RIGHTS` yourself.

4. **While it runs**, do nothing in the working copy and nothing on GitHub yourself: the
   workflow's steps own every git and gh action. Wait for its completion notification.

5. **When it ends**, report to the owner in Turkish, from the returned report only:
   - the `outcome` and, if it is `red`, the failed step and the reason from `failure`;
   - `summaryTr` as the per-ticket summary (`CONTEXT.md` terms stay English);
   - for a dry-run, the `wouldHaveDone` list, so the owner can judge it;
   - the `skipped` tickets with their reasons, if any.

   Do not ask the three-option merge question: inside this run the pipeline's gates
   decided the merge. Do not merge, close, relabel or retry anything after the run,
   and do not start another run; the owner starts the next one.
