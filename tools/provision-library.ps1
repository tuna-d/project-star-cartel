# Gives this checkout (usually a fresh worktree) a complete Unity Library, so its first Unity run skips the full import.
# A Library is about 5 GB and drive C: has little room, so:
#   -From <worktree>  moves that worktree's Library here (same drive: instant, no extra disk). Use a worktree whose work
#                     is finished and whose Unity is not running.
#   no -From          copies the main checkout's Library, one copy at a time, only when the disk has room for it, and
#                     deletes a copy that did not finish (a partly copied Library gives bogus compile errors in PackageCache).
# Run from the repository root of the checkout that needs the Library:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/provision-library.ps1 -From "C:\...\t3-1234abcd"

param(
    [string]$From,
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [string]$MainCheckout = "C:\Users\Tunahan Demirel\Unity_Projects\star-cartel",
    [int]$SpareGB = 10
)

$ErrorActionPreference = "Stop"
$target = Join-Path (Resolve-Path $ProjectPath).Path "Library"
if (Test-Path $target) { "Library already present: $target"; exit 0 }

function Assert-NoUnityOn($path) {
    $full = (Resolve-Path $path).Path.TrimEnd('\').Replace('\', '/')
    $running = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" |
        Where-Object { $_.CommandLine -and $_.CommandLine.Replace('\', '/') -like "*$full*" }
    if ($running) { throw "Unity is running on $path (process $($running[0].ProcessId)); wait for it or pick another source." }
}

if ($From) {
    $source = Join-Path $From "Library"
    if (-not (Test-Path $source)) { throw "No Library in $From." }
    Assert-NoUnityOn $From
    Move-Item -Path $source -Destination $target
    "Moved $source -> $target"
    exit 0
}

$source = Join-Path $MainCheckout "Library"
if (-not (Test-Path $source)) { throw "No Library in the main checkout ($MainCheckout)." }

# One copy at a time: parallel copies once filled drive C: and crashed every agent.
$lock = Join-Path ([IO.Path]::GetTempPath()) "star-cartel-library-copy.lock"
$stream = $null
while (-not $stream) {
    try { $stream = [IO.File]::Open($lock, 'OpenOrCreate', 'ReadWrite', 'None') }
    catch { "Another Library copy is running; waiting..."; Start-Sleep -Seconds 20 }
}
try {
    $bytes = (Get-ChildItem -Recurse -File -Force $source | Measure-Object -Sum Length).Sum
    $drive = Get-PSDrive -Name ((Resolve-Path $ProjectPath).Path.Substring(0, 1))
    $needed = $bytes + $SpareGB * 1GB
    if ($drive.Free -lt $needed) {
        throw ("Not enough disk: the copy needs {0:N1} GB plus {1} GB spare, {2:N1} GB free. Move a Library from a finished worktree with -From instead." -f ($bytes / 1GB), $SpareGB, ($drive.Free / 1GB))
    }
    robocopy $source $target /E /NFL /NDL /NJH /NJS /NP /MT:16 | Out-Null
    if ($LASTEXITCODE -ge 8) { Remove-Item -Recurse -Force $target -ErrorAction SilentlyContinue; throw "robocopy failed ($LASTEXITCODE); the partial copy was deleted." }
    $copied = (Get-ChildItem -Recurse -File -Force $target | Measure-Object -Sum Length).Sum
    if ($copied -lt $bytes * 0.98) {
        Remove-Item -Recurse -Force $target -ErrorAction SilentlyContinue
        throw ("The copy is incomplete ({0:N1} of {1:N1} GB); it was deleted." -f ($copied / 1GB), ($bytes / 1GB))
    }
    "Copied {0:N1} GB: $source -> $target" -f ($copied / 1GB)
}
finally { $stream.Dispose() }
