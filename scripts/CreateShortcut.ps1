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
    Write-Host 'NvPanel.exe was not found. Put this script in the NV Panel app folder or its scripts subfolder.' -ForegroundColor Red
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
    $sc.Description = 'NV Panel - NVIDIA Control Panel'
    $sc.Save()
}

$desktop = [Environment]::GetFolderPath('Desktop')
New-Shortcut (Join-Path $desktop 'NV Panel.lnk')

$programs = [Environment]::GetFolderPath('Programs')
if ($programs) { New-Shortcut (Join-Path $programs 'NV Panel.lnk') }

Write-Host "Shortcuts created: Desktop & Start Menu -> NV Panel" -ForegroundColor Green
Write-Host "App location: $exe"
