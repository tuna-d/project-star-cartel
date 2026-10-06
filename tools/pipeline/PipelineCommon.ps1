# Shared helpers for the autonomous ticket pipeline. Dot-source this file:
#   . (Join-Path $PSScriptRoot 'PipelineCommon.ps1')
# Every pipeline step that touches a checkout calls Assert-PipelineWorkingCopy first,
# so nothing the pipeline does can land in the repo owner's own checkout.

$script:PipelineMarkerName = 'star-cartel-pipeline'
$script:PipelineRepoUrl = 'https://github.com/tuna-d/project-star-cartel.git'
$script:PipelineRepo = 'tuna-d/project-star-cartel'  # the same repository, as gh --repo takes it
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

# --- Codex worker ---------------------------------------------------------------------

# Refs and HEAD of a checkout, as a snapshot for Compare-CheckoutSnapshot. Any commit,
# branch, tag, stash or push made during a run changes one of these entries.
function Get-GitRefsSnapshot([string]$Path) {
    $ErrorActionPreference = 'Continue'
    $entries = [ordered]@{
        'HEAD'        = "$(& git -C $Path --no-optional-locks rev-parse HEAD 2>$null)"
        'HEAD branch' = "$(& git -C $Path --no-optional-locks symbolic-ref -q HEAD 2>$null)"
    }
    foreach ($line in @(& git -C $Path --no-optional-locks for-each-ref '--format=%(refname) %(objectname)')) {
        $name, $sha = "$line".Split(' ', 2)
        $entries[$name] = $sha
    }
    return $entries
}

# Changed and untracked files, one porcelain status line each; empty when the checkout
# is clean. Ignored files (Library, Temp, Logs) are left out.
function Get-ChangedFiles([string]$Path) {
    @(Invoke-Git $Path @('--no-optional-locks', 'status', '--porcelain=v1', '--untracked-files=all') | Where-Object { $_ })
}

# Throws unless the ticket (the JSON shape of `gh issue view --json`) is open and
# labelled ready-for-codex. Other tickets are not the Codex worker's to build.
function Get-TicketLabels($Ticket) { @($Ticket.labels | ForEach-Object { $_.name }) }

function Assert-CodexTicket($Ticket) {
    $labels = Get-TicketLabels $Ticket
    if ($Ticket.state -ne 'OPEN') { throw "Ticket #$($Ticket.number) is $($Ticket.state), not open." }
    if ($labels -notcontains 'ready-for-codex') {
        throw "Ticket #$($Ticket.number) is not labelled ready-for-codex (labels: $($labels -join ', '))."
    }
}

# The prompt for `codex exec`: codex-worker-prompt.md with the ticket quoted in full,
# because the Codex sandbox has no network and cannot fetch the issue itself.
function New-CodexWorkerPrompt($Ticket) {
    $template = Get-Content -LiteralPath (Join-Path $script:PipelineScriptsRoot 'codex-worker-prompt.md') -Raw -Encoding utf8
    $comments = ''
    if (@($Ticket.comments).Count -gt 0) {
        $comments = "`n### Comments`n" + (@($Ticket.comments | ForEach-Object { "`n**$($_.author.login):**`n`n$($_.body)`n" }) -join '')
    }
    $values = @{
        'NUMBER'   = "$($Ticket.number)"
        'TITLE'    = "$($Ticket.title)"
        'LABELS'   = (Get-TicketLabels $Ticket) -join ', '
        'BODY'     = "$($Ticket.body)"
        'COMMENTS' = $comments
    }
    # One pass over the template, so a placeholder written inside the ticket text is
    # left as it is instead of being filled in by a later replacement.
    return [regex]::Replace($template, '\{\{([A-Z]+)\}\}', { param($m) $values[$m.Groups[1].Value] })
}

# The events of a `codex exec --json` run, one object per JSONL line. Lines that are
# not JSON objects are skipped.
function Read-CodexEvents([string]$File) {
    if (-not (Test-Path -LiteralPath $File -PathType Leaf)) { return @() }
    $events = foreach ($line in Get-Content -LiteralPath $File -Encoding utf8) {
        if ("$line".TrimStart().StartsWith('{')) {
            try { $line | ConvertFrom-Json } catch { }
        }
    }
    return @($events)
}

# The final report Codex wrote (codex-report.schema.json), or $null when there is none
# or it does not have the expected shape.
function Read-CodexReport([string]$LastMessage) {
    if ([string]::IsNullOrWhiteSpace($LastMessage)) { return $null }
    try { $report = $LastMessage | ConvertFrom-Json } catch { return $null }
    if (-not $report) { return $null }
    $names = @($report.PSObject.Properties | ForEach-Object { $_.Name })
    foreach ($name in 'status', 'failed_steps', 'summary', 'tests') { if ($names -notcontains $name) { return $null } }
    if ($report.status -notin 'done', 'failed') { return $null }
    return $report
}

# The verdict on one Codex worker run. The exit code of `codex exec` is 0 even when a
# step failed, so it is only one sign among several. Green only when every sign agrees:
# the process exited 0 within the timeout, the session completed its turn without an
# error event, the report parses and says done with no failed step, the run left
# changes in the working copy, and no git ref moved. Commands that exited non-zero are
# listed but do not decide the verdict: test-first runs red tests on purpose, and a
# search with no match exits 1.
function Get-CodexVerdict {
    param(
        [object[]]$Events = @(),
        [string]$LastMessage,
        [int]$ExitCode,
        [string[]]$ChangedFiles = @(),
        [string[]]$RefsChanged = @(),
        [switch]$TimedOut
    )
    $problems = @()
    $Events = @($Events | Where-Object { $_ })
    $report = Read-CodexReport $LastMessage
    if ($TimedOut) { $problems += 'Codex was killed after the timeout.' }
    elseif ($ExitCode -ne 0) { $problems += "codex exec exited with exit code $ExitCode." }
    foreach ($e in $Events | Where-Object { $_.type -in 'turn.failed', 'error' }) {
        $message = if ($e.error.message) { $e.error.message } else { $e.message }
        $problems += "The Codex session reported $($e.type): $message"
    }
    if (-not ($Events | Where-Object { $_.type -eq 'turn.completed' })) {
        $problems += 'The Codex session did not complete its turn (no turn.completed event).'
    }
    if (-not $report) {
        $problems += 'Codex did not write a readable final report.'
    } else {
        if ($report.status -ne 'done') { $problems += "Codex reported status '$($report.status)'." }
        foreach ($step in @($report.failed_steps)) { if ($step) { $problems += "Codex reported a failed step: $step" } }
    }
    if (@($ChangedFiles | Where-Object { $_ }).Count -eq 0) { $problems += 'The run changed nothing in the working copy.' }
    if (@($RefsChanged).Count -gt 0) {
        $problems += "Git refs changed during the run ($($RefsChanged -join ', ')): Codex must not commit, branch or push."
    }
    $failedCommands = @($Events | Where-Object {
        $_.type -eq 'item.completed' -and $_.item.type -eq 'command_execution' -and $_.item.status -eq 'failed'
    } | ForEach-Object { "exit $($_.item.exit_code): $($_.item.command)" })
    [pscustomobject]@{
        Passed         = ($problems.Count -eq 0)
        Problems       = $problems
        Report         = $report
        FailedCommands = $failedCommands
    }
}

# The GitHub CLI: $env:GH_EXE (the tests point it at tests\fake-gh.cmd), else gh on PATH.
function Get-GhExe { if ($env:GH_EXE) { return $env:GH_EXE } else { return 'gh' } }

# Runs gh and returns its stdout as one string; throws with gh's message on a non-zero
# exit code. stderr goes to a file: gh prints notices there that would break the JSON.
function Invoke-Gh([string[]]$Arguments) {
    $ErrorActionPreference = 'Continue'
    $gh = Get-GhExe
    # Windows PowerShell (and PowerShell before 7.3) quotes an argument with spaces but
    # does not escape the double quotes inside it, so a title like 'Show the "Paid"
    # toast' would reach gh as several arguments.
    if ($PSVersionTable.PSVersion -lt [version]'7.3') { $Arguments = @($Arguments | ForEach-Object { $_ -replace '"', '\"' }) }
    $ghErrors = Join-Path ([IO.Path]::GetTempPath()) ("sc-gh-" + [Guid]::NewGuid().ToString('N') + '.txt')
    try {
        $output = & $gh @Arguments 2>$ghErrors
        $code = $LASTEXITCODE
        $ghMessage = Get-Content -LiteralPath $ghErrors -Raw -ErrorAction SilentlyContinue
    } finally { Remove-Item -LiteralPath $ghErrors -Force -ErrorAction SilentlyContinue }
    if ($code -ne 0) { throw "gh $($Arguments[0..1] -join ' ') failed:`n$ghMessage" }
    return ($output -join "`n")
}

# Runs gh and returns its JSON output as objects.
function Invoke-GhJson([string[]]$Arguments) {
    return (Invoke-Gh $Arguments) | ConvertFrom-Json
}

# --- Orchestrator ---------------------------------------------------------------------

$script:WorkerLabels = [ordered]@{ 'ready-for-claude' = 'claude'; 'ready-for-codex' = 'codex' }

# The issue numbers listed under the ticket's "## Blocked by" heading, up to the next
# heading. "None (can start immediately)" and a missing section both mean no blockers.
function Get-TicketBlockers($Ticket) {
    $match = [regex]::Match("$($Ticket.body)", '(?ms)^##\s*Blocked by\s*$(.*?)(?=^##?\s|\z)')
    if (-not $match.Success) { return @() }
    $blockers = foreach ($line in $match.Groups[1].Value -split "`r?`n") {
        if ($line -match '^\s*[-*]\s*#\d') {
            [regex]::Matches($line, '#(\d+)') | ForEach-Object { [int]$_.Groups[1].Value }
        }
    }
    return @($blockers)
}

# The issue number a ticket/<number>-<slug> branch belongs to, or $null for any other branch.
function Get-TicketBranchIssue([string]$Branch) {
    $match = [regex]::Match($Branch, '^(?:refs/heads/|origin/)?ticket/(\d+)(?:-|$)')
    if ($match.Success) { return [int]$match.Groups[1].Value }
    return $null
}

# The next ticket to build, and why every other candidate was skipped. $Issues is every
# issue (open and closed, the JSON of `gh issue list --state all --json
# number,title,state,labels,body`): the candidates are the open ones labelled
# ready-for-claude or ready-for-codex, and the closed ones are what resolves blockers.
# $Branches are the branches on origin, $LocalBranches the working copy's own, and
# $PullRequests the open PRs (`gh pr list --json
# number,headRefName,baseRefName,isCrossRepository,isDraft,url`); a branch or PR belongs
# to a ticket by its ticket/<number>- name.
#
# A candidate is skipped when it is titled "Spec:", is labelled ready-for-human, carries
# both worker labels, has a blocker that is open or cannot be found, or already has a
# ticket/ branch or PR. The one exception is a ready-for-codex ticket with exactly one
# open PR (the owner ran it in the Codex app): it is taken over at the gates, as long as
# the PR is a ready PR from this repository into development and the working copy has no
# leftover local branch of that name. The lowest-numbered candidate left wins, with
# Route claude or codex (build it with that worker) or takeover (gate the PR). $Only
# limits the candidates to one issue, with the same rules.
function Select-NextTicket {
    param(
        [object[]]$Issues = @(),
        [string[]]$Branches = @(),
        [string[]]$LocalBranches = @(),
        [object[]]$PullRequests = @(),
        [int]$Only = 0
    )
    $state = @{}
    foreach ($issue in $Issues) { $state[[int]$issue.number] = "$($issue.state)" }
    $branchFor = @{}
    foreach ($branch in @($Branches) + @($LocalBranches)) {
        $number = Get-TicketBranchIssue $branch
        if ($number -and -not $branchFor.ContainsKey($number)) { $branchFor[$number] = $branch -replace '^(refs/heads/|origin/)', '' }
    }
    $localBranches = @($LocalBranches | ForEach-Object { $_ -replace '^refs/heads/', '' })
    $prsFor = @{}
    foreach ($pr in $PullRequests | Where-Object { $_ }) {
        $number = Get-TicketBranchIssue "$($pr.headRefName)"
        if ($number) { $prsFor[$number] = @($prsFor[$number]) + @($pr) | Where-Object { $_ } }
    }

    $selected = $null
    $skipped = @()
    $candidates = $Issues | Where-Object {
        $issue = $_
        $workerLabels = @(Get-TicketLabels $issue | Where-Object { $script:WorkerLabels.Contains($_) })
        $issue.state -eq 'OPEN' -and $workerLabels.Count -gt 0 -and ($Only -eq 0 -or [int]$issue.number -eq $Only)
    } | Sort-Object { [int]$_.number }
    foreach ($ticket in $candidates) {
        $number = [int]$ticket.number
        $labels = Get-TicketLabels $ticket
        $workers = @($labels | Where-Object { $script:WorkerLabels.Contains($_) })
        $worker = if ($workers.Count -eq 1) { $script:WorkerLabels[$workers[0]] }
        $openBlockers = @(Get-TicketBlockers $ticket | Where-Object { $state[$_] -ne 'CLOSED' })
        $prs = @($prsFor[$number] | Where-Object { $_ } | Sort-Object { [int]$_.number })
        $takeover = $null
        $reason = if ("$($ticket.title)" -match '^\s*Spec:') { 'it is a parent spec (titled "Spec:")' }
            elseif ($labels -contains 'ready-for-human') { 'it is labelled ready-for-human' }
            elseif ($workers.Count -gt 1) { "it is labelled for both workers ($($workers -join ', '))" }
            elseif ($openBlockers.Count -gt 0) {
                $named = $openBlockers | ForEach-Object { if ($state.ContainsKey($_)) { "#$_" } else { "#$_ (not found)" } }
                "it is blocked by $($named -join ', ')"
            }
            elseif ($prs.Count -gt 0 -and $worker -ne 'codex') {
                "it already has the open PR #$($prs[0].number) ($($prs[0].headRefName)); only ready-for-codex PRs are taken over"
            }
            elseif ($prs.Count -gt 1) { "it has several open PRs ($(($prs | ForEach-Object { "#$($_.number)" }) -join ', ')); take over one by hand" }
            elseif ($prs.Count -eq 1) {
                $pr = $prs[0]
                if ($pr.isCrossRepository) { "its PR #$($pr.number) comes from a fork" }
                elseif ("$($pr.baseRefName)" -ne 'development') { "its PR #$($pr.number) targets $($pr.baseRefName), not development" }
                elseif ($pr.isDraft) { "its PR #$($pr.number) is a draft" }
                elseif ($localBranches -contains "$($pr.headRefName)") {
                    "the working copy already has the local branch $($pr.headRefName) (a dry-run leftover?); delete it by hand to take over PR #$($pr.number)"
                }
                else { $takeover = [pscustomobject]@{ Number = [int]$pr.number; Branch = "$($pr.headRefName)"; Url = "$($pr.url)" } }
            }
            elseif ($branchFor.ContainsKey($number)) { "it already has the branch $($branchFor[$number]) but no open PR" }
        if ($reason) {
            $skipped += [pscustomobject]@{ Number = $number; Title = "$($ticket.title)"; Reason = $reason }
        } elseif (-not $selected) {
            $selected = [pscustomobject]@{
                Number      = $number
                Title       = "$($ticket.title)"
                Labels      = $labels
                Worker      = $worker
                Route       = if ($takeover) { 'takeover' } else { $worker }
                PullRequest = $takeover
            }
        }
    }
    [pscustomobject]@{ Selected = $selected; Skipped = $skipped }
}

# ticket/<number>-<slug>: the first five words of the title, lowercase ASCII letters and
# digits joined by hyphens.
function Get-TicketBranchName([int]$Number, [string]$Title) {
    $words = @([regex]::Matches($Title.ToLowerInvariant(), '[a-z0-9]+') | ForEach-Object { $_.Value } | Select-Object -First 5)
    if ($words.Count -eq 0) { return "ticket/$Number" }
    return "ticket/$Number-$($words -join '-')"
}

# The TestResults*.xml files among `git status --porcelain` lines: a test run outside
# run-gates.ps1 left them, and they are refused rather than committed.
function Get-StrayTestResultFiles([string[]]$StatusLines) {
    @($StatusLines | ForEach-Object { ($_.Substring(3) -split ' -> ')[-1].Trim('"') } | Where-Object { $_ -match '(^|/)TestResults[^/]*\.xml$' })
}

# The orchestrator's commit message for a review-fix round: "Fix review findings, round
# <n> (#<number>)", then the fixer's English summary.
function New-ReviewFixCommitMessage([int]$Number, [int]$Round, [string]$Body) {
    New-TicketCommitMessage -Number $Number -Title "Fix review findings, round $Round" -Body $Body
}

# The orchestrator's commit message for a ticket: "<title> (#<number>)", then the
# worker's English summary.
function New-TicketCommitMessage([int]$Number, [string]$Title, [string]$Body) {
    $message = "$($Title.Trim()) (#$Number)"
    if (-not [string]::IsNullOrWhiteSpace($Body)) { $message += "`n`n$($Body.Trim())" }
    return $message
}

# Throws unless the message references the issue and carries no AI attribution (the
# repo rule in CLAUDE.md holds under automation too, whatever a harness adds).
function Assert-CommitMessage([string]$Message, [int]$Number) {
    if ($Message -notmatch "#$Number\b") { throw "The commit message does not reference #$Number." }
    Assert-NoAiAttribution -Text $Message -What 'The commit message'
}

# Throws when the text carries AI attribution. Everything the pipeline writes to git or
# GitHub (commits, PR text, issue comments) goes through it.
function Assert-NoAiAttribution([string]$Text, [string]$What) {
    $attribution = @('Co-Authored-By:', 'Generated with \[?(Claude|Codex|ChatGPT|OpenAI)', 'noreply@anthropic\.com', [char]::ConvertFromUtf32(0x1F916))
    foreach ($pattern in $attribution) {
        $found = [regex]::Match($Text, $pattern, 'IgnoreCase')
        if ($found.Success) { throw "$What carries AI attribution ('$($found.Value)'), which the repo rules forbid." }
    }
}

# The description of the PR the orchestrator opens for a green ticket: the issue
# reference, the worker's English summary and the commits on the branch.
function New-PullRequestBody([int]$Number, [string]$Summary, [string[]]$Commits) {
    $lines = @("Ticket: #$Number", '')
    if (-not [string]::IsNullOrWhiteSpace($Summary)) { $lines += $Summary.Trim(), '' }
    $lines += '## Commits', ''
    $lines += @($Commits | ForEach-Object { "- $_" })
    $lines += '', 'Opened and merged by the ticket pipeline after green EditMode and PlayMode gates.'
    return ($lines -join "`n")
}

# The issue comment that hands a red ticket to the owner: which step failed, the reason
# (failing tests, findings, the branch and PR), and what the pipeline did and did not do.
function New-HumanHandoffComment([string]$Step, [string]$Reason) {
    $quoted = (($Reason.Trim() -split "`r?`n") | ForEach-Object { "    $_" }) -join "`n"
    return @"
The ticket pipeline stopped at the **$Step** step and handed this ticket to a human (``ready-for-human``).

What failed:

$quoted

The whole run has stopped: no later ticket was started. Nothing was force-pushed or deleted; the branch, any PR and the pipeline working copy are left as they are for a look. To put the ticket back in the queue, resolve it and remove ``ready-for-human``.
"@
}
