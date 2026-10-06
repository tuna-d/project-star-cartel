<#
.SYNOPSIS
Creates the pipeline's dedicated working copy and imports the Unity project in it once.

.DESCRIPTION
Makes a full clone (never a git worktree) of the GitHub repository on `development`,
marks it as the pipeline working copy, and opens it once in Unity batchmode so its own
Library is imported. Running it again on an existing working copy skips the clone and
only reopens the project, which reuses the imported Library.

The owner's checkout (the one this script is run from) is fingerprinted before and
after, and the script fails if anything in it changed.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/setup-working-copy.ps1
#>
param(
    # Where the working copy lives. Default: $env:STAR_CARTEL_PIPELINE_DIR, else
    # ..\star-cartel-pipeline next to this checkout.
    [string]$Path,
    # Clone and mark only, without opening the project in Unity.
    [switch]$SkipImport
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
$Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
$ownerCheckout = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))

if ($Path.TrimEnd('\') -ieq $ownerCheckout.TrimEnd('\')) {
    throw "Refusing to use the checkout this script is run from ($ownerCheckout) as the pipeline working copy."
}

$ownerIsPipeline = Test-PipelineMarker $ownerCheckout
if (-not $ownerIsPipeline) { $ownerBefore = Get-CheckoutSnapshot $ownerCheckout }

if (Test-Path -LiteralPath $Path) {
    Assert-PipelineWorkingCopy $Path
    Write-Host "Working copy already exists at $Path; skipping the clone."
} else {
    Write-Host "Cloning $script:PipelineRepoUrl (development) into $Path ..."
    Invoke-Git (Split-Path -Parent $Path) @('clone', '--branch', 'development', $script:PipelineRepoUrl, $Path) | Out-Null
    $marker = "Star Cartel pipeline working copy. Created $(Get-Date -Format o) by tools/pipeline/setup-working-copy.ps1."
    Set-Content -LiteralPath (Get-PipelineMarkerPath $Path) -Value $marker -Encoding ascii
    Assert-PipelineWorkingCopy $Path
}

if (-not $SkipImport) {
    if (Test-UnityProjectOpen $Path) { throw "Unity already has $Path open. Close it and run this again." }
    $unity = Get-UnityExe $Path
    $libraryExisted = Test-Path -LiteralPath (Join-Path $Path 'Library') -PathType Container
    $logDir = Join-Path $Path 'Logs'
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    $log = Join-Path $logDir 'pipeline-import.log'
    if ($libraryExisted) { Write-Host 'Opening the project in batchmode (reusing the existing Library) ...' }
    else { Write-Host 'Importing the project for the first time in batchmode. This can take a while ...' }
    $started = Get-Date
    $arguments = "-batchmode -nographics -quit -projectPath `"$Path`" -logFile `"$log`""
    $process = Start-Process -FilePath $unity -ArgumentList $arguments -Wait -PassThru -NoNewWindow
    $elapsed = [int]((Get-Date) - $started).TotalSeconds
    Restore-EditorGeneratedFiles $Path
    if ($process.ExitCode -ne 0) { throw "Unity import failed with exit code $($process.ExitCode) after ${elapsed}s. See $log." }
    Write-Host "Import finished in ${elapsed}s (Library $(if ($libraryExisted) { 'reused' } else { 'created' })). Log: $log"
}

if (-not $ownerIsPipeline) {
    $changed = Compare-CheckoutSnapshot $ownerBefore (Get-CheckoutSnapshot $ownerCheckout)
    if ($changed.Count -gt 0) { throw "The owner's checkout at $ownerCheckout changed during setup: $($changed -join ', ')" }
    Write-Host "Owner's checkout at $ownerCheckout verified unchanged."
}
Write-Host "Pipeline working copy ready at $Path"
