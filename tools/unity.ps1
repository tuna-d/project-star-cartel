# Runs the Unity Editor in batch mode on this checkout and, for a test run, prints the result summary.
# Use it for every command-line Unity run, from any shell (Codex shells included). Run from the repository root:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/unity.ps1 -Tests EditMode
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/unity.ps1 -Tests PlayMode -Filter "StarCartel.Tests.HoloFloorScreenTests|StarCartel.Tests.ScreenshotTool"
# Results go to Logs/<Name>.xml and Logs/<Name>.log (Name defaults to the platform). The exit code is Unity's: 0 = all passed.
# PlayMode runs with graphics (the ScreenshotTool needs them); EditMode runs with -nographics.
# The Unity Editor must not have this same checkout open; another worktree may be open.

param(
    [ValidateSet("EditMode", "PlayMode")][string]$Tests,
    [string]$Filter,
    [string]$Name,
    [string]$ProjectPath = (Split-Path -Parent $PSScriptRoot),
    [string]$UnityExe = "C:\Program Files\Unity\Hub\Editor\6000.3.19f1\Editor\Unity.exe",
    [string[]]$Extra = @()
)

# Some agent shells start without these Windows variables; without them Unity's Package Manager stops with
# 'The "path" argument must be of type string. Received undefined' before any test runs.
if (-not $env:ALLUSERSPROFILE) { $env:ALLUSERSPROFILE = 'C:\ProgramData' }
if (-not $env:PUBLIC) { $env:PUBLIC = 'C:\Users\Public' }
if (-not $env:CommonProgramFiles) { $env:CommonProgramFiles = 'C:\Program Files\Common Files' }
if (-not ${env:CommonProgramFiles(x86)}) { ${env:CommonProgramFiles(x86)} = 'C:\Program Files (x86)\Common Files' }
if (-not $env:CommonProgramW6432) { $env:CommonProgramW6432 = 'C:\Program Files\Common Files' }
if (-not $env:COMPUTERNAME) { $env:COMPUTERNAME = [System.Environment]::MachineName }
if (-not $env:OS) { $env:OS = 'Windows_NT' }

$ProjectPath = (Resolve-Path $ProjectPath).Path
if (-not (Test-Path (Join-Path $ProjectPath "Library"))) {
    Write-Host "No Library in $ProjectPath. Run tools/provision-library.ps1 first, or Unity imports everything from scratch (slow)."
}
$logs = Join-Path $ProjectPath "Logs"
New-Item -ItemType Directory -Force -Path $logs | Out-Null
if (-not $Name) { $Name = if ($Tests) { $Tests } else { "unity" } }
$results = Join-Path $logs "$Name.xml"
$log = Join-Path $logs "$Name.log"

$arguments = @("-batchmode", "-projectPath", $ProjectPath, "-logFile", $log)
if ($Tests -ne "PlayMode") { $arguments += "-nographics" }
if ($Tests) {
    if (Test-Path $results) { Remove-Item $results }
    $arguments += @("-runTests", "-testPlatform", $Tests, "-testResults", $results)
    if ($Filter) { $arguments += @("-testFilter", $Filter) }
} else { $arguments += "-quit" }
$arguments += $Extra

# Unity.exe is a GUI-subsystem program, so wait for it explicitly; quote every argument for paths with spaces.
$argLine = ($arguments | ForEach-Object { '"' + ($_ -replace '"', '\"') + '"' }) -join ' '
$process = Start-Process -FilePath $UnityExe -ArgumentList $argLine -NoNewWindow -Wait -PassThru
$code = $process.ExitCode

if ($Tests -and (Test-Path $results)) {
    & (Join-Path $PSScriptRoot "test-summary.ps1") $results
} elseif ($code -ne 0) {
    Write-Host "Unity exited with $code and wrote no results. Last errors in ${log}:"
    Select-String -Path $log -Pattern "error [A-Z]+[0-9]+|Aborting batchmode|Failed to resolve packages|Scripts have compiler errors" |
        Select-Object -First 15 | ForEach-Object { "  " + $_.Line.Trim() }
}
exit $code
