# Lists the test classes outside your own diff that refer to something your change removed or renamed, so you run them
# too: a test elsewhere may still expect what you took away (e.g. a GameObject name like "Missing", a member, a constant).
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/affected-tests.ps1 -Base origin/spec/407-v0773-polish
# Prints one class per line and, last, a -testFilter value for tools/unity.ps1. A heuristic: it finds names, not meaning.

param([string]$Base = "origin/development", [string]$Head = "HEAD")

$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $diff = git diff "$Base...$Head" --unified=0 -- "Assets/_Project/Scripts" "Assets/_Project/Editor" | Out-String
    $removed = @(); $added = @()
    foreach ($line in $diff -split "`n") {
        if ($line.StartsWith("---") -or $line.StartsWith("+++")) { continue }
        if ($line.StartsWith("-")) { $removed += $line.Substring(1) }
        elseif ($line.StartsWith("+")) { $added += $line.Substring(1) }
    }
    $addedText = $added -join "`n"

    # Names that the change took away: string literals (GameObject names, labels) and declared members or types.
    $names = New-Object System.Collections.Generic.HashSet[string]
    foreach ($line in $removed) {
        if ($line.TrimStart().StartsWith("//")) { continue }
        foreach ($m in [regex]::Matches($line, '"([A-Za-z][A-Za-z0-9 _\-]{2,40})"')) { [void]$names.Add('"' + $m.Groups[1].Value + '"') }
        foreach ($m in [regex]::Matches($line, '\b(?:class|struct|enum|interface|const\s+\w+|static\s+\w+|public\s+[\w<>\[\],? ]+?|internal\s+[\w<>\[\],? ]+?|private\s+[\w<>\[\],? ]+?)\s+([A-Z]\w{3,})\s*[({=;]')) {
            [void]$names.Add($m.Groups[1].Value)
        }
    }
    $gone = @($names | Where-Object { -not $addedText.Contains($_) })
    if ($gone.Count -eq 0) { "Nothing removed or renamed that tests could refer to."; return }

    $changedTests = @(git diff "$Base...$Head" --name-only -- "Assets/_Project/Tests" | ForEach-Object { Split-Path -Leaf $_ })
    $hits = @{}
    foreach ($file in Get-ChildItem -Recurse -Filter *.cs "Assets/_Project/Tests") {
        if ($changedTests -contains $file.Name) { continue }
        $text = Get-Content -Raw $file.FullName
        foreach ($name in $gone) {
            $pattern = if ($name.StartsWith('"')) { [regex]::Escape($name) } else { '\b' + [regex]::Escape($name) + '\b' }
            if ($text -match $pattern) {
                $class = [IO.Path]::GetFileNameWithoutExtension($file.Name)
                if (-not $hits.ContainsKey($class)) { $hits[$class] = New-Object System.Collections.Generic.List[string] }
                $hits[$class].Add($name)
            }
        }
    }
    if ($hits.Count -eq 0) { "No other test class refers to the removed names: " + ($gone -join ", "); return }
    foreach ($class in ($hits.Keys | Sort-Object)) { "{0}  ({1})" -f $class, (($hits[$class] | Select-Object -Unique) -join ", ") }
    "-Filter `"" + (($hits.Keys | Sort-Object | ForEach-Object { "StarCartel.Tests.$_" }) -join "|") + "`""
}
finally { Pop-Location }
