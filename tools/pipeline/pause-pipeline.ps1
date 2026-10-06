<#
.SYNOPSIS
Pauses the ticket pipeline between tickets, resumes it, or says whether it is paused.

.DESCRIPTION
The orchestrator checks the pause before it selects each ticket (the first one too). A
pause never interrupts a ticket that is being built: the ticket in progress is finished
(merged, or handed to a human), and then the run stops with the outcome "paused" and
notifies the owner. To go on, resume and start the pipeline again.

The pause is the file Logs\pipeline.pause in the pipeline working copy. Logs is ignored
by git, so the file never makes the working copy dirty. The script can be run from the
owner's own checkout: like the other steps it finds the working copy by itself.

The last line is "PAUSE: ON" or "PAUSE: OFF" (exit code 0), or "PAUSE: ERROR" (exit
code 2) when there is no working copy.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/pause-pipeline.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/pause-pipeline.ps1 -Resume
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/pause-pipeline.ps1 -Status
#>
param(
    # Lift the pause.
    [switch]$Resume,
    # Only report whether the pipeline is paused.
    [switch]$Status,
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

try {
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path
    $pauseFile = Join-Path $Path 'Logs\pipeline.pause'

    if ($Resume) {
        if (Test-Path -LiteralPath $pauseFile) { Remove-Item -LiteralPath $pauseFile -Force }
        Write-Host 'The pipeline is not paused. Start it again to go on.'
    } elseif (-not $Status) {
        New-Item -ItemType Directory -Force -Path (Split-Path -Parent $pauseFile) | Out-Null
        Set-Content -LiteralPath $pauseFile -Value 'Paused by the owner: the pipeline stops before it selects the next ticket. Lift it with pause-pipeline.ps1 -Resume.' -Encoding utf8
        Write-Host 'The pipeline stops before the next ticket. Lift the pause with -Resume.'
    }
} catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    Write-Host 'PAUSE: ERROR'
    exit 2
}

Write-Host "PAUSE: $(if (Test-Path -LiteralPath $pauseFile) { 'ON' } else { 'OFF' })"
exit 0
