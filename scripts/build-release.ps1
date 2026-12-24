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
    throw "找不到 $dist\NvPanel.exe，请先执行发布或去掉 -SkipPublish。"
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
NV Panel $Version — 便携版使用说明

1. 直接运行本目录下的 NvPanel.exe（自包含，无需安装 .NET / Windows App Runtime / NVIDIA App）。
2. 双击 CreateShortcut.cmd 可创建桌面和开始菜单快捷方式。
3. 需要：64 位 Windows 10 1809+ 或 Windows 11，以及正常安装的 NVIDIA 显卡驱动。
4. 请勿只复制 NvPanel.exe —— 必须保留整个文件夹（包含运行时 DLL 与 resources.pri）。
5. 设计规范与实现说明见 docs\DESIGN.md，更多信息见 README.md。
"@
Set-Content -LiteralPath (Join-Path $portableDir '开始使用.txt') -Value $guide -Encoding UTF8

# ---------- 2. source ----------
Write-Host "==> assemble source folder" -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path (Join-Path $sourceDir 'NvPanel') | Out-Null
$srcRoot = Join-Path $sourceDir 'NvPanel'
$rootFiles = @('NvPanel.csproj', 'app.manifest', 'App.xaml', 'App.xaml.cs', 'AppSettings.cs', 'Elevation.cs', 'Loc.cs', 'MainWindow.xaml', 'MainWindow.xaml.cs', 'NvContext.cs', 'ThemeManager.cs', 'TrayIcon.cs', 'WindowSnapshot.cs', 'StartupManager.cs', 'SingleInstance.cs', 'UpdateService.cs', 'UpdateUI.cs', 'SetupWizard.cs', 'MiniMonitorWindow.cs', 'MonitorHistory.cs', 'Logger.cs', 'Ui.cs', 'README.md', 'LICENSE', 'THIRD-PARTY-NOTICES.md', '.gitignore')
foreach ($f in $rootFiles) { Copy-Item -LiteralPath (Join-Path $root $f) -Destination $srcRoot -Force }
foreach ($d in @('Assets', 'Core', 'Views', 'docs', 'scripts')) {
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
NV Panel $Version — 完整套件

app\        可直接运行的便携版（入口 app\NvPanel.exe）
source\     完整源码（source\NvPanel.csproj），含 docs\ 与 scripts\build-release.ps1
docs\       设计规范与实现说明（docs\DESIGN.md）及实机截图
README.md   功能、兼容性、构建与使用说明
LICENSE     MIT 许可证
THIRD-PARTY-NOTICES.md  第三方参考与组件声明

快速开始：直接运行 app\NvPanel.exe；需要快捷方式时双击 app\CreateShortcut.cmd。
"@
Set-Content -LiteralPath (Join-Path $kitDir '开始使用.txt') -Value $kitGuide -Encoding UTF8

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
