<#
.SYNOPSIS
  Read-only check of everything this repo needs from outside git: SDKs, engines, model, databases, CLIs.
.DESCRIPTION
  Prints one line per dependency with what it is for and how to get it. Changes nothing.
  Exit code: 0 when every REQUIRED item is present, 1 otherwise (optional items never fail the run).
  Install the Kamala engines with: .\eng\kamala.ps1 setup
.EXAMPLE
  pwsh eng/doctor.ps1
  pwsh eng/doctor.ps1 -Json     # machine-readable, used by the agent's /doctor command
#>
[CmdletBinding()]
param([switch]$Json)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$onWindows = $IsWindows -or $env:OS -eq 'Windows_NT'
$exe = if ($onWindows) { '.exe' } else { '' }

# The .NET SDK may be installed per user (dotnet-install.ps1) without being on PATH, and an older machine-wide dotnet
# (e.g. SDK 8 in Program Files) may come first. Put the first install that has an SDK 10 at the front of PATH.
$dotnetDirs = @("$HOME/.dotnet", "$env:ProgramFiles/dotnet") + @(Get-Command dotnet -All -ErrorAction SilentlyContinue | ForEach-Object { Split-Path $_.Source })
$sdk10Dir = $dotnetDirs | Where-Object { $_ -and (Test-Path "$_/dotnet$exe") } |
    Where-Object { (& "$_/dotnet$exe" --list-sdks 2>$null) -match '^10\.' } | Select-Object -First 1
if ($sdk10Dir) { $env:PATH = "$sdk10Dir$([IO.Path]::PathSeparator)$env:PATH" }
$cargoBin = Join-Path $HOME '.cargo/bin'
if (Test-Path $cargoBin) { $env:PATH = "$cargoBin$([IO.Path]::PathSeparator)$env:PATH" }

function Find-Command([string]$name) { (Get-Command $name -ErrorAction SilentlyContinue | Select-Object -First 1).Source }

function Find-Soffice {
    if ($env:FILES_SOFFICE -and (Test-Path $env:FILES_SOFFICE)) { return $env:FILES_SOFFICE }
    $c = Find-Command 'soffice'
    if ($c) { return $c }
    foreach ($p in @("$env:ProgramFiles\LibreOffice\program\soffice.exe", "${env:ProgramFiles(x86)}\LibreOffice\program\soffice.exe",
                     '/usr/bin/soffice', '/Applications/LibreOffice.app/Contents/MacOS/soffice')) {
        if ($p -and (Test-Path $p)) { return $p }
    }
}

$venvPython = if ($onWindows) { Join-Path $root '.venv-docengine/Scripts/python.exe' } else { Join-Path $root '.venv-docengine/bin/python' }
$imgcore = Join-Path $root "engines/imgcore/target/release/imgcore$exe"
$model = Join-Path $root 'models/realesr-general-x4v3.onnx'

$dotnetSdks = if (Find-Command 'dotnet') { (& dotnet --list-sdks 2>$null) -join '; ' } else { '' }
# Never run the WindowsApps python.exe: it is a Microsoft Store stub that can open the Store instead of answering.
$python313 = @(
    "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe",
    "$env:ProgramFiles\Python313\python.exe",
    (Find-Command 'python3.13'), (Find-Command 'python3'), (Find-Command 'python')
) | Where-Object { $_ -and (Test-Path $_) -and $_ -notlike '*WindowsApps*' } |
    Where-Object { (& $_ --version 2>$null) -match 'Python 3\.13' } | Select-Object -First 1
$soffice = Find-Soffice

# Installed is not enough: the Docker engine must be running, and gh must be logged in to open PRs.
$docker = Find-Command 'docker'
$dockerUp = $docker -and ($null -ne (& docker info --format '{{.ServerVersion}}' 2>$null)) -and $LASTEXITCODE -eq 0
$dockerFix = if ($docker) { 'start Docker Desktop (installed, engine not running)' } else { 'winget install Docker.DockerDesktop (admin, WSL2)' }
$gh = Find-Command 'gh'
$ghAuthed = $gh -and ($null -ne (& gh auth status 2>&1)) -and $LASTEXITCODE -eq 0
$ghFix = if ($gh) { 'gh auth login (installed, not logged in)' } else { 'winget install GitHub.cli; then gh auth login' }

# Required = needed to build and run the unit tests. Engines are required for the full Kamala suite (CI enforces it).
$checks = @(
    [pscustomobject]@{ Name = '.NET 10 SDK';         Required = $true;  Ok = $dotnetSdks -match '(^|; )10\.';        Detail = $dotnetSdks;  For = 'build, tests, both web apps';            Fix = 'https://dot.net/v1/dotnet-install.ps1 -Channel 10.0 (or winget install Microsoft.DotNet.SDK.10)' }
    [pscustomobject]@{ Name = 'git';                 Required = $true;  Ok = [bool](Find-Command 'git');            Detail = (Find-Command 'git'); For = 'source control';                         Fix = 'winget install Git.Git' }
    [pscustomobject]@{ Name = 'Rust (cargo)';        Required = $false; Ok = [bool](Find-Command 'cargo');          Detail = (Find-Command 'cargo'); For = 'builds engines/imgcore (image tools)';  Fix = '.\eng\kamala.ps1 setup' }
    [pscustomobject]@{ Name = 'imgcore binary';      Required = $false; Ok = (Test-Path $imgcore);                  Detail = $imgcore;     For = 'compress/resize/crop/rotate/enhance';    Fix = '.\eng\kamala.ps1 setup' }
    [pscustomobject]@{ Name = 'Python 3.13';         Required = $false; Ok = [bool]$python313;                      Detail = $python313;   For = 'docengine (PDF and Word output)';        Fix = '.\eng\kamala.ps1 setup' }
    [pscustomobject]@{ Name = 'docengine venv';      Required = $false; Ok = (Test-Path $venvPython);               Detail = $venvPython;  For = 'PDF tools, AI upscale';                  Fix = '.\eng\kamala.ps1 setup' }
    [pscustomobject]@{ Name = 'Upscale model';       Required = $false; Ok = (Test-Path $model);                    Detail = $model;       For = 'AI upscale (SHA-256 pinned download)';   Fix = '.\eng\kamala.ps1 setup' }
    [pscustomobject]@{ Name = 'LibreOffice';         Required = $false; Ok = [bool]$soffice;                        Detail = $soffice;     For = 'Word to PDF/JPG, DOC to DOCX';           Fix = '.\eng\kamala.ps1 setup (winget, asks for admin)' }
    [pscustomobject]@{ Name = 'Docker';              Required = $false; Ok = [bool]$dockerUp;                      Detail = $docker;  For = 'SQL Server container, Commonlyz DB tests, compose'; Fix = $dockerFix }
    [pscustomobject]@{ Name = 'SQL Server LocalDB';  Required = $false; Ok = [bool](Find-Command 'sqllocaldb');     Detail = (Find-Command 'sqllocaldb'); For = 'Commonlyz without Docker (IIS default)'; Fix = 'winget install Microsoft.SQLServer.2022.Express, or set COMMONLYZ_TEST_SQL' }
    [pscustomobject]@{ Name = 'GitHub CLI (gh)';     Required = $false; Ok = [bool]$ghAuthed;                      Detail = $gh;      For = 'agent opens PRs, reads issues and CI';   Fix = $ghFix }
    [pscustomobject]@{ Name = '.env';                Required = $false; Ok = (Test-Path (Join-Path $root '.env'));  Detail = '';           For = 'docker compose passwords';               Fix = 'copy .env.example .env and set the passwords' }
)

if ($Json) {
    $checks | ConvertTo-Json -Depth 3
} else {
    foreach ($c in $checks) {
        $state = if ($c.Ok) { 'ok     ' } elseif ($c.Required) { 'MISSING' } else { 'missing' }
        $color = if ($c.Ok) { 'Green' } elseif ($c.Required) { 'Red' } else { 'Yellow' }
        Write-Host ('{0} {1,-20} {2}' -f $state, $c.Name, $c.For) -ForegroundColor $color
        if (-not $c.Ok) { Write-Host ('        fix: {0}' -f $c.Fix) -ForegroundColor DarkGray }
    }
    $missingEngines = @($checks | Where-Object { -not $_.Ok -and $_.Fix -like '*kamala.ps1 setup*' }).Count
    if ($missingEngines) { Write-Host "`n$missingEngines Kamala engine item(s) missing: those tools are disabled and their tests return early." -ForegroundColor Yellow }
}

if (@($checks | Where-Object { $_.Required -and -not $_.Ok }).Count) { exit 1 }
exit 0
