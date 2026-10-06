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
(`.last.json`). Options: `-Path`, `-TimeoutMinutes` (default 60), and `-TicketFile` to
read the ticket JSON from a file instead of GitHub. Set `CODEX_EXE` if `codex.cmd` is
not on `PATH`.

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
```

Plain PowerShell, no Pester and no Unity needed. The Codex worker tests use
`tests\fake-codex.cmd` in place of the real CLI, so they need no Codex and no network. Each exits 0 when every check passes.
