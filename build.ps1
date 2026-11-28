<#
.SYNOPSIS
    Builds, tests and publishes Insomnia.

.DESCRIPTION
    1. Checks for a .NET 8+ SDK
    2. Restores, builds (Release) and runs unit tests
    3. Publishes a self-contained single-file win-x64 executable (no .NET install needed to run it)
    4. Creates a portable ZIP
    5. Compiles the Inno Setup installer when ISCC.exe (Inno Setup 6) is available

.EXAMPLE
    .\build.ps1
    .\build.ps1 -SkipTests
    .\build.ps1 -SkipInstaller
#>
[CmdletBinding()]
param(
    [ValidateSet('Release', 'Debug')]
    [string] $Configuration = 'Release',
    [switch] $SkipTests,
    [switch] $SkipInstaller
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root        = $PSScriptRoot
$solution    = Join-Path $root 'Insomnia.sln'
$appProject  = Join-Path $root 'src\Insomnia.App\Insomnia.App.csproj'
$artifacts   = Join-Path $root 'artifacts'
$publishDir  = Join-Path $artifacts 'publish\win-x64'
$portableDir = Join-Path $artifacts 'portable'
$installerScript = Join-Path $root 'installer\Insomnia.iss'

function Invoke-Step([string] $Name, [scriptblock] $Action) {
    Write-Host "==> $Name" -ForegroundColor Cyan
    & $Action
    if ($LASTEXITCODE -ne 0) { throw "Step failed: $Name (exit code $LASTEXITCODE)" }
}

# --- SDK check -------------------------------------------------------------
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '.NET SDK not found. Install the .NET 8 SDK (or newer) from https://dotnet.microsoft.com/download'
}
$sdks = & dotnet --list-sdks
$major = $sdks | ForEach-Object { [int]($_ -split '\.')[0] } | Sort-Object -Descending | Select-Object -First 1
if (-not $major -or $major -lt 8) {
    throw ".NET 8 SDK or newer is required. Installed SDKs:`n$($sdks -join "`n")"
}
Write-Host "Using .NET SDK major version $major"

# Version from Directory.Build.props
[xml] $props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = $props.Project.PropertyGroup.Version
Write-Host "Insomnia version $version"

# --- Build & test ----------------------------------------------------------
Invoke-Step 'Restore' { dotnet restore $solution }
Invoke-Step 'Build'   { dotnet build $solution -c $Configuration --no-restore }

if (-not $SkipTests) {
    Invoke-Step 'Test' { dotnet test $solution -c $Configuration --no-build --logger 'console;verbosity=normal' }
}

# --- Publish ---------------------------------------------------------------
if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
Invoke-Step 'Publish self-contained single-file win-x64' {
    dotnet publish $appProject -c $Configuration -r win-x64 --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:DebugType=none `
        -o $publishDir
}

$exe = Join-Path $publishDir 'Insomnia.exe'
if (-not (Test-Path $exe)) { throw "Publish did not produce $exe" }
Write-Host ("Published {0} ({1:N1} MB)" -f $exe, ((Get-Item $exe).Length / 1MB))

# --- Portable ZIP ----------------------------------------------------------
New-Item -ItemType Directory -Force -Path $portableDir | Out-Null
$zip = Join-Path $portableDir "Insomnia-$version-win-x64-portable.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
$staging = Join-Path $artifacts 'portable-staging'
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Force -Path $staging | Out-Null
Copy-Item $exe $staging
Copy-Item (Join-Path $root 'README.md') $staging
Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zip
Remove-Item $staging -Recurse -Force
Write-Host "Portable ZIP: $zip"

# --- Installer -------------------------------------------------------------
if ($SkipInstaller) {
    Write-Host 'Installer skipped (-SkipInstaller).'
    return
}

$iscc = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -ErrorAction SilentlyContinue
if (-not $iscc) {
    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
    )
    $iscc = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}

if (-not $iscc) {
    Write-Warning 'Inno Setup 6 (ISCC.exe) not found; installer not built. Install it with: winget install JRSoftware.InnoSetup'
    return
}

Invoke-Step 'Compile installer' {
    & $iscc "/DAppVersion=$version" "/DPublishDir=$publishDir" "/O$(Join-Path $artifacts 'installer')" $installerScript
}
Write-Host "Installer: $(Join-Path $artifacts 'installer')" -ForegroundColor Green
