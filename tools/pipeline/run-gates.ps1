<#
.SYNOPSIS
Runs the gates (EditMode and PlayMode tests) in the pipeline working copy.

.DESCRIPTION
Runs each suite with the batchmode command documented in CLAUDE.md, reads its NUnit
results file and prints one line per suite plus the names of the failing tests. The
last line is always one of:

  GATES: PASS    exit code 0  every suite ran and every test passed
  GATES: FAIL    exit code 1  a suite is red (failing tests, compile errors, no results
                              file, zero tests, a non-zero Unity exit code, the timeout,
                              or Unity opened the project between suites)
  GATES: ERROR   exit code 2  the gates could not run: the working copy is missing, is
                              not the pipeline's, has no Unity project, Unity is not
                              installed, or Unity has it open (an Editor or another
                              batchmode run)

Every suite runs even when an earlier one is red, so the list of failing tests is
complete. Results and logs are written to Logs\gates-<suite>.xml and .log in the
working copy (ignored by git). The editor-generated files are restored afterwards.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/run-gates.ps1
#>
param(
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path,
    # Which suites to run, in order. Workers can run just one for a quicker check; the
    # orchestrator always runs both.
    [ValidateSet('EditMode', 'PlayMode')]
    [string[]]$Suites = @('EditMode', 'PlayMode'),
    # A suite that runs longer than this is killed and counted as red.
    [int]$TimeoutMinutes = 30
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

function Stop-WithError([string]$message) {
    Write-Host "ERROR: $message"
    Write-Host 'GATES: ERROR'
    exit 2
}

try {
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path
    if (-not (Test-Path -LiteralPath (Join-Path $Path 'ProjectSettings\ProjectVersion.txt') -PathType Leaf)) {
        throw "'$Path' has no Unity project (no ProjectSettings\ProjectVersion.txt)."
    }
    if (Test-UnityProjectOpen $Path) {
        throw "Unity has the project open at '$Path' (an Editor or another batchmode run). Close it and run the gates again."
    }
    $unity = Get-UnityExe $Path
} catch { Stop-WithError $_.Exception.Message }

$logDir = Join-Path $Path 'Logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$results = @()
try {
    foreach ($suite in $Suites) {
        $resultsFile = Join-Path $logDir "gates-$($suite.ToLowerInvariant()).xml"
        $log = Join-Path $logDir "gates-$($suite.ToLowerInvariant()).log"
        # A stale file from an earlier run must never be read as this run's result.
        Remove-Item -LiteralPath $resultsFile -Force -ErrorAction SilentlyContinue
        if (Test-UnityProjectOpen $Path) {
            $results += [pscustomobject](New-SuiteResult $suite "Not run: Unity opened the project at '$Path' while the gates were running.")
            break
        }

        Write-Host "Running $suite tests in $Path ..."
        $started = Get-Date
        $arguments = "-batchmode -projectPath `"$Path`" -runTests -testPlatform $suite -testResults `"$resultsFile`" -logFile `"$log`""
        $process = Start-Process -FilePath $unity -ArgumentList $arguments -PassThru -NoNewWindow
        $null = $process.Handle  # Windows PowerShell only keeps ExitCode if the handle was opened.
        if (-not $process.WaitForExit($TimeoutMinutes * 60 * 1000)) {
            # Kill the whole tree: Unity's helper processes would otherwise keep the project locked.
            & cmd /c "taskkill /PID $($process.Id) /T /F >nul 2>&1"
            $process.WaitForExit()
            $result = [pscustomobject](New-SuiteResult $suite "Killed after the $TimeoutMinutes minute timeout.")
        } else {
            $result = Read-TestResults -Suite $suite -ResultsFile $resultsFile -UnityExitCode $process.ExitCode
        }
        $result | Add-Member -NotePropertyName Seconds -NotePropertyValue ([int]((Get-Date) - $started).TotalSeconds)
        $result | Add-Member -NotePropertyName Log -NotePropertyValue $log
        $results += $result
    }
} finally {
    try { Restore-EditorGeneratedFiles $Path } catch { Write-Host "WARNING: could not restore editor-generated files: $($_.Exception.Message)" }
}

Write-Host ''
foreach ($r in $results) {
    if ($r.Passed) {
        Write-Host "$($r.Suite): PASS  $($r.Total - $r.Skipped) passed, $($r.Skipped) skipped ($($r.Seconds)s)"
    } else {
        $where = if ($r.Log) { " ($($r.Seconds)s, log: $($r.Log))" } else { '' }
        Write-Host "$($r.Suite): FAIL  $($r.Problem)$where"
        foreach ($t in $r.FailedTests) {
            if ($t.Message) { Write-Host "  - $($t.Name): $($t.Message)" } else { Write-Host "  - $($t.Name)" }
        }
    }
}
if ($results.Count -eq 0 -or @($results | Where-Object { -not $_.Passed }).Count -gt 0) {
    Write-Host 'GATES: FAIL'
    exit 1
}
Write-Host 'GATES: PASS'
exit 0
