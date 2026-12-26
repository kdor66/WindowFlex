<#
.SYNOPSIS
  Builds, tests and packages WindowFlex into dist\.
.PARAMETER Version
  Package version.
.PARAMETER SkipTests
  Skip the unit tests.
.PARAMETER CertThumbprint
  Optional code-signing certificate thumbprint. Requires signtool on PATH. Without it the packages stay unsigned.
.PARAMETER TimestampUrl
  RFC 3161 timestamp server for signing.
#>
param(
    [string]$Version = '1.1.0',
    [switch]$SkipTests,
    [string]$CertThumbprint,
    [string]$TimestampUrl
)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'src\WindowFlex.UI\WindowFlex.UI.csproj'
$publishSetup = Join-Path $root 'artifacts\publish\setup'
$publishPortable = Join-Path $root 'artifacts\publish\portable'
$dist = Join-Path $root 'dist'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

function Invoke-Checked([string]$exe, [string[]]$arguments) {
    & $exe @arguments
    if ($LASTEXITCODE -ne 0) { throw "$exe failed with exit code $LASTEXITCODE" }
}

function Find-Iscc {
    $command = Get-Command iscc -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    foreach ($candidate in @(
            "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe",
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            "$env:ProgramFiles\Inno Setup 6\ISCC.exe")) {
        if (Test-Path $candidate) { return $candidate }
    }
    throw 'Inno Setup 6 (ISCC.exe) was not found.'
}

function Get-SignCommand {
    if (-not $CertThumbprint) { return $null }
    if (-not $TimestampUrl) { throw '-CertThumbprint requires -TimestampUrl.' }
    return "signtool sign /sha1 $CertThumbprint /fd sha256 /tr $TimestampUrl /td sha256"
}

$sign = Get-SignCommand

if (-not $SkipTests) {
    Invoke-Checked dotnet @('test', (Join-Path $root 'tests\WindowFlex.Tests\WindowFlex.Tests.csproj'),
        '-c', 'Release', '--filter', 'Category!=Desktop&Category!=Compat', '--nologo', '-v', 'q')
}

foreach ($path in @($publishSetup, $publishPortable)) {
    if (Test-Path $path) { Remove-Item $path -Recurse -Force }
}
New-Item -ItemType Directory -Force $dist | Out-Null

# Setup payload: a folder, so startup needs no self-extraction.
Invoke-Checked dotnet @('publish', $project, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
    "-p:Version=$Version", '-p:DebugType=none', '-o', $publishSetup, '--nologo', '-v', 'q')

# Portable: one EXE. WPF native libraries self-extract to %TEMP%\.net on first run.
# Not compressed: compressed assemblies are unpacked into private memory, and the ZIP compresses them anyway.
Invoke-Checked dotnet @('publish', $project, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
    '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
    "-p:Version=$Version", '-p:DebugType=none', '-o', $publishPortable, '--nologo', '-v', 'q')

if ($sign) {
    Invoke-Checked cmd @('/c', "$sign `"$publishSetup\WindowFlex.exe`"")
    Invoke-Checked cmd @('/c', "$sign `"$publishPortable\WindowFlex.exe`"")
}

# Portable package
$staging = Join-Path $root 'artifacts\portable-zip'
if (Test-Path $staging) { Remove-Item $staging -Recurse -Force }
New-Item -ItemType Directory -Force $staging | Out-Null
Copy-Item (Join-Path $publishPortable 'WindowFlex.exe') $staging
New-Item -ItemType File (Join-Path $staging 'WindowFlex.portable') | Out-Null
Copy-Item (Join-Path $root 'README.md') $staging
$zip = Join-Path $dist "WindowFlex_Portable_${Version}_x64.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
Compress-Archive -Path (Join-Path $staging '*') -DestinationPath $zip -CompressionLevel Optimal

# Setup package
$isccArguments = @("/DAppVersion=$Version", "/DSourceDir=$publishSetup", "/DOutputDir=$dist", '/Qp')
if ($sign) { $isccArguments += "/DSignCommand=$sign `$f" }
$isccArguments += (Join-Path $root 'installer\WindowFlex.iss')
Invoke-Checked (Find-Iscc) $isccArguments

foreach ($doc in 'README.md', 'CHANGELOG.md', 'TEST_REPORT.md') {
    $source = Join-Path $root $doc
    if (Test-Path $source) { Copy-Item $source $dist -Force }
}

$packages = Get-ChildItem $dist -File | Where-Object { $_.Extension -in '.exe', '.zip' -and $_.Name -like "*_${Version}_*" }
$packages | ForEach-Object {
    $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $($_.Name)"
} | Set-Content (Join-Path $dist 'SHA256SUMS.txt') -Encoding ascii
$packages | Select-Object Name, @{ n = 'MB'; e = { [math]::Round($_.Length / 1MB, 1) } } | Format-Table -AutoSize
