<#
.SYNOPSIS
Keeps the computer from idle-sleeping while the ticket pipeline runs.

.DESCRIPTION
The orchestrator starts this at the beginning of a run and stops it at the end, whatever
the outcome. -Action Start launches a hidden holder process that asks Windows to keep the
system awake (SetThreadExecutionState with ES_SYSTEM_REQUIRED; the display may still
turn off) and writes its process id to Logs\pipeline-awake.lock in the working copy.
The holder lets go when the lock file is gone (-Action Stop removes it), or after
-MaxHours, so a run that died without stopping it does not keep the computer awake
for ever. A second Start while a holder runs keeps that holder.

It prevents idle sleep only: closing the lid or choosing Sleep still sleeps.

The last line is "AWAKE: ON" or "AWAKE: OFF" (exit code 0), or "AWAKE: ERROR" (exit
code 2) when there is no working copy or the holder did not start.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/keep-awake.ps1 -Action Start
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/keep-awake.ps1 -Action Stop
#>
param(
    # Start a holder, Stop it, or Hold (what the holder process itself runs).
    [ValidateSet('Start', 'Stop', 'Hold')]
    [string]$Action = 'Start',
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path,
    # The holder lets go after this long even if nobody stops it.
    [double]$MaxHours = 12,
    # How often the holder checks the lock file.
    [int]$PollSeconds = 20
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

function Get-Holder([string]$lock) {
    if (-not (Test-Path -LiteralPath $lock)) { return $null }
    $holderId = 0
    if (-not [int]::TryParse((Get-Content -LiteralPath $lock -Raw).Trim(), [ref]$holderId)) { return $null }
    $process = Get-Process -Id $holderId -ErrorAction SilentlyContinue
    if ($process -and $process.ProcessName -like 'powershell*') { return $process }
    return $null
}

try {
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path
    $lock = Join-Path $Path 'Logs\pipeline-awake.lock'

    switch ($Action) {
        'Hold' {
            Add-Type -Namespace StarCartel -Name Power -MemberDefinition '[DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint esFlags);'
            $ES_CONTINUOUS = [uint32]'0x80000000'
            $ES_SYSTEM_REQUIRED = [uint32]'0x00000001'
            $until = (Get-Date).AddHours($MaxHours)
            try {
                [StarCartel.Power]::SetThreadExecutionState($ES_CONTINUOUS -bor $ES_SYSTEM_REQUIRED) | Out-Null
                while ((Test-Path -LiteralPath $lock) -and (Get-Date) -lt $until) { Start-Sleep -Seconds $PollSeconds }
            } finally {
                [StarCartel.Power]::SetThreadExecutionState($ES_CONTINUOUS) | Out-Null
            }
            exit 0
        }
        'Start' {
            if (Get-Holder $lock) {
                Write-Host "Already kept awake by process $((Get-Content -LiteralPath $lock -Raw).Trim())."
            } else {
                New-Item -ItemType Directory -Force -Path (Split-Path -Parent $lock) | Out-Null
                Set-Content -LiteralPath $lock -Value '0' -Encoding ascii
                $holder = Start-Process -FilePath 'powershell' -WindowStyle Hidden -PassThru -ArgumentList @(
                    '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"",
                    '-Action', 'Hold', '-Path', "`"$Path`"", '-MaxHours', "$MaxHours", '-PollSeconds', "$PollSeconds")
                Set-Content -LiteralPath $lock -Value "$($holder.Id)" -Encoding ascii
                Start-Sleep -Seconds 1
                if ($holder.HasExited) { throw "The keep-awake holder exited at once (exit code $($holder.ExitCode))." }
                Write-Host "Kept awake by process $($holder.Id) until the run ends, at most $MaxHours hours."
            }
            Write-Host 'AWAKE: ON'
        }
        'Stop' {
            $holder = Get-Holder $lock
            if (Test-Path -LiteralPath $lock) { Remove-Item -LiteralPath $lock -Force }
            if ($holder) {
                if (-not $holder.WaitForExit(($PollSeconds + 10) * 1000)) { Stop-Process -Id $holder.Id -Force }
                Write-Host "Process $($holder.Id) no longer keeps the computer awake."
            }
            Write-Host 'AWAKE: OFF'
        }
    }
} catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    Write-Host 'AWAKE: ERROR'
    exit 2
}
exit 0
