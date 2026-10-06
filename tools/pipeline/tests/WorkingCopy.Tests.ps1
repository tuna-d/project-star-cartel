# Plain-PowerShell tests for the pipeline working-copy helpers. No Pester needed:
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/tests/WorkingCopy.Tests.ps1
# Exits 0 when every check passes, 1 otherwise.

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\PipelineCommon.ps1')

$script:failures = 0
function Check([string]$name, [scriptblock]$body) {
    try { & $body; Write-Host "PASS  $name" }
    catch { $script:failures++; Write-Host "FAIL  $name -- $($_.Exception.Message)" }
}
function Assert-True($condition, [string]$message) { if (-not $condition) { throw $message } }
function Assert-Throws([scriptblock]$body, [string]$expected) {
    $threw = $false
    try { & $body } catch { $threw = $true; Assert-True ($_.Exception.Message -like "*$expected*") "unexpected error: $($_.Exception.Message)" }
    Assert-True $threw "expected an error containing '$expected'"
}
function New-TempRepo {
    $dir = Join-Path ([IO.Path]::GetTempPath()) ("sc-pipeline-test-" + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    git -C $dir init --quiet 2>$null | Out-Null
    Set-Content -Path (Join-Path $dir 'tracked.txt') -Value 'tracked' -Encoding ascii
    git -C $dir add tracked.txt 2>$null | Out-Null
    git -C $dir -c user.name=test -c user.email=test@example.com commit --quiet -m init 2>$null | Out-Null
    return $dir
}

$plain = New-TempRepo
$marked = New-TempRepo
Set-Content -Path (Join-Path $marked '.git\star-cartel-pipeline') -Value 'test' -Encoding ascii
$notRepo = Join-Path ([IO.Path]::GetTempPath()) ("sc-pipeline-test-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $notRepo | Out-Null
$worktreeLike = New-TempRepo
Remove-Item -Recurse -Force (Join-Path $worktreeLike '.git')
Set-Content -Path (Join-Path $worktreeLike '.git') -Value 'gitdir: C:/elsewhere/.git/worktrees/x' -Encoding ascii

try {
    Check 'guard accepts a marked full clone' {
        Assert-PipelineWorkingCopy -Path $marked
    }
    Check 'guard refuses a clone without the marker (the owner''s checkout)' {
        Assert-Throws { Assert-PipelineWorkingCopy -Path $plain } 'not the pipeline working copy'
    }
    Check 'guard refuses the repository these scripts are run from when it is unmarked' {
        $repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..')).Path
        if (-not (Test-PipelineMarker -Path $repoRoot)) {
            Assert-Throws { Assert-PipelineWorkingCopy -Path $repoRoot } 'not the pipeline working copy'
        }
    }
    Check 'guard refuses a folder that is not a git repository' {
        Assert-Throws { Assert-PipelineWorkingCopy -Path $notRepo } 'not a git clone'
    }
    Check 'guard refuses a git worktree' {
        Assert-Throws { Assert-PipelineWorkingCopy -Path $worktreeLike } 'not a git clone'
    }
    Check 'guard refuses a missing folder' {
        Assert-Throws { Assert-PipelineWorkingCopy -Path (Join-Path $notRepo 'missing') } 'does not exist'
    }
    Check 'restoring editor-generated files refuses an unmarked checkout' {
        Assert-Throws { Restore-EditorGeneratedFiles -Path $plain } 'not the pipeline working copy'
    }
    Check 'restoring editor-generated files deletes the untracked ones Unity creates' {
        New-Item -ItemType Directory -Force -Path (Join-Path $marked '.vscode'), (Join-Path $marked 'ProjectSettings') | Out-Null
        Set-Content -Path (Join-Path $marked '.vscode\settings.json') -Value '{}' -Encoding ascii
        git -C $marked add .vscode/settings.json 2>$null | Out-Null
        git -C $marked -c user.name=test -c user.email=test@example.com commit --quiet -m vscode 2>$null | Out-Null
        Set-Content -Path (Join-Path $marked 'ProjectSettings\SceneTemplateSettings.json') -Value '{}' -Encoding ascii
        Restore-EditorGeneratedFiles -Path $marked
        $status = git -C $marked status --porcelain=v1 --untracked-files=all
        Assert-True (-not $status) "working copy still dirty: $status"
    }
    Check 'default working copy sits next to the owner checkout, not inside it' {
        $default = Get-PipelineWorkingCopyPath
        Assert-True ((Split-Path -Leaf $default) -eq 'star-cartel-pipeline') "unexpected default $default"
    }
    Check 'STAR_CARTEL_PIPELINE_DIR overrides the working copy path' {
        $old = $env:STAR_CARTEL_PIPELINE_DIR
        try {
            $env:STAR_CARTEL_PIPELINE_DIR = $marked
            Assert-True ((Get-PipelineWorkingCopyPath) -eq $marked) 'override ignored'
        } finally { $env:STAR_CARTEL_PIPELINE_DIR = $old }
    }
    Check 'owner snapshot detects a changed file' {
        Set-Content -Path (Join-Path $plain 'a.txt') -Value 'one' -Encoding ascii
        $before = Get-CheckoutSnapshot -Path $plain
        Assert-True ((Compare-CheckoutSnapshot $before (Get-CheckoutSnapshot -Path $plain)).Count -eq 0) 'snapshot not stable'
        Set-Content -Path (Join-Path $plain 'a.txt') -Value 'two' -Encoding ascii
        Assert-True ((Compare-CheckoutSnapshot $before (Get-CheckoutSnapshot -Path $plain)).Count -gt 0) 'untracked change not detected'
        Add-Content -Path (Join-Path $plain 'tracked.txt') -Value 'edit' -Encoding ascii
        $modified = Get-CheckoutSnapshot -Path $plain
        Add-Content -Path (Join-Path $plain 'tracked.txt') -Value 'second edit' -Encoding ascii
        Assert-True ((Compare-CheckoutSnapshot $modified (Get-CheckoutSnapshot -Path $plain)).Count -gt 0) 'second edit to a modified file not detected'
    }
} finally {
    foreach ($d in $plain, $marked, $notRepo, $worktreeLike) { Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue }
}

if ($script:failures -gt 0) { Write-Host "$script:failures check(s) failed"; exit 1 }
Write-Host 'All checks passed'
exit 0
