# A stand-in for the GitHub CLI, used by Finish.Tests.ps1 through GH_EXE. It keeps the
# issues and PRs of one test in the JSON file FAKE_GH_STATE and records every call in it:
#   {
#     "bare":   "<path of the bare origin repo>",  PR heads are read from its branches
#     "issues": { "42": { "number": 42, "title": "...", "state": "OPEN", "labels": [] } },
#     "prs":    { "31": { "number": 31, "state": "OPEN", "headRefName": "...", "baseRefName": "development", ... } },
#     "nextPr": 50,                                the number `pr create` gives
#     "fail":   "pr merge",                        a "<command> <subcommand>" that exits 1
#     "calls":  [ "pr view 31 --repo ...", ... ],   every command line, appended
#     "comments": [ { "issue": 42, "body": "..." } ]
#   }
# Only the commands the pipeline scripts use are known; anything else exits 1.
$ErrorActionPreference = 'Stop'
# fake-gh.cmd hands the command line over in FAKE_GH_ARGS: passed as arguments, Windows
# PowerShell would try to bind '--repo' and the like as parameters of this script.
# Inside an argument, a double quote arrives escaped as \".
$tokens = @([regex]::Matches("$env:FAKE_GH_ARGS", '"((?:\\"|[^"])*)"|((?:\\"|\S)+)') | ForEach-Object {
        $(if ($_.Groups[1].Success) { $_.Groups[1].Value } else { $_.Groups[2].Value }) -replace '\\"', '"'
    })
$stateFile = $env:FAKE_GH_STATE
$state = Get-Content -LiteralPath $stateFile -Raw -Encoding utf8 | ConvertFrom-Json
$state.calls = @($state.calls) + @("$env:FAKE_GH_ARGS")

function Save { $state | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $stateFile -Encoding utf8 }
function Option([string]$name) {
    $i = [array]::IndexOf($tokens, $name)
    if ($i -ge 0 -and $i + 1 -lt $tokens.Count) { return $tokens[$i + 1] }
    return $null
}
function Fail([string]$message) { Save; [Console]::Error.WriteLine($message); exit 1 }
function Head([string]$branch) {
    $ErrorActionPreference = 'Continue'
    $sha = & git -C $state.bare rev-parse --verify --quiet "refs/heads/$branch" 2>$null
    return "$sha"
}

$command = "$($tokens[0]) $($tokens[1])"
if ($state.fail -and $state.fail -eq $command) { Fail "fake gh: $command failed as the test asked" }
$number = "$($tokens[2])"

switch ($command) {
    'issue view' {
        $issue = $state.issues.$number
        if (-not $issue) { Fail "fake gh: no issue #$number" }
        Save; $issue | ConvertTo-Json -Depth 5; exit 0
    }
    'issue edit' {
        $issue = $state.issues.$number
        if (-not $issue) { Fail "fake gh: no issue #$number" }
        $label = Option '--add-label'
        if ($label) { $issue.labels = @($issue.labels) + @([pscustomobject]@{ name = $label }) }
        Save; exit 0
    }
    'issue comment' {
        if (-not $state.issues.$number) { Fail "fake gh: no issue #$number" }
        $body = [string](Get-Content -LiteralPath (Option '--body-file') -Raw -Encoding utf8)
        $state.comments = @($state.comments) + @([pscustomobject]@{ issue = [int]$number; body = $body })
        Save; exit 0
    }
    'issue close' {
        $issue = $state.issues.$number
        if (-not $issue) { Fail "fake gh: no issue #$number" }
        $issue.state = 'CLOSED'
        $comment = Option '--comment'
        if ($comment) { $state.comments = @($state.comments) + @([pscustomobject]@{ issue = [int]$number; body = $comment }) }
        Save; exit 0
    }
    'pr list' {
        $head = Option '--head'
        $open = @($state.prs.PSObject.Properties | ForEach-Object { $_.Value } | Where-Object { $_.state -eq 'OPEN' -and (-not $head -or $_.headRefName -eq $head) })
        Save; ConvertTo-Json -InputObject $open -Depth 5; exit 0
    }
    'pr create' {
        $prNumber = [int]$state.nextPr
        $pr = [pscustomobject]@{
            number            = $prNumber
            state             = 'OPEN'
            title             = Option '--title'
            body              = [string](Get-Content -LiteralPath (Option '--body-file') -Raw -Encoding utf8)
            headRefName       = Option '--head'
            baseRefName       = Option '--base'
            isCrossRepository = $false
            headRefOid        = ''
            url               = "https://github.com/tuna-d/project-star-cartel/pull/$prNumber"
        }
        $state.prs | Add-Member -NotePropertyName "$prNumber" -NotePropertyValue $pr
        $state.nextPr = $prNumber + 1
        Save; Write-Output $pr.url; exit 0
    }
    'pr view' {
        $pr = $state.prs.$number
        if (-not $pr) { Fail "fake gh: no PR #$number" }
        if ($pr.state -eq 'OPEN') { $pr.headRefOid = Head $pr.headRefName }
        Save; $pr | ConvertTo-Json -Depth 5; exit 0
    }
    'pr merge' {
        $pr = $state.prs.$number
        if (-not $pr) { Fail "fake gh: no PR #$number" }
        $match = Option '--match-head-commit'
        if ($match -and $match -ne (Head $pr.headRefName)) { Fail "fake gh: head of PR #$number is not $match" }
        $pr.state = 'MERGED'
        $pr | Add-Member -NotePropertyName mergeCommit -NotePropertyValue ([pscustomobject]@{ oid = 'merge0000000' }) -Force
        Save; exit 0
    }
    default { Fail "fake gh: unknown command '$command'" }
}
