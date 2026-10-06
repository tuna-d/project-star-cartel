# Plain-PowerShell tests for the gate script. No Pester and no Unity needed: the
# verdict is checked on fixture result files, and run-gates.ps1 is checked only on the
# paths where it must refuse before ever starting Unity.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/tests/Gates.Tests.ps1
# Exits 0 when every check passes, 1 otherwise.

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\PipelineCommon.ps1')
$gateScript = Join-Path $PSScriptRoot '..\run-gates.ps1'

$script:failures = 0
function Check([string]$name, [scriptblock]$body) {
    try { & $body; Write-Host "PASS  $name" }
    catch { $script:failures++; Write-Host "FAIL  $name -- $($_.Exception.Message)" }
}
function Assert-True($condition, [string]$message) { if (-not $condition) { throw $message } }
function New-TempDir {
    $dir = Join-Path ([IO.Path]::GetTempPath()) ("sc-gates-test-" + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    return $dir
}
function New-ResultsFile([string]$dir, [string]$name, [string]$runResult, [int]$total, [int]$failed, [string]$cases) {
    $file = Join-Path $dir $name
    $passed = $total - $failed
    $xml = @"
<?xml version="1.0" encoding="utf-8"?>
<test-run id="2" testcasecount="$total" result="$runResult" total="$total" passed="$passed" failed="$failed" skipped="0">
  <test-suite type="TestSuite" name="Star Cartel" result="$runResult" total="$total" passed="$passed" failed="$failed">
$cases
  </test-suite>
</test-run>
"@
    Set-Content -LiteralPath $file -Value $xml -Encoding utf8
    return $file
}
$passingCase = '<test-case name="Draws" fullname="StarCartel.Tests.TurnTests.Draws" result="Passed" />'
$failingCase = @'
<test-case name="PaysRent" fullname="StarCartel.Tests.RentTests.PaysRent" result="Failed">
  <failure>
    <message><![CDATA[  Expected: 3
  But was:  2
]]></message>
    <stack-trace><![CDATA[at StarCartel.Tests.RentTests.PaysRent ()]]></stack-trace>
  </failure>
</test-case>
'@
# Runs run-gates.ps1 in a child PowerShell, as the orchestrator would, and returns its
# exit code and output.
function Invoke-GateScript([string]$path) {
    # Under 'Stop', Windows PowerShell would turn any stderr line of the child into an error.
    $ErrorActionPreference = 'Continue'
    $output = & powershell -NoProfile -ExecutionPolicy Bypass -File $gateScript -Path $path 2>&1 | ForEach-Object { "$_" }
    return @{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
}
function New-MarkedRepo {
    $dir = New-TempDir
    git -C $dir init --quiet 2>$null | Out-Null
    Set-Content -Path (Join-Path $dir '.git\star-cartel-pipeline') -Value 'test' -Encoding ascii
    return $dir
}

$fixtures = New-TempDir
$repos = @()
try {
    Check 'a passing run is green with its counts' {
        $file = New-ResultsFile $fixtures 'pass.xml' 'Passed' 2 0 ($passingCase + $passingCase)
        $r = Read-TestResults -Suite 'EditMode' -ResultsFile $file -UnityExitCode 0
        Assert-True $r.Passed "expected green: $($r.Problem)"
        Assert-True ($r.Total -eq 2 -and $r.Failed -eq 0) "unexpected counts $($r.Total)/$($r.Failed)"
    }
    Check 'a failing test makes the run red and is named with its message' {
        $file = New-ResultsFile $fixtures 'fail.xml' 'Failed' 2 1 ($passingCase + $failingCase)
        $r = Read-TestResults -Suite 'EditMode' -ResultsFile $file -UnityExitCode 2
        Assert-True (-not $r.Passed) 'expected red'
        Assert-True ($r.FailedTests.Count -eq 1) "expected one failing test, got $($r.FailedTests.Count)"
        Assert-True ($r.FailedTests[0].Name -eq 'StarCartel.Tests.RentTests.PaysRent') "wrong name $($r.FailedTests[0].Name)"
        Assert-True ($r.FailedTests[0].Message -eq 'Expected: 3') "wrong message '$($r.FailedTests[0].Message)'"
    }
    Check 'a missing results file is red, never green' {
        $r = Read-TestResults -Suite 'PlayMode' -ResultsFile (Join-Path $fixtures 'missing.xml') -UnityExitCode 0
        Assert-True (-not $r.Passed) 'expected red'
        Assert-True ($r.Problem -like '*no results file*') "unexpected problem '$($r.Problem)'"
    }
    Check 'an unreadable results file is red' {
        $file = Join-Path $fixtures 'broken.xml'
        Set-Content -LiteralPath $file -Value '<test-run result="Passed"' -Encoding ascii
        $r = Read-TestResults -Suite 'EditMode' -ResultsFile $file -UnityExitCode 0
        Assert-True (-not $r.Passed) 'expected red'
    }
    Check 'a run with zero tests is red' {
        $file = New-ResultsFile $fixtures 'empty.xml' 'Passed' 0 0 ''
        $r = Read-TestResults -Suite 'EditMode' -ResultsFile $file -UnityExitCode 0
        Assert-True (-not $r.Passed) 'expected red'
        Assert-True ($r.Problem -like '*no tests*') "unexpected problem '$($r.Problem)'"
    }
    Check 'a non-zero Unity exit code is red even when the file says passed' {
        $file = New-ResultsFile $fixtures 'pass-exit.xml' 'Passed' 1 0 $passingCase
        $r = Read-TestResults -Suite 'EditMode' -ResultsFile $file -UnityExitCode 1
        Assert-True (-not $r.Passed) 'expected red'
        Assert-True ($r.Problem -like '*exit code 1*') "unexpected problem '$($r.Problem)'"
    }
    Check 'a failed run with no failing test-case still reports the run as red' {
        $file = New-ResultsFile $fixtures 'setup-fail.xml' 'Failed(Child)' 1 0 $passingCase
        $r = Read-TestResults -Suite 'EditMode' -ResultsFile $file -UnityExitCode 2
        Assert-True (-not $r.Passed) 'expected red'
    }

    Check 'the gate refuses a missing working copy with the could-not-run code' {
        $r = Invoke-GateScript (Join-Path $fixtures 'no-such-copy')
        Assert-True ($r.ExitCode -eq 2) "exit code $($r.ExitCode): $($r.Output)"
        Assert-True ($r.Output -like '*GATES: ERROR*') "no ERROR line: $($r.Output)"
        Assert-True ($r.Output -notlike '*GATES: PASS*') 'reported green'
    }
    Check 'the gate refuses a checkout without the pipeline marker' {
        $plain = New-TempDir; $script:repos += $plain
        git -C $plain init --quiet 2>$null | Out-Null
        $r = Invoke-GateScript $plain
        Assert-True ($r.ExitCode -eq 2) "exit code $($r.ExitCode): $($r.Output)"
        Assert-True ($r.Output -like '*not the pipeline working copy*') "unexpected output: $($r.Output)"
    }
    Check 'the gate refuses a working copy with no Unity project in it' {
        $repo = New-MarkedRepo; $script:repos += $repo
        $r = Invoke-GateScript $repo
        Assert-True ($r.ExitCode -eq 2) "exit code $($r.ExitCode): $($r.Output)"
        Assert-True ($r.Output -like '*no Unity project*') "unexpected output: $($r.Output)"
    }
    Check 'the gate refuses a working copy that Unity has open' {
        $repo = New-MarkedRepo; $script:repos += $repo
        New-Item -ItemType Directory -Path (Join-Path $repo 'ProjectSettings'), (Join-Path $repo 'Temp') | Out-Null
        Set-Content -Path (Join-Path $repo 'ProjectSettings\ProjectVersion.txt') -Value 'm_EditorVersion: 0.0.0f0' -Encoding ascii
        $lock = [IO.File]::Open((Join-Path $repo 'Temp\UnityLockfile'), 'Create', 'ReadWrite', 'None')
        try { $r = Invoke-GateScript $repo } finally { $lock.Close() }
        Assert-True ($r.ExitCode -eq 2) "exit code $($r.ExitCode): $($r.Output)"
        Assert-True ($r.Output -like '*has the project open*') "unexpected output: $($r.Output)"
    }
} finally {
    foreach ($d in @($fixtures) + $script:repos) { Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue }
}

if ($script:failures -gt 0) { Write-Host "$script:failures check(s) failed"; exit 1 }
Write-Host 'All checks passed'
exit 0
