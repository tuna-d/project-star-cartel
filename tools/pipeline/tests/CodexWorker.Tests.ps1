# Plain-PowerShell tests for the Codex worker adapter. No Pester, no Codex and no
# network needed: the verdict is checked on fixture events, and run-codex-worker.ps1
# runs against a fake codex (tests\fake-codex.ps1, picked up through CODEX_EXE) in a
# throwaway marked git repo, with the ticket read from a file instead of GitHub.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/pipeline/tests/CodexWorker.Tests.ps1
# Exits 0 when every check passes, 1 otherwise.

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '..\PipelineCommon.ps1')
$workerScript = Join-Path $PSScriptRoot '..\run-codex-worker.ps1'
$fakeCodex = Join-Path $PSScriptRoot 'fake-codex.cmd'

$script:failures = 0
function Check([string]$name, [scriptblock]$body) {
    try { & $body; Write-Host "PASS  $name" }
    catch { $script:failures++; Write-Host "FAIL  $name -- $($_.Exception.Message)" }
}
function Assert-True($condition, [string]$message) { if (-not $condition) { throw $message } }
function New-TempDir {
    $dir = Join-Path ([IO.Path]::GetTempPath()) ("sc-codex-test-" + [Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $dir | Out-Null
    return $dir
}
# A marked repo with one commit, so HEAD exists and a clean status means "no changes".
function New-MarkedRepo {
    $ErrorActionPreference = 'Continue'
    $dir = New-TempDir
    git -C $dir init --quiet 2>$null | Out-Null
    git -C $dir config user.email 'test@example.com'
    git -C $dir config user.name 'test'
    Set-Content -Path (Join-Path $dir 'README.md') -Value 'test' -Encoding ascii
    Set-Content -Path (Join-Path $dir '.gitignore') -Value '/Logs/' -Encoding ascii
    New-Item -ItemType Directory -Path (Join-Path $dir '.vscode') | Out-Null
    Set-Content -Path (Join-Path $dir '.vscode\settings.json') -Value '{}' -Encoding ascii
    git -C $dir add -A 2>$null | Out-Null
    git -C $dir commit --quiet -m 'init' 2>$null | Out-Null
    Set-Content -Path (Join-Path $dir '.git\star-cartel-pipeline') -Value 'test' -Encoding ascii
    return $dir
}
function New-Ticket([string]$label = 'ready-for-codex', [string]$state = 'OPEN') {
    [pscustomobject]@{
        number   = 42
        title    = 'Show the score'
        state    = $state
        body     = "## What to build`n`nA score label.`n`n## Acceptance criteria`n`n- [ ] The score shows."
        labels   = @([pscustomobject]@{ name = $label })
        comments = @([pscustomobject]@{ author = [pscustomobject]@{ login = 'tuna-d' }; body = 'Use Orbitron.' })
    }
}
function New-TicketFile($ticket) {
    $file = Join-Path (New-TempDir) 'ticket.json'
    $ticket | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $file -Encoding utf8
    return $file
}
function Event([hashtable]$e) { [pscustomobject]$e }
function Item([string]$type, [hashtable]$fields) {
    $item = @{ id = 'item_1'; type = $type } + $fields
    Event @{ type = 'item.completed'; item = [pscustomobject]$item }
}
$doneReport = '{"status":"done","failed_steps":[],"summary":"Added a score label.","tests":"EditMode: 12 passed."}'
$completed = @((Event @{ type = 'thread.started' }), (Event @{ type = 'turn.started' }), (Event @{ type = 'turn.completed' }))

# Runs run-codex-worker.ps1 in a child PowerShell with the fake codex, as the
# orchestrator would, and returns its exit code and output. $mode tells the fake what to do.
function Invoke-Worker([string]$path, [string]$ticketFile, [string]$mode) {
    $ErrorActionPreference = 'Continue'
    $env:CODEX_EXE = $fakeCodex
    $env:FAKE_CODEX_MODE = $mode
    try {
        $output = & powershell -NoProfile -ExecutionPolicy Bypass -File $workerScript -Issue 42 -Path $path -TicketFile $ticketFile 2>&1 | ForEach-Object { "$_" }
    } finally {
        Remove-Item Env:CODEX_EXE, Env:FAKE_CODEX_MODE -ErrorAction SilentlyContinue
    }
    return @{ ExitCode = $LASTEXITCODE; Output = ($output -join "`n") }
}
function Get-Head([string]$path) { (git -C $path rev-parse HEAD) }

$temp = @()
try {
    # --- The prompt -------------------------------------------------------------------
    Check 'the prompt quotes the ticket and its comments' {
        $prompt = New-CodexWorkerPrompt (New-Ticket)
        Assert-True ($prompt -like '*ticket #42*') 'no issue number'
        Assert-True ($prompt -like '*Show the score*') 'no title'
        Assert-True ($prompt -like '*- `[ `] The score shows.*') 'no body'
        Assert-True ($prompt -like '*tuna-d*Use Orbitron.*') 'no comment'
        Assert-True ($prompt -like '*ready-for-codex*') 'no labels'
        Assert-True ($prompt -notlike '*{{*') 'a placeholder was left in'
    }
    Check 'placeholders inside the ticket text are not filled in' {
        $ticket = New-Ticket
        $ticket.title = 'Show {{BODY}}'
        $prompt = New-CodexWorkerPrompt $ticket
        Assert-True ($prompt -like '*Show {{BODY}}*') 'a placeholder in the title was replaced'
    }
    Check 'the prompt overrides committing, pull requests and merging' {
        $prompt = New-CodexWorkerPrompt (New-Ticket)
        foreach ($word in 'uncommitted', 'commit', 'pull request', 'merge', 'AGENTS.md') {
            Assert-True ($prompt -like "*$word*") "the prompt does not mention '$word'"
        }
    }

    # --- Which tickets ----------------------------------------------------------------
    Check 'an open ready-for-codex ticket is accepted' { Assert-CodexTicket (New-Ticket) }
    Check 'a ready-for-claude ticket is refused' {
        $refused = $false
        try { Assert-CodexTicket (New-Ticket 'ready-for-claude') } catch { $refused = $_.Exception.Message -like '*ready-for-codex*' }
        Assert-True $refused 'not refused'
    }
    Check 'a closed ticket is refused' {
        $refused = $false
        try { Assert-CodexTicket (New-Ticket 'ready-for-codex' 'CLOSED') } catch { $refused = $true }
        Assert-True $refused 'not refused'
    }

    # --- The verdict ------------------------------------------------------------------
    Check 'changes, a completed turn and a done report are green' {
        $v = Get-CodexVerdict -Events $completed -LastMessage $doneReport -ExitCode 0 -ChangedFiles @(' M a.cs')
        Assert-True $v.Passed "expected green: $($v.Problems -join '; ')"
        Assert-True ($v.Report.summary -eq 'Added a score label.') 'summary not returned'
    }
    Check 'no changes is red although the exit code is 0 and the report says done' {
        $v = Get-CodexVerdict -Events $completed -LastMessage $doneReport -ExitCode 0 -ChangedFiles @()
        Assert-True (-not $v.Passed) 'expected red'
        Assert-True (($v.Problems -join ' ') -like '*changed nothing*') "wrong problem: $($v.Problems -join '; ')"
    }
    Check 'a reported failed step is red although the exit code is 0' {
        $report = '{"status":"done","failed_steps":["dotnet build kept failing"],"summary":"s","tests":"t"}'
        $v = Get-CodexVerdict -Events $completed -LastMessage $report -ExitCode 0 -ChangedFiles @(' M a.cs')
        Assert-True (-not $v.Passed) 'expected red'
        Assert-True (($v.Problems -join ' ') -like '*dotnet build kept failing*') 'failed step not named'
    }
    Check 'a failed status is red' {
        $report = '{"status":"failed","failed_steps":[],"summary":"Spec gap.","tests":"none"}'
        $v = Get-CodexVerdict -Events $completed -LastMessage $report -ExitCode 0 -ChangedFiles @(' M a.cs')
        Assert-True (-not $v.Passed) 'expected red'
        Assert-True ($v.Report.summary -eq 'Spec gap.') 'summary of a failed run not returned'
    }
    Check 'a turn.failed or error event is red' {
        foreach ($bad in @((Event @{ type = 'turn.failed'; error = [pscustomobject]@{ message = 'stream closed' } }),
                           (Event @{ type = 'error'; message = 'rate limited' }))) {
            $v = Get-CodexVerdict -Events ($completed + $bad) -LastMessage $doneReport -ExitCode 0 -ChangedFiles @(' M a.cs')
            Assert-True (-not $v.Passed) "expected red for $($bad.type)"
        }
    }
    Check 'a session without turn.completed is red' {
        $v = Get-CodexVerdict -Events $completed[0..1] -LastMessage $doneReport -ExitCode 0 -ChangedFiles @(' M a.cs')
        Assert-True (-not $v.Passed) 'expected red'
    }
    Check 'a missing or unreadable report is red' {
        foreach ($message in @($null, '', 'All done!', '{"status":"done"}')) {
            $v = Get-CodexVerdict -Events $completed -LastMessage $message -ExitCode 0 -ChangedFiles @(' M a.cs')
            Assert-True (-not $v.Passed) "expected red for '$message'"
        }
    }
    Check 'a non-zero exit code, a timeout or moved git refs are red' {
        $v = Get-CodexVerdict -Events $completed -LastMessage $doneReport -ExitCode 1 -ChangedFiles @(' M a.cs')
        Assert-True (-not $v.Passed) 'exit code 1 was green'
        $v = Get-CodexVerdict -Events $completed -LastMessage $doneReport -ExitCode 0 -ChangedFiles @(' M a.cs') -TimedOut
        Assert-True (-not $v.Passed) 'timeout was green'
        $v = Get-CodexVerdict -Events $completed -LastMessage $doneReport -ExitCode 0 -ChangedFiles @(' M a.cs') -RefsChanged @('HEAD')
        Assert-True (-not $v.Passed) 'moved refs were green'
    }
    Check 'failed commands are listed but do not decide the verdict' {
        $red = Item 'command_execution' @{ command = 'rg Score'; exit_code = 1; status = 'failed' }
        $v = Get-CodexVerdict -Events ($completed + $red) -LastMessage $doneReport -ExitCode 0 -ChangedFiles @(' M a.cs')
        Assert-True $v.Passed "expected green: $($v.Problems -join '; ')"
        Assert-True ($v.FailedCommands.Count -eq 1 -and $v.FailedCommands[0] -like '*rg Score*') 'failed command not listed'
    }
    Check 'events are read from JSONL, skipping lines that are not JSON' {
        $file = Join-Path (New-TempDir) 'events.jsonl'
        Set-Content -LiteralPath $file -Encoding utf8 -Value @('{"type":"thread.started"}', 'Reading prompt from stdin...', '{"type":"turn.completed"}')
        $events = Read-CodexEvents $file
        Assert-True ($events.Count -eq 2 -and $events[1].type -eq 'turn.completed') "read $($events.Count) events"
    }

    # --- The script, with the fake codex ----------------------------------------------
    $ticketFile = New-TicketFile (New-Ticket)
    $temp += Split-Path -Parent $ticketFile

    Check 'the script refuses a folder without the pipeline marker' {
        $dir = New-TempDir; $script:temp += $dir
        $r = Invoke-Worker $dir $ticketFile 'write'
        Assert-True ($r.ExitCode -eq 2) "exit code $($r.ExitCode)"
        Assert-True ($r.Output -like '*CODEX: ERROR*') $r.Output
        Assert-True (-not (Test-Path (Join-Path $dir 'Logs\fake-codex-args.txt'))) 'codex was started'
    }
    Check 'the script refuses a working copy with local changes' {
        $repo = New-MarkedRepo; $script:temp += $repo
        Set-Content -Path (Join-Path $repo 'stray.txt') -Value 'x'
        $r = Invoke-Worker $repo $ticketFile 'write'
        Assert-True ($r.ExitCode -eq 2) "exit code $($r.ExitCode)"
        Assert-True ($r.Output -like '*stray.txt*') $r.Output
    }
    Check 'the script refuses a ticket that is not ready-for-codex' {
        $repo = New-MarkedRepo; $script:temp += $repo
        $claudeTicket = New-TicketFile (New-Ticket 'ready-for-claude'); $script:temp += (Split-Path -Parent $claudeTicket)
        $r = Invoke-Worker $repo $claudeTicket 'write'
        Assert-True ($r.ExitCode -eq 2) "exit code $($r.ExitCode)"
        Assert-True (-not (Test-Path (Join-Path $repo 'Logs\fake-codex-args.txt'))) 'codex was started'
    }
    Check 'a run that writes files leaves them uncommitted and returns the summary' {
        $repo = New-MarkedRepo; $script:temp += $repo
        $head = Get-Head $repo
        $r = Invoke-Worker $repo $ticketFile 'write'
        Assert-True ($r.ExitCode -eq 0) "exit code $($r.ExitCode): $($r.Output)"
        Assert-True ($r.Output -match '(?m)^CODEX: DONE\s*$') $r.Output
        Assert-True ($r.Output -like '*SUMMARY: Added a score label.*') 'summary not printed'
        Assert-True ((Get-Head $repo) -eq $head) 'HEAD moved'
        Assert-True (Test-Path (Join-Path $repo 'Score.cs')) 'the change is gone'
        Assert-True ((git -C $repo status --porcelain) -like '*Score.cs*') 'the change is not uncommitted'
        $result = Get-Content -LiteralPath (Join-Path $repo 'Logs\codex-42.result.json') -Raw | ConvertFrom-Json
        Assert-True ($result.verdict -eq 'DONE' -and $result.summary -eq 'Added a score label.') 'result file wrong'
        $summary = Get-Content -LiteralPath (Join-Path $repo 'Logs\codex-42.summary.md') -Raw
        Assert-True ($summary.Trim() -eq 'Added a score label.') "summary file for the commit body wrong: $summary"
        $prompt = Get-Content -LiteralPath (Join-Path $repo 'Logs\codex-42.prompt.md') -Raw
        Assert-True ($prompt -like '*Show the score*') 'prompt not saved'
    }
    Check 'codex is run headless with the workspace-write sandbox in the working copy' {
        $repo = New-MarkedRepo; $script:temp += $repo
        $r = Invoke-Worker $repo $ticketFile 'write'
        $argLine = Get-Content -LiteralPath (Join-Path $repo 'Logs\fake-codex-args.txt') -Raw
        Assert-True ($argLine -like 'exec *') "not codex exec: $argLine"
        Assert-True ($argLine -like '*--sandbox workspace-write*') "no workspace-write sandbox: $argLine"
        Assert-True ($argLine -like "*--cd*$repo*") "not run in the working copy: $argLine"
        Assert-True ($argLine -like '*--output-schema*') "no output schema: $argLine"
    }
    Check 'a run that changes nothing is a failure although codex exits 0' {
        $repo = New-MarkedRepo; $script:temp += $repo
        $r = Invoke-Worker $repo $ticketFile 'nothing'
        Assert-True ($r.ExitCode -eq 1) "exit code $($r.ExitCode): $($r.Output)"
        Assert-True ($r.Output -match '(?m)^CODEX: FAIL\s*$') $r.Output
    }
    Check 'a run whose report names a failed step is a failure although codex exits 0' {
        $repo = New-MarkedRepo; $script:temp += $repo
        $r = Invoke-Worker $repo $ticketFile 'failedstep'
        Assert-True ($r.ExitCode -eq 1) "exit code $($r.ExitCode): $($r.Output)"
        Assert-True ($r.Output -like '*Could not write Assets/Score.cs*') 'failed step not shown'
        Assert-True ($r.Output -like '*SUMMARY:*') 'summary not printed on failure'
        Assert-True (-not (Test-Path (Join-Path $repo 'Logs\codex-42.summary.md'))) 'a failed run wrote a summary file for the commit'
    }
    Check 'a run that commits is a failure' {
        $repo = New-MarkedRepo; $script:temp += $repo
        $r = Invoke-Worker $repo $ticketFile 'commit'
        Assert-True ($r.ExitCode -eq 1) "exit code $($r.ExitCode): $($r.Output)"
        Assert-True ($r.Output -like '*git*') $r.Output
    }
    Check 'editor-generated files changed by the run are not counted as the implementation' {
        $repo = New-MarkedRepo; $script:temp += $repo
        $r = Invoke-Worker $repo $ticketFile 'editoronly'
        Assert-True ($r.ExitCode -eq 1) "exit code $($r.ExitCode): $($r.Output)"
        Assert-True (-not (git -C $repo status --porcelain)) 'editor-generated file left dirty'
    }
} finally {
    foreach ($dir in $temp) { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue }
}

if ($script:failures -gt 0) { Write-Host "$script:failures check(s) failed."; exit 1 }
Write-Host 'All checks passed.'
exit 0
