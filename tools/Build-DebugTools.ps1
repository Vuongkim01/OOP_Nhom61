param([switch]$SkipCompile)
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$gameRoot = Join-Path $projectRoot 'Builds\Windows'
$menuRoot = Join-Path $projectRoot 'Builds\DebugMenu'
$running = @(Get-Process TamQuoc,TamQuoc.DebugMenu -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq (Join-Path $gameRoot 'TamQuoc.exe') -or $_.Path -eq (Join-Path $menuRoot 'TamQuoc.DebugMenu.exe') })
if ($running.Count -gt 0) { throw 'Đóng game bản thường và menu trước khi cập nhật.' }
if (!$SkipCompile) {
    & (Join-Path $PSScriptRoot 'Update-WindowsCode.ps1') -LocalTools -Apply
    if (!$?) { throw 'Cập nhật game bản thường thất bại.' }
}
New-Item -ItemType Directory -Force -Path $menuRoot | Out-Null
& dotnet publish (Join-Path $PSScriptRoot 'DebugMenu\TamQuoc.DebugMenu.csproj') -c Release -r win-x64 --self-contained false -o $menuRoot --ignore-failed-sources
if ($LASTEXITCODE -ne 0) { throw 'Build menu thất bại.' }
Write-Output "Game: $gameRoot\TamQuoc.exe"
Write-Output "Menu: $menuRoot\TamQuoc.DebugMenu.exe"
