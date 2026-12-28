<#
  PreToolUse guard for Claude Code. Enforces CLAUDE.md §3 in code instead of trusting the prompt:
    deny  merge a PR, push to main/master, force-push, skipping git hooks, commit/merge on main/master
    ask   installs and new dependencies, recursive deletes, history-destroying git, branch deletion,
          edits to CI workflows, build/analyzer settings, secrets, and this guard itself
  Input: the hook JSON on stdin. Output: a permission decision JSON on stdout (nothing = no opinion).
  Fails open (prints nothing) on unexpected input, so a broken guard never blocks normal work.
  It is a guard rail against accidents, not a sandbox: a determined script can always find another way.
  Test: pwsh .claude/hooks/guard.tests.ps1
#>
$ErrorActionPreference = 'Stop'
$protected = @('main', 'master')

function Write-Decision([string]$decision, [string]$reason) {
    @{ hookSpecificOutput = @{ hookEventName = 'PreToolUse'; permissionDecision = $decision; permissionDecisionReason = "guard: $reason" } } |
        ConvertTo-Json -Compress -Depth 4
    exit 0
}

try { $hook = [Console]::In.ReadToEnd() | ConvertFrom-Json } catch { exit 0 }
$tool = [string]$hook.tool_name
$inputObj = $hook.tool_input
$cwd = if ($hook.cwd -and (Test-Path -LiteralPath $hook.cwd)) { (Resolve-Path -LiteralPath $hook.cwd).Path } else { (Get-Location).Path }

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

function Get-Tokens([string]$text) {
    # Split on whitespace and strip shell punctuation around each word: quotes, ( ) { } and a trailing ;
    @($text -split '\s+' | ForEach-Object { $_ -replace '^[(\{''"]+', '' -replace '[)\}''";]+$', '' } | Where-Object { $_ })
}

function Resolve-Dir([string]$dir, [string]$base) {
    if (-not $dir -or $dir -eq '~') { return $HOME }
    $d = $dir -replace '^~', $HOME
    if ($d -match '^/([a-zA-Z])(/|$)') { $d = "$($Matches[1]):/" + $d.Substring(3) }   # Git Bash /c/... -> C:/...
    if (-not [IO.Path]::IsPathRooted($d)) { $d = Join-Path $base $d }
    if (Test-Path -LiteralPath $d -PathType Container) { return (Resolve-Path -LiteralPath $d).Path }
    return $null
}

function Get-BranchAt([string]$dir) {
    if (-not $dir) { return '?' }
    try { $b = (& git -C $dir rev-parse --abbrev-ref HEAD 2>$null | Out-String).Trim() } catch { $b = '' }
    return $b   # '' = not a git repository (the git command will fail on its own)
}

# Branch-sensitive decision: deny on a protected branch, ask when the branch cannot be known in advance.
function Test-Branch([string]$branch, [string]$what) {
    if ($branch -in $protected) { Write-Decision 'deny' "$what on $branch is never allowed; work on an agent/* branch and open a PR" }
    if ($branch -eq '?') { Write-Decision 'ask' "cannot tell in advance which branch this $what runs on" }
}

# Each simple command of a chain is checked separately and in order, tracking the directory and branch that
# earlier steps switch to (cd, git switch/checkout), so "git switch main && git commit" is caught.
# Text inside commit messages or heredocs (lines that do not start with a command) is not mistaken for one.
$segments = $command -split '(\r?\n|&&|\|\||;|\|)' | ForEach-Object { $_.Trim() } | Where-Object { $_ -and $_ -notmatch '^(\r?\n|&&|\|\||;|\|)$' }
$branch = $null   # current branch of $cwd as later segments will see it; $null = not looked up yet; '?' = unknowable

foreach ($seg in $segments) {
    $tokens = Get-Tokens $seg
    # Drop wrappers and leading env assignments: FOO=1, sudo, env, nohup, time, command, exec, timeout <n>.
    while ($tokens.Count) {
        if ($tokens[0] -match '^[A-Za-z_][A-Za-z0-9_]*=' -or $tokens[0] -in @('sudo', '&', '.', 'command', 'exec', 'env', 'nohup', 'time', 'builtin')) { $tokens = @($tokens | Select-Object -Skip 1) }
        elseif ($tokens[0] -eq 'timeout') { $tokens = @($tokens | Select-Object -Skip 1); while ($tokens.Count -and $tokens[0] -match '^-') { $tokens = @($tokens | Select-Object -Skip 1) }; $tokens = @($tokens | Select-Object -Skip 1) }
        else { break }
    }
    if (-not $tokens.Count) { continue }
    $exe = ($tokens[0] -replace '^.*[\\/]', '' -replace '\.exe$', '').ToLowerInvariant()
    $argv = @($tokens | Select-Object -Skip 1)
    $sub = if ($argv.Count) { $argv[0].ToLowerInvariant() } else { '' }
    $rest = @($argv | Select-Object -Skip 1)

    # ---- directory changes
    if ($exe -in @('cd', 'set-location', 'sl', 'chdir', 'pushd', 'push-location')) {
        $target = @($argv | Where-Object { $_ -notmatch '^-' } | Select-Object -First 1)
        $resolved = Resolve-Dir ([string]($target | Select-Object -First 1)) $cwd
        if ($resolved) { $cwd = $resolved; $branch = $null } else { $branch = '?' }
        continue
    }

    if ($exe -eq 'git') {
        # Global options before the subcommand: -C <dir> and -c <k=v> take a value; others (--no-pager, -P,
        # --git-dir=..., --work-tree=...) do not. -C changes which repository (and branch) the command uses.
        $i = 0; $gitDir = $null; $configs = @()
        while ($i -lt $argv.Count -and $argv[$i] -match '^-') {
            if ($argv[$i] -ceq '-C') { $gitDir = Resolve-Dir $argv[$i + 1] $cwd; if (-not $gitDir) { $gitDir = '?' }; $i += 2 }
            elseif ($argv[$i] -ceq '-c') { $configs += $argv[$i + 1]; $i += 2 }
            else { $i += 1 }
        }
        $sub = if ($i -lt $argv.Count) { $argv[$i].ToLowerInvariant() } else { '' }
        $rest = @($argv | Select-Object -Skip ($i + 1))
        $flagsOnly = @(Get-Tokens ($seg -replace '"[^"]*"|''[^'']*''', ' ') | Where-Object { $_ -match '^-' })   # flags outside quoted text

        function Get-SegmentBranch {
            if ($gitDir -eq '?') { return '?' }
            if ($gitDir) { return Get-BranchAt $gitDir }
            if ($null -eq $script:branch) { $script:branch = Get-BranchAt $cwd }
            return $script:branch
        }

        # Skipping hooks: --no-verify, commit -n, or pointing core.hooksPath elsewhere.
        if ($configs | Where-Object { $_ -match '(?i)^core\.hooksPath=' }) { Write-Decision 'deny' 'never bypass git hooks (core.hooksPath)' }
        if ($sub -in @('commit', 'push', 'merge', 'am', 'rebase', 'cherry-pick', 'revert', 'pull') -and $flagsOnly -contains '--no-verify') {
            Write-Decision 'deny' 'never skip git hooks (--no-verify)'
        }
        if ($sub -eq 'commit' -and ($flagsOnly | Where-Object { $_ -cmatch '^-[a-zA-Z]*n[a-zA-Z]*$' -and $_ -notmatch '^--' })) {
            Write-Decision 'deny' 'never skip git hooks (git commit -n)'
        }

        switch ($sub) {
            'push' {
                if ($rest | Where-Object { $_ -match '^(--force|--force-with-lease(=.*)?|--force-if-includes|--mirror)$' -or $_ -cmatch '^-[a-zA-Z]*f[a-zA-Z]*$' -or $_ -match '^\+' }) {
                    Write-Decision 'deny' 'force-push is never allowed'
                }
                if ($rest | Where-Object { $_ -in @('--all', '--branches') }) { Write-Decision 'ask' 'pushes every local branch, including protected ones' }
                if ($rest | Where-Object { $_ -eq '--delete' -or $_ -cmatch '^-[a-zA-Z]*d[a-zA-Z]*$' -or $_ -match '^:' }) { Write-Decision 'ask' 'deletes a remote branch' }
                # Positional args: remote, then refspecs. -o/--push-option/--repo take a value.
                $positional = @(); $skip = $false
                foreach ($t in $rest) {
                    if ($skip) { $skip = $false; continue }
                    if ($t -in @('-o', '--push-option', '--repo')) { $skip = $true; continue }
                    if ($t -notmatch '^-') { $positional += $t }
                }
                $refs = @($positional | Select-Object -Skip 1)
                if (-not $refs.Count) { Test-Branch (Get-SegmentBranch) 'push'; break }
                foreach ($ref in $refs) {
                    $dest = (($ref -split ':')[-1]) -replace '^refs/', '' -replace '^heads/', ''
                    if ($dest -in @('HEAD', '@')) { $dest = Get-SegmentBranch }
                    Test-Branch $dest 'push'
                }
            }
            'commit' { Test-Branch (Get-SegmentBranch) 'commit' }
            'merge'  { if (-not ($rest -contains '--abort')) { Test-Branch (Get-SegmentBranch) 'merge' } }
            'switch' {
                $name = $null; $positional = @(); $takeNext = $false
                foreach ($t in $rest) {
                    if ($takeNext) { $name = $t; $takeNext = $false; continue }
                    if ($t -cin @('-c', '-C', '--create', '--force-create', '--orphan')) { $takeNext = $true; continue }
                    if ($t -notmatch '^-') { $positional += $t }
                }
                if (-not $name) { $name = $positional | Select-Object -First 1 }
                if ($rest -contains '--detach' -or -not $name -or $name -eq '-') { $name = '?' }
                if (-not $gitDir) { $branch = $name }
            }
            'checkout' {
                if ($rest -contains '--' -or $rest -contains '.') { Write-Decision 'ask' 'git checkout -- discards local changes' }
                $name = $null; $positional = @(); $takeNext = $false
                foreach ($t in $rest) {
                    if ($takeNext) { $name = $t; $takeNext = $false; continue }
                    if ($t -cin @('-b', '-B', '--orphan')) { $takeNext = $true; continue }
                    if ($t -notmatch '^-') { $positional += $t }
                }
                if (-not $name) { $name = $positional | Select-Object -First 1 }
                if (-not $name -or $name -eq '-' -or $rest -contains '--detach') { $name = '?' }
                if (-not $gitDir) { $branch = $name }
            }
            'reset'  { if ($rest -contains '--hard') { Write-Decision 'ask' 'git reset --hard discards work' } }
            'clean'  { if ($rest | Where-Object { $_ -match '^-[a-zA-Z]*f' }) { Write-Decision 'ask' 'git clean deletes untracked files' } }
            'branch' {
                if ($rest | Where-Object { $_ -cmatch '^-(D|d)$' -or $_ -eq '--delete' }) { Write-Decision 'ask' 'deletes a branch' }
                if ($rest | Where-Object { $_ -cmatch '^-(f|M|m)$' -or $_ -in @('--force', '--move') }) { Write-Decision 'ask' 'moves or renames a branch' }
            }
            'restore' { if (-not ($rest -contains '--staged')) { Write-Decision 'ask' 'git restore discards local changes' } }
            'stash'  { if ($rest | Where-Object { $_ -in @('drop', 'clear') }) { Write-Decision 'ask' 'drops stashed work' } }
            'rebase' { Write-Decision 'ask' 'rebase rewrites history' }
            'update-ref' { Write-Decision 'ask' 'moves a ref directly' }
            'filter-branch' { Write-Decision 'deny' 'history rewriting is never allowed' }
        }
        continue
    }

    if ($exe -eq 'gh') {
        if ($sub -eq 'pr' -and $rest.Count -and $rest[0] -eq 'merge') { Write-Decision 'ask' 'merging a pull request needs the owner to allow it' }
        if ($sub -eq 'api' -and ($seg -match '/merge\b' -or $seg -match '(?i)(-X|--method)\s*(PUT|DELETE|PATCH)')) { Write-Decision 'ask' 'gh api call that changes repository state' }
        if ($sub -eq 'repo' -and $rest.Count -and $rest[0] -in @('delete', 'archive', 'edit')) { Write-Decision 'deny' 'repository settings belong to the owner' }
        if ($sub -in @('secret', 'variable')) { Write-Decision 'ask' 'changes GitHub secrets or variables' }
        continue
    }

    # ---- installs and new dependencies (CLAUDE.md §3: ask first)
    $packageArgs = @($rest | Where-Object { $_ -notmatch '^-' })
    $isPip = ($exe -in @('pip', 'pip3') -and $sub -eq 'install') -or
             ($exe -in @('python', 'python3', 'py') -and $seg -match '-m\s+pip\s+install')
    $pinnedPip = $isPip -and $seg -match '(^|\s)(-r|--requirement)\s' -and $seg -match '--require-hashes'
    $isInstall =
        ($exe -in @('winget', 'choco', 'scoop', 'brew', 'apt', 'apt-get', 'dnf', 'yum') -and $sub -in @('install', 'upgrade')) -or
        ($exe -in @('npm', 'pnpm', 'yarn') -and ($sub -eq 'add' -or ($sub -in @('i', 'install') -and ($packageArgs.Count -or $argv -contains '-g' -or $argv -contains '--global')))) -or
        ($exe -eq 'dotnet' -and $sub -eq 'tool' -and $rest.Count -and $rest[0] -in @('install', 'update') -and ($rest -contains '-g' -or $rest -contains '--global')) -or
        ($exe -eq 'dotnet' -and $sub -eq 'add' -and $rest -contains 'package') -or
        ($exe -eq 'cargo' -and $sub -in @('install', 'add')) -or
        ($isPip -and -not $pinnedPip) -or
        ($exe -eq 'rustup-init') -or
        ($exe -in @('pwsh', 'powershell', 'bash', 'sh') -and $seg -match '\.(ps1|sh)["'']?\s+(setup|install)\b') -or
        ($seg -match 'dotnet-install\.(ps1|sh)') -or
        ($exe -in @('msiexec', 'install-module', 'install-package', 'add-appxpackage'))
    if ($isInstall) { Write-Decision 'ask' "installs software or adds a dependency: $seg" }

    # ---- recursive deletes (build output is fine)
    $isRecursiveDelete =
        ($exe -eq 'rm' -and ($argv | Where-Object { $_ -match '^-[a-zA-Z]*[rR]' -or $_ -eq '--recursive' })) -or
        ($exe -in @('remove-item', 'ri', 'del', 'erase', 'rd', 'rmdir') -and $seg -match '(?i)\s-r(ecurse)?\b') -or
        ($exe -in @('rmdir', 'rd', 'del', 'erase') -and $seg -match '(?i)\s/s\b')
    if ($isRecursiveDelete) {
        $isCmd = $exe -in @('rd', 'rmdir', 'del', 'erase')
        $targets = @($argv | Where-Object { $_ -notmatch '^-' -and -not ($isCmd -and $_ -match '^/[a-zA-Z]$') })
        $onlyBuildOutput = $targets.Count -and -not ($targets | Where-Object {
            ($_ -replace '\\', '/').TrimEnd('/') -notmatch '(^|/)(bin|obj|target|TestResults|artifacts|node_modules|__pycache__)(/\*?)?$' })
        if (-not $onlyBuildOutput) { Write-Decision 'ask' "recursive delete: $seg" }
    }
}
exit 0
