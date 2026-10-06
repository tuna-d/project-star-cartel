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

## Editor-generated files

Opening the project rewrites `.vscode/settings.json` (the VS Code package writes the
folder name into `dotnet.defaultSolution`). The pipeline restores the files listed in
`$EditorGeneratedFiles` in `PipelineCommon.ps1` after every Unity run in the working
copy, with `Restore-EditorGeneratedFiles`, so the copy does not look dirty. Any later
step that runs Unity in the working copy (for example the gate script) should call it
too.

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
```

Plain PowerShell, no Pester needed. Exits 0 when every check passes.
