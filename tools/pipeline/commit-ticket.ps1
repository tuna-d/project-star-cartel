<#
.SYNOPSIS
Creates the ticket branch in the pipeline working copy and commits the worker's changes.

.DESCRIPTION
The orchestrator, not the worker, owns git. After a worker has left its implementation
as uncommitted changes on development, this script checks that the worker did not move
HEAD (development still equals origin/development), creates
ticket/<number>-<slug> off it, and commits every change with the message
"<ticket title> (#<number>)" followed by the worker's English summary (-BodyFile). The
message must reference the issue and carry no AI attribution. Nothing is pushed.

The editor-generated files are restored first, so they are never committed. Stray
TestResults*.xml files are refused rather than committed.

The last line is always one of:

  COMMIT: DONE    exit code 0  the branch was created and the changes committed
  COMMIT: FAIL    exit code 1  nothing to commit, HEAD moved, the branch already exists,
                               a stray file, a bad message, or git refused the commit
  COMMIT: ERROR   exit code 2  the step could not run: no working copy, Unity has it
                               open, or the ticket cannot be read

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/commit-ticket.ps1 -Issue 142 -BodyFile Logs\claude-142.summary.md
#>
param(
    [Parameter(Mandatory = $true)]
    [int]$Issue,
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path,
    # The commit body: the worker's English summary. Relative paths are taken from the
    # working copy.
    [string]$BodyFile,
    # Read the ticket from this file (the JSON of `gh issue view --json
    # number,title,state,labels`) instead of GitHub. Used by the tests.
    [string]$TicketFile
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

function Stop-With([string]$word, [int]$code, [string]$message) {
    Write-Host "$(if ($code -eq 2) { 'ERROR' } else { 'PROBLEM' }): $message"
    Write-Host "COMMIT: $word"
    exit $code
}

try {
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path
    if (Test-UnityProjectOpen $Path) { throw "Unity has $Path open. Wait for it to close before committing." }

    if ($TicketFile) {
        $ticket = Get-Content -LiteralPath $TicketFile -Raw -Encoding utf8 | ConvertFrom-Json
    } else {
        $ghErrors = Join-Path ([IO.Path]::GetTempPath()) "sc-commit-gh-$Issue.txt"
        $ErrorActionPreference = 'Continue'
        $json = & gh issue view $Issue --repo $script:PipelineRepo --json number,title,state,labels 2>$ghErrors
        $ErrorActionPreference = 'Stop'
        $ghMessage = Get-Content -LiteralPath $ghErrors -Raw -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $ghErrors -Force -ErrorAction SilentlyContinue
        if ($LASTEXITCODE -ne 0) { throw "gh could not read issue #${Issue}:`n$ghMessage" }
        $ticket = ($json -join "`n") | ConvertFrom-Json
    }
    if ($ticket.number -ne $Issue) { throw "The ticket read is #$($ticket.number), not #$Issue." }

    $body = ''
    if ($BodyFile) {
        if (-not [IO.Path]::IsPathRooted($BodyFile)) { $BodyFile = Join-Path $Path $BodyFile }
        if (-not (Test-Path -LiteralPath $BodyFile -PathType Leaf)) { throw "The body file $BodyFile does not exist." }
        $body = Get-Content -LiteralPath $BodyFile -Raw -Encoding utf8
    }
} catch { Stop-With 'ERROR' 2 $_.Exception.Message }

try {
    Restore-EditorGeneratedFiles $Path

    $current = Invoke-Git $Path @('rev-parse', '--abbrev-ref', 'HEAD')
    if ($current -ne 'development') { Stop-With 'FAIL' 1 "The working copy is on '$current', not development." }
    $head = Invoke-Git $Path @('rev-parse', 'HEAD')
    $upstream = Invoke-Git $Path @('rev-parse', 'refs/remotes/origin/development')
    if ($head -ne $upstream) {
        Stop-With 'FAIL' 1 "development ($head) is not origin/development ($upstream): something committed during the worker step. Workers must not commit."
    }

    $changed = @(Get-ChangedFiles $Path)
    if ($changed.Count -eq 0) { Stop-With 'FAIL' 1 'There is nothing to commit: the worker left no changes.' }
    $stray = @($changed | ForEach-Object { ($_.Substring(3) -split ' -> ')[-1].Trim('"') } | Where-Object { $_ -match '(^|/)TestResults[^/]*\.xml$' })
    if ($stray.Count -gt 0) {
        Stop-With 'FAIL' 1 "Stray test result files would be committed: $($stray -join ', '). Run tests through run-gates.ps1, which writes to Logs."
    }

    $branch = Get-TicketBranchName $Issue $ticket.title
    foreach ($ref in "refs/heads/$branch", "refs/remotes/origin/$branch") {
        $ErrorActionPreference = 'Continue'
        & git -C $Path show-ref --verify --quiet $ref 2>$null
        $exists = ($LASTEXITCODE -eq 0)
        $ErrorActionPreference = 'Stop'
        if ($exists) { Stop-With 'FAIL' 1 "The branch $branch already exists ($ref). Nothing is deleted automatically; remove it by hand if it is a dry-run leftover." }
    }

    $message = New-TicketCommitMessage -Number $Issue -Title $ticket.title -Body $body
    try { Assert-CommitMessage -Message $message -Number $Issue } catch { Stop-With 'FAIL' 1 $_.Exception.Message }

    $logDir = Join-Path $Path 'Logs'
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    $messageFile = Join-Path $logDir "commit-$Issue.txt"
    [IO.File]::WriteAllText($messageFile, $message + "`n", (New-Object Text.UTF8Encoding $false))

    Invoke-Git $Path @('checkout', '-b', $branch) | Out-Null
    Invoke-Git $Path @('add', '-A') | Out-Null
    Invoke-Git $Path @('commit', '--quiet', '-F', $messageFile) | Out-Null
    $sha = Invoke-Git $Path @('rev-parse', '--short', 'HEAD')
} catch { Stop-With 'FAIL' 1 $_.Exception.Message }

Write-Host "Committed $($changed.Count) changed file(s):"
foreach ($line in $changed) { Write-Host "  $line" }
Write-Host "SUBJECT: $(($message -split "`n")[0])"
Write-Host "BRANCH: $branch"
Write-Host "COMMIT: $sha"
Write-Host 'COMMIT: DONE'
exit 0
