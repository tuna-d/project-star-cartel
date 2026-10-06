<#
.SYNOPSIS
Commits a review-fix round on the ticket branch in the pipeline working copy.

.DESCRIPTION
The review stage (#183) of the orchestrator: when the Claude review of a
needs-claude-review ticket has findings, a Claude fixer subagent changes files on the
ticket branch and leaves them uncommitted. This script checks that the working copy is
still on a ticket/<number>- branch at the commit the previous step reported
(-ExpectedHead, full or short SHA, so the fixer committed nothing), and commits every
change with the message "Fix review findings, round <n> (#<number>)" followed by the
fixer's English summary (-BodyFile). The message must carry no AI attribution. Nothing
is pushed.

The editor-generated files are restored before committing, so they are never
committed. Stray TestResults*.xml files are refused rather than committed.

The last line is always one of:

  COMMIT: DONE    exit code 0  the fix was committed on the ticket branch
  COMMIT: FAIL    exit code 1  nothing to commit, not on the ticket branch, HEAD moved,
                               a stray file, a bad message, or git refused the commit
  COMMIT: ERROR   exit code 2  the step could not run: no working copy, Unity has it
                               open, a round other than 1 or 2, or no body file

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/commit-fix.ps1 -Issue 142 -Round 1 -ExpectedHead 1a2b3c4 -BodyFile Logs\review-fix-142-1.summary.md
#>
param(
    [Parameter(Mandatory = $true)]
    [int]$Issue,
    # The review-fix round, 1 or 2: the pipeline allows at most two.
    [Parameter(Mandatory = $true)]
    [int]$Round,
    # The SHA the previous step (commit, takeover or the last fix) printed.
    [Parameter(Mandatory = $true)]
    [string]$ExpectedHead,
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path,
    # The commit body: the fixer's English summary. Relative paths are taken from the
    # working copy.
    [string]$BodyFile
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

function Stop-With([string]$word, [int]$code, [string]$message) {
    Write-Host "$(if ($code -eq 2) { 'ERROR' } else { 'PROBLEM' }): $message"
    Write-Host "COMMIT: $word"
    exit $code
}

try {
    if ($Round -lt 1 -or $Round -gt 2) { throw "Round $Round is not a review-fix round: the pipeline allows rounds 1 and 2 only." }
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path
    if (Test-UnityProjectOpen $Path) { throw "Unity has $Path open. Wait for it to close before committing." }

    $body = ''
    if ($BodyFile) {
        if (-not [IO.Path]::IsPathRooted($BodyFile)) { $BodyFile = Join-Path $Path $BodyFile }
        if (-not (Test-Path -LiteralPath $BodyFile -PathType Leaf)) { throw "The body file $BodyFile does not exist." }
        $body = Get-Content -LiteralPath $BodyFile -Raw -Encoding utf8
    }
} catch { Stop-With 'ERROR' 2 $_.Exception.Message }

try {
    $branch = Invoke-Git $Path @('rev-parse', '--abbrev-ref', 'HEAD')
    if ($branch -notlike "ticket/$Issue-*" -and $branch -ne "ticket/$Issue") {
        Stop-With 'FAIL' 1 "The working copy is on '$branch', not on the ticket/$Issue- branch the review fixed."
    }
    $head = Invoke-Git $Path @('rev-parse', 'HEAD')
    $ErrorActionPreference = 'Continue'
    $expected = & git -C $Path rev-parse --verify --quiet "$ExpectedHead^{commit}" 2>$null
    $ErrorActionPreference = 'Stop'
    if ("$expected" -ne $head) {
        Stop-With 'FAIL' 1 "$branch is at $head, not at ${ExpectedHead}: something committed during the fix step. Fixers must not commit."
    }
    Restore-EditorGeneratedFiles $Path

    $changed = @(Get-ChangedFiles $Path)
    if ($changed.Count -eq 0) { Stop-With 'FAIL' 1 'There is nothing to commit: the fixer left no changes.' }
    $stray = @(Get-StrayTestResultFiles $changed)
    if ($stray.Count -gt 0) {
        Stop-With 'FAIL' 1 "Stray test result files would be committed: $($stray -join ', '). Run tests through run-gates.ps1, which writes to Logs."
    }

    $message = New-ReviewFixCommitMessage -Number $Issue -Round $Round -Body $body
    try { Assert-CommitMessage -Message $message -Number $Issue } catch { Stop-With 'FAIL' 1 $_.Exception.Message }

    $logDir = Join-Path $Path 'Logs'
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    $messageFile = Join-Path $logDir "commit-fix-$Issue-$Round.txt"
    [IO.File]::WriteAllText($messageFile, $message + "`n", (New-Object Text.UTF8Encoding $false))

    Invoke-Git $Path @('add', '-A') | Out-Null
    Invoke-Git $Path @('commit', '--quiet', '-F', $messageFile) | Out-Null
    $sha = Invoke-Git $Path @('rev-parse', '--short', 'HEAD')
} catch { Stop-With 'FAIL' 1 $_.Exception.Message }

Write-Host "Committed $($changed.Count) changed file(s):"
foreach ($line in $changed) { Write-Host "  $line" }
Write-Host "SUBJECT: $(($message -split "`n")[0])"
Write-Host "BRANCH: $branch"
Write-Host "SHA: $sha"
Write-Host 'COMMIT: DONE'
exit 0
