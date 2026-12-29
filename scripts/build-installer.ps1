[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [string]$Version = '',
    [string]$PublishDir = '',
    [string]$OutputDir = '',
    [switch]$SkipPublish
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$projectPath = Join-Path $repoRoot 'Falchion.App\Falchion.App.csproj'
$issPath = Join-Path $repoRoot 'installer\Falchion-Lite.iss'
$propsPath = Join-Path $repoRoot 'Directory.Build.props'

if ([string]::IsNullOrWhiteSpace($Version)) {
    [xml]$propsXml = Get-Content -Path $propsPath -Raw
    $versionNode = $propsXml.SelectSingleNode('//PropertyGroup/Version')
    if ($null -eq $versionNode -or [string]::IsNullOrWhiteSpace($versionNode.InnerText)) {
        throw "Could not read <Version> from '$propsPath'. Please specify -Version."
    }
    $Version = $versionNode.InnerText.Trim()
}

if ([string]::IsNullOrWhiteSpace($PublishDir)) {
    $PublishDir = Join-Path $repoRoot "artifacts\Falchion.App-$Runtime"
}

if ([string]::IsNullOrWhiteSpace($OutputDir)) {
    $OutputDir = Join-Path $repoRoot 'artifacts\installer'
}

if (-not $SkipPublish) {
    Write-Host "==> Publishing Falchion.App ($Configuration, $Runtime, v$Version) -> $PublishDir" -ForegroundColor Cyan
    & dotnet publish $projectPath `
        -c $Configuration `
        -r $Runtime `
        --self-contained true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:Version=$Version `
        -o $PublishDir

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed (exit code $LASTEXITCODE)."
    }
}

$publishedExe = Join-Path $PublishDir 'Falchion.App.exe'
if (-not (Test-Path -Path $publishedExe -PathType Leaf)) {
    throw "Published EXE not found: '$publishedExe'."
}

function Find-Iscc {
    $onPath = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if ($null -ne $onPath) {
        return $onPath.Source
    }

    $candidates = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'),
        (Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Inno Setup 6\ISCC.exe'),
        (Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles')) 'Inno Setup 6\ISCC.exe')
    )

    foreach ($candidate in $candidates) {
        if (-not [string]::IsNullOrWhiteSpace($candidate) -and (Test-Path -Path $candidate -PathType Leaf)) {
            return $candidate
        }
    }

    return $null
}

$iscc = Find-Iscc
if ($null -eq $iscc) {
    Write-Error @"
Inno Setup 6 (ISCC.exe) was not found.
Please install Inno Setup 6, e.g. per-user without admin privileges:
  winget install --id JRSoftware.InnoSetup -e --scope user
Or add ISCC.exe to PATH and re-run this script.
"@
    exit 1
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

Write-Host "==> Building installer with $iscc" -ForegroundColor Cyan
& $iscc `
    "/DMyAppVersion=$Version" `
    "/DPublishDir=$PublishDir" `
    "/DOutputDir=$OutputDir" `
    $issPath

if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed (exit code $LASTEXITCODE)."
}

$setupFile = Join-Path $OutputDir "FalchionLite-Setup-$Version-$Runtime.exe"
if (Test-Path -Path $setupFile -PathType Leaf) {
    $hash = (Get-FileHash -Path $setupFile -Algorithm SHA256).Hash.ToLowerInvariant()
    $sizeMb = [Math]::Round((Get-Item -Path $setupFile).Length / 1MB, 2)
    Write-Host "==> Installer created: $setupFile ($sizeMb MB)" -ForegroundColor Green
    Write-Host "    SHA-256: $hash"
}
else {
    Write-Warning "ISCC completed successfully, but the expected file was not found: '$setupFile'."
}
