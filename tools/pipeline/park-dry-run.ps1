<#
.SYNOPSIS
Puts the pipeline working copy back on a clean development after a dry-run, keeping
what the dry-run made on a dry-run/ branch.

.DESCRIPTION
The last step of a dry-run (#195), green or red. A dry-run commits on the ticket branch
but never pushes, and a step that stopped halfway can leave uncommitted changes. Left
as they are, the next update-working-copy.ps1 stops on the local changes and the
selection skips the ticket because of its local ticket/ branch. This script, in the
pipeline working copy:

1. Restores the editor-generated files, so they are never committed.
2. Commits any other uncommitted change, untracked files included, as "Dry-run
   leftovers (#<issue>)": on the ticket branch (-Branch) when the working copy is on
   it, or on a new branch dry-run/<number>-<slug>-<stamp>-uncommitted when it is on
   development (a worker or commit step that stopped before the branch existed).
3. Checks out development and renames the local ticket branch, if there is one, to
   dry-run/<number>-<slug>-<stamp>. Renaming keeps every commit; nothing is deleted
   and nothing is pushed.

Afterwards the working copy is on development with no local changes, and the ticket can
be selected again. The dry-run's result can still be inspected on the dry-run/ branches
it prints.

The last line is always one of:

  PARK: DONE    exit code 0  the working copy is on a clean development; PARKED: lines
                             name each dry-run/ branch and its commit (or "nothing")
  PARK: FAIL    exit code 1  the working copy is on another branch (nothing is touched),
                             git refused a step, or development has commits that
                             origin/development does not (left for a human)
  PARK: ERROR   exit code 2  the step could not run: no working copy, Unity has it
                             open, or -Branch is not a ticket/ branch of -Issue

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/park-dry-run.ps1 -Issue 173 -Branch ticket/173-how-to-play-from-the
#>
param(
    [Parameter(Mandatory = $true)]
    [int]$Issue,
    # The ticket branch the dry-run used: ticket/<issue>-<slug>, or the PR branch of a takeover.
    [Parameter(Mandatory = $true)]
    [string]$Branch,
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

function Stop-With([string]$word, [int]$code, [string]$message) {
    Write-Host "$(if ($code -eq 2) { 'ERROR' } else { 'PROBLEM' }): $message"
    Write-Host "PARK: $word"
    exit $code
}

try {
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path
    if (Test-UnityProjectOpen $Path) { throw "Unity has $Path open. Wait for it to close before parking the dry-run." }
    if ((Get-TicketBranchIssue $Branch) -ne $Issue) { throw "'$Branch' is not a ticket/ branch of #$Issue." }
} catch { Stop-With 'ERROR' 2 $_.Exception.Message }

$parkedName = "dry-run/$($Branch -replace '^ticket/', '')-$(Get-Date -Format 'yyyyMMdd-HHmmss')"
$parked = @()

function Test-LocalBranch([string]$name) {
    $ErrorActionPreference = 'Continue'
    & git -C $Path show-ref --verify --quiet "refs/heads/$name" 2>$null
    return ($LASTEXITCODE -eq 0)
}

try {
    $current = Invoke-Git $Path @('rev-parse', '--abbrev-ref', 'HEAD')
    if ($current -ne 'development' -and $current -ne $Branch) {
        Stop-With 'FAIL' 1 "The working copy is on '$current', neither development nor $Branch; left as it is for a look."
    }

    Restore-EditorGeneratedFiles $Path
    $changed = @(Get-ChangedFiles $Path)
    if ($changed.Count -gt 0) {
        if ($current -eq 'development') {
            $leftovers = "$parkedName-uncommitted"
            Invoke-Git $Path @('checkout', '--quiet', '-b', $leftovers) | Out-Null
        } else {
            $leftovers = $Branch
        }
        $message = "Dry-run leftovers (#$Issue)`n`nUncommitted changes a pipeline dry-run left in the working copy, committed here so the working copy can go back to development. Never pushed."
        Assert-CommitMessage -Message $message -Number $Issue
        $logDir = Join-Path $Path 'Logs'
        New-Item -ItemType Directory -Force -Path $logDir | Out-Null
        $messageFile = Join-Path $logDir "park-$Issue.txt"
        [IO.File]::WriteAllText($messageFile, $message + "`n", (New-Object Text.UTF8Encoding $false))
        Invoke-Git $Path @('add', '-A') | Out-Null
        Invoke-Git $Path @('commit', '--quiet', '-F', $messageFile) | Out-Null
        Write-Host "Committed $($changed.Count) leftover file(s) on ${leftovers}:"
        foreach ($line in $changed) { Write-Host "  $line" }
        if ($leftovers -ne $Branch) { $parked += $leftovers }
    }

    Invoke-Git $Path @('checkout', '--quiet', 'development') | Out-Null
    if (Test-LocalBranch $Branch) {
        Invoke-Git $Path @('branch', '-m', $Branch, $parkedName) | Out-Null
        $parked = @($parkedName) + $parked
    }
} catch { Stop-With 'FAIL' 1 $_.Exception.Message }

foreach ($name in $parked) {
    Write-Host "PARKED: $name $(Invoke-Git $Path @('rev-parse', '--short', $name))"
}
if ($parked.Count -eq 0) { Write-Host 'PARKED: nothing' }

$left = @(Get-ChangedFiles $Path)
if ($left.Count -gt 0) { Stop-With 'FAIL' 1 "The working copy still has local changes on development:`n$($left -join "`n")" }
$ahead = @(Invoke-Git $Path @('rev-list', 'origin/development..development'))
if ($ahead.Count -gt 0) {
    Stop-With 'FAIL' 1 "development has $($ahead.Count) commit(s) that origin/development does not; left for a human, update-working-copy.ps1 cannot fast-forward over them."
}
Write-Host "WORKING COPY: development $(Invoke-Git $Path @('rev-parse', '--short', 'HEAD')), clean"
Write-Host 'PARK: DONE'
exit 0
