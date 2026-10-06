<#
.SYNOPSIS
Picks the next ticket for the orchestrator and says why every other candidate waits.

.DESCRIPTION
Read-only. Reads every issue from GitHub and the ticket/ branches on origin (through the
pipeline working copy), then applies the selection rules (Select-NextTicket in
PipelineCommon.ps1): open tickets labelled ready-for-claude or ready-for-codex whose
blockers are all closed, lowest issue number first. Issues titled "Spec:", tickets
labelled ready-for-human, tickets labelled for both workers and tickets that already
have a ticket/ branch (on origin or in the working copy) are skipped.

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
        $issues = @(Invoke-GhJson @('issue', 'list', '--repo', $script:PipelineRepo, '--state', 'all', '--limit', '1000', '--json', 'number,title,state,labels,body'))
    }
    # ConvertFrom-Json in Windows PowerShell returns a JSON array as one object; unroll it.
    $issues = @($issues | ForEach-Object { $_ })

    if (-not $PSBoundParameters.ContainsKey('Branches')) {
        # The branches on GitHub, then the working copy's own: a local branch is usually
        # a dry-run leftover, and commit-ticket.ps1 would refuse to reuse it anyway.
        $Branches = @(Invoke-Git $Path @('ls-remote', '--heads', 'origin') | ForEach-Object { ("$_" -split '\s+')[-1] }) +
            @(Invoke-Git $Path @('for-each-ref', '--format=%(refname)', 'refs/heads/ticket/'))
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
[IO.File]::WriteAllText((Join-Path $logDir 'pipeline-selection.json'), ($result | ConvertTo-Json -Depth 4), (New-Object Text.UTF8Encoding $false))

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
