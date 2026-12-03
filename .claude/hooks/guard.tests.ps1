<#
  Self-test for guard.ps1:  pwsh .claude/hooks/guard.tests.ps1
  Feeds hook JSON for each case and checks the decision (allow = no output). Exit 1 on any mismatch.
#>
$ErrorActionPreference = 'Stop'
$guard = Join-Path $PSScriptRoot 'guard.ps1'

# Throwaway repos on 'main' and on an agent branch, for the branch-aware rules.
$tmp = Join-Path ([IO.Path]::GetTempPath()) ("guard-test-" + [guid]::NewGuid().ToString('N'))
$onMain = Join-Path $tmp 'main'; $onAgent = Join-Path $tmp 'agent'
foreach ($d in $onMain, $onAgent) {
    New-Item -ItemType Directory -Force $d | Out-Null
    git -C $d init -q -b main
    git -C $d -c user.name=t -c user.email=t@t commit -q --allow-empty -m init
}
git -C $onAgent switch -q -c agent/test

$cases = @(
    # tool, input, cwd, expected
    @('Bash', @{ command = 'git status' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'git commit -m "T-1: x"' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'git commit -m "T-1: x"' }, $onMain, 'deny'),
    @('Bash', @{ command = 'git push -u origin agent/test' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'git push' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'git push' }, $onMain, 'deny'),
    @('Bash', @{ command = 'git push origin main' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push origin HEAD:refs/heads/main' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push --force origin agent/test' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push origin +agent/test' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push --force-with-lease' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push origin --delete agent/old' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'cd x && git commit --no-verify -m y' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git -C . merge agent/test' }, $onMain, 'deny'),
    @('Bash', @{ command = 'git merge origin/main' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'git reset --hard HEAD~1' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'git reset --soft HEAD~1' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'git branch -D agent/old' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'git rebase origin/main' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'gh pr merge 5 --squash' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'gh pr create --title x --body y' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'gh pr checks' }, $onAgent, 'allow'),
    @('Bash', @{ command = "git commit -F - <<'EOF'`nnever git push --force here`nEOF" }, $onAgent, 'allow'),
    @('Bash', @{ command = 'winget install GitHub.cli' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'npm i -g typescript' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'dotnet tool restore' }, $onAgent, 'allow'),
    @('PowerShell', @{ command = 'pwsh -NoProfile -File eng/kamala.ps1 setup' }, $onAgent, 'ask'),
    @('PowerShell', @{ command = 'pwsh eng/kamala.ps1 test' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'rm -rf src/Kamala.Web' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'rm -rf bin obj engines/imgcore/target' }, $onAgent, 'allow'),
    @('PowerShell', @{ command = 'Remove-Item -Recurse -Force .\docs' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'dotnet build Commonlyz.slnx -c Release && dotnet test' }, $onAgent, 'allow'),
    @('Edit', @{ file_path = 'C:\repo\.github\workflows\ci.yml' }, $onAgent, 'ask'),
    @('Write', @{ file_path = '/repo/.env' }, $onAgent, 'ask'),
    @('Write', @{ file_path = '/repo/.env.example' }, $onAgent, 'allow'),
    @('Edit', @{ file_path = '/repo/Directory.Build.props' }, $onAgent, 'ask'),
    @('Edit', @{ file_path = '/repo/.claude/hooks/guard.ps1' }, $onAgent, 'ask'),
    @('Edit', @{ file_path = '/repo/src/Kamala.Web/wwwroot/js/tool.js' }, $onAgent, 'allow'),
    @('Read', @{ file_path = '/repo/.env' }, $onAgent, 'allow'),   # reads are handled by permissions.deny, not this hook

    # Regressions found by the security review (2026-12-03).
    @('Bash', @{ command = 'git switch main && git commit -m x' }, $onAgent, 'deny'),
    @('PowerShell', @{ command = 'git switch main; git commit -m x' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git switch main && git merge --ff-only agent/x && git push' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git switch -c agent/new && git commit -m x && git push -u origin agent/new' }, $onMain, 'allow'),
    @('Bash', @{ command = "cd `"$onMain`" && git commit -m x" }, $onAgent, 'deny'),
    @('Bash', @{ command = "cd `"$onAgent`" && git commit -m x" }, $onMain, 'allow'),
    @('Bash', @{ command = "git -C `"$onMain`" commit -m x" }, $onAgent, 'deny'),
    @('Bash', @{ command = 'cd does-not-exist && git commit -m x' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'git push origin agent/x HEAD:heads/main' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push origin agent/x "HEAD:main"' }, $onAgent, 'deny'),
    @('Bash', @{ command = "git push origin 'agent/x:main'" }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push -u origin HEAD' }, $onMain, 'deny'),
    @('Bash', @{ command = 'git push -u origin HEAD' }, $onAgent, 'allow'),
    @('Bash', @{ command = '(cd sub && git push origin main)' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push origin agent/x -fu' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push -uf origin agent/x' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push origin "+agent/x"' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git --no-pager push --force origin agent/x' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'env GIT_TERMINAL_PROMPT=0 git push origin main' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'timeout 60 git push origin main' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git push --all origin' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'rm -rf bin /c/Users/someone/repo/src' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'git commit -n -m x' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git -c core.hooksPath=nul commit -m x' }, $onAgent, 'deny'),
    @('Bash', @{ command = 'git commit -m "never use --no-verify here"' }, $onAgent, 'allow'),
    @('Bash', @{ command = "git commit -F - <<'EOF'`nDo not pass --no-verify`nEOF" }, $onAgent, 'allow'),
    @('Bash', @{ command = 'git commit -am "fix"' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'dotnet add src/App package Foo' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'cargo add serde' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'pip install requests' }, $onAgent, 'ask'),
    @('Bash', @{ command = '.venv/bin/python -m pip install --require-hashes --no-deps -r requirements.txt' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'npm install left-pad' }, $onAgent, 'ask'),
    @('Bash', @{ command = 'npm install' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'npm ci' }, $onAgent, 'allow'),
    @('Bash', @{ command = 'git branch -f main abc123' }, $onAgent, 'ask'),
    @('PowerShell', @{ command = 'pwsh ./scripts/bootstrap.ps1 install' }, $onAgent, 'ask')
)

$failed = 0
try {
    foreach ($c in $cases) {
        $json = @{ tool_name = $c[0]; tool_input = $c[1]; cwd = $c[2]; hook_event_name = 'PreToolUse' } | ConvertTo-Json -Compress -Depth 4
        $out = $json | pwsh -NoProfile -NonInteractive -File $guard
        $actual = if ($out) { ($out | ConvertFrom-Json).hookSpecificOutput.permissionDecision } else { 'allow' }
        $label = "{0,-10} {1}" -f $c[0], ($c[1].Values | Select-Object -First 1)
        if ($actual -eq $c[3]) { Write-Host "ok    $($c[3].PadRight(5)) $label" -ForegroundColor Green }
        else { $failed++; Write-Host "FAIL  expected $($c[3]) got $actual : $label" -ForegroundColor Red }
    }
} finally { Remove-Item -Recurse -Force $tmp }

Write-Host "`n$($cases.Count - $failed)/$($cases.Count) passed"
if ($failed) { exit 1 }
