<#
  PreToolUse guard for Claude Code. Enforces CLAUDE.md §3 in code instead of trusting the prompt:
    deny  merge a PR, push to main/master, force-push, --no-verify, commit on main/master
    ask   installs, recursive deletes, history-destroying git, branch deletion,
          edits to CI workflows, build/analyzer settings, secrets, and this guard itself
  Input: the hook JSON on stdin. Output: a permission decision JSON on stdout (nothing = no opinion).
  Fails open (prints nothing) on unexpected input, so a broken guard never blocks normal work.
  Test: '{"tool_name":"Bash","tool_input":{"command":"git push origin main"}}' | pwsh -File .claude/hooks/guard.ps1
#>
$ErrorActionPreference = 'Stop'
$protected = @('main', 'master')

function Write-Decision([string]$decision, [string]$reason) {
    @{ hookSpecificOutput = @{ hookEventName = 'PreToolUse'; permissionDecision = $decision; permissionDecisionReason = "guard: $reason" } } |
        ConvertTo-Json -Compress -Depth 4
    exit 0
}

function Get-CurrentBranch {
    try { (& git rev-parse --abbrev-ref HEAD 2>$null | Out-String).Trim() } catch { '' }
}

try { $hook = [Console]::In.ReadToEnd() | ConvertFrom-Json } catch { exit 0 }
$tool = [string]$hook.tool_name
$inputObj = $hook.tool_input
if ($hook.cwd -and (Test-Path -LiteralPath $hook.cwd)) { Set-Location -LiteralPath $hook.cwd }

# ------------------------------------------------------------------------------------------------ file edits
if ($tool -in @('Edit', 'Write', 'MultiEdit', 'NotebookEdit')) {
    $path = [string]$inputObj.file_path
    if (-not $path) { $path = [string]$inputObj.notebook_path }
    $p = $path -replace '\\', '/'
    $rules = @(
        @{ Re = '/\.github/workflows/';                              Why = 'CI workflow edits need the owner''s OK' },
        @{ Re = '/(Directory\.Build\.props|Directory\.Packages\.props|\.editorconfig|global\.json)$'; Why = 'build, analyzer or package-version settings need the owner''s OK' },
        @{ Re = '/\.env(\.[^/]*)?$';                                  Why = 'secrets file' ; Except = '\.env\.example$' },
        @{ Re = '\.(pfx|pem|key|p12|snk)$';                           Why = 'key or certificate file' },
        @{ Re = '/appsettings\.Production[^/]*\.json$';               Why = 'production configuration' },
        @{ Re = '/\.claude/(settings(\.local)?\.json|hooks/)';        Why = 'changes the agent''s own guard rails' }
    )
    foreach ($r in $rules) {
        if ($p -match $r.Re -and -not ($r.Except -and $p -match $r.Except)) { Write-Decision 'ask' "$($r.Why): $path" }
    }
    exit 0
}

# ------------------------------------------------------------------------------------------------ shell commands
if ($tool -notin @('Bash', 'PowerShell')) { exit 0 }
$command = [string]$inputObj.command
if (-not $command) { exit 0 }

# Look at each simple command of a chain separately, so text inside a commit message or heredoc
# (a line that does not start with git/gh/...) is not mistaken for a command.
$segments = $command -split '(\r?\n|&&|\|\||;|\|)' | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -notmatch '^(\r?\n|&&|\|\||;|\|)$' }
$branch = $null

foreach ($seg in $segments) {
    $tokens = @($seg -split '\s+' | Where-Object { $_ })
    # Drop leading env assignments (FOO=1), sudo, call operators.
    while ($tokens.Count -and ($tokens[0] -match '^[A-Za-z_][A-Za-z0-9_]*=' -or $tokens[0] -in @('sudo', '&', 'command', 'exec'))) { $tokens = @($tokens | Select-Object -Skip 1) }
    if (-not $tokens.Count) { continue }
    $exe = ($tokens[0] -replace '^.*[\\/]', '' -replace '\.exe$', '').ToLowerInvariant()
    $argv = @($tokens | Select-Object -Skip 1)
    $sub = if ($argv.Count) { $argv[0].ToLowerInvariant() } else { '' }
    $rest = @($argv | Select-Object -Skip 1)

    if ($seg -match '(^|\s)--no-verify(\s|$)') { Write-Decision 'deny' 'never skip git hooks (--no-verify)' }

    if ($exe -eq 'git') {
        # Skip global options like -C <dir>, -c k=v.
        $i = 0
        while ($i -lt $argv.Count -and $argv[$i] -match '^-(C|c)$') { $i += 2 }
        $sub = if ($i -lt $argv.Count) { $argv[$i].ToLowerInvariant() } else { '' }
        $rest = @($argv | Select-Object -Skip ($i + 1))

        switch ($sub) {
            'push' {
                if ($rest | Where-Object { $_ -match '^(-f|--force|--force-with-lease(=.*)?|--force-if-includes|--mirror)$' -or $_ -match '^\+' }) {
                    Write-Decision 'deny' 'force-push is never allowed'
                }
                if ($rest | Where-Object { $_ -match '^(--delete|-d)$' -or $_ -match '^:[^/]' }) { Write-Decision 'ask' 'deletes a remote branch' }
                $refs = @($rest | Where-Object { $_ -notmatch '^-' } | Select-Object -Skip 1)   # skip the remote name
                foreach ($ref in $refs) {
                    $target = ($ref -split ':')[-1] -replace '^refs/heads/', ''
                    if ($target -in $protected) { Write-Decision 'deny' "pushing to $target is never allowed; push an agent/* branch and open a PR" }
                }
                if (-not $refs.Count) {
                    if ($null -eq $branch) { $branch = Get-CurrentBranch }
                    if ($branch -in $protected) { Write-Decision 'deny' "current branch is $branch; push an agent/* branch and open a PR" }
                }
            }
            'commit' {
                if ($null -eq $branch) { $branch = Get-CurrentBranch }
                if ($branch -in $protected) { Write-Decision 'deny' "never commit on $branch; create an agent/* branch first (git switch -c agent/<slug>)" }
            }
            'merge' {
                if ($null -eq $branch) { $branch = Get-CurrentBranch }
                if ($branch -in $protected) { Write-Decision 'deny' "never merge into $branch; the owner merges PRs" }
            }
            'reset'  { if ($rest -contains '--hard') { Write-Decision 'ask' 'git reset --hard discards work' } }
            'clean'  { if ($rest | Where-Object { $_ -match '^-[a-zA-Z]*f' }) { Write-Decision 'ask' 'git clean deletes untracked files' } }
            'branch' { if ($rest | Where-Object { $_ -cmatch '^-(D|d)$' -or $_ -eq '--delete' }) { Write-Decision 'ask' 'deletes a branch' } }
            'checkout' { if ($rest -contains '--' -or $rest -contains '.') { Write-Decision 'ask' 'git checkout -- discards local changes' } }
            'restore' { if (-not ($rest -contains '--staged')) { Write-Decision 'ask' 'git restore discards local changes' } }
            'stash'  { if ($rest | Where-Object { $_ -in @('drop', 'clear') }) { Write-Decision 'ask' 'drops stashed work' } }
            'rebase' { Write-Decision 'ask' 'rebase rewrites history' }
            'filter-branch' { Write-Decision 'deny' 'history rewriting is never allowed' }
        }
        continue
    }

    if ($exe -eq 'gh') {
        if ($sub -eq 'pr' -and $rest.Count -and $rest[0] -eq 'merge') { Write-Decision 'deny' 'the agent never merges PRs; the owner does' }
        if ($sub -eq 'api' -and ($seg -match '/merge\b' -or $seg -match '(?i)-X\s*(PUT|DELETE)')) { Write-Decision 'ask' 'gh api call that changes repository state' }
        if ($sub -eq 'repo' -and $rest.Count -and $rest[0] -in @('delete', 'archive', 'edit')) { Write-Decision 'deny' 'repository settings belong to the owner' }
        if ($sub -in @('secret', 'variable')) { Write-Decision 'ask' 'changes GitHub secrets or variables' }
        continue
    }

    # Installs (CLAUDE.md §3: ask first).
    $isInstall =
        ($exe -in @('winget', 'choco', 'scoop', 'brew', 'apt', 'apt-get', 'dnf', 'yum') -and $sub -in @('install', 'upgrade')) -or
        ($exe -in @('npm', 'pnpm', 'yarn') -and $sub -in @('i', 'install', 'add') -and ($argv -contains '-g' -or $argv -contains '--global')) -or
        ($exe -eq 'dotnet' -and $sub -eq 'tool' -and $rest.Count -and $rest[0] -in @('install', 'update') -and ($rest -contains '-g' -or $rest -contains '--global')) -or
        ($exe -eq 'cargo' -and $sub -eq 'install') -or
        ($exe -eq 'rustup-init') -or
        ($exe -in @('pwsh', 'powershell') -and $seg -match 'kamala\.ps1"?\s+setup') -or
        ($seg -match 'dotnet-install\.(ps1|sh)') -or
        ($exe -in @('msiexec', 'install-module', 'install-package'))
    if ($isInstall) { Write-Decision 'ask' "installs software on this machine: $seg" }

    # Recursive deletes.
    $isRecursiveDelete =
        ($exe -eq 'rm' -and ($argv | Where-Object { $_ -match '^-[a-zA-Z]*[rR]' -or $_ -eq '--recursive' })) -or
        ($exe -in @('remove-item', 'ri', 'del', 'rd', 'rmdir') -and $seg -match '(?i)-r(ecurse)?\b') -or
        ($exe -in @('rmdir', 'rd') -and $seg -match '(?i)/s\b')
    if ($isRecursiveDelete) {
        # Build output is fine to delete.
        $targets = @($argv | Where-Object { $_ -notmatch '^-' -and $_ -notmatch '^/' })
        $onlyBuildOutput = $targets.Count -and -not ($targets | Where-Object { ($_ -replace '\\', '/').TrimEnd('/') -notmatch '(^|/)(bin|obj|target|TestResults|artifacts|node_modules|__pycache__)(/\*?)?$' })
        if (-not $onlyBuildOutput) { Write-Decision 'ask' "recursive delete: $seg" }
    }
}
exit 0
