# Shared helpers for the autonomous ticket pipeline. Dot-source this file:
#   . (Join-Path $PSScriptRoot 'PipelineCommon.ps1')
# Every pipeline step that touches a checkout calls Assert-PipelineWorkingCopy first,
# so nothing the pipeline does can land in the repo owner's own checkout.

$script:PipelineMarkerName = 'star-cartel-pipeline'
$script:PipelineRepoUrl = 'https://github.com/tuna-d/project-star-cartel.git'
$script:PipelineScriptsRoot = $PSScriptRoot
# Tracked files the Unity Editor rewrites every time it opens the project. The VS Code
# package puts the folder name into dotnet.defaultSolution, so in a folder called
# star-cartel-pipeline the file always differs from what is committed.
$script:EditorGeneratedFiles = @('.vscode/settings.json')
# Untracked files the Unity Editor creates in a project that does not have them yet.
$script:EditorCreatedFiles = @('ProjectSettings/SceneTemplateSettings.json')

# The dedicated working copy: $env:STAR_CARTEL_PIPELINE_DIR, or a folder named
# star-cartel-pipeline next to the checkout these scripts are run from.
function Get-PipelineWorkingCopyPath {
    if ($env:STAR_CARTEL_PIPELINE_DIR) { return $env:STAR_CARTEL_PIPELINE_DIR }
    $repoRoot = Split-Path -Parent (Split-Path -Parent $script:PipelineScriptsRoot)
    return Join-Path (Split-Path -Parent $repoRoot) 'star-cartel-pipeline'
}

# The marker lives inside .git, so it is never committed and never shows up in a diff.
# Only setup-working-copy.ps1 writes it, and only into a clone it just made.
function Get-PipelineMarkerPath([string]$Path) { Join-Path $Path ".git\$script:PipelineMarkerName" }

function Test-PipelineMarker([string]$Path) {
    (Test-Path -LiteralPath (Join-Path $Path '.git') -PathType Container) -and
    (Test-Path -LiteralPath (Get-PipelineMarkerPath $Path) -PathType Leaf)
}

# Throws unless $Path is the pipeline's own full clone. The owner's checkout has no
# marker, and a git worktree has a .git file instead of a folder, so both are refused.
function Assert-PipelineWorkingCopy([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Container)) {
        throw "Pipeline guard: '$Path' does not exist. Create it with tools/pipeline/setup-working-copy.ps1."
    }
    if (-not (Test-Path -LiteralPath (Join-Path $Path '.git') -PathType Container)) {
        throw "Pipeline guard: '$Path' is not a git clone (no .git folder; worktrees are not allowed)."
    }
    if (-not (Test-PipelineMarker $Path)) {
        throw "Pipeline guard: '$Path' is not the pipeline working copy (no .git\$script:PipelineMarkerName marker). Refusing to touch it; it may be the owner's checkout."
    }
}

# Unity.exe for the project's editor version: $env:UNITY_EXE, or the Unity Hub install.
function Get-UnityExe([string]$ProjectPath) {
    if ($env:UNITY_EXE) {
        if (-not (Test-Path -LiteralPath $env:UNITY_EXE)) { throw "UNITY_EXE points to a missing file: $env:UNITY_EXE" }
        return $env:UNITY_EXE
    }
    $versionFile = Join-Path $ProjectPath 'ProjectSettings\ProjectVersion.txt'
    $line = Get-Content -LiteralPath $versionFile | Where-Object { $_ -like 'm_EditorVersion:*' } | Select-Object -First 1
    if (-not $line) { throw "No m_EditorVersion in $versionFile" }
    $version = $line.Split(':')[1].Trim()
    $exe = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$version\Editor\Unity.exe"
    if (-not (Test-Path -LiteralPath $exe)) { throw "Unity $version not found at $exe. Install it with Unity Hub or set UNITY_EXE." }
    return $exe
}

# True while an Editor (or another batchmode run) has the project open: Unity holds
# Temp\UnityLockfile open for as long as the project is loaded.
function Test-UnityProjectOpen([string]$ProjectPath) {
    $lockfile = Join-Path $ProjectPath 'Temp\UnityLockfile'
    if (-not (Test-Path -LiteralPath $lockfile)) { return $false }
    try {
        $stream = [IO.File]::Open($lockfile, 'Open', 'ReadWrite', 'None')
        $stream.Close()
        return $false
    } catch { return $true }
}

# Runs git in $Path and throws on a non-zero exit code. Returns its output lines.
# Windows PowerShell turns git's stderr progress into errors under 'Stop', so only the
# exit code decides failure here. A trailing backslash is trimmed because Windows
# PowerShell would let it escape the closing quote of a path with spaces.
function Invoke-Git([string]$Path, [string[]]$Arguments) {
    $ErrorActionPreference = 'Continue'
    $Path = $Path.TrimEnd('\')
    $output = & git -C $Path @Arguments 2>&1
    if ($LASTEXITCODE -ne 0) { throw "git $($Arguments -join ' ') failed in '$Path':`n$($output -join "`n")" }
    return $output | ForEach-Object { "$_" }
}

# Puts the editor-generated files back to HEAD and deletes the editor-created ones that
# are not tracked, so a Unity run does not leave the working copy looking dirty.
# Guarded: never runs on the owner's checkout.
function Restore-EditorGeneratedFiles([string]$Path) {
    Assert-PipelineWorkingCopy $Path
    Invoke-Git $Path (@('checkout', 'HEAD', '--') + $script:EditorGeneratedFiles) | Out-Null
    foreach ($file in $script:EditorCreatedFiles) {
        $tracked = Invoke-Git $Path @('ls-files', '--', $file)
        if (-not $tracked) { Remove-Item -LiteralPath (Join-Path $Path $file) -Force -ErrorAction SilentlyContinue }
    }
}

# A read-only fingerprint of a checkout: HEAD, branch, status, the full diff against
# HEAD and the content of every untracked file. Ignored files (Library, Temp, Logs)
# are left out because a running Editor rewrites them all the time.
function Get-CheckoutSnapshot([string]$Path) {
    $ErrorActionPreference = 'Continue'
    $sha = [Security.Cryptography.SHA256]::Create()
    $hash = { param([byte[]]$bytes) [BitConverter]::ToString($sha.ComputeHash($bytes)) }
    $head = & git -C $Path --no-optional-locks rev-parse HEAD 2>$null
    $branch = & git -C $Path --no-optional-locks rev-parse --abbrev-ref HEAD 2>$null
    $status = @(& git -C $Path --no-optional-locks status --porcelain=v1 --untracked-files=all)
    $diff = (& git -C $Path --no-optional-locks diff HEAD --binary 2>$null) -join "`n"
    $entries = [ordered]@{
        'HEAD'   = "$head"
        'branch' = "$branch"
        'status' = ($status -join "`n")
        'diff'   = (& $hash ([Text.Encoding]::UTF8.GetBytes($diff)))
    }
    foreach ($line in $status | Where-Object { $_ -like '`?`? *' }) {
        $file = Join-Path $Path $line.Substring(3).Trim('"')
        if (Test-Path -LiteralPath $file -PathType Leaf) {
            $entries["untracked:$($line.Substring(3))"] = (& $hash ([IO.File]::ReadAllBytes($file)))
        }
    }
    return $entries
}

# Names of the snapshot entries that differ; empty when the checkout is unchanged.
function Compare-CheckoutSnapshot($Before, $After) {
    $keys = @($Before.Keys) + @($After.Keys) | Sort-Object -Unique
    return @($keys | Where-Object { $Before[$_] -ne $After[$_] })
}

# A red suite result with no tests, the shape Read-TestResults returns. Callers set
# Problem, or fill it in from a results file.
function New-SuiteResult([string]$Suite, [string]$Problem) {
    [ordered]@{ Suite = $Suite; Passed = $false; Total = 0; Failed = 0; Skipped = 0; FailedTests = @(); Problem = $Problem }
}

# The verdict on one Unity test run, from its NUnit results file and Unity's exit code.
# Green only when every sign agrees: Unity exited 0, the file exists and parses, it ran
# at least one test, none failed and the run's result is Passed. Anything else is red,
# so a run that never happened can never be mistaken for a passing one.
function Read-TestResults([string]$Suite, [string]$ResultsFile, [int]$UnityExitCode) {
    $result = New-SuiteResult $Suite
    if (-not (Test-Path -LiteralPath $ResultsFile -PathType Leaf)) {
        $result.Problem = "Unity wrote no results file (exit code $UnityExitCode). Compile errors or a crash are likely; see the log."
        return [pscustomobject]$result
    }
    try { [xml]$xml = Get-Content -LiteralPath $ResultsFile -Raw -Encoding utf8 }
    catch {
        $result.Problem = "The results file could not be read: $($_.Exception.Message)"
        return [pscustomobject]$result
    }
    $run = $xml.SelectSingleNode('/test-run')
    if (-not $run) {
        $result.Problem = 'The results file has no test-run element.'
        return [pscustomobject]$result
    }
    $result.Total = [int]$run.GetAttribute('total')
    $result.Failed = [int]$run.GetAttribute('failed')
    $result.Skipped = [int]$run.GetAttribute('skipped')
    $result.FailedTests = @($xml.SelectNodes("//test-case[starts-with(@result, 'Failed')]") | ForEach-Object {
        $message = $_.SelectSingleNode('failure/message')
        $firstLine = if ($message) { @($message.InnerText -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ }) | Select-Object -First 1 }
        [pscustomobject]@{ Name = $_.GetAttribute('fullname'); Message = "$firstLine" }
    })
    $runResult = $run.GetAttribute('result')
    if ($result.FailedTests.Count -gt 0 -or $result.Failed -gt 0) {
        $result.Problem = "$([Math]::Max($result.Failed, $result.FailedTests.Count)) test(s) failed."
    } elseif ($runResult -notlike 'Passed*') {
        $result.Problem = "The run's result is '$runResult' although no test case failed (a setup or teardown failure?)."
    } elseif ($result.Total -eq 0) {
        $result.Problem = 'The run contains no tests.'
    } elseif ($UnityExitCode -ne 0) {
        $result.Problem = "Unity exited with exit code $UnityExitCode although the results file says passed."
    } else {
        $result.Passed = $true
    }
    return [pscustomobject]$result
}
