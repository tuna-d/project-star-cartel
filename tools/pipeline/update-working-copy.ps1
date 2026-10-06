<#
.SYNOPSIS
Brings the pipeline working copy up to date with the latest origin/development.

.DESCRIPTION
Run between tickets. Fetches origin, checks out development and fast-forwards it.
Library, Temp and Logs are ignored by git, so the imported Library is kept as it is.
Tracked files that Unity rewrites on every open ($EditorGeneratedFiles in
PipelineCommon.ps1) are restored first. Apart from those, the script never discards
work: if the working copy has local changes, or development cannot be fast-forwarded,
it stops and says so.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/update-working-copy.ps1
#>
param(
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
$Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
Assert-PipelineWorkingCopy $Path

if (Test-UnityProjectOpen $Path) { throw "Unity has $Path open. Wait for it to close before updating." }

Restore-EditorGeneratedFiles $Path
$dirty = Invoke-Git $Path @('status', '--porcelain=v1', '--untracked-files=all')
if ($dirty) {
    throw "The working copy at $Path has local changes; not updating so nothing is lost:`n$($dirty -join "`n")"
}

Invoke-Git $Path @('fetch', 'origin', '--prune') | Out-Null
Invoke-Git $Path @('checkout', 'development') | Out-Null
Invoke-Git $Path @('merge', '--ff-only', 'origin/development') | Out-Null

$head = Invoke-Git $Path @('log', '-1', '--format=%h %s')
Write-Host "Working copy at $Path is on development: $head"
