<#
.SYNOPSIS
Hands a red ticket to the owner: labels it ready-for-human and comments on the issue
with what failed.

.DESCRIPTION
The failure step of a real orchestrator run (#184). When a gate is red, a worker cannot
finish, a review finding is left or the state is unexpected, the orchestrator calls
this once for the ticket and then stops the whole run. The comment (English, from
New-HumanHandoffComment) names the failed step, quotes the reason and says that the run
stopped and nothing was force-pushed or deleted. The worker label stays; the selection
skips any ticket labelled ready-for-human, so the ticket stays out of the queue until
the owner removes the label.

The reason comes in a UTF-8 file (-ReasonFile): it is several lines of test names,
findings and messages, which survive no command line quoting.

The last line is always one of:

  FLAG: DONE    exit code 0  the label is added and the comment written
  FLAG: FAIL    exit code 1  gh refused the label or the comment
  FLAG: ERROR   exit code 2  the step could not run: no reason file, or the comment
                             would carry AI attribution

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/flag-for-human.ps1 -Issue 142 -Step gates -ReasonFile Logs\flag-142.reason.md
#>
param(
    [Parameter(Mandatory = $true)]
    [int]$Issue,
    # The orchestrator step that failed: select, takeover, worker, commit, gates, review,
    # review fix, finish or orchestrator.
    [Parameter(Mandatory = $true)]
    [string]$Step,
    # A UTF-8 file with what failed and where.
    [Parameter(Mandatory = $true)]
    [string]$ReasonFile
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

function Stop-With([string]$word, [int]$code, [string]$message) {
    Write-Host "$(if ($code -eq 2) { 'ERROR' } else { 'PROBLEM' }): $message"
    Write-Host "FLAG: $word"
    exit $code
}

try {
    if (-not (Test-Path -LiteralPath $ReasonFile -PathType Leaf)) { throw "The reason file $ReasonFile does not exist." }
    $reason = [IO.File]::ReadAllText((Resolve-Path -LiteralPath $ReasonFile).ProviderPath, [Text.Encoding]::UTF8)
    if ([string]::IsNullOrWhiteSpace($reason)) { throw "The reason file $ReasonFile is empty." }
    $comment = New-HumanHandoffComment -Step $Step -Reason $reason
    Assert-NoAiAttribution -Text $comment -What 'The issue comment'
    $commentFile = Join-Path ([IO.Path]::GetTempPath()) ("sc-flag-$Issue-" + [Guid]::NewGuid().ToString('N') + '.md')
    [IO.File]::WriteAllText($commentFile, $comment + "`n", (New-Object Text.UTF8Encoding $false))
} catch { Stop-With 'ERROR' 2 $_.Exception.Message }

try {
    Invoke-Gh @('issue', 'edit', "$Issue", '--repo', $script:PipelineRepo, '--add-label', 'ready-for-human') | Out-Null
    Write-Host "LABELLED: #$Issue ready-for-human"
    Invoke-Gh @('issue', 'comment', "$Issue", '--repo', $script:PipelineRepo, '--body-file', $commentFile) | Out-Null
    Write-Host "COMMENTED: #$Issue"
} catch {
    Stop-With 'FAIL' 1 $_.Exception.Message
} finally {
    Remove-Item -LiteralPath $commentFile -Force -ErrorAction SilentlyContinue
}

Write-Host 'FLAG: DONE'
exit 0
