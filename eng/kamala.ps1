<#
.SYNOPSIS
  Kamala engines on a developer machine: install them, run the full test suite against them, or run the site.
.DESCRIPTION
  setup  Installs what is missing and builds/downloads the engines into git-ignored folders of this repo:
           Rust (rustup, user install)          -> engines/imgcore/target/release/imgcore
           Python 3.13 (winget, user scope)     -> .venv-docengine (hash-pinned packages)
           Real-ESRGAN model (SHA-256 checked)  -> models/realesr-general-x4v3.onnx
           LibreOffice (winget, asks for admin) -> Word conversions      (skip with -SkipLibreOffice)
           GitHub CLI (winget)                  -> agent PR/issue access (skip with -SkipGh)
         Safe to re-run: finished steps are skipped. Model URL and hash come from .github/workflows/kamala.yml.
  test   cargo test, then dotnet test tests/Kamala.Tests with every engine wired in.
         -RequireEngines makes a missing engine fail the run (what CI does).
  run    Starts the API (http://localhost:5280) in the background and the website (http://localhost:5290);
         Ctrl+C stops both.
.EXAMPLE
  pwsh eng/kamala.ps1 setup
  pwsh eng/kamala.ps1 test -RequireEngines
  pwsh eng/kamala.ps1 run
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)][ValidateSet('setup', 'test', 'run')][string]$Command,
    [switch]$SkipLibreOffice,
    [switch]$SkipGh,
    [switch]$RequireEngines
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$onWindows = $IsWindows -or $env:OS -eq 'Windows_NT'
$exe = if ($onWindows) { '.exe' } else { '' }
$sep = [IO.Path]::PathSeparator

$paths = [ordered]@{
    Imgcore   = Join-Path $root "engines/imgcore/target/release/imgcore$exe"
    Python    = if ($onWindows) { Join-Path $root '.venv-docengine/Scripts/python.exe' } else { Join-Path $root '.venv-docengine/bin/python' }
    DocEngine = Join-Path $root 'engines/docengine'
    Model     = Join-Path $root 'models/realesr-general-x4v3.onnx'
}

function Write-Step([string]$text) { Write-Host "==> $text" -ForegroundColor Cyan }
function Find-Command([string]$name) { (Get-Command $name -ErrorAction SilentlyContinue | Select-Object -First 1).Source }
function Add-ToPath([string]$dir) { if ((Test-Path $dir) -and -not (($env:PATH -split $sep) -contains $dir)) { $env:PATH = "$dir$sep$env:PATH" } }
function Invoke-Native([string]$file, [string[]]$arguments) {
    & $file @arguments
    if ($LASTEXITCODE -ne 0) { throw "'$file $($arguments -join ' ')' failed with exit code $LASTEXITCODE" }
}

# Per-user installs that may not be on PATH in this shell yet. The per-user .NET goes first even if PATH has it:
# an older machine-wide dotnet (e.g. SDK 8 in Program Files) listed earlier would otherwise win.
$userDotnet = Join-Path $HOME '.dotnet'
if (Test-Path $userDotnet) { $env:PATH = "$userDotnet$sep$env:PATH" }
Add-ToPath (Join-Path $HOME '.cargo/bin')

function Find-Soffice {
    if ($env:FILES_SOFFICE -and (Test-Path $env:FILES_SOFFICE)) { return $env:FILES_SOFFICE }
    $c = Find-Command 'soffice'
    if ($c) { return $c }
    foreach ($p in @("$env:ProgramFiles\LibreOffice\program\soffice.exe", "${env:ProgramFiles(x86)}\LibreOffice\program\soffice.exe",
                     '/usr/bin/soffice', '/Applications/LibreOffice.app/Contents/MacOS/soffice')) {
        if ($p -and (Test-Path $p)) { return $p }
    }
}

function Find-Python313 {
    $candidates = @(
        "$env:LOCALAPPDATA\Programs\Python\Python313\python.exe",
        "$env:ProgramFiles\Python313\python.exe",
        (Find-Command 'python3.13'),
        (Find-Command 'python3'),
        (Find-Command 'python')
    ) | Where-Object { $_ -and (Test-Path $_) -and $_ -notlike '*WindowsApps*' }
    foreach ($p in $candidates) { if ((& $p --version 2>$null) -match 'Python 3\.13') { return $p } }
}

function Install-Winget([string]$id, [string]$scope) {
    if (-not (Find-Command 'winget')) { throw "winget is not available: install $id manually." }
    $wingetArgs = @('install', '--id', $id, '-e', '--silent', '--accept-package-agreements', '--accept-source-agreements', '--disable-interactivity')
    if ($scope) { $wingetArgs += @('--scope', $scope) }
    & winget @wingetArgs
    # 0 = installed; -1978335189 (0x8A15002B) = already installed / no applicable upgrade.
    if ($LASTEXITCODE -notin 0, -1978335189) { throw "winget install $id failed with exit code $LASTEXITCODE" }
}

function Get-ModelPin {
    $workflow = Get-Content (Join-Path $root '.github/workflows/kamala.yml') -Raw
    $url = [regex]::Match($workflow, 'MODEL_URL:\s*(\S+)').Groups[1].Value
    $sha = [regex]::Match($workflow, 'MODEL_SHA256:\s*([0-9a-fA-F]{64})').Groups[1].Value
    if (-not $url -or -not $sha) { throw 'MODEL_URL / MODEL_SHA256 not found in .github/workflows/kamala.yml' }
    @{ Url = $url; Sha256 = $sha.ToLowerInvariant() }
}

function Invoke-Setup {
    Write-Step 'Rust toolchain'
    if (-not (Find-Command 'cargo')) {
        if ($onWindows) {
            # GNU host: ships its own linker, so no Visual Studio Build Tools are needed (imgcore is pure Rust).
            $init = Join-Path ([IO.Path]::GetTempPath()) 'rustup-init.exe'
            Invoke-WebRequest 'https://static.rust-lang.org/rustup/dist/x86_64-pc-windows-msvc/rustup-init.exe' -OutFile $init
            Invoke-Native $init @('-y', '--default-host', 'x86_64-pc-windows-gnu', '--default-toolchain', 'stable', '--profile', 'minimal')
            Remove-Item $init
        } else {
            Invoke-Native 'sh' @('-c', 'curl --proto =https --tlsv1.2 -sSf https://sh.rustup.rs | sh -s -- -y --profile minimal')
        }
        Add-ToPath (Join-Path $HOME '.cargo/bin')
    }
    Invoke-Native 'cargo' @('--version')

    Write-Step 'imgcore (cargo build --release --locked)'
    Push-Location (Join-Path $root 'engines/imgcore')
    try { Invoke-Native 'cargo' @('build', '--release', '--locked') } finally { Pop-Location }

    Write-Step 'Python 3.13'
    $python = Find-Python313
    if (-not $python) {
        if (-not $onWindows) { throw 'Install Python 3.13 with your package manager, then re-run setup.' }
        Install-Winget 'Python.Python.3.13' 'user'
        $python = Find-Python313
        if (-not $python) { throw 'Python 3.13 was installed but not found; open a new terminal and re-run setup.' }
    }
    Invoke-Native $python @('--version')

    Write-Step 'docengine venv (.venv-docengine, hash-pinned)'
    if (-not (Test-Path $paths.Python)) { Invoke-Native $python @('-m', 'venv', (Join-Path $root '.venv-docengine')) }
    Invoke-Native $paths.Python @('-m', 'pip', 'install', '--quiet', '--disable-pip-version-check', '--require-hashes', '--no-deps',
                                  '-r', (Join-Path $root 'engines/docengine/requirements.txt'))

    Write-Step 'Upscale model (SHA-256 pinned)'
    $pin = Get-ModelPin
    if (-not (Test-Path $paths.Model) -or (Get-FileHash $paths.Model -Algorithm SHA256).Hash.ToLowerInvariant() -ne $pin.Sha256) {
        New-Item -ItemType Directory -Force (Split-Path $paths.Model) | Out-Null
        $partial = "$($paths.Model).download"
        Invoke-WebRequest $pin.Url -OutFile $partial
        $actual = (Get-FileHash $partial -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($actual -ne $pin.Sha256) { Remove-Item $partial; throw "Model hash mismatch: expected $($pin.Sha256), got $actual. Not installed." }
        Move-Item $partial $paths.Model -Force
    }
    Write-Host "model ok: $($paths.Model)"

    if (-not $SkipLibreOffice) {
        Write-Step 'LibreOffice (Word conversions)'
        if (-not (Find-Soffice)) {
            if (-not $onWindows) { throw 'Install LibreOffice (e.g. apt install libreoffice-writer-nogui), or re-run with -SkipLibreOffice.' }
            Install-Winget 'TheDocumentFoundation.LibreOffice' $null   # machine-wide MSI: Windows asks for admin
        }
        Write-Host "soffice: $(Find-Soffice)"
    }

    if (-not $SkipGh -and $onWindows) {
        Write-Step 'GitHub CLI'
        if (-not (Find-Command 'gh') -and -not (Test-Path "$env:ProgramFiles\GitHub CLI\gh.exe")) { Install-Winget 'GitHub.cli' $null }
        Write-Host 'gh installed. Sign in once with: gh auth login'
    }

    Write-Step '.NET local tools (dotnet-ef)'
    Push-Location $root
    try { Invoke-Native 'dotnet' @('tool', 'restore') } finally { Pop-Location }

    Write-Step 'Done. Check with: pwsh eng/doctor.ps1'
}

function Set-EngineEnvironment {
    $soffice = Find-Soffice
    # Test-host variables (tests/Kamala.Tests/Integration/ApiFactory.cs) ...
    $env:FILES_IMGCORE = $paths.Imgcore
    $env:FILES_PYTHON = $paths.Python
    $env:FILES_DOCENGINE = $paths.DocEngine
    $env:FILES_MODEL = $paths.Model
    $env:FILES_SOFFICE = if ($soffice) { $soffice } else { '' }
    # ... and the API's own configuration keys (Files:Engines:*).
    $env:Files__Engines__ImgcorePath = $paths.Imgcore
    $env:Files__Engines__PythonPath = $paths.Python
    $env:Files__Engines__DocEngineDirectory = $paths.DocEngine
    $env:Files__Engines__UpscaleModelPath = $paths.Model
    $env:Files__Engines__SofficePath = $env:FILES_SOFFICE
    foreach ($k in $paths.Keys) { if (-not (Test-Path $paths[$k])) { Write-Warning "$k missing ($($paths[$k])): run 'pwsh eng/kamala.ps1 setup'" } }
    if (-not $soffice) { Write-Warning 'LibreOffice not found: Word tools are disabled.' }
}

function Invoke-Test {
    Set-EngineEnvironment
    if ($RequireEngines) { $env:FILES_REQUIRE_ENGINES = '1' }
    if (Find-Command 'cargo') {
        Write-Step 'cargo test (imgcore)'
        Push-Location (Join-Path $root 'engines/imgcore')
        try { Invoke-Native 'cargo' @('test', '--release', '--locked') } finally { Pop-Location }
    } else { Write-Warning 'cargo not found: skipping imgcore unit tests.' }
    Write-Step 'dotnet test tests/Kamala.Tests'
    Invoke-Native 'dotnet' @('test', (Join-Path $root 'tests/Kamala.Tests'), '-c', 'Release')
}

function Invoke-Run {
    Set-EngineEnvironment
    $api = Start-Process dotnet -ArgumentList @('run', '--project', (Join-Path $root 'src/Kamala.Api'), '--launch-profile', 'http') -NoNewWindow -PassThru
    try {
        Write-Host 'API: http://localhost:5280   Website: http://localhost:5290   (Ctrl+C stops both)' -ForegroundColor Green
        Invoke-Native 'dotnet' @('run', '--project', (Join-Path $root 'src/Kamala.Web'), '--launch-profile', 'http')
    } finally {
        if (-not $api.HasExited) { Stop-Process -Id $api.Id -Force }
    }
}

switch ($Command) {
    'setup' { Invoke-Setup }
    'test'  { Invoke-Test }
    'run'   { Invoke-Run }
}
