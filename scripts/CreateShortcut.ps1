# Creates Desktop and Start Menu shortcuts for NV Panel.
# Works when placed in a "scripts" subfolder next to NvPanel.exe, or in the same folder.
param()

$ErrorActionPreference = 'Stop'
$baseDir = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $baseDir 'NvPanel.exe'
if (-not (Test-Path -LiteralPath $exe)) {
    $exe = Join-Path $PSScriptRoot 'NvPanel.exe'
    $baseDir = $PSScriptRoot
}
if (-not (Test-Path -LiteralPath $exe)) {
    Write-Host '未找到 NvPanel.exe，请把本脚本放在 NV Panel 程序目录或 scripts 子目录中使用。' -ForegroundColor Red
    exit 1
}

$ws = New-Object -ComObject WScript.Shell
function New-Shortcut([string]$Path) {
    $folder = Split-Path -Parent $Path
    if (-not (Test-Path -LiteralPath $folder)) { New-Item -ItemType Directory -Force -Path $folder | Out-Null }
    $sc = $ws.CreateShortcut($Path)
    $sc.TargetPath = $exe
    $sc.WorkingDirectory = $baseDir
    $sc.IconLocation = "$exe,0"
    $sc.Description = 'NV Panel — NVIDIA 显卡控制台'
    $sc.Save()
}

$desktop = [Environment]::GetFolderPath('Desktop')
New-Shortcut (Join-Path $desktop 'NV Panel.lnk')

$programs = [Environment]::GetFolderPath('Programs')
if ($programs) { New-Shortcut (Join-Path $programs 'NV Panel.lnk') }

Write-Host "已创建快捷方式：桌面 & 开始菜单 → NV Panel" -ForegroundColor Green
Write-Host "程序位置：$exe"
