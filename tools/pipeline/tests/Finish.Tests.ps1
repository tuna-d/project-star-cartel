# Plain-PowerShell tests for the orchestrator's last steps: the push, PR, merge and close
# of a green ticket (finish-ticket.ps1), the hand-off of a red one (flag-for-human.ps1),
# the pause between tickets (pause-pipeline.ps1) and keeping the computer awake
# (keep-awake.ps1). No Pester, no Unity and no network needed: git runs in a throwaway
# marked clone of a local bare repo, and gh is tests\fake-gh.cmd (through GH_EXE),
# which keeps the issues and PRs in a JSON file.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/tests/Finish.Tests.ps1
# Exits 0 when every check passes, 1 otherwise.

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\PipelineCommon.ps1')
$finishScript = Join-Path $PSScriptRoot '..\finish-ticket.ps1'
$flagScript = Join-Path $PSScriptRoot '..\flag-for-human.ps1'
$pauseScript = Join-Path $PSScriptRoot '..\pause-pipeline.ps1'
$awakeScript = Join-Path $PSScriptRoot '..\keep-awake.ps1'
$fakeGh = Join-Path $PSScriptRoot 'fake-gh.cmd'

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
    $dir = Join-Path ([IO.Path]::GetTempPath()) ("sc-finish-test-" + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    $script:temp += $dir
    return $dir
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
function Git-Quiet([string]$path, [string[]]$arguments) {
    $ErrorActionPreference = 'Continue'
    & git -C $path @arguments 2>$null | Out-Null
}

# A marked clone of a bare repo with a development branch, like the real working copy,
# plus the seed repo that plays the owner or the Codex app pushing to origin.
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
    return [pscustomobject]@{ Root = $root; Bare = $bare; Seed = $seed; Clone = $clone }
}
# Commits one file on $branch in the seed repo and pushes it to origin.
function Push-SeedCommit($wc, [string]$branch, [string]$file, [string]$content) {
    $ErrorActionPreference = 'Continue'
    $seed = $wc.Seed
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
# The working copy as commit-ticket.ps1 leaves it: on ticket/42-show-the-score with one
# commit on top of development, nothing pushed, the worker's summary in Logs.
function New-TicketClone {
    $wc = New-MarkedClone
    Git-Quiet $wc.Clone @('checkout', '--quiet', '-b', 'ticket/42-show-the-score')
    Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score {}' -Encoding ascii
    Git-Quiet $wc.Clone @('add', '-A')
    Git-Quiet $wc.Clone @('commit', '--quiet', '-m', 'Show the score (#42)')
    New-Item -ItemType Directory -Force -Path (Join-Path $wc.Clone 'Logs') | Out-Null
    Set-Content -LiteralPath (Join-Path $wc.Clone 'Logs\claude-42.summary.md') -Value 'Adds a score label to the HUD.' -Encoding utf8
    $wc | Add-Member -NotePropertyName Head -NotePropertyValue "$(Read-Git $wc.Clone @('rev-parse', 'HEAD'))"
    $wc | Add-Member -NotePropertyName Branch -NotePropertyValue 'ticket/42-show-the-score'
    return $wc
}

# The fake gh's state for one test: issue #42 open, and $prs as given.
function New-GhState($wc, [object[]]$prs = @(), [string]$fail, [string]$issueState = 'OPEN') {
    $prMap = [ordered]@{}
    foreach ($pr in $prs) { $prMap["$($pr.number)"] = $pr }
    $state = [pscustomobject]@{
        bare     = $wc.Bare
        issues   = [pscustomobject]@{ '42' = [pscustomobject]@{ number = 42; title = 'Show the score'; state = $issueState; labels = @([pscustomobject]@{ name = 'ready-for-claude' }) } }
        prs      = [pscustomobject]$prMap
        nextPr   = 50
        fail     = $fail
        calls    = @()
        comments = @()
    }
    $file = Join-Path $wc.Root 'gh-state.json'
    $state | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $file -Encoding utf8
    $env:FAKE_GH_STATE = $file
    return $file
}
function Read-GhState { Get-Content -LiteralPath $env:FAKE_GH_STATE -Raw -Encoding utf8 | ConvertFrom-Json }
function Get-GhCalls([string]$prefix) { @((Read-GhState).calls | Where-Object { "$_".StartsWith($prefix) }) }
function TakeoverPr([string]$branch = 'ticket/42-show-the-score', [string]$base = 'development', [string]$state = 'OPEN') {
    [pscustomobject]@{
        number = 31; state = $state; title = 'Show the score (#42)'; body = 'From the Codex app.'
        headRefName = $branch; baseRefName = $base; isCrossRepository = $false; headRefOid = ''
        url = 'https://github.com/tuna-d/project-star-cartel/pull/31'
    }
}
function Invoke-Finish($wc, [string]$expected, [string[]]$extra = @()) {
    if (-not $expected) { $expected = $wc.Head }
    Invoke-Script $finishScript (@('-Issue', '42', '-ExpectedHead', $expected, '-Path', $wc.Clone) + $extra)
}
function Remote-Head($wc, [string]$branch) {
    $ErrorActionPreference = 'Continue'
    return "$(& git -C $wc.Bare rev-parse --verify --quiet "refs/heads/$branch" 2>$null)"
}
function New-ReasonFile($wc, [string]$text) {
    $file = Join-Path $wc.Root 'reason.md'
    [IO.File]::WriteAllText($file, $text, (New-Object Text.UTF8Encoding $false))
    return $file
}

$script:temp = @()
$env:GH_EXE = $fakeGh
try {
    # --- finish-ticket.ps1: a new ticket -----------------------------------------------
    Check 'a green ticket is pushed, gets a PR into development, is merged and its issue closed' {
        $wc = New-TicketClone
        New-GhState $wc | Out-Null
        $run = Invoke-Finish $wc -extra @('-BodyFile', 'Logs\claude-42.summary.md')
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output.TrimEnd() -like '*FINISH: DONE') "no DONE verdict:`n$($run.Output)"
        Assert-Equal $wc.Head (Remote-Head $wc $wc.Branch) 'the branch on origin'
        $state = Read-GhState
        $pr = $state.prs.'50'
        Assert-True ($null -ne $pr) 'no PR was created'
        Assert-Equal 'development' $pr.baseRefName 'PR base'
        Assert-Equal $wc.Branch $pr.headRefName 'PR head'
        Assert-Equal 'Show the score (#42)' $pr.title 'PR title'
        Assert-True ($pr.body -match '#42') "the PR body does not reference the issue:`n$($pr.body)"
        Assert-True ($pr.body -like '*Adds a score label to the HUD.*') "the PR body has no summary:`n$($pr.body)"
        Assert-True ($pr.body -notmatch 'Generated with|Co-Authored-By') 'the PR body carries AI attribution'
        Assert-Equal 'MERGED' $pr.state 'PR state'
        $merge = @(Get-GhCalls 'pr merge')
        Assert-Equal 1 $merge.Count 'merge calls'
        Assert-True ($merge[0] -like '*--merge*' -and $merge[0] -like "*--match-head-commit $($wc.Head)*") "the merge is not pinned to the gated commit: $($merge[0])"
        Assert-True ($merge[0] -notmatch '--delete-branch|--admin|--auto') "the merge deletes or forces: $($merge[0])"
        Assert-Equal 'CLOSED' $state.issues.'42'.state 'issue state'
        Assert-True ($run.Output -match '(?m)^PR: #50 ') "no PR: line:`n$($run.Output)"
        Assert-True ($run.Output -match '(?m)^CLOSED: #42') "no CLOSED: line:`n$($run.Output)"
        Assert-True ($null -ne (Read-Git $wc.Clone @('rev-parse', '--verify', '--quiet', "refs/heads/$($wc.Branch)"))) 'the local branch was deleted'
    }
    Check 'a ticket title with double quotes reaches gh as one argument' {
        $wc = New-TicketClone
        $file = New-GhState $wc
        $state = Read-GhState
        $state.issues.'42'.title = 'Show the "Paid" toast'
        $state | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath $file -Encoding utf8
        $run = Invoke-Finish $wc
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-Equal 'Show the "Paid" toast (#42)' (Read-GhState).prs.'50'.title 'PR title'
    }
    Check 'the scripts never force-push, delete a branch or merge into main' {
        foreach ($file in $finishScript, $flagScript) {
            $source = Get-Content -LiteralPath $file -Raw
            Assert-True ($source -notmatch '--force|-f\b.*push|push.*\+refs|--delete|branch\s+-D|--admin') "$(Split-Path -Leaf $file) has a force or delete"
        }
    }
    Check 'a HEAD that moved since the gates is not pushed' {
        $wc = New-TicketClone
        New-GhState $wc | Out-Null
        Set-Content -Path (Join-Path $wc.Clone 'Extra.cs') -Value 'class Extra {}' -Encoding ascii
        Git-Quiet $wc.Clone @('add', '-A'); Git-Quiet $wc.Clone @('commit', '--quiet', '-m', 'sneaky')
        $run = Invoke-Finish $wc
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*FINISH: FAIL*') 'no FAIL verdict'
        Assert-Equal '' (Remote-Head $wc $wc.Branch) 'the branch was pushed'
        Assert-Equal 0 @(Get-GhCalls 'pr create').Count 'a PR was created'
    }
    Check 'a working copy with local changes is not pushed' {
        $wc = New-TicketClone
        New-GhState $wc | Out-Null
        Set-Content -Path (Join-Path $wc.Clone 'Loose.cs') -Value 'class Loose {}' -Encoding ascii
        $run = Invoke-Finish $wc
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*Loose.cs*') "the change is not named:`n$($run.Output)"
        Assert-Equal '' (Remote-Head $wc $wc.Branch) 'the branch was pushed'
    }
    Check 'development that moved on since the gates ran stops the merge before the push' {
        $wc = New-TicketClone
        New-GhState $wc | Out-Null
        Push-SeedCommit $wc 'development' 'Other.cs' 'class Other {}' | Out-Null
        $run = Invoke-Finish $wc
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*development*moved*') "the reason is not given:`n$($run.Output)"
        Assert-Equal '' (Remote-Head $wc $wc.Branch) 'the branch was pushed'
        Assert-Equal 0 @(Get-GhCalls 'pr merge').Count 'a merge was attempted'
    }
    Check 'a branch that already exists on origin with other commits is not overwritten' {
        $wc = New-TicketClone
        New-GhState $wc | Out-Null
        $theirs = Push-SeedCommit $wc $wc.Branch 'Theirs.cs' 'class Theirs {}'
        $run = Invoke-Finish $wc
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-Equal $theirs (Remote-Head $wc $wc.Branch) 'the branch on origin was overwritten'
        Assert-Equal 0 @(Get-GhCalls 'pr merge').Count 'a merge was attempted'
    }
    Check 'an open PR that already exists for the branch is an unexpected state' {
        $wc = New-TicketClone
        New-GhState $wc @((TakeoverPr)) | Out-Null
        $run = Invoke-Finish $wc
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*#31*') "the PR is not named:`n$($run.Output)"
        Assert-Equal 0 @(Get-GhCalls 'pr merge').Count 'a merge was attempted'
    }
    Check 'a merge that GitHub refuses leaves the issue open and says what was done' {
        $wc = New-TicketClone
        New-GhState $wc -fail 'pr merge' | Out-Null
        $run = Invoke-Finish $wc
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*FINISH: FAIL*') 'no FAIL verdict'
        Assert-True ($run.Output -match '(?m)^PUSHED: ') "the push is not reported:`n$($run.Output)"
        Assert-True ($run.Output -match '(?m)^PR: #50 ') "the PR is not reported:`n$($run.Output)"
        Assert-Equal 'OPEN' (Read-GhState).issues.'42'.state 'issue state'
    }
    Check 'a ticket that is already closed is not merged' {
        $wc = New-TicketClone
        New-GhState $wc -issueState 'CLOSED' | Out-Null
        $run = Invoke-Finish $wc
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-Equal '' (Remote-Head $wc $wc.Branch) 'the branch was pushed'
    }
    Check 'finish-ticket.ps1 refuses a folder that is not the working copy' {
        $dir = New-TempDir
        $run = Invoke-Script $finishScript @('-Issue', '42', '-ExpectedHead', 'abc', '-Path', $dir)
        Assert-Equal 2 $run.ExitCode 'exit code'
        Assert-True ($run.Output -like '*FINISH: ERROR*') 'no error verdict'
    }

    # --- finish-ticket.ps1: a takeover ---------------------------------------------------
    Check 'a taken-over PR gets the local commits pushed and is merged without a new PR' {
        $wc = New-MarkedClone
        Push-SeedCommit $wc 'ticket/42-show-the-score' 'Score.cs' 'class Score {}' | Out-Null
        Git-Quiet $wc.Clone @('fetch', '--quiet', 'origin')
        Git-Quiet $wc.Clone @('checkout', '--quiet', '-b', 'ticket/42-show-the-score', '--track', 'origin/ticket/42-show-the-score')
        Set-Content -Path (Join-Path $wc.Clone 'Score.cs') -Value 'class Score { int value; }' -Encoding ascii
        Git-Quiet $wc.Clone @('commit', '--quiet', '-am', 'Fix review findings, round 1 (#42)')
        $head = "$(Read-Git $wc.Clone @('rev-parse', 'HEAD'))"
        New-GhState $wc @((TakeoverPr)) | Out-Null
        $run = Invoke-Script $finishScript @('-Issue', '42', '-ExpectedHead', $head.Substring(0, 7), '-PullRequest', '31', '-Path', $wc.Clone)
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-Equal $head (Remote-Head $wc 'ticket/42-show-the-score') 'the fix commit on origin'
        $state = Read-GhState
        Assert-Equal 'MERGED' $state.prs.'31'.state 'PR state'
        Assert-Equal 0 @(Get-GhCalls 'pr create').Count 'a second PR was created'
        Assert-Equal 'CLOSED' $state.issues.'42'.state 'issue state'
    }
    Check 'a taken-over PR into another branch than development is never merged' {
        $wc = New-MarkedClone
        Push-SeedCommit $wc 'ticket/42-show-the-score' 'Score.cs' 'class Score {}' | Out-Null
        Git-Quiet $wc.Clone @('fetch', '--quiet', 'origin')
        Git-Quiet $wc.Clone @('checkout', '--quiet', '-b', 'ticket/42-show-the-score', '--track', 'origin/ticket/42-show-the-score')
        $head = "$(Read-Git $wc.Clone @('rev-parse', 'HEAD'))"
        New-GhState $wc @((TakeoverPr -base 'main')) | Out-Null
        $run = Invoke-Script $finishScript @('-Issue', '42', '-ExpectedHead', $head, '-PullRequest', '31', '-Path', $wc.Clone)
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*main*') "the base is not named:`n$($run.Output)"
        Assert-Equal 0 @(Get-GhCalls 'pr merge').Count 'a merge was attempted'
    }

    # --- flag-for-human.ps1 -------------------------------------------------------------
    Check 'a red ticket is labelled ready-for-human with a comment saying what failed' {
        $wc = New-MarkedClone
        New-GhState $wc | Out-Null
        $reason = "ScoreTests.Null failed: expected 0 -> got null`nBranch: ticket/42-show-the-score"
        $run = Invoke-Script $flagScript @('-Issue', '42', '-Step', 'gates', '-ReasonFile', (New-ReasonFile $wc $reason))
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output.TrimEnd() -like '*FLAG: DONE') "no DONE verdict:`n$($run.Output)"
        $state = Read-GhState
        Assert-True (@($state.issues.'42'.labels | ForEach-Object { $_.name }) -contains 'ready-for-human') 'the label was not added'
        $comment = @($state.comments | Where-Object { $_.issue -eq 42 })
        Assert-Equal 1 $comment.Count 'comments'
        Assert-True ($comment[0].body -like '*gates*') "the step is not named:`n$($comment[0].body)"
        Assert-True ($comment[0].body -like '*expected 0 -> got null*') "the reason is not quoted:`n$($comment[0].body)"
        Assert-True ($comment[0].body -like '*ticket/42-show-the-score*') "the branch is not named:`n$($comment[0].body)"
        Assert-True ($comment[0].body -notmatch 'Generated with|Co-Authored-By') 'the comment carries AI attribution'
    }
    Check 'a failing gh call is reported as FLAG: FAIL' {
        $wc = New-MarkedClone
        New-GhState $wc -fail 'issue comment' | Out-Null
        $run = Invoke-Script $flagScript @('-Issue', '42', '-Step', 'gates', '-ReasonFile', (New-ReasonFile $wc 'red'))
        Assert-Equal 1 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output -like '*FLAG: FAIL*') 'no FAIL verdict'
    }
    Check 'a missing reason file is an error and nothing is written' {
        $wc = New-MarkedClone
        New-GhState $wc | Out-Null
        $run = Invoke-Script $flagScript @('-Issue', '42', '-Step', 'gates', '-ReasonFile', (Join-Path $wc.Root 'missing.md'))
        Assert-Equal 2 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-Equal 0 @((Read-GhState).calls).Count 'gh was called'
    }

    # --- pause-pipeline.ps1 -------------------------------------------------------------
    Check 'the pause is off, can be switched on and off, and never dirties the working copy' {
        $wc = New-MarkedClone
        $run = Invoke-Script $pauseScript @('-Status', '-Path', $wc.Clone)
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output.TrimEnd() -like '*PAUSE: OFF') "not off at the start:`n$($run.Output)"
        $run = Invoke-Script $pauseScript @('-Path', $wc.Clone)
        Assert-True ($run.Output.TrimEnd() -like '*PAUSE: ON') "not on after pausing:`n$($run.Output)"
        Assert-True (Test-Path -LiteralPath (Join-Path $wc.Clone 'Logs\pipeline.pause')) 'no pause file'
        $run = Invoke-Script $pauseScript @('-Status', '-Path', $wc.Clone)
        Assert-True ($run.Output.TrimEnd() -like '*PAUSE: ON') "status is not on:`n$($run.Output)"
        Assert-Equal '' "$(Read-Git $wc.Clone @('status', '--porcelain'))" 'the pause file shows up in git status'
        $run = Invoke-Script $pauseScript @('-Resume', '-Path', $wc.Clone)
        Assert-True ($run.Output.TrimEnd() -like '*PAUSE: OFF') "not off after resuming:`n$($run.Output)"
        Assert-True (-not (Test-Path -LiteralPath (Join-Path $wc.Clone 'Logs\pipeline.pause'))) 'the pause file is still there'
    }
    Check 'pause-pipeline.ps1 refuses a folder that is not the working copy' {
        $dir = New-TempDir
        $run = Invoke-Script $pauseScript @('-Path', $dir)
        Assert-Equal 2 $run.ExitCode 'exit code'
        Assert-True (-not (Test-Path -LiteralPath (Join-Path $dir 'Logs\pipeline.pause'))) 'a pause file was written'
    }

    # --- keep-awake.ps1 -----------------------------------------------------------------
    Check 'keep-awake starts one holder, keeps it on a second start and stops it' {
        $wc = New-MarkedClone
        $lock = Join-Path $wc.Clone 'Logs\pipeline-awake.lock'
        $run = Invoke-Script $awakeScript @('-Action', 'Start', '-Path', $wc.Clone, '-PollSeconds', '1')
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output.TrimEnd() -like '*AWAKE: ON') "not on:`n$($run.Output)"
        $holder = [int](Get-Content -LiteralPath $lock -Raw).Trim()
        Assert-True ($null -ne (Get-Process -Id $holder -ErrorAction SilentlyContinue)) 'the holder process is not running'
        $run = Invoke-Script $awakeScript @('-Action', 'Start', '-Path', $wc.Clone, '-PollSeconds', '1')
        Assert-Equal $holder ([int](Get-Content -LiteralPath $lock -Raw).Trim()) 'a second holder was started'
        $run = Invoke-Script $awakeScript @('-Action', 'Stop', '-Path', $wc.Clone)
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output.TrimEnd() -like '*AWAKE: OFF') "not off:`n$($run.Output)"
        Assert-True (-not (Test-Path -LiteralPath $lock)) 'the lock file is still there'
        Assert-True ($null -eq (Get-Process -Id $holder -ErrorAction SilentlyContinue)) 'the holder process is still running'
        Assert-Equal '' "$(Read-Git $wc.Clone @('status', '--porcelain'))" 'keep-awake dirtied the working copy'
    }
    Check 'stopping keep-awake when it is not on is fine' {
        $wc = New-MarkedClone
        $run = Invoke-Script $awakeScript @('-Action', 'Stop', '-Path', $wc.Clone)
        Assert-Equal 0 $run.ExitCode "exit code; output:`n$($run.Output)"
        Assert-True ($run.Output.TrimEnd() -like '*AWAKE: OFF') "not off:`n$($run.Output)"
    }
} finally {
    Remove-Item Env:GH_EXE, Env:FAKE_GH_STATE -ErrorAction SilentlyContinue
    foreach ($dir in $script:temp) { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue }
}

if ($script:failures -gt 0) { Write-Host "$script:failures check(s) failed."; exit 1 }
Write-Host 'All checks passed.'
exit 0
