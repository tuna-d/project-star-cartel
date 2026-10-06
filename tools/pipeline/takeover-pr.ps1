<#
.SYNOPSIS
Takes over an open PR of a ready-for-codex ticket: checks its branch out in the pipeline
working copy so the gates can run on it.

.DESCRIPTION
For a ready-for-codex ticket the owner already ran in the Codex app, the orchestrator
skips the worker and continues at the gates on that PR. This script reads the PR and
checks that it is still what the selection saw: open, from this repository, into
development, on a ticket/<issue>- branch, and its head on origin is the commit GitHub
reports. Then it checks the branch out from origin in the working copy (which must be
clean and on development) and, when development has moved on since the PR was made,
merges origin/development into it, so the gates test what the merge would produce. A
conflict is a failure: the merge is aborted and nothing is left half-done.

Nothing is pushed. The merge commit, if any, stays local; a real run pushes it before
merging the PR.

The last line is always one of:

  TAKEOVER: DONE    exit code 0  the PR branch is checked out (and development merged in)
  TAKEOVER: FAIL    exit code 1  the PR is not open, not into development, not this
                                 ticket's, its head moved, the working copy is dirty or
                                 not on development, the branch already exists locally,
                                 or development conflicts with it
  TAKEOVER: ERROR   exit code 2  the step could not run: no working copy, Unity has it
                                 open, or the PR cannot be read

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/takeover-pr.ps1 -Issue 142 -PullRequest 150
#>
param(
    [Parameter(Mandatory = $true)]
    [int]$Issue,
    [Parameter(Mandatory = $true)]
    [int]$PullRequest,
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path,
    # Read the PR from this file (the JSON of `gh pr view --json
    # number,state,headRefName,baseRefName,isCrossRepository,headRefOid,url`) instead of
    # GitHub. Used by the tests.
    [string]$PullRequestFile
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

function Stop-With([string]$word, [int]$code, [string]$message) {
    Write-Host "$(if ($code -eq 2) { 'ERROR' } else { 'PROBLEM' }): $message"
    Write-Host "TAKEOVER: $word"
    exit $code
}

try {
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path
    if (Test-UnityProjectOpen $Path) { throw "Unity has $Path open. Wait for it to close before taking over a PR." }

    if ($PullRequestFile) {
        $pr = Get-Content -LiteralPath $PullRequestFile -Raw -Encoding utf8 | ConvertFrom-Json
    } else {
        $pr = Invoke-GhJson @('pr', 'view', "$PullRequest", '--repo', $script:PipelineRepo, '--json', 'number,state,headRefName,baseRefName,isCrossRepository,headRefOid,url')
    }
} catch { Stop-With 'ERROR' 2 $_.Exception.Message }

$branch = "$($pr.headRefName)"
if ($pr.state -ne 'OPEN') { Stop-With 'FAIL' 1 "PR #$PullRequest is $($pr.state), not open." }
if ($pr.isCrossRepository) { Stop-With 'FAIL' 1 "PR #$PullRequest comes from a fork." }
if ("$($pr.baseRefName)" -ne 'development') { Stop-With 'FAIL' 1 "PR #$PullRequest targets $($pr.baseRefName), not development." }
if ((Get-TicketBranchIssue $branch) -ne $Issue) { Stop-With 'FAIL' 1 "PR #$PullRequest is on the branch '$branch', which is not a ticket/$Issue- branch of #$Issue." }

try {
    $current = Invoke-Git $Path @('rev-parse', '--abbrev-ref', 'HEAD')
    if ($current -ne 'development') { Stop-With 'FAIL' 1 "The working copy is on '$current', not development." }
    Restore-EditorGeneratedFiles $Path
    $dirty = @(Get-ChangedFiles $Path)
    if ($dirty.Count -gt 0) { Stop-With 'FAIL' 1 "The working copy has local changes:`n$($dirty -join "`n")" }

    $ErrorActionPreference = 'Continue'
    & git -C $Path show-ref --verify --quiet "refs/heads/$branch" 2>$null
    $exists = ($LASTEXITCODE -eq 0)
    $ErrorActionPreference = 'Stop'
    if ($exists) { Stop-With 'FAIL' 1 "The local branch $branch already exists. Nothing is deleted automatically; remove it by hand if it is a dry-run leftover." }

    Invoke-Git $Path @('fetch', 'origin', 'development', "+refs/heads/${branch}:refs/remotes/origin/$branch") | Out-Null
    $head = Invoke-Git $Path @('rev-parse', "refs/remotes/origin/$branch")
    if ($head -ne "$($pr.headRefOid)") {
        Stop-With 'FAIL' 1 "The head of PR #$PullRequest moved: GitHub reports $($pr.headRefOid), origin/$branch is $head."
    }

    Invoke-Git $Path @('checkout', '--quiet', '-b', $branch, '--track', "origin/$branch") | Out-Null

    $ErrorActionPreference = 'Continue'
    & git -C $Path merge-base --is-ancestor refs/remotes/origin/development HEAD 2>$null
    $upToDate = ($LASTEXITCODE -eq 0)
    $ErrorActionPreference = 'Stop'
    $merged = 'none'
    if (-not $upToDate) {
        $message = "Merge development into $branch (#$Issue)"
        $ErrorActionPreference = 'Continue'
        $output = & git -C $Path merge --no-ff --no-edit -m $message refs/remotes/origin/development 2>&1
        $mergeCode = $LASTEXITCODE
        $ErrorActionPreference = 'Stop'
        if ($mergeCode -ne 0) {
            $conflicts = @(Invoke-Git $Path @('diff', '--name-only', '--diff-filter=U'))
            $ErrorActionPreference = 'Continue'
            & git -C $Path merge --abort 2>$null
            $ErrorActionPreference = 'Stop'
            Stop-With 'FAIL' 1 "development does not merge cleanly into $branch (conflict in: $($conflicts -join ', ')).`n$($output -join "`n")"
        }
        $merged = 'origin/development'
    }
    $sha = Invoke-Git $Path @('rev-parse', '--short', 'HEAD')
} catch { Stop-With 'FAIL' 1 $_.Exception.Message }

Write-Host "PR: #$PullRequest $($pr.url)"
Write-Host "BRANCH: $branch"
Write-Host "MERGED: $merged"
Write-Host "SHA: $sha"
Write-Host 'TAKEOVER: DONE'
exit 0
