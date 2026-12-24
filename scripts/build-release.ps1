param(
    [string]$DotNet = 'dotnet',
    [string]$Runtime = 'win-x64',
    [string]$Version = '1.9.3a',
    [string]$ReleaseDir = 'release',
    [switch]$SkipPublish
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root "dist\$Runtime"
$release = Join-Path $root $ReleaseDir
$tar = Join-Path $env:SystemRoot 'System32\tar.exe'

if (-not $SkipPublish) {
    Write-Host "==> dotnet publish ($Runtime, self-contained)" -ForegroundColor Cyan
    & $DotNet publish (Join-Path $root 'NvPanel.csproj') -c Release -r $Runtime --self-contained true -o $dist
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }
}
if (-not (Test-Path -LiteralPath (Join-Path $dist 'NvPanel.exe'))) {
    throw "$dist\NvPanel.exe was not found. Publish first or remove -SkipPublish."
}

if (Test-Path -LiteralPath $release) { Remove-Item -LiteralPath $release -Recurse -Force }
New-Item -ItemType Directory -Force -Path $release | Out-Null

$portableName = "NVPanel-$Version-$Runtime-portable"
$portableDir = Join-Path $release $portableName
$sourceName = "NVPanel-$Version-source"
$sourceDir = Join-Path $release $sourceName
$kitName = "NVPanel-$Version-kit"
$kitDir = Join-Path $release $kitName

# ---------- 1. portable app ----------
Write-Host "==> assemble portable folder" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $portableDir | Out-Null
Copy-Item -Path (Join-Path $dist '*') -Destination $portableDir -Recurse -Force
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $portableDir -Force
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $portableDir -Force
Copy-Item -LiteralPath (Join-Path $root 'THIRD-PARTY-NOTICES.md') -Destination $portableDir -Force
Copy-Item -LiteralPath (Join-Path $root 'docs') -Destination (Join-Path $portableDir 'docs') -Recurse -Force
New-Item -ItemType Directory -Force -Path (Join-Path $portableDir 'scripts') | Out-Null
Copy-Item -LiteralPath (Join-Path $root 'scripts\CreateShortcut.ps1') -Destination (Join-Path $portableDir 'scripts') -Force
Copy-Item -LiteralPath (Join-Path $root 'scripts\CreateShortcut.cmd') -Destination (Join-Path $portableDir 'CreateShortcut.cmd') -Force

$guide = @"
NV Panel $Version - Portable edition

1. Run NvPanel.exe in this folder (self-contained; no .NET, Windows App Runtime or NVIDIA App installation needed).
2. Run CreateShortcut.cmd to create Desktop and Start Menu shortcuts.
3. Requirements: 64-bit Windows 10 1809+ or Windows 11, plus a working NVIDIA display driver.
4. Do not copy NvPanel.exe alone - keep the whole folder (runtime DLLs and resources.pri are required).
5. See docs\DESIGN.md for design notes and README.md for usage, compatibility and build information.
"@
Set-Content -LiteralPath (Join-Path $portableDir 'Getting Started.txt') -Value $guide -Encoding UTF8

# ---------- 2. source ----------
Write-Host "==> assemble source folder" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path (Join-Path $sourceDir 'NvPanel') | Out-Null
$srcRoot = Join-Path $sourceDir 'NvPanel'
$rootFiles = @('NvPanel.csproj', 'app.manifest', 'App.xaml', 'App.xaml.cs', 'AppSettings.cs', 'Elevation.cs', 'Loc.cs', 'MainWindow.xaml', 'MainWindow.xaml.cs', 'NvContext.cs', 'ThemeManager.cs', 'TrayIcon.cs', 'WindowSnapshot.cs', 'StartupManager.cs', 'SingleInstance.cs', 'UpdateService.cs', 'UpdateUI.cs', 'SetupWizard.cs', 'MiniMonitorWindow.cs', 'MonitorHistory.cs', 'Logger.cs', 'Ui.cs', 'README.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md', '.gitignore', '.editorconfig')
foreach ($f in $rootFiles) { Copy-Item -LiteralPath (Join-Path $root $f) -Destination $srcRoot -Force }
$sourceDirs = @('Assets', 'Core', 'Views', 'docs', 'scripts')
if (Test-Path -LiteralPath (Join-Path $root '.github')) { $sourceDirs += '.github' }
foreach ($d in $sourceDirs) {
    Copy-Item -LiteralPath (Join-Path $root $d) -Destination (Join-Path $srcRoot $d) -Recurse -Force
}

# ---------- 3. kit ----------
Write-Host "==> assemble all-in-one kit" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path $kitDir | Out-Null
Copy-Item -LiteralPath $portableDir -Destination (Join-Path $kitDir 'app') -Recurse -Force
Copy-Item -LiteralPath $srcRoot -Destination (Join-Path $kitDir 'source') -Recurse -Force
Copy-Item -LiteralPath (Join-Path $root 'README.md') -Destination $kitDir -Force
Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $kitDir -Force
Copy-Item -LiteralPath (Join-Path $root 'THIRD-PARTY-NOTICES.md') -Destination $kitDir -Force
Copy-Item -LiteralPath (Join-Path $root 'docs') -Destination (Join-Path $kitDir 'docs') -Recurse -Force
$kitGuide = @"
NV Panel $Version - Complete kit

app\        Ready-to-run portable app (start app\NvPanel.exe)
source\     Complete source (source\NvPanel.csproj), including docs\ and scripts\build-release.ps1
docs\       Design notes (docs\DESIGN.md) and screenshots
README.md   Features, compatibility, build and usage information
LICENSE     MIT license
THIRD-PARTY-NOTICES.md  Third-party references and component notices

Quick start: run app\NvPanel.exe. For shortcuts, run app\CreateShortcut.cmd.
"@
Set-Content -LiteralPath (Join-Path $kitDir 'Getting Started.txt') -Value $kitGuide -Encoding UTF8

# ---------- 4. zip ----------
function New-Zip([string]$ZipPath, [string]$Folder) {
    if (Test-Path -LiteralPath $ZipPath) { Remove-Item -LiteralPath $ZipPath -Force }
    Push-Location $release
    try {
        & $tar -a -cf $ZipPath $Folder
        if ($LASTEXITCODE -ne 0) { throw "tar failed for $ZipPath" }
    } finally { Pop-Location }
}

Write-Host "==> create zip archives" -ForegroundColor Cyan
$portableZip = Join-Path $release "$portableName.zip"
$sourceZip = Join-Path $release "$sourceName.zip"
$kitZip = Join-Path $release "$kitName.zip"
New-Zip $portableZip $portableName
New-Zip $sourceZip $sourceName
New-Zip $kitZip $kitName

# keep the uncompressed portable folder, drop duplicate source/kit staging folders
Remove-Item -LiteralPath $sourceDir -Recurse -Force
Remove-Item -LiteralPath $kitDir -Recurse -Force

Write-Host ""
Write-Host "==> release artifacts" -ForegroundColor Green
Get-ChildItem -LiteralPath $release | ForEach-Object {
    if ($_.PSIsContainer) {
        $sum = (Get-ChildItem -LiteralPath $_.FullName -Recurse -File | Measure-Object Length -Sum).Sum
        "{0,-48} {1,8:N1} MB (folder)" -f $_.Name, ($sum / 1MB)
    } else {
        "{0,-48} {1,8:N1} MB" -f $_.Name, ($_.Length / 1MB)
    }
}
