# A stand-in for the Codex CLI, used by CodexWorker.Tests.ps1 through CODEX_EXE. It
# behaves like `codex exec --json`: JSONL events on stdout, the final report in the
# --output-last-message file, exit code 0 whatever happened (as the real CLI does).
# FAKE_CODEX_MODE picks what the session does:
#   write       writes Score.cs and reports done
#   nothing     changes nothing and reports done
#   failedstep  writes Score.cs and reports a failed step
#   commit      writes Score.cs and commits it
#   editoronly  only rewrites .vscode/settings.json, as a Unity run would
$ErrorActionPreference = 'Continue'
# fake-codex.cmd hands the command line over in FAKE_CODEX_ARGS: passed as arguments,
# Windows PowerShell would try to bind '--cd' and '-' as parameters of this script.
$commandLine = $env:FAKE_CODEX_ARGS
$cd = [regex]::Match($commandLine, '--cd "([^"]+)"').Groups[1].Value
$last = [regex]::Match($commandLine, '--output-last-message "([^"]+)"').Groups[1].Value
$null = @($input)  # drain the prompt from stdin
New-Item -ItemType Directory -Force -Path (Join-Path $cd 'Logs') | Out-Null
Set-Content -LiteralPath (Join-Path $cd 'Logs\fake-codex-args.txt') -Value $commandLine

$report = '{"status":"done","failed_steps":[],"summary":"Added a score label.","tests":"EditMode: 12 passed."}'
switch ($env:FAKE_CODEX_MODE) {
    'write' { Set-Content -LiteralPath (Join-Path $cd 'Score.cs') -Value 'class Score {}' }
    'nothing' { }
    'failedstep' {
        Set-Content -LiteralPath (Join-Path $cd 'Score.cs') -Value 'class Score {}'
        $report = '{"status":"done","failed_steps":["Could not write Assets/Score.cs"],"summary":"Partly added a score label.","tests":"not run"}'
    }
    'commit' {
        Set-Content -LiteralPath (Join-Path $cd 'Score.cs') -Value 'class Score {}'
        git -C $cd add Score.cs 2>&1 | Out-Null
        git -C $cd commit --quiet -m 'score' 2>&1 | Out-Null
    }
    'editoronly' { Set-Content -LiteralPath (Join-Path $cd '.vscode\settings.json') -Value '{"dotnet.defaultSolution":"x.sln"}' }
}
Write-Output '{"type":"thread.started","thread_id":"fake"}'
Write-Output '{"type":"turn.started"}'
Write-Output '{"type":"item.completed","item":{"id":"item_0","type":"command_execution","command":"rg Score","exit_code":1,"status":"failed"}}'
Write-Output ('{"type":"item.completed","item":{"id":"item_1","type":"agent_message","text":' + ($report | ConvertTo-Json) + '}}')
Write-Output '{"type":"turn.completed","usage":{"input_tokens":1,"output_tokens":1}}'
Set-Content -LiteralPath $last -Value $report -Encoding utf8
exit 0
