<#
.SYNOPSIS
Picks the next ticket for the orchestrator and says why every other candidate waits.

.DESCRIPTION
Read-only. Reads every issue from GitHub and the ticket/ branches on origin (through the
pipeline working copy), then applies the selection rules (Select-NextTicket in
PipelineCommon.ps1): open tickets labelled ready-for-claude or ready-for-codex whose
blockers are all closed, lowest issue number first. Issues titled "Spec:", tickets
labelled ready-for-human, tickets labelled for both workers and tickets that already
have a ticket/ branch on origin are skipped.

The output lists the skipped candidates with their reason and ends with one line:

  SELECTED: #<n> <worker> <title>   exit code 0  the ticket to build, worker claude or codex
  SELECTED: none                    exit code 0  no ticket is ready
  SELECTED: ERROR                   exit code 2  the selection could not run (no working
                                                 copy, gh or git failed)

The same data is written to Logs\pipeline-selection.json in the working copy.

.EXAMPLE
powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/select-ticket.ps1
#>
param(
    # Default: $env:STAR_CARTEL_PIPELINE_DIR, else ..\star-cartel-pipeline next to this checkout.
    [string]$Path,
    # Only consider this issue (the same rules apply). Used to run one chosen ticket.
    [int]$Issue = 0,
    # Read the issues from this file (the JSON of `gh issue list --state all --json
    # number,title,state,labels,body`) instead of GitHub. Used by the tests.
    [string]$IssuesFile,
    # Use these branch names instead of the branches on origin. Used by the tests.
    [string[]]$Branches
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'PipelineCommon.ps1')

try {
    if (-not $Path) { $Path = Get-PipelineWorkingCopyPath }
    $Path = [IO.Path]::GetFullPath($Path).TrimEnd('\')
    Assert-PipelineWorkingCopy $Path

    if ($IssuesFile) {
        $issues = @(Get-Content -LiteralPath $IssuesFile -Raw -Encoding utf8 | ConvertFrom-Json)
    } else {
        # stderr goes to a file: gh prints notices there that would break the JSON.
        $ghErrors = Join-Path ([IO.Path]::GetTempPath()) 'sc-select-gh.txt'
        $ErrorActionPreference = 'Continue'
        $json = & gh issue list --repo $script:PipelineRepo --state all --limit 1000 --json number,title,state,labels,body 2>$ghErrors
        $ErrorActionPreference = 'Stop'
        $ghMessage = Get-Content -LiteralPath $ghErrors -Raw -ErrorAction SilentlyContinue
        Remove-Item -LiteralPath $ghErrors -Force -ErrorAction SilentlyContinue
        if ($LASTEXITCODE -ne 0) { throw "gh could not list the issues:`n$ghMessage" }
        $issues = @(($json -join "`n") | ConvertFrom-Json)
    }
    # ConvertFrom-Json in Windows PowerShell returns a JSON array as one object; unroll it.
    $issues = @($issues | ForEach-Object { $_ })

    if (-not $PSBoundParameters.ContainsKey('Branches')) {
        # The branches on GitHub are what counts: a local dry-run branch does not block.
        $Branches = @(Invoke-Git $Path @('ls-remote', '--heads', 'origin') | ForEach-Object { ("$_" -split '\s+')[-1] })
    }
    $selection = Select-NextTicket -Issues $issues -Branches $Branches -Only $Issue
} catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    Write-Host 'SELECTED: ERROR'
    exit 2
}

$selected = $selection.Selected
$result = [ordered]@{
    workingCopy = $Path
    selected    = if ($selected) {
        [ordered]@{
            number = $selected.Number
            title  = $selected.Title
            labels = @($selected.Labels)
            worker = $selected.Worker
            branch = Get-TicketBranchName $selected.Number $selected.Title
        }
    } else { $null }
    skipped     = @($selection.Skipped | ForEach-Object { [ordered]@{ number = $_.Number; title = $_.Title; reason = $_.Reason } })
}
$logDir = Join-Path $Path 'Logs'
New-Item -ItemType Directory -Force -Path $logDir | Out-Null
$result | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $logDir 'pipeline-selection.json') -Encoding utf8

Write-Host "Working copy: $Path"
if ($selection.Skipped.Count -gt 0) {
    Write-Host 'Skipped:'
    foreach ($s in $selection.Skipped) { Write-Host "  #$($s.Number) $($s.Title): $($s.Reason)" }
}
if ($selected) {
    Write-Host "SELECTED: #$($selected.Number) $($selected.Worker) $($selected.Title)"
} else {
    Write-Host 'SELECTED: none'
}
exit 0
