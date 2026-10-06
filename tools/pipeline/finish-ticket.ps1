<#
.SYNOPSIS
Finishes a green ticket: pushes its branch, opens the PR into development (or uses the
taken-over one), merges it and closes the issue.

.DESCRIPTION
The last step of a real orchestrator run (#184), after green gates and, for a
needs-claude-review ticket, a review with no finding left. In the pipeline working copy,
which must be clean and on the ticket/<issue>- branch at -ExpectedHead (the SHA the
last commit, takeover or fix step printed, so what is merged is what the gates tested):

1. Checks that origin/development is still an ancestor of the branch: if development
   moved on since the gates ran, the merge would produce a tree nobody tested, so it
   stops before pushing.
2. Pushes the branch to origin, never forced: a branch on origin with commits the
   working copy does not have makes the push, and the step, fail.
3. Without -PullRequest, opens the PR into development (title "<ticket title>
   (#<issue>)", body from New-PullRequestBody with the worker's summary from -BodyFile).
   An open PR that already exists for the branch is an unexpected state. With
   -PullRequest (a takeover), that PR must be open, from this repository, into
   development and on this branch.
4. Merges the PR with a merge commit, pinned to the pushed commit
   (--match-head-commit). The base must be development: nothing is ever merged into
   main. No branch is deleted.
5. Closes the issue with gh issue close (merging into development does not close it).

Every step that happened is printed as it happens (PUSHED:, PR:, MERGED:, CLOSED:), so
a failure halfway says what is already done.

The last line is always one of:

  FINISH: DONE    exit code 0  the PR is merged into development and the issue closed
  FINISH: FAIL    exit code 1  a check failed (HEAD moved, local changes, development
                               moved on, the ticket is closed, the PR is not what it
                               should be) or git or gh refused the push, PR, merge or close
  FINISH: ERROR   exit code 2  the step could not run: no working copy, Unity has it
                               open, the ticket cannot be read, or no body file

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/finish-ticket.ps1 -Issue 142 -ExpectedHead 1a2b3c4 -BodyFile Logs\claude-142.summary.md
#>
param(
    [Parameter(Mandatory = $true)]
    [int]$Issue,
    # The SHA the last step (commit, takeover or the last review fix) printed.
    [Parameter(Mandatory = $true)]
    [string]$ExpectedHead,
    # The PR of a takeover. Without it a new PR is opened.
    [int]$PullRequest = 0,
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path,
    # The worker's English summary for the PR body. Relative paths are taken from the
    # working copy.
    [string]$BodyFile
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

function Stop-With([string]$word, [int]$code, [string]$message) {
    Write-Host "$(if ($code -eq 2) { 'ERROR' } else { 'PROBLEM' }): $message"
    Write-Host "FINISH: $word"
    exit $code
}

try {
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path
    if (Test-UnityProjectOpen $Path) { throw "Unity has $Path open. Wait for it to close before finishing the ticket." }

    $ticket = Invoke-GhJson @('issue', 'view', "$Issue", '--repo', $script:PipelineRepo, '--json', 'number,title,state')
    if ($ticket.number -ne $Issue) { throw "The ticket read is #$($ticket.number), not #$Issue." }

    $summary = ''
    if ($BodyFile) {
        if (-not [IO.Path]::IsPathRooted($BodyFile)) { $BodyFile = Join-Path $Path $BodyFile }
        if (-not (Test-Path -LiteralPath $BodyFile -PathType Leaf)) { throw "The body file $BodyFile does not exist." }
        $summary = Get-Content -LiteralPath $BodyFile -Raw -Encoding utf8
    }
} catch { Stop-With 'ERROR' 2 $_.Exception.Message }

if ($ticket.state -ne 'OPEN') { Stop-With 'FAIL' 1 "#$Issue is $($ticket.state), not open." }

# --- Checks: is the branch exactly what the gates tested? ---------------------------
try {
    $branch = Invoke-Git $Path @('rev-parse', '--abbrev-ref', 'HEAD')
    if ($branch -notlike "ticket/$Issue-*" -and $branch -ne "ticket/$Issue") {
        Stop-With 'FAIL' 1 "The working copy is on '$branch', not on a ticket/$Issue- branch."
    }
    $head = Invoke-Git $Path @('rev-parse', 'HEAD')
    $ErrorActionPreference = 'Continue'
    $expected = & git -C $Path rev-parse --verify --quiet "$ExpectedHead^{commit}" 2>$null
    $ErrorActionPreference = 'Stop'
    if ("$expected" -ne $head) {
        Stop-With 'FAIL' 1 "$branch is at $head, not at ${ExpectedHead}, the commit the gates tested."
    }
    Restore-EditorGeneratedFiles $Path
    $dirty = @(Get-ChangedFiles $Path)
    if ($dirty.Count -gt 0) { Stop-With 'FAIL' 1 "The working copy has local changes the gates may not have tested:`n$($dirty -join "`n")" }

    Invoke-Git $Path @('fetch', 'origin', 'development') | Out-Null
    $ErrorActionPreference = 'Continue'
    & git -C $Path merge-base --is-ancestor refs/remotes/origin/development HEAD 2>$null
    $upToDate = ($LASTEXITCODE -eq 0)
    $ErrorActionPreference = 'Stop'
    if (-not $upToDate) {
        Stop-With 'FAIL' 1 "development moved on since the gates ran: origin/development is not in $branch, so the merge would produce code nobody tested."
    }
    $commits = @(Invoke-Git $Path @('log', '--reverse', '--format=%s', 'refs/remotes/origin/development..HEAD'))
    if ($commits.Count -eq 0) { Stop-With 'FAIL' 1 "$branch has no commits on top of development." }

    if ($PullRequest -gt 0) {
        $pr = Invoke-GhJson @('pr', 'view', "$PullRequest", '--repo', $script:PipelineRepo, '--json', 'number,state,headRefName,baseRefName,isCrossRepository,url')
        if ($pr.state -ne 'OPEN') { Stop-With 'FAIL' 1 "PR #$PullRequest is $($pr.state), not open." }
        if ($pr.isCrossRepository) { Stop-With 'FAIL' 1 "PR #$PullRequest comes from a fork." }
        if ("$($pr.baseRefName)" -ne 'development') { Stop-With 'FAIL' 1 "PR #$PullRequest targets $($pr.baseRefName), not development. The pipeline only merges into development." }
        if ("$($pr.headRefName)" -ne $branch) { Stop-With 'FAIL' 1 "PR #$PullRequest is on $($pr.headRefName), not on $branch." }
    } else {
        $open = @(Invoke-GhJson @('pr', 'list', '--repo', $script:PipelineRepo, '--head', $branch, '--state', 'open', '--json', 'number,url') | Where-Object { $_ })
        if ($open.Count -gt 0) { Stop-With 'FAIL' 1 "$branch already has the open PR #$($open[0].number) ($($open[0].url)), which the selection did not see." }
        $title = "$("$($ticket.title)".Trim()) (#$Issue)"
        $body = New-PullRequestBody -Number $Issue -Summary $summary -Commits $commits
        try { Assert-NoAiAttribution -Text "$title`n$body" -What 'The PR text' } catch { Stop-With 'FAIL' 1 $_.Exception.Message }
    }
} catch { Stop-With 'FAIL' 1 $_.Exception.Message }

# --- Push, PR, merge, close ---------------------------------------------------------
$step = 'push'
try {
    # A plain push of exactly this branch: never forced, so commits on origin that the
    # working copy does not have are never overwritten.
    $ErrorActionPreference = 'Continue'
    $pushOutput = & git -C $Path push --porcelain origin "refs/heads/${branch}:refs/heads/$branch" 2>&1
    $pushCode = $LASTEXITCODE
    $ErrorActionPreference = 'Stop'
    if ($pushCode -ne 0) { throw "git push of $branch was refused:`n$($pushOutput -join "`n")" }
    Write-Host "PUSHED: $branch $($head.Substring(0, 7))"

    if ($PullRequest -eq 0) {
        $step = 'PR'
        $logDir = Join-Path $Path 'Logs'
        New-Item -ItemType Directory -Force -Path $logDir | Out-Null
        $bodyPath = Join-Path $logDir "pr-$Issue.md"
        [IO.File]::WriteAllText($bodyPath, $body + "`n", (New-Object Text.UTF8Encoding $false))
        $url = (Invoke-Gh @('pr', 'create', '--repo', $script:PipelineRepo, '--base', 'development', '--head', $branch, '--title', $title, '--body-file', $bodyPath)).Trim()
        $match = [regex]::Match($url, '/pull/(\d+)')
        if (-not $match.Success) { throw "gh pr create printed no PR URL: $url" }
        $PullRequest = [int]$match.Groups[1].Value
    }

    # GitHub may take a moment to see the pushed commit as the PR head.
    $step = 'merge'
    for ($try = 1; ; $try++) {
        $pr = Invoke-GhJson @('pr', 'view', "$PullRequest", '--repo', $script:PipelineRepo, '--json', 'number,state,headRefName,baseRefName,headRefOid,url')
        if ("$($pr.headRefOid)" -eq $head -or $try -ge 10) { break }
        Start-Sleep -Seconds 3
    }
    Write-Host "PR: #$PullRequest $($pr.url)"
    if ("$($pr.baseRefName)" -ne 'development') { throw "PR #$PullRequest targets $($pr.baseRefName), not development. The pipeline only merges into development." }
    if ("$($pr.headRefOid)" -ne $head) { throw "The head of PR #$PullRequest is $($pr.headRefOid), not the pushed $head." }

    Invoke-Gh @('pr', 'merge', "$PullRequest", '--repo', $script:PipelineRepo, '--merge', '--match-head-commit', $head) | Out-Null
    $merged = Invoke-GhJson @('pr', 'view', "$PullRequest", '--repo', $script:PipelineRepo, '--json', 'state,mergeCommit')
    if ($merged.state -ne 'MERGED') { throw "PR #$PullRequest is $($merged.state) after gh pr merge, not merged." }
    Write-Host "MERGED: #$PullRequest into development $("$($merged.mergeCommit.oid)".Substring(0, [Math]::Min(7, "$($merged.mergeCommit.oid)".Length)))"

    $step = 'close'
    Invoke-Gh @('issue', 'close', "$Issue", '--repo', $script:PipelineRepo, '--comment', "Merged into development with #$PullRequest by the ticket pipeline.") | Out-Null
    Write-Host "CLOSED: #$Issue"
} catch {
    $done = switch ($step) {
        'push' { 'Nothing was pushed.' }
        'PR' { "$branch is pushed, but no PR was opened." }
        'merge' { "$branch is pushed and PR #$PullRequest is open, but it is not merged." }
        'close' { "PR #$PullRequest is merged, but #$Issue is still open." }
    }
    Stop-With 'FAIL' 1 "$($_.Exception.Message)`n$done"
}

Write-Host 'FINISH: DONE'
exit 0
