# Prints the totals of a Unity Test Runner results file and each failed test with its message.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/test-summary.ps1 Logs/PlayMode.xml
# tools/unity.ps1 calls it after every test run.

param([Parameter(Mandatory = $true)][string]$Results, [int]$MessageLength = 400)

[xml]$xml = Get-Content -Raw -Encoding utf8 $Results
$run = $xml.'test-run'
"{0}: {1} total, {2} passed, {3} failed, {4} skipped" -f (Split-Path -Leaf $Results), $run.total, $run.passed, $run.failed, $run.skipped
foreach ($case in $xml.SelectNodes("//test-case[@result='Failed']")) {
    "FAILED {0}" -f $case.fullname
    $message = [string]$case.failure.message.'#cdata-section'
    if (-not $message) { $message = [string]$case.failure.message }
    $message = ($message -replace "\s+", " ").Trim()
    if ($message.Length -gt $MessageLength) { $message = $message.Substring(0, $MessageLength) + "..." }
    "  $message"
}
