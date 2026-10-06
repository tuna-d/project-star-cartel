<#
.SYNOPSIS
Runs the Codex CLI headless on one ready-for-codex ticket in the pipeline working copy.

.DESCRIPTION
Fetches the ticket, builds the prompt from codex-worker-prompt.md (the ticket quoted in
full, the project rules, and the override of the AGENTS.md finishing steps: change
files only, no commit, no PR, no merge) and runs `codex exec` with the workspace-write
sandbox in the working copy. The implementation is left as uncommitted changes; the
orchestrator does all git and GitHub work afterwards.

The exit code of `codex exec` is 0 even when a step failed, so success is decided from
the working-copy diff, the session events and Codex's final report (see Get-CodexVerdict
in PipelineCommon.ps1). The output ends with Codex's summary and a verdict line:

  CODEX: DONE    exit code 0  the run left changes and reported every step done
  CODEX: FAIL    exit code 1  the run changed nothing, reported a failed step or status,
                              ended with an error event, wrote no readable report, moved
                              a git ref, exited non-zero or timed out
  CODEX: ERROR   exit code 2  the run could not start: the working copy is missing, not
                              the pipeline's or has local changes, the ticket cannot be
                              read or is not an open ready-for-codex ticket, or codex is
                              not installed

The prompt, the JSONL events, Codex's stderr, its final report and a result file for
the orchestrator are written to Logs\codex-<issue>.* in the working copy.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/run-codex-worker.ps1 -Issue 142
#>
param(
    [Parameter(Mandatory = $true)]
    [int]$Issue,
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path,
    # Read the ticket from this file (the JSON of `gh issue view --json
    # number,title,state,body,labels,comments`) instead of GitHub. Used by the tests.
    [string]$TicketFile,
    # A run that takes longer than this is killed and counted as a failure.
    [int]$TimeoutMinutes = 60
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

function Stop-WithError([string]$message) {
    Write-Host "ERROR: $message"
    Write-Host 'CODEX: ERROR'
    exit 2
}

try {
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path
    Restore-EditorGeneratedFiles $Path
    $dirty = Get-ChangedFiles $Path
    if ($dirty.Count -gt 0) {
        throw "The working copy at '$Path' has local changes, so the run's changes could not be told apart:`n$($dirty -join "`n")"
    }

    if ($TicketFile) {
        $ticket = Get-Content -LiteralPath $TicketFile -Raw -Encoding utf8 | ConvertFrom-Json
    } else {
        # stderr goes to a file: gh prints notices there that would break the JSON.
        $ghErrors = Join-Path ([IO.Path]::GetTempPath()) "sc-codex-gh-$Issue.txt"
        $ErrorActionPreference = 'Continue'
        $json = & gh issue view $Issue --repo $script:PipelineRepo --json number,title,state,body,labels,comments 2>$ghErrors
        $ErrorActionPreference = 'Stop'
        $ghMessage = Get-Content -LiteralPath $ghErrors -Raw -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $ghErrors -Force -ErrorAction SilentlyContinue
        if ($LASTEXITCODE -ne 0) { throw "gh could not read issue #${Issue}:`n$ghMessage" }
        $ticket = ($json -join "`n") | ConvertFrom-Json
    }
    if ($ticket.number -ne $Issue) { throw "The ticket read is #$($ticket.number), not #$Issue." }
    Assert-CodexTicket $ticket

    $codex = if ($env:CODEX_EXE) { $env:CODEX_EXE } else { (Get-Command codex.cmd -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1).Source }
    if (-not $codex -or -not (Test-Path -LiteralPath $codex)) { throw 'The Codex CLI was not found. Install it (npm install -g @openai/codex) or set CODEX_EXE.' }
} catch { Stop-WithError $_.Exception.Message }

$logDir = Join-Path $Path 'Logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$prefix = Join-Path $logDir "codex-$Issue"
$promptFile = "$prefix.prompt.md"
$eventsFile = "$prefix.jsonl"
$stderrFile = "$prefix.stderr.log"
$lastFile = "$prefix.last.json"
$resultFile = "$prefix.result.json"
# A stale file from an earlier run must never be read as this run's result.
foreach ($file in $promptFile, $eventsFile, $stderrFile, $lastFile, $resultFile) {
    Remove-Item -LiteralPath $file -Force -ErrorAction SilentlyContinue
}
[IO.File]::WriteAllText($promptFile, (New-CodexWorkerPrompt $ticket), (New-Object Text.UTF8Encoding $false))
$schema = Join-Path $PSScriptRoot 'codex-report.schema.json'
$refsBefore = Get-GitRefsSnapshot $Path

Write-Host "Running Codex on #${Issue}: $($ticket.title)"
Write-Host "  in $Path (log: $eventsFile)"
$timedOut = $false
$exitCode = -1
try {
    # The prompt goes in on stdin ('-'), so its length and quoting never hit the command line.
    $arguments = "exec --sandbox workspace-write --cd `"$Path`" --json --color never --output-schema `"$schema`" --output-last-message `"$lastFile`" -"
    $process = Start-Process -FilePath $codex -ArgumentList $arguments -PassThru -NoNewWindow `
        -RedirectStandardInput $promptFile -RedirectStandardOutput $eventsFile -RedirectStandardError $stderrFile
    $null = $process.Handle  # Windows PowerShell only keeps ExitCode if the handle was opened.
    if (-not $process.WaitForExit($TimeoutMinutes * 60 * 1000)) {
        # Kill the whole tree: codex.cmd starts node, which starts the sandboxed shells.
        & cmd /c "taskkill /PID $($process.Id) /T /F >nul 2>&1"
        $process.WaitForExit()
        $timedOut = $true
    } else {
        $exitCode = $process.ExitCode
    }
} catch {
    Stop-WithError "codex could not be started: $($_.Exception.Message)"
} finally {
    # Codex may have run Unity through the gate script, which rewrites these files. A
    # ticket that really changes one of them is not supported by the pipeline.
    try { Restore-EditorGeneratedFiles $Path } catch { Write-Host "WARNING: could not restore editor-generated files: $($_.Exception.Message)" }
}

$refsChanged = Compare-CheckoutSnapshot $refsBefore (Get-GitRefsSnapshot $Path)
$changed = Get-ChangedFiles $Path
$lastMessage = if (Test-Path -LiteralPath $lastFile) { Get-Content -LiteralPath $lastFile -Raw -Encoding utf8 } else { $null }
$verdict = Get-CodexVerdict -Events (Read-CodexEvents $eventsFile) -LastMessage $lastMessage -ExitCode $exitCode `
    -ChangedFiles $changed -RefsChanged $refsChanged -TimedOut:$timedOut
$report = $verdict.Report
$word = if ($verdict.Passed) { 'DONE' } else { 'FAIL' }

[ordered]@{
    issue          = $Issue
    verdict        = $word
    summary        = if ($report) { $report.summary } else { $null }
    tests          = if ($report) { $report.tests } else { $null }
    failedSteps    = if ($report) { @($report.failed_steps) } else { @() }
    problems       = @($verdict.Problems)
    changedFiles   = @($changed)
    failedCommands = @($verdict.FailedCommands)
    exitCode       = $exitCode
    timedOut       = $timedOut
    events         = $eventsFile
    stderr         = $stderrFile
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $resultFile -Encoding utf8

Write-Host ''
Write-Host "Changed files ($($changed.Count)):"
foreach ($line in $changed) { Write-Host "  $line" }
if ($verdict.FailedCommands.Count -gt 0) {
    Write-Host "Commands that exited non-zero during the run: $($verdict.FailedCommands.Count) (not a verdict on their own; see $eventsFile)"
}
if (-not $verdict.Passed) {
    Write-Host 'Problems:'
    foreach ($problem in $verdict.Problems) { Write-Host "  - $problem" }
}
if ($report) {
    Write-Host "SUMMARY: $($report.summary)"
    Write-Host "TESTS: $($report.tests)"
}
Write-Host "CODEX: $word"
if ($verdict.Passed) { exit 0 }
exit 1
