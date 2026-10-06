# Pipeline working copy

The autonomous ticket pipeline (spec #177) never works in the repo owner's checkout.
It uses its own **full clone** of the repository (not a git worktree) with its own
imported `Library`, so the owner can keep the Unity Editor open on their own checkout.

Default location: `..\star-cartel-pipeline`, next to the checkout the scripts are run
from (for example `C:\Users\<you>\Unity_Projects\star-cartel-pipeline`). Set
`STAR_CARTEL_PIPELINE_DIR` to put it somewhere else. Set `UNITY_EXE` if Unity is not
installed through Unity Hub under `Program Files`.

## Create it (once)

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/setup-working-copy.ps1
```

1. Clones `https://github.com/tuna-d/project-star-cartel.git` on `development` into the
   working copy folder. It clones from GitHub, not from the local checkout.
2. Writes the marker file `.git\star-cartel-pipeline` inside the clone. The marker lives
   in `.git`, so it is never committed.
3. Opens the project once in Unity batchmode (`-quit`), which imports it and creates
   the working copy's own `Library`. The log is `Logs\pipeline-import.log` in the
   working copy. Pass `-SkipImport` to clone without importing.
4. Fingerprints the owner's checkout (HEAD, branch, status, diff and untracked files)
   before and after, and fails if anything changed.

Running it again on an existing working copy skips the clone and only reopens the
project, which reuses the imported `Library` and is much faster. To start from scratch,
delete the working copy folder by hand and run the script again.

## Update it (between tickets)

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/update-working-copy.ps1
```

Fetches `origin`, checks out `development` and fast-forwards it to
`origin/development`. `Library`, `Temp` and `Logs` are ignored by git, so the imported
`Library` survives. Apart from the editor-generated files below, it never discards
anything: if the working copy has local changes
or `development` cannot be fast-forwarded, it stops with an error.

## Run the gates

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/run-gates.ps1
```

Runs the EditMode and then the PlayMode tests in the working copy with the batchmode
command from `CLAUDE.md` (`-batchmode -runTests -testPlatform <suite> -testResults`),
one Unity run per suite. Both suites always run, so the list of failing tests is
complete. The output ends with one line per suite, the failing tests (full name and the
first line of the assertion message) and a final verdict:

| Last line      | Exit code | Meaning |
|----------------|-----------|---------|
| `GATES: PASS`  | 0 | Every suite ran and every test passed. |
| `GATES: FAIL`  | 1 | A suite is red: failing tests, compile errors, no results file, zero tests, a non-zero Unity exit code, the timeout, or Unity opened the project between suites. |
| `GATES: ERROR` | 2 | The gates could not run: the working copy is missing, has no marker, has no Unity project, Unity is not installed, or Unity has it open. |

Green needs every sign to agree (Unity exit code 0, a results file that parses, at
least one test, no failures, run result `Passed`), so a run that did not happen is
never reported as green. The working copy must not be open in an Editor; the owner's
Editor on their own checkout does not matter. Results and logs go to
`Logs\gates-editmode.xml`/`.log` and `Logs\gates-playmode.xml`/`.log` in the working
copy. Options: `-Path`, `-Suites EditMode` (or `PlayMode`) for a quicker check by a
worker, `-TimeoutMinutes` (default 30 per suite).

## Run the Codex worker

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/run-codex-worker.ps1 -Issue <number>
```

Runs the Codex CLI headless on one open `ready-for-codex` ticket in the working copy:
`codex exec --sandbox workspace-write --json --output-schema codex-report.schema.json`,
with the prompt from `codex-worker-prompt.md` on stdin. The prompt quotes the ticket in
full (the sandbox has no network, so Codex cannot run `gh`), points Codex at the
project rules, and overrides the finishing steps of `AGENTS.md`: change files and run
tests only, no git writes, no PR, no merge, then stop with a JSON report (`status`,
`failed_steps`, `summary`, `tests`). The implementation is left as uncommitted changes;
the orchestrator does the branch, commit and PR. The working copy must have no local
changes when the run starts, so every change afterwards is the run's.

`codex exec` exits 0 even when a step failed, so the exit code is only one sign among
several (`Get-CodexVerdict` in `PipelineCommon.ps1`):

| Last line      | Exit code | Meaning |
|----------------|-----------|---------|
| `CODEX: DONE`  | 0 | The run left changes, completed its turn and reported `done` with no failed step. |
| `CODEX: FAIL`  | 1 | The run changed nothing, reported `failed` or a failed step, ended with a `turn.failed` or `error` event, wrote no readable report, moved a git ref (commit, branch, stash, push), exited non-zero or hit the timeout. |
| `CODEX: ERROR` | 2 | The run could not start: the working copy is missing, not the pipeline's or has local changes; the ticket cannot be read or is not an open `ready-for-codex` ticket; or `codex` is not installed. |

Commands that exited non-zero during the session are counted and listed but do not
decide the verdict: test-first runs red tests on purpose, and a search with no match
exits 1. Before the verdict line the output lists the changed files, the problems on a
failure, and `SUMMARY:` and `TESTS:` from Codex's report, for the final report. The
same data is in `Logs\codex-<issue>.result.json`, next to the prompt (`.prompt.md`),
the JSONL events (`.jsonl`), Codex's stderr (`.stderr.log`) and its raw report
(`.last.json`). On `CODEX: DONE` the summary alone also goes to `.summary.md`, the
commit body for `commit-ticket.ps1`. Options: `-Path`, `-TimeoutMinutes` (default 60), and `-TicketFile` to
read the ticket JSON from a file instead of GitHub. Set `CODEX_EXE` if `codex.cmd` is
not on `PATH`.

## Run the orchestrator (dry-run)

The orchestrator is the Workflow script `orchestrator.workflow.js`. The owner starts it
explicitly, from a Claude session, by asking for the workflow with
`{scriptPath: "tools/pipeline/orchestrator.workflow.js", args: {dryRun: true}}`
(a `/run-pipeline` command follows in #185). Only dry-run exists so far: any other
`args` are refused until real merge rights arrive (#184). Optional args: `issue` (only
consider that ticket, the selection rules still apply) and `scriptsDir` (default
`tools/pipeline`, relative to the session's folder).

One run handles one ticket, each step in its own subagent so the orchestrator's context
stays small. The selection gives the ticket one of three routes:

| Route      | Ticket | Steps after Select |
|------------|--------|--------------------|
| `claude`   | `ready-for-claude` | Build (Claude worker), Commit, Gates |
| `codex`    | `ready-for-codex` without a PR | Build (Codex worker), Commit, Gates |
| `takeover` | `ready-for-codex` with an open PR (the owner ran it in the Codex app) | Take over, Gates |

A ticket labelled `needs-claude-review` then goes through Review, whatever its route.

1. **Select.** `update-working-copy.ps1`, then `select-ticket.ps1`.
2. **Build** (`claude` and `codex`).
   - `claude`: a Claude worker subagent implements the ticket test-first in the working
     copy. It changes files and runs tests through `run-gates.ps1 -Suites ...` only: no
     git or gh writes, no merge question. It writes its English summary to
     `Logs\claude-<issue>.summary.md` and reports `done` or `failed`.
   - `codex`: `run-codex-worker.ps1` runs the Codex CLI on the ticket; on
     `CODEX: DONE` it writes Codex's summary to `Logs\codex-<issue>.summary.md`.
3. **Commit** (`claude` and `codex`). `commit-ticket.ps1` creates the branch and the
   commit, with the summary file as the body.
4. **Take over** (`takeover`, instead of Build and Commit). `takeover-pr.ps1` checks the
   PR's branch out in the working copy and merges a newer `development` into it locally.
5. **Gates.** `run-gates.ps1` on the result, both suites.
6. **Review** (`needs-claude-review` only; other tickets skip it). A Claude subagent
   runs the `code-review` skill at `medium` on the ticket branch (the commits since
   `origin/development`) and reports every finding. The level is always `medium`; a
   review that reports another level, or could not run, is a failure. With findings, a
   Claude fixer subagent fixes them on the same branch (Claude, also on a Codex
   ticket) and leaves them uncommitted, `commit-fix.ps1` commits them, and the gates run
   again on both suites. Then the next review. At most **two** fix rounds: if the
   review after the second one still has findings, the ticket is a failure. A fixer
   that cannot fix a finding (it is wrong, or needs a design decision) reports
   `failed`, which is a failure too: there is no ping-pong over a disputed finding.

The run returns a report: the selected ticket, its `route` and the skipped ones with
reasons, each step's result (the review as `steps.review.rounds`, each with its review, fix,
fix commit and gates, and `steps.review.fixRounds`), the outcome (`green`, `red` or
`nothing-to-do`) and `wouldHaveDone`: what a real run would do. Green: push (with the
fix commits), PR, merge and `gh issue close`; for a takeover, the push of the
development merge and the fix commits (if there were any), the merge of the existing
PR and the close. Red: the `ready-for-human` label, issue comment,
notification and stop. The orchestrator's own steps do none of them in dry-run. The
Claude worker is kept from `git push` and `gh` writes by its prompt only:
`commit-ticket.ps1` catches a commit or a branch switch afterwards, but a push or a
relabel would already have happened. The Codex sandbox cannot write `.git` or reach the
network at all.

A dry-run leaves the working copy on the ticket branch with the commit and any review
fix commits (or the PR branch, for a takeover). The next run's `update-working-copy.ps1` switches back to
`development`; the local branch stays and the selection skips that ticket, so delete the
branch by hand to run it again. A failed worker leaves its changes uncommitted, and the
next update stops until they are cleared by hand. Nothing is deleted automatically.

### Select the next ticket

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/select-ticket.ps1
```

Read-only. Reads every issue and the open PRs through `gh` and the branches on `origin`
and in the working copy, and picks the lowest-numbered open ticket labelled
`ready-for-claude` (worker `claude`) or `ready-for-codex` (worker `codex`) whose blockers
(the `## Blocked by` list) are all closed. A branch or PR belongs to a ticket by its
`ticket/<issue>-` name; a PR from any other branch is not seen. Skipped, with the reason
printed: issues titled `Spec:`, tickets labelled `ready-for-human`, tickets labelled for
both workers, tickets with an open or unknown blocker (a number missing from the issue
list, such as a PR), and tickets that already have a `ticket/<issue>-` branch or PR.

The one exception is a `ready-for-codex` ticket with an open PR: it is selected with the
route `takeover`, so the orchestrator gates that PR instead of building the ticket again.
Only a plain PR qualifies: exactly one, from this repository, into `development`, not a
draft, and no local branch of that name left in the working copy; anything else is
skipped with the reason. A `ready-for-claude` ticket with a PR, or any ticket with a
branch but no open PR, is skipped and reported.

Only the `## Blocked by` list in the ticket body counts, not GitHub's own issue
relationships. Before the last line comes `ROUTE: claude`, `ROUTE: codex` or
`ROUTE: takeover PR #<n> <branch>`. The last line is `SELECTED: #<n> <worker> <title>`,
`SELECTED: none` (both exit 0) or `SELECTED: ERROR` (exit 2); the same data, with the
branch name the ticket would get (the PR's branch for a takeover) and the PR, is in
`Logs\pipeline-selection.json`. `-Issue <n>` considers only that ticket.

### Take over a PR

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/takeover-pr.ps1 -Issue <number> -PullRequest <number>
```

Reads the PR again and checks it is still what the selection saw: open, from this
repository, into `development`, on a `ticket/<issue>-` branch, with its head on `origin`
at the commit GitHub reports. Then, in a working copy that is clean and on
`development`, it checks the branch out from `origin`. When `development` has moved on
since the PR was made, it merges `origin/development` into the branch with the message
`Merge development into <branch> (#<issue>)`, so the gates test what the merge would
produce. Nothing is pushed. The last line is `TAKEOVER: DONE` (0, with `BRANCH:`,
`MERGED: none` or `MERGED: origin/development`, and `SHA:`), `TAKEOVER: FAIL` (1: the PR
changed or does not qualify, the working copy is dirty or not on `development`, the
local branch exists, or `development` conflicts with the PR; a conflicting merge is
aborted) or `TAKEOVER: ERROR` (2: no working copy, Unity has it open, the PR cannot be
read).

### Branch and commit

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/commit-ticket.ps1 -Issue <number> -BodyFile Logs\claude-<number>.summary.md
```

Checks that the working copy is on `development` and still equal to
`origin/development` (so the worker committed nothing), restores the editor-generated
files, creates `ticket/<issue>-<first five words of the title>` and commits every
change. The message is `<ticket title> (#<issue>)` and the body file; a message without
the issue reference or with AI attribution (`Co-Authored-By:`, `Generated with Claude`, ...)
is refused, and so are stray `TestResults*.xml` files. Nothing is pushed. The last
line is `COMMIT: DONE` (0), `COMMIT: FAIL` (1: nothing to commit, HEAD moved, the
branch exists, a stray file, a bad message) or `COMMIT: ERROR` (2: no working copy,
Unity has it open, the ticket cannot be read).

### Commit a review fix

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/commit-fix.ps1 -Issue <number> -Round 1 -ExpectedHead <sha> -BodyFile Logseview-fix-<number>-1.summary.md
```

Checks that the working copy is on a `ticket/<issue>-` branch at `-ExpectedHead` (the
`SHA:` the commit, takeover or previous fix step printed, so the fixer committed
nothing), restores the editor-generated files and commits every change on that branch
with the message `Fix review findings, round <n> (#<issue>)` and the body file. The same
message rules and stray-file check as `commit-ticket.ps1` apply. `-Round` is 1 or 2.
Nothing is pushed. The last line is `COMMIT: DONE` (0, with `SUBJECT:`, `BRANCH:` and
`SHA:`), `COMMIT: FAIL` (1: nothing to commit, not on the ticket branch, HEAD moved, a
stray file, a bad message) or `COMMIT: ERROR` (2: no working copy, Unity has it open, a
round other than 1 or 2, a missing body file).

## Editor-generated files

Opening the project rewrites `.vscode/settings.json` (the VS Code package writes the
folder name into `dotnet.defaultSolution`), and creates the untracked
`ProjectSettings/SceneTemplateSettings.json`. After every Unity run in the working copy,
`Restore-EditorGeneratedFiles` restores the files listed in `$EditorGeneratedFiles` in
`PipelineCommon.ps1` and deletes the untracked ones listed in `$EditorCreatedFiles`, so
the copy does not look dirty. Every step that runs Unity in the working copy (the
gate script does) calls it afterwards.

## The guard

Every pipeline step that touches a checkout dot-sources `PipelineCommon.ps1` and calls
`Assert-PipelineWorkingCopy <path>` first. It refuses any folder that:

- does not exist,
- is not a full git clone (no `.git` folder; a worktree has a `.git` file), or
- has no `.git\star-cartel-pipeline` marker.

The owner's checkout never has the marker, so a step pointed at it stops before doing
anything. Only `setup-working-copy.ps1` writes the marker, and only into a clone it has
just made.

`PipelineCommon.ps1` also has `Test-UnityProjectOpen` (is `Temp\UnityLockfile` held?)
and `Get-UnityExe` (the Unity Hub install for `ProjectSettings\ProjectVersion.txt`).

## Tests

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/tests/WorkingCopy.Tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/tests/Gates.Tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/tests/CodexWorker.Tests.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/tests/Orchestrator.Tests.ps1
node --test tools/pipeline/tests/orchestrator-flow.test.mjs
```

Plain PowerShell, no Pester and no Unity needed. Each exits 0 when every check passes.
The flow tests run `orchestrator.workflow.js` in Node with scripted subagent results,
so the order of steps, the review-fix loop and the dry-run report are checked without
Claude, Unity or the network.
The Codex worker tests use `tests\fake-codex.cmd` in place of the real CLI, so they
need no Codex and no network.
