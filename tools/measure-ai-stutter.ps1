# Repeats the AI-turn stutter measurement: runs the development Windows build through a scripted game of AI Players only
# and prints the [Frame spike] lines and the summary the build wrote (see FrameSpikeLog, AIOnlyBaselineRun).
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/unity.ps1 -Name build-dev -Extra "-executeMethod","StarCartel.EditorTools.WindowsBuild.BuildFromCommandLine","-development"
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/measure-ai-stutter.ps1 -Seed 1 -Players 3 -Difficulty normal
# The game plays at the AI speed in the player's settings (PlayerPrefs, Normal unless changed), so use the same one before
# and after a fix. Needs a real display: frame times are not measured headless. The log goes to Logs/ai-stutter.log.

param(
    [string]$Exe = "Builds/Windows/StarCartel.exe",
    [int]$Seed = 1,
    [ValidateRange(2, 5)][int]$Players = 3,
    [ValidateSet("easy", "normal", "hard")][string]$Difficulty = "normal",
    [int]$Turns = 0,   # stop after this many AI turns; 0 = play until the game ends
    [int]$TimeoutMinutes = 40
)

$root = Split-Path -Parent $PSScriptRoot
$exePath = Join-Path $root $Exe
if (-not (Test-Path $exePath)) { throw "No build at $exePath. Build with -development first (see the header of this script)." }
$logs = Join-Path $root "Logs"
New-Item -ItemType Directory -Force -Path $logs | Out-Null
$log = Join-Path $logs "ai-stutter.log"
if (Test-Path $log) { Remove-Item $log }

$arguments = @("-screen-fullscreen", "0", "-screen-width", "1920", "-screen-height", "1080", "-logFile", $log,
    "-ai-only-baseline", "-ai-only-seed", $Seed, "-ai-only-players", $Players, "-ai-only-difficulty", $Difficulty)
if ($Turns -gt 0) { $arguments += @("-ai-only-turns", $Turns) }
# Quote every argument: the checkout path has spaces.
$argLine = ($arguments | ForEach-Object { '"' + $_ + '"' }) -join ' '
$process = Start-Process -FilePath $exePath -ArgumentList $argLine -PassThru
$timedOut = -not $process.WaitForExit($TimeoutMinutes * 60 * 1000)
if ($timedOut) {
    $process.Kill()
    $process.WaitForExit()
}

Get-Content $log | Select-String -Pattern "^\[Frame spike" | ForEach-Object { $_.Line }
$timings = @(Get-Content $log | Select-String -Pattern "^\[AI timing\]")
Write-Host ("[AI timing] decisions: {0}" -f $timings.Count)
if ($timedOut) { throw "Timed out after $TimeoutMinutes minutes; see $log." }
if ($process.ExitCode -ne 0) { throw "AI-only baseline run exited with code $($process.ExitCode); see $log." }
