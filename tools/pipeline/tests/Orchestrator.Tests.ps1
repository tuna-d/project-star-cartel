# Plain-PowerShell tests for the orchestrator's own steps: ticket selection, the branch
# and commit it makes for a ticket, the takeover of a PR and the review-fix commits. No Pester, no Unity and no network needed:
# selection runs on fixture issues and branches, and commit-ticket.ps1 runs in a
# throwaway marked clone of a local bare repo, with the ticket read from a file.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/tests/Orchestrator.Tests.ps1
# Exits 0 when every check passes, 1 otherwise.

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\PipelineCommon.ps1')
$selectScript = Join-Path $PSScriptRoot '..\select-ticket.ps1'
$commitScript = Join-Path $PSScriptRoot '..\commit-ticket.ps1'
$takeoverScript = Join-Path $PSScriptRoot '..\takeover-pr.ps1'
$commitFixScript = Join-Path $PSScriptRoot '..\commit-fix.ps1'
$parkScript = Join-Path $PSScriptRoot '..\park-dry-run.ps1'

$script:failures = 0
function Check([string]$name, [scriptblock]$body) {
    try { & $body; Write-Host "PASS  $name" }
    catch { $script:failures++; Write-Host "FAIL  $name -- $($_.Exception.Message)" }
}
function Assert-True($condition, [string]$message) { if (-not $condition) { throw $message } }
function Assert-Equal($expected, $actual, [string]$what) {
    if ("$expected" -ne "$actual") { throw "$what`: expected '$expected', got '$actual'" }
}
function New-TempDir {
    $dir = Join-Path ([IO.Path]::GetTempPath()) ("sc-orch-test-" + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    return $dir
}

# An issue in the JSON shape of `gh issue list --json number,title,state,labels,body`.
function Issue([int]$number, [string[]]$labels = @('ready-for-claude'), [int[]]$blockedBy = @(), [string]$state = 'OPEN', [string]$title) {
    if (-not $title) { $title = "Ticket $number" }
    $blockers = if ($blockedBy.Count -gt 0) { ($blockedBy | ForEach-Object { "- #$_" }) -join "`n" } else { 'None - can start immediately' }
    [pscustomobject]@{
        number = $number
        title  = $title
        state  = $state
        labels = @($labels | ForEach-Object { [pscustomobject]@{ name = $_ } })
        body   = "## Parent`n`n#1`n`n## What to build`n`nSee #99.`n`n## Blocked by`n`n$blockers`n`nWhy this label: because."
    }
}
# A pull request in the JSON shape of `gh pr list --json
# number,headRefName,baseRefName,isCrossRepository,isDraft,url`.
function PullRequest([int]$number, [string]$branch, [string]$base = 'development', [switch]$draft, [switch]$fork) {
    [pscustomobject]@{
        number            = $number
        headRefName       = $branch
        baseRefName       = $base
        isCrossRepository = [bool]$fork
        isDraft           = [bool]$draft
        url               = "https://github.com/tuna-d/project-star-cartel/pull/$number"
    }
}
function Skipped($selection, [int]$number) { @($selection.Skipped | Where-Object { $_.Number -eq $number }) | Select-Object -First 1 }

# A marked clone of a bare repo that has a development branch, the shape of the real
# working copy: on development, in step with origin/development.
function New-MarkedClone {
    $ErrorActionPreference = 'Continue'
    $root = New-TempDir
    $bare = Join-Path $root 'origin.git'
    $seed = Join-Path $root 'seed'
    $clone = Join-Path $root 'clone'
    git init --quiet --bare $bare 2>$null | Out-Null
    git init --quiet $seed 2>$null | Out-Null
    git -C $seed config user.email 'test@example.com'
    git -C $seed config user.name 'test'
    Set-Content -Path (Join-Path $seed 'README.md') -Value 'test' -Encoding ascii
    Set-Content -Path (Join-Path $seed '.gitignore') -Value '/Logs/' -Encoding ascii
    New-Item -ItemType Directory -Path (Join-Path $seed '.vscode') | Out-Null
    Set-Content -Path (Join-Path $seed '.vscode\settings.json') -Value '{}' -Encoding ascii
    git -C $seed add -A 2>$null | Out-Null
    git -C $seed commit --quiet -m 'init' 2>$null | Out-Null
    git -C $seed branch -M development 2>$null | Out-Null
    git -C $seed push --quiet $bare development 2>$null | Out-Null
    git clone --quiet --branch development $bare $clone 2>$null | Out-Null
    git -C $clone config user.email 'test@example.com'
    git -C $clone config user.name 'test'
    Set-Content -Path (Join-Path $clone '.git\star-cartel-pipeline') -Value 'test' -Encoding ascii
    return [pscustomobject]@{ Root = $root; Bare = $bare; Clone = $clone }
}
function New-TicketFile($ticket) {
    $dir = New-TempDir
    $script:temp += $dir
    $file = Join-Path $dir 'ticket.json'
    $ticket | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $file -Encoding utf8
    return $file
}
function Invoke-Script([string]$script, [string[]]$arguments) {
    $ErrorActionPreference = 'Continue'
    $output = & powershell -NoProfile -ExecutionPolicy Bypass -File $script @arguments 2>&1 | ForEach-Object { "$_" }
    return @{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
}
function Read-Git([string]$path, [string[]]$arguments) {
    $ErrorActionPreference = 'Continue'
    return (& git -C $path @arguments 2>$null)
}
# Commits one file on $branch in the seed repo (a new branch starts from development)
# and pushes it to the bare origin, the way the Codex app or a merge would. Returns the
# commit's SHA.
function Push-SeedCommit($wc, [string]$branch, [string]$file, [string]$content) {
    $ErrorActionPreference = 'Continue'
    $seed = Join-Path $wc.Root 'seed'
    & git -C $seed show-ref --verify --quiet "refs/heads/$branch" 2>$null
    if ($LASTEXITCODE -eq 0) { git -C $seed checkout --quiet $branch 2>$null | Out-Null }
    else { git -C $seed checkout --quiet -b $branch development 2>$null | Out-Null }
    Set-Content -Path (Join-Path $seed $file) -Value $content -Encoding ascii
    git -C $seed add -A 2>$null | Out-Null
    git -C $seed commit --quiet -m "change $file on $branch" 2>$null | Out-Null
    git -C $seed push --quiet $wc.Bare $branch 2>$null | Out-Null
    $sha = git -C $seed rev-parse HEAD
    git -C $seed checkout --quiet development 2>$null | Out-Null
    return "$sha"
}
# An open PR for #42, the JSON of `gh pr view --json
# number,state,headRefName,baseRefName,isCrossRepository,headRefOid,url`.
function OpenPr([string]$sha, [string]$state = 'OPEN', [string]$base = 'development', [string]$branch = 'ticket/42-show-the-score') {
    [pscustomobject]@{
        number            = 31
        state             = $state
        headRefName       = $branch
        baseRefName       = $base
        isCrossRepository = $false
        headRefOid        = $sha
        url               = 'https://github.com/tuna-d/project-star-cartel/pull/31'
    }
}

$script:temp = @()
try {
    # --- Blockers ---------------------------------------------------------------------
    Check 'blockers are read from the Blocked by section only' {
        $blockers = Get-TicketBlockers (Issue 10 -blockedBy 3, 4)
        Assert-Equal '3,4' ($blockers -join ',') 'blockers'
        $ticket = Issue 10
        $ticket.body = "## Blocked by`n`n- #12, #13`n- #14 (the API)`n`nSee #99."
        Assert-Equal '12,13,14' ((Get-TicketBlockers $ticket) -join ',') 'several blockers on one bullet'
    }
    Check 'a ticket that can start immediately has no blockers' {
        Assert-Equal 0 @(Get-TicketBlockers (Issue 10)).Count 'blocker count'
    }
    Check 'a ticket without a Blocked by section has no blockers' {
        $ticket = Issue 10
        $ticket.body = "## What to build`n`nSee #5."
        Assert-Equal 0 @(Get-TicketBlockers $ticket).Count 'blocker count'
    }

    # --- Selection --------------------------------------------------------------------
    Check 'the lowest-numbered unblocked ticket is picked' {
        $issues = @((Issue 12), (Issue 11), (Issue 13 -labels 'ready-for-codex'))
        $selection = Select-NextTicket -Issues $issues
        Assert-Equal 11 $selection.Selected.Number 'selected'
        Assert-Equal 'claude' $selection.Selected.Worker 'worker'
    }
    Check 'a ready-for-codex ticket gets the codex worker' {
        $selection = Select-NextTicket -Issues @((Issue 13 -labels 'ready-for-codex', 'needs-claude-review'))
        Assert-Equal 13 $selection.Selected.Number 'selected'
        Assert-Equal 'codex' $selection.Selected.Worker 'worker'
    }
    Check 'a ticket with an open blocker is skipped, one with closed blockers is not' {
        $issues = @((Issue 3 -state 'CLOSED'), (Issue 4 -labels 'ready-for-human'), (Issue 10 -blockedBy 3, 4), (Issue 11 -blockedBy 3))
        $selection = Select-NextTicket -Issues $issues
        Assert-Equal 11 $selection.Selected.Number 'selected'
        Assert-True ((Skipped $selection 10).Reason -like '*#4*') "the reason does not name the open blocker: $((Skipped $selection 10).Reason)"
        Assert-True ((Skipped $selection 10).Reason -notlike '*#3*') 'the closed blocker was named as open'
    }
    Check 'a blocker that cannot be found blocks the ticket' {
        $selection = Select-NextTicket -Issues @((Issue 10 -blockedBy 77))
        Assert-True ($null -eq $selection.Selected) 'a ticket with an unknown blocker was picked'
        Assert-True ((Skipped $selection 10).Reason -like '*#77*') 'the reason does not name the missing blocker'
    }
    Check 'Spec issues are never picked' {
        $selection = Select-NextTicket -Issues @((Issue 5 -title 'Spec: Autonomous ticket pipeline'), (Issue 6))
        Assert-Equal 6 $selection.Selected.Number 'selected'
        Assert-True ((Skipped $selection 5).Reason -like '*Spec*') 'the spec was not reported as skipped'
    }
    Check 'ready-for-human tickets are never picked' {
        $selection = Select-NextTicket -Issues @((Issue 5 -labels 'ready-for-human', 'ready-for-claude'), (Issue 6))
        Assert-Equal 6 $selection.Selected.Number 'selected'
        Assert-True ((Skipped $selection 5).Reason -like '*ready-for-human*') 'the ticket was not reported as skipped'
    }
    Check 'tickets without a ready label and closed tickets are not candidates' {
        $selection = Select-NextTicket -Issues @((Issue 5 -labels 'needs-triage'), (Issue 6 -state 'CLOSED'), (Issue 7))
        Assert-Equal 7 $selection.Selected.Number 'selected'
        Assert-True ($null -eq (Skipped $selection 5) -and $null -eq (Skipped $selection 6)) 'non-candidates were reported as skipped'
    }
    Check 'a ticket labelled for both workers is skipped' {
        $selection = Select-NextTicket -Issues @((Issue 5 -labels 'ready-for-claude', 'ready-for-codex'))
        Assert-True ($null -eq $selection.Selected) 'a ticket with both labels was picked'
        Assert-True ((Skipped $selection 5).Reason -like '*both*') 'no reason given'
    }
    Check 'a ticket that already has a ticket/ branch is skipped' {
        $branches = @('development', 'main', 'ticket/5-show-score', 'ticket/60-other', 'feature/7-x')
        $selection = Select-NextTicket -Issues @((Issue 5), (Issue 6), (Issue 7)) -Branches $branches
        Assert-Equal 6 $selection.Selected.Number 'selected (ticket/60 must not count as #6)'
        Assert-True ((Skipped $selection 5).Reason -like '*ticket/5-show-score*') 'the reason does not name the branch'
    }
    Check 'a ticket without a branch or PR takes the route of its worker' {
        $selection = Select-NextTicket -Issues @((Issue 5), (Issue 6 -labels 'ready-for-codex'))
        Assert-Equal 'claude' $selection.Selected.Route 'route of a ready-for-claude ticket'
        Assert-True ($null -eq $selection.Selected.PullRequest) 'a pull request was attached'
        Assert-Equal 'codex' (Select-NextTicket -Issues @((Issue 6 -labels 'ready-for-codex'))).Selected.Route 'route of a ready-for-codex ticket'
    }
    Check 'a ready-for-codex ticket with an open PR is taken over at the gates' {
        $issues = @((Issue 5 -labels 'ready-for-codex'), (Issue 6))
        $selection = Select-NextTicket -Issues $issues -Branches @('ticket/5-show-score') -PullRequests @(PullRequest 31 'ticket/5-show-score')
        Assert-Equal 5 $selection.Selected.Number 'selected'
        Assert-Equal 'takeover' $selection.Selected.Route 'route'
        Assert-Equal 'codex' $selection.Selected.Worker 'worker'
        Assert-Equal 31 $selection.Selected.PullRequest.Number 'pull request'
        Assert-Equal 'ticket/5-show-score' $selection.Selected.PullRequest.Branch 'pull request branch'
    }
    Check 'a ready-for-claude ticket with an open PR is skipped and the PR named' {
        $selection = Select-NextTicket -Issues @((Issue 5), (Issue 6)) -Branches @('ticket/5-x') -PullRequests @(PullRequest 31 'ticket/5-x')
        Assert-Equal 6 $selection.Selected.Number 'selected'
        Assert-True ((Skipped $selection 5).Reason -like '*PR #31*') "the reason does not name the PR: $((Skipped $selection 5).Reason)"
    }
    Check 'a ready-for-codex ticket with a branch but no open PR is skipped' {
        $selection = Select-NextTicket -Issues @((Issue 5 -labels 'ready-for-codex')) -Branches @('ticket/5-x')
        Assert-True ($null -eq $selection.Selected) 'it was picked'
        Assert-True ((Skipped $selection 5).Reason -like '*ticket/5-x*no open PR*') "reason: $((Skipped $selection 5).Reason)"
    }
    Check 'a PR is only taken over when it is a plain PR into development' {
        $cases = @(
            @{ Prs = @((PullRequest 31 'ticket/5-x'), (PullRequest 32 'ticket/5-y')); Reason = '*#31*#32*' },
            @{ Prs = @(PullRequest 31 'ticket/5-x' -base 'main'); Reason = '*#31*main*' },
            @{ Prs = @(PullRequest 31 'ticket/5-x' -draft); Reason = '*#31*draft*' },
            @{ Prs = @(PullRequest 31 'ticket/5-x' -fork); Reason = '*#31*fork*' })
        foreach ($case in $cases) {
            $selection = Select-NextTicket -Issues @((Issue 5 -labels 'ready-for-codex')) -Branches @('ticket/5-x') -PullRequests $case.Prs
            Assert-True ($null -eq $selection.Selected) "picked with $($case.Reason)"
            Assert-True ((Skipped $selection 5).Reason -like $case.Reason) "reason: $((Skipped $selection 5).Reason)"
        }
    }
    Check 'a PR is not taken over while a local branch of that name is left in the working copy' {
        $selection = Select-NextTicket -Issues @((Issue 5 -labels 'ready-for-codex')) -Branches @('ticket/5-x') -LocalBranches @('refs/heads/ticket/5-x') -PullRequests @(PullRequest 31 'ticket/5-x')
        Assert-True ($null -eq $selection.Selected) 'it was picked'
        Assert-True ((Skipped $selection 5).Reason -like '*local branch ticket/5-x*') "reason: $((Skipped $selection 5).Reason)"
    }
    Check 'a blocked ready-for-codex ticket with an open PR is not taken over' {
        $selection = Select-NextTicket -Issues @((Issue 4), (Issue 5 -labels 'ready-for-codex' -blockedBy 4)) -Branches @('ticket/5-x') -PullRequests @(PullRequest 31 'ticket/5-x') -Only 5
        Assert-True ($null -eq $selection.Selected) 'it was picked'
        Assert-True ((Skipped $selection 5).Reason -like '*#4*') "reason: $((Skipped $selection 5).Reason)"
    }
    Check 'PRs from branches that are not ticket branches belong to no ticket' {
        $selection = Select-NextTicket -Issues @((Issue 5 -labels 'ready-for-codex')) -PullRequests @(PullRequest 31 'feature/5-x')
        Assert-Equal 'codex' $selection.Selected.Route 'route'
    }
    Check 'nothing is selected when no ticket is ready' {
        $selection = Select-NextTicket -Issues @((Issue 5 -labels 'ready-for-human'))
        Assert-True ($null -eq $selection.Selected) 'something was selected'
    }
    Check 'Only limits selection to one ticket and still applies the rules' {
        $issues = @((Issue 5), (Issue 6), (Issue 7 -title 'Spec: x'))
        Assert-Equal 6 (Select-NextTicket -Issues $issues -Only 6).Selected.Number 'selected'
        $selection = Select-NextTicket -Issues $issues -Only 7
        Assert-True ($null -eq $selection.Selected) 'an excluded ticket was picked through Only'
        Assert-Equal 1 @($selection.Skipped).Count 'skipped count'
    }

    # --- select-ticket.ps1 ------------------------------------------------------------
    Check 'select-ticket.ps1 prints the selection and writes it as JSON' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $issuesFile = Join-Path $wc.Root 'issues.json'
        @((Issue 3 -state 'CLOSED'), (Issue 9 -blockedBy 3), (Issue 8 -title 'Spec: big')) | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $issuesFile -Encoding utf8
        $run = Invoke-Script $selectScript @('-Path', $wc.Clone, '-IssuesFile', $issuesFile, '-Branches', 'ticket/2-old')
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*SELECTED: #9 claude*') "no SELECTED line:`n$($run.Output)"
        $json = Get-Content -LiteralPath (Join-Path $wc.Clone 'Logs\pipeline-selection.json') -Raw | ConvertFrom-Json
        Assert-Equal 9 $json.selected.number 'json selected'
        Assert-Equal $wc.Clone $json.workingCopy 'json working copy'
        Assert-Equal 8 $json.skipped[0].number 'json skipped'
    }
    Check 'select-ticket.ps1 skips a ticket with a local ticket/ branch in the working copy' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        Read-Git $wc.Clone @('branch', 'ticket/9-dry-run-leftover') | Out-Null
        $issuesFile = Join-Path $wc.Root 'issues.json'
        @((Issue 9), (Issue 10)) | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $issuesFile -Encoding utf8
        $run = Invoke-Script $selectScript @('-Path', $wc.Clone, '-IssuesFile', $issuesFile)
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*#9*ticket/9-dry-run-leftover*') "the local branch was not named:`n$($run.Output)"
        Assert-True ($run.Output -like '*SELECTED: #10 claude*') "#10 was not selected:`n$($run.Output)"
    }
    Check 'select-ticket.ps1 reports the takeover route and the PR' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $issuesFile = Join-Path $wc.Root 'issues.json'
        @((Issue 9 -labels 'ready-for-codex' -title 'Show the score'), (Issue 10)) | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $issuesFile -Encoding utf8
        $prsFile = Join-Path $wc.Root 'prs.json'
        @((PullRequest 31 'ticket/9-show-the-score-codex')) | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $prsFile -Encoding utf8
        $run = Invoke-Script $selectScript @('-Path', $wc.Clone, '-IssuesFile', $issuesFile, '-PullRequestsFile', $prsFile, '-Branches', 'ticket/9-show-the-score-codex')
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*ROUTE: takeover PR #31*') "no ROUTE line:`n$($run.Output)"
        Assert-True ($run.Output -like '*SELECTED: #9 codex*') "no SELECTED line:`n$($run.Output)"
        $json = Get-Content -LiteralPath (Join-Path $wc.Clone 'Logs\pipeline-selection.json') -Raw | ConvertFrom-Json
        Assert-Equal 'takeover' $json.selected.route 'json route'
        Assert-Equal 31 $json.selected.pullRequest.number 'json pull request'
        Assert-Equal 'ticket/9-show-the-score-codex' $json.selected.branch 'json branch (the PR branch, not a new name)'
    }
    Check 'select-ticket.ps1 reports the route of a ticket to build' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $issuesFile = Join-Path $wc.Root 'issues.json'
        @((Issue 9 -labels 'ready-for-codex')) | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $issuesFile -Encoding utf8
        $prsFile = Join-Path $wc.Root 'prs.json'
        '[]' | Set-Content -LiteralPath $prsFile -Encoding utf8
        $run = Invoke-Script $selectScript @('-Path', $wc.Clone, '-IssuesFile', $issuesFile, '-PullRequestsFile', $prsFile)
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*ROUTE: codex*') "no ROUTE line:`n$($run.Output)"
        $json = Get-Content -LiteralPath (Join-Path $wc.Clone 'Logs\pipeline-selection.json') -Raw | ConvertFrom-Json
        Assert-Equal 'codex' $json.selected.route 'json route'
        Assert-True ($null -eq $json.selected.pullRequest) 'json pull request'
    }
    Check 'select-ticket.ps1 says so when nothing is ready' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $issuesFile = Join-Path $wc.Root 'issues.json'
        @((Issue 8 -title 'Spec: big')) | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $issuesFile -Encoding utf8
        $run = Invoke-Script $selectScript @('-Path', $wc.Clone, '-IssuesFile', $issuesFile)
        Assert-Equal 0 $run.ExitCode 'exit code'
        Assert-True ($run.Output -like '*SELECTED: none*') "no SELECTED: none line:`n$($run.Output)"
    }
    Check 'select-ticket.ps1 refuses a folder that is not the working copy' {
        $dir = New-TempDir; $script:temp += $dir
        $run = Invoke-Script $selectScript @('-Path', $dir, '-IssuesFile', (Join-Path $dir 'none.json'))
        Assert-Equal 2 $run.ExitCode 'exit code'
        Assert-True ($run.Output -like '*SELECTED: ERROR*') 'no error verdict'
    }

    # --- Branch name and commit message -----------------------------------------------
    Check 'the branch name is ticket/<number>-<short slug of the title>' {
        Assert-Equal 'ticket/181-orchestrator-tracer-bullet-one-claude' (Get-TicketBranchName 181 'Orchestrator tracer bullet: one Claude ticket in dry-run') 'branch'
        Assert-Equal 'ticket/7-how-to-play-from-the' (Get-TicketBranchName 7 'How to Play from the Pause menu') 'branch'
        Assert-Equal 'ticket/8-ai-cancel-a-rent-kr' (Get-TicketBranchName 8 "AI: cancel a Rent (Kr) $([char]0x2014) 'quickly'") 'branch'
        Assert-Equal 'ticket/9' (Get-TicketBranchName 9 '???') 'branch without slug'
    }
    Check 'the commit message references the issue and carries the summary' {
        $message = New-TicketCommitMessage -Number 42 -Title 'Show the score' -Body 'Adds a score label.'
        $lines = $message -split "`n"
        Assert-Equal 'Show the score (#42)' $lines[0] 'subject'
        Assert-True ($message -like '*Adds a score label.*') 'no body'
        Assert-True ($message -like '*#42*') 'no issue reference'
    }
    Check 'a commit message with AI attribution is refused' {
        foreach ($bad in @(
            "Fix (#42)`n`nCo-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>",
            "Fix (#42)`n`n$([char]0xD83E)$([char]0xDD16) Generated with [Claude Code](https://claude.com/claude-code)",
            "Fix (#42)`n`nGenerated with Codex")) {
            $refused = $false
            try { Assert-CommitMessage -Message $bad -Number 42 } catch { $refused = $true }
            Assert-True $refused "not refused: $bad"
        }
        $refused = $false
        try { Assert-CommitMessage -Message 'Fix the score' -Number 42 } catch { $refused = $true }
        Assert-True $refused 'a message without the issue reference was accepted'
        Assert-CommitMessage -Message "Show the score (#42)`n`nAdds a label for Claude players. Generated with the existing builder." -Number 42
    }

    # --- commit-ticket.ps1 ------------------------------------------------------------
    $ticket = [pscustomobject]@{ number = 42; title = 'Show the score'; state = 'OPEN'; labels = @([pscustomobject]@{ name = 'ready-for-claude' }); body = 'x' }

    Check 'commit-ticket.ps1 branches off development and commits every change' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $base = Read-Git $wc.Clone @('rev-parse', 'HEAD')
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score {}' -Encoding ascii
        Set-Content -Path (Join-Path $wc.Clone 'README.md') -Value 'changed' -Encoding ascii
        Set-Content -Path (Join-Path $wc.Clone '.vscode\settings.json') -Value '{"editor":1}' -Encoding ascii
        New-Item -ItemType Directory -Path (Join-Path $wc.Clone 'Logs') | Out-Null
        $bodyFile = Join-Path $wc.Clone 'Logs\claude-42.summary.md'
        Set-Content -LiteralPath $bodyFile -Value 'Adds a score label to the HUD.' -Encoding utf8
        $run = Invoke-Script $commitScript @('-Issue', '42', '-Path', $wc.Clone, '-TicketFile', (New-TicketFile $ticket), '-BodyFile', $bodyFile)
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*COMMIT: DONE*') "no DONE verdict:`n$($run.Output)"
        Assert-True ($run.Output -like '*BRANCH: ticket/42-show-the-score*') 'no BRANCH line'
        Assert-Equal 1 @($run.Output -split "`n" | Where-Object { $_ -like 'COMMIT:*' }).Count 'COMMIT: lines (only the verdict)'
        Assert-Equal 'ticket/42-show-the-score' (Read-Git $wc.Clone @('rev-parse', '--abbrev-ref', 'HEAD')) 'current branch'
        Assert-Equal $base (Read-Git $wc.Clone @('rev-parse', 'HEAD~1')) 'parent of the commit'
        Assert-Equal 0 @(Read-Git $wc.Clone @('status', '--porcelain')).Count 'files left uncommitted'
        $files = @(Read-Git $wc.Clone @('show', '--name-only', '--format=', 'HEAD'))
        Assert-True ($files -contains 'Score.cs' -and $files -contains 'README.md') "committed files: $($files -join ', ')"
        Assert-True ($files -notcontains '.vscode/settings.json') 'the editor-generated file was committed'
        $message = (Read-Git $wc.Clone @('log', '-1', '--format=%B')) -join "`n"
        Assert-True ($message -like 'Show the score (#42)*Adds a score label to the HUD.*') "message: $message"
        Assert-Equal 0 @(Read-Git $wc.Bare @('branch', '--list', 'ticket/*')).Count 'something was pushed'
    }
    Check 'commit-ticket.ps1 fails when there is nothing to commit' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $run = Invoke-Script $commitScript @('-Issue', '42', '-Path', $wc.Clone, '-TicketFile', (New-TicketFile $ticket))
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*COMMIT: FAIL*') 'no FAIL verdict'
        Assert-Equal 'development' (Read-Git $wc.Clone @('rev-parse', '--abbrev-ref', 'HEAD')) 'a branch was created'
    }
    Check 'commit-ticket.ps1 fails when the worker moved HEAD' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score {}' -Encoding ascii
        Read-Git $wc.Clone @('add', '-A') | Out-Null
        Read-Git $wc.Clone @('commit', '-q', '-m', 'worker commit') | Out-Null
        Set-Content -Path (Join-Path $wc.Clone 'More.cs') -Value 'class More {}' -Encoding ascii
        $run = Invoke-Script $commitScript @('-Issue', '42', '-Path', $wc.Clone, '-TicketFile', (New-TicketFile $ticket))
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*origin/development*') "the reason does not say why:`n$($run.Output)"
    }
    Check 'commit-ticket.ps1 fails when the branch already exists' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        Read-Git $wc.Clone @('branch', 'ticket/42-show-the-score') | Out-Null
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score {}' -Encoding ascii
        $run = Invoke-Script $commitScript @('-Issue', '42', '-Path', $wc.Clone, '-TicketFile', (New-TicketFile $ticket))
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*already exists*') "the reason does not say why:`n$($run.Output)"
        Assert-True (Test-Path (Join-Path $wc.Clone 'Score.cs')) 'the change was lost'
    }
    Check 'commit-ticket.ps1 refuses stray test result files' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score {}' -Encoding ascii
        Set-Content -Path (Join-Path $wc.Clone 'TestResults-42.xml') -Value '<x/>' -Encoding ascii
        $run = Invoke-Script $commitScript @('-Issue', '42', '-Path', $wc.Clone, '-TicketFile', (New-TicketFile $ticket))
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*TestResults-42.xml*') "the file is not named:`n$($run.Output)"
    }
    Check 'commit-ticket.ps1 refuses a summary with AI attribution' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score {}' -Encoding ascii
        $bodyFile = Join-Path $wc.Root 'body.md'
        Set-Content -LiteralPath $bodyFile -Value "Adds a label.`n`nCo-Authored-By: Claude <noreply@anthropic.com>" -Encoding utf8
        $run = Invoke-Script $commitScript @('-Issue', '42', '-Path', $wc.Clone, '-TicketFile', (New-TicketFile $ticket), '-BodyFile', $bodyFile)
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-Equal 'development' (Read-Git $wc.Clone @('rev-parse', '--abbrev-ref', 'HEAD')) 'a branch was created'
    }
    Check 'commit-ticket.ps1 refuses a folder that is not the working copy' {
        $dir = New-TempDir; $script:temp += $dir
        $run = Invoke-Script $commitScript @('-Issue', '42', '-Path', $dir, '-TicketFile', (New-TicketFile $ticket))
        Assert-Equal 2 $run.ExitCode 'exit code'
        Assert-True ($run.Output -like '*COMMIT: ERROR*') 'no error verdict'
    }

    # --- takeover-pr.ps1 --------------------------------------------------------------
    $prBranch = 'ticket/42-show-the-score'
    function Invoke-Takeover($wc, $pr) {
        Invoke-Script $takeoverScript @('-Issue', '42', '-PullRequest', "$($pr.number)", '-Path', $wc.Clone, '-PullRequestFile', (New-TicketFile $pr))
    }

    Check 'takeover-pr.ps1 checks out the PR branch without changing it' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $sha = Push-SeedCommit $wc $prBranch 'Score.cs' 'class Score {}'
        $run = Invoke-Takeover $wc (OpenPr $sha)
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*TAKEOVER: DONE*') "no DONE verdict:`n$($run.Output)"
        Assert-True ($run.Output -like "*BRANCH: $prBranch*") 'no BRANCH line'
        Assert-True ($run.Output -like '*MERGED: none*') "a merge was reported:`n$($run.Output)"
        Assert-Equal $prBranch (Read-Git $wc.Clone @('rev-parse', '--abbrev-ref', 'HEAD')) 'current branch'
        Assert-Equal $sha (Read-Git $wc.Clone @('rev-parse', 'HEAD')) 'HEAD'
        Assert-Equal 0 @(Read-Git $wc.Clone @('status', '--porcelain')).Count 'the working copy is dirty'
    }
    Check 'takeover-pr.ps1 merges a newer development into the branch, locally only' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $sha = Push-SeedCommit $wc $prBranch 'Score.cs' 'class Score {}'
        $dev = Push-SeedCommit $wc 'development' 'Other.cs' 'class Other {}'
        $run = Invoke-Takeover $wc (OpenPr $sha)
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*MERGED: origin/development*') "the merge was not reported:`n$($run.Output)"
        Assert-Equal $sha (Read-Git $wc.Clone @('rev-parse', 'HEAD^1')) 'first parent'
        Assert-Equal $dev (Read-Git $wc.Clone @('rev-parse', 'HEAD^2')) 'second parent'
        Assert-True (Test-Path (Join-Path $wc.Clone 'Other.cs')) 'the development change is missing'
        Assert-Equal $sha (Read-Git $wc.Bare @('rev-parse', $prBranch)) 'the merge was pushed'
        $message = (Read-Git $wc.Clone @('log', '-1', '--format=%B')) -join "`n"
        Assert-True ($message -like '*#42*' -and $message -notlike '*Co-Authored-By*') "merge message: $message"
    }
    Check 'takeover-pr.ps1 fails on a conflict with development and leaves nothing half-merged' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $sha = Push-SeedCommit $wc $prBranch 'README.md' 'from the PR'
        Push-SeedCommit $wc 'development' 'README.md' 'from development' | Out-Null
        $run = Invoke-Takeover $wc (OpenPr $sha)
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*TAKEOVER: FAIL*' -and $run.Output -like '*conflict*') "no conflict failure:`n$($run.Output)"
        Assert-Equal $sha (Read-Git $wc.Clone @('rev-parse', 'HEAD')) 'HEAD'
        Assert-Equal 0 @(Read-Git $wc.Clone @('status', '--porcelain')).Count 'the merge was left half-done'
    }
    Check 'takeover-pr.ps1 fails when the PR is not what the selection saw' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $sha = Push-SeedCommit $wc $prBranch 'Score.cs' 'class Score {}'
        $cases = @(
            @{ Pr = (OpenPr 'ffffffffffffffffffffffffffffffffffffffff'); Reason = '*moved*' },
            @{ Pr = (OpenPr $sha -state 'MERGED'); Reason = '*MERGED*' },
            @{ Pr = (OpenPr $sha -base 'main'); Reason = '*main*' },
            @{ Pr = (OpenPr $sha -branch 'ticket/43-other'); Reason = '*#42*' })
        foreach ($case in $cases) {
            $run = Invoke-Takeover $wc $case.Pr
            Assert-Equal 1 $run.ExitCode "exit code for $($case.Reason); output:`n$($run.Output)"
            Assert-True ($run.Output -like $case.Reason) "reason not given:`n$($run.Output)"
            Assert-Equal 'development' (Read-Git $wc.Clone @('rev-parse', '--abbrev-ref', 'HEAD')) 'the branch was checked out'
        }
    }
    Check 'takeover-pr.ps1 fails on a working copy with local changes or a leftover branch' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $sha = Push-SeedCommit $wc $prBranch 'Score.cs' 'class Score {}'
        Set-Content -Path (Join-Path $wc.Clone 'Dirty.cs') -Value 'x' -Encoding ascii
        $run = Invoke-Takeover $wc (OpenPr $sha)
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*Dirty.cs*') "the change is not named:`n$($run.Output)"
        Remove-Item -LiteralPath (Join-Path $wc.Clone 'Dirty.cs')
        Read-Git $wc.Clone @('branch', $prBranch, 'HEAD') | Out-Null
        $run = Invoke-Takeover $wc (OpenPr $sha)
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*already exists*') "the leftover branch is not named:`n$($run.Output)"
    }
    Check 'takeover-pr.ps1 refuses a folder that is not the working copy' {
        $dir = New-TempDir; $script:temp += $dir
        $run = Invoke-Script $takeoverScript @('-Issue', '42', '-PullRequest', '31', '-Path', $dir, '-PullRequestFile', (New-TicketFile (OpenPr 'x')))
        Assert-Equal 2 $run.ExitCode 'exit code'
        Assert-True ($run.Output -like '*TAKEOVER: ERROR*') 'no error verdict'
    }

    # --- commit-fix.ps1 ---------------------------------------------------------------
    # A working copy on the ticket branch with the ticket's commit, the state after
    # Commit (or Take over) and a green gate run. Returns the branch HEAD.
    function New-TicketBranchClone {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        Read-Git $wc.Clone @('checkout', '-q', '-b', $prBranch) | Out-Null
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score {}' -Encoding ascii
        Read-Git $wc.Clone @('add', '-A') | Out-Null
        Read-Git $wc.Clone @('commit', '-q', '-m', 'Show the score (#42)') | Out-Null
        $wc | Add-Member -NotePropertyName Head -NotePropertyValue (Read-Git $wc.Clone @('rev-parse', 'HEAD'))
        return $wc
    }
    function Invoke-CommitFix($wc, [string]$expectedHead, [int]$round = 1, [string]$bodyFile) {
        $arguments = @('-Issue', '42', '-Round', "$round", '-ExpectedHead', $expectedHead, '-Path', $wc.Clone)
        if ($bodyFile) { $arguments += @('-BodyFile', $bodyFile) }
        Invoke-Script $commitFixScript $arguments
    }

    Check 'commit-fix.ps1 commits the review fix on the ticket branch' {
        $wc = New-TicketBranchClone
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score { int value; }' -Encoding ascii
        Set-Content -Path (Join-Path $wc.Clone '.vscode\settings.json') -Value '{"editor":1}' -Encoding ascii
        New-Item -ItemType Directory -Path (Join-Path $wc.Clone 'Logs') | Out-Null
        $bodyFile = Join-Path $wc.Clone 'Logs\review-fix-42-1.summary.md'
        Set-Content -LiteralPath $bodyFile -Value 'Guards the score against a null player.' -Encoding utf8
        $run = Invoke-CommitFix $wc $wc.Head 1 $bodyFile
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*COMMIT: DONE*') "no DONE verdict:`n$($run.Output)"
        Assert-True ($run.Output -like "*BRANCH: $prBranch*") 'no BRANCH line'
        $sha = Read-Git $wc.Clone @('rev-parse', '--short', 'HEAD')
        Assert-True ($run.Output -like "*SHA: $sha*") "no SHA line for $sha"
        Assert-Equal $prBranch (Read-Git $wc.Clone @('rev-parse', '--abbrev-ref', 'HEAD')) 'current branch'
        Assert-Equal $wc.Head (Read-Git $wc.Clone @('rev-parse', 'HEAD~1')) 'parent of the fix commit'
        Assert-Equal 0 @(Read-Git $wc.Clone @('status', '--porcelain')).Count 'files left uncommitted'
        $files = @(Read-Git $wc.Clone @('show', '--name-only', '--format=', 'HEAD'))
        Assert-True ($files -notcontains '.vscode/settings.json') 'the editor-generated file was committed'
        $message = (Read-Git $wc.Clone @('log', '-1', '--format=%B')) -join "`n"
        Assert-True ($message -like 'Fix review findings, round 1 (#42)*Guards the score against a null player.*') "message: $message"
        Assert-Equal 0 @(Read-Git $wc.Bare @('branch', '--list', 'ticket/*')).Count 'something was pushed'
    }
    Check 'commit-fix.ps1 accepts the short SHA a step printed' {
        $wc = New-TicketBranchClone
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score { int value; }' -Encoding ascii
        $run = Invoke-CommitFix $wc (Read-Git $wc.Clone @('rev-parse', '--short', 'HEAD')) 2
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        $message = (Read-Git $wc.Clone @('log', '-1', '--format=%B')) -join "`n"
        Assert-True ($message -like 'Fix review findings, round 2 (#42)*') "message: $message"
    }
    Check 'commit-fix.ps1 fails when the fixer left no changes' {
        $wc = New-TicketBranchClone
        $run = Invoke-CommitFix $wc $wc.Head
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*COMMIT: FAIL*' -and $run.Output -like '*nothing to commit*') "no reason:`n$($run.Output)"
    }
    Check 'commit-fix.ps1 fails when the fixer moved HEAD' {
        $wc = New-TicketBranchClone
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score { int value; }' -Encoding ascii
        Read-Git $wc.Clone @('commit', '-q', '-am', 'fixer commit') | Out-Null
        Set-Content -Path (Join-Path $wc.Clone 'More.cs') -Value 'class More {}' -Encoding ascii
        $run = Invoke-CommitFix $wc $wc.Head
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*must not commit*') "the reason does not say why:`n$($run.Output)"
    }
    Check 'commit-fix.ps1 fails when the working copy is not on the ticket branch' {
        $wc = New-TicketBranchClone
        Read-Git $wc.Clone @('checkout', '-q', 'development') | Out-Null
        Set-Content -Path (Join-Path $wc.Clone 'More.cs') -Value 'class More {}' -Encoding ascii
        $run = Invoke-CommitFix $wc (Read-Git $wc.Clone @('rev-parse', 'HEAD'))
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*ticket/42-*') "the reason does not name the expected branch:`n$($run.Output)"
    }
    Check 'commit-fix.ps1 refuses stray test result files and AI attribution' {
        $wc = New-TicketBranchClone
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score { int value; }' -Encoding ascii
        Set-Content -Path (Join-Path $wc.Clone 'TestResults-42.xml') -Value '<x/>' -Encoding ascii
        $run = Invoke-CommitFix $wc $wc.Head
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*TestResults-42.xml*') "the file is not named:`n$($run.Output)"
        Remove-Item -LiteralPath (Join-Path $wc.Clone 'TestResults-42.xml')
        $bodyFile = Join-Path $wc.Root 'body.md'
        Set-Content -LiteralPath $bodyFile -Value "Fixes it.`n`nCo-Authored-By: Claude <noreply@anthropic.com>" -Encoding utf8
        $run = Invoke-CommitFix $wc $wc.Head 1 $bodyFile
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-Equal $wc.Head (Read-Git $wc.Clone @('rev-parse', 'HEAD')) 'a commit was made'
    }
    Check 'commit-fix.ps1 refuses a round other than 1 or 2' {
        $wc = New-TicketBranchClone
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score { int value; }' -Encoding ascii
        $run = Invoke-CommitFix $wc $wc.Head 3
        Assert-Equal 2 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*COMMIT: ERROR*') 'no error verdict'
    }
    Check 'commit-fix.ps1 refuses a folder that is not the working copy' {
        $dir = New-TempDir; $script:temp += $dir
        $run = Invoke-Script $commitFixScript @('-Issue', '42', '-Round', '1', '-ExpectedHead', 'abc', '-Path', $dir)
        Assert-Equal 2 $run.ExitCode 'exit code'
        Assert-True ($run.Output -like '*COMMIT: ERROR*') 'no error verdict'
    }

    # --- park-dry-run.ps1 (#195) ------------------------------------------------------
    function Invoke-Park($wc, [string]$branch = $prBranch) {
        Invoke-Script $parkScript @('-Issue', '42', '-Branch', $branch, '-Path', $wc.Clone)
    }
    function Get-ParkedBranches($wc) { ,@(Read-Git $wc.Clone @('for-each-ref', '--format=%(refname:short)', 'refs/heads/dry-run/')) }
    function Assert-CleanDevelopment($wc) {
        Assert-Equal 'development' (Read-Git $wc.Clone @('rev-parse', '--abbrev-ref', 'HEAD')) 'branch after parking'
        Assert-Equal '' ((Read-Git $wc.Clone @('status', '--porcelain=v1', '--untracked-files=all')) -join ' ') 'status after parking'
        Assert-Equal (Read-Git $wc.Clone @('rev-parse', 'origin/development')) (Read-Git $wc.Clone @('rev-parse', 'development')) 'development moved'
    }

    Check 'park-dry-run.ps1 commits the leftovers on the ticket branch, renames it to dry-run/ and returns to a clean development' {
        $wc = New-TicketBranchClone
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score { int half; }' -Encoding ascii
        Set-Content -Path (Join-Path $wc.Clone 'Leftover.cs') -Value 'class Leftover {}' -Encoding ascii
        Set-Content -Path (Join-Path $wc.Clone '.vscode\settings.json') -Value '{"unity": 1}' -Encoding ascii
        $run = Invoke-Park $wc
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output.TrimEnd() -like '*PARK: DONE') "no DONE verdict:`n$($run.Output)"
        Assert-CleanDevelopment $wc
        Assert-Equal '' (Read-Git $wc.Clone @('for-each-ref', 'refs/heads/ticket/')) 'the ticket branch is still there, so the selection would skip #42'
        $parked = Get-ParkedBranches $wc
        Assert-Equal 1 $parked.Count "parked branches: $($parked -join ', ')"
        Assert-True ($parked[0] -match '^dry-run/42-show-the-score-\d{8}-\d{6}$') "parked name: $($parked[0])"
        Assert-True ($run.Output -like "*PARKED: $($parked[0]) *") "the parked branch is not reported:`n$($run.Output)"
        Assert-Equal $wc.Head (Read-Git $wc.Clone @('rev-parse', "$($parked[0])~1")) 'the ticket commit is not under the leftovers commit'
        $files = @(Read-Git $wc.Clone @('show', '--name-only', '--format=', $parked[0]))
        Assert-Equal 'Leftover.cs Score.cs' (($files | Sort-Object) -join ' ') 'files of the leftovers commit'
        Assert-True ((Read-Git $wc.Clone @('log', '-1', '--format=%B', $parked[0])) -match '#42') 'the leftovers commit does not reference #42'
    }
    Check 'park-dry-run.ps1 renames a clean ticket branch without adding a commit' {
        $wc = New-TicketBranchClone
        $run = Invoke-Park $wc
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-CleanDevelopment $wc
        $parked = Get-ParkedBranches $wc
        Assert-Equal 1 $parked.Count 'parked branches'
        Assert-Equal $wc.Head (Read-Git $wc.Clone @('rev-parse', $parked[0])) 'the parked branch tip'
    }
    Check 'park-dry-run.ps1 parks the uncommitted work of a failed worker on development' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        Set-Content -Path (Join-Path $wc.Clone 'Half.cs') -Value 'class Half {}' -Encoding ascii
        $run = Invoke-Park $wc
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-CleanDevelopment $wc
        $parked = Get-ParkedBranches $wc
        Assert-Equal 1 $parked.Count 'parked branches'
        Assert-True ($parked[0] -match '^dry-run/42-show-the-score-\d{8}-\d{6}-uncommitted$') "parked name: $($parked[0])"
        Assert-Equal 'Half.cs' ((Read-Git $wc.Clone @('show', '--name-only', '--format=', $parked[0])) -join ' ') 'files of the leftovers commit'
    }
    Check 'park-dry-run.ps1 has nothing to park on a clean development' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        $run = Invoke-Park $wc
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*PARKED: nothing*') "no 'nothing' line:`n$($run.Output)"
        Assert-Equal 0 (Get-ParkedBranches $wc).Count 'parked branches'
    }
    Check 'park-dry-run.ps1 leaves an unexpected branch alone' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        Read-Git $wc.Clone @('checkout', '-q', '-b', 'ticket/7-other') | Out-Null
        Set-Content -Path (Join-Path $wc.Clone 'Other.cs') -Value 'class Other {}' -Encoding ascii
        $run = Invoke-Park $wc
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output.TrimEnd() -like '*PARK: FAIL') "no FAIL verdict:`n$($run.Output)"
        Assert-Equal 'ticket/7-other' (Read-Git $wc.Clone @('rev-parse', '--abbrev-ref', 'HEAD')) 'the branch was switched'
        Assert-True ((Read-Git $wc.Clone @('status', '--porcelain=v1')) -like '*Other.cs*') 'the leftover was touched'
    }
    Check 'park-dry-run.ps1 says when development has commits origin does not' {
        $wc = New-MarkedClone; $script:temp += $wc.Root
        Set-Content -Path (Join-Path $wc.Clone 'Sneaky.cs') -Value 'class Sneaky {}' -Encoding ascii
        Read-Git $wc.Clone @('add', '-A') | Out-Null
        Read-Git $wc.Clone @('commit', '-q', '-m', 'worker commit') | Out-Null
        $run = Invoke-Park $wc
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*origin/development*') "the reason does not say why:`n$($run.Output)"
    }
    Check 'park-dry-run.ps1 refuses a branch of another ticket and a folder that is not the working copy' {
        $wc = New-TicketBranchClone
        $run = Invoke-Park $wc 'ticket/7-other'
        Assert-Equal 2 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-Equal $prBranch (Read-Git $wc.Clone @('rev-parse', '--abbrev-ref', 'HEAD')) 'the branch was switched'
        $dir = New-TempDir; $script:temp += $dir
        $run = Invoke-Script $parkScript @('-Issue', '42', '-Branch', $prBranch, '-Path', $dir)
        Assert-Equal 2 $run.ExitCode 'exit code'
        Assert-True ($run.Output -like '*PARK: ERROR*') 'no error verdict'
    }
} finally {
    foreach ($dir in $script:temp) { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue }
}

if ($script:failures -gt 0) { Write-Host "$script:failures check(s) failed."; exit 1 }
Write-Host 'All checks passed.'
exit 0
