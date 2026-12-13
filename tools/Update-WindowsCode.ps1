param([switch]$Apply, [switch]$Development, [switch]$LocalTools, [switch]$CleanRelease)
$ErrorActionPreference = 'Stop'
if ($Development -and $Apply) { throw 'Không được ghi DLL debug vào bản phát hành. Dùng Build-DebugTools.ps1.' }
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$manifestPath = Join-Path $projectRoot 'Builds\Windows\CODE-UPDATE.json'
if ($LocalTools -and ($Development -or $CleanRelease)) { throw 'LocalTools không dùng cùng Development/CleanRelease.' }
if (!$Development -and !$CleanRelease -and !$LocalTools -and (Test-Path -LiteralPath $manifestPath)) {
    $previousBuild = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
    if ($previousBuild.LocalTools) { $LocalTools = $true }
}
$managed = Join-Path $projectRoot 'Builds\Windows\TamQuoc_Data\Managed'
$stage = Join-Path $projectRoot 'Builds\Windows-CodeUpdate\staging'
if ($Development) { $stage = Join-Path $projectRoot 'Builds\Windows-CodeUpdate\staging-debug' }
if ($LocalTools) { $stage = Join-Path $projectRoot 'Builds\Windows-CodeUpdate\staging-localtools' }
if (!(Test-Path -LiteralPath (Join-Path $managed 'UnityEngine.CoreModule.dll'))) {
    throw 'Cần bản Windows Mono đã build đầy đủ trong Builds/Windows.'
}
$sdkRoot = Join-Path $env:ProgramFiles 'dotnet\sdk'
$compiler = Get-ChildItem -LiteralPath $sdkRoot -Directory |
    Sort-Object { [version]$_.Name } -Descending |
    ForEach-Object { Join-Path $_.FullName 'Roslyn\bincore\csc.dll' } |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (!$compiler) { throw 'Cần .NET SDK có trình biên dịch C# Roslyn.' }
New-Item -ItemType Directory -Force -Path $stage | Out-Null
$assemblies = @('Core', 'Application', 'Infrastructure', 'Presentation')
$framework = @(Get-ChildItem -LiteralPath $managed -Filter '*.dll' |
    Where-Object { $_.Name -notlike 'TamQuoc.*' } | ForEach-Object { $_.FullName })
$compiled = @()
foreach ($assembly in $assemblies) {
    $name = 'TamQuoc.' + $assembly
    $output = Join-Path $stage ($name + '.dll')
    $source = Join-Path $projectRoot ('Assets\Scripts\' + $assembly)
    $response = Join-Path $stage ($name + '.rsp')
    $arguments = @('/nostdlib+', '/target:library', '/langversion:8.0', '/optimize+', '/deterministic+', '/debug:portable', '/nowarn:0649',
        '/define:UNITY_STANDALONE_WIN;UNITY_STANDALONE;UNITY_2022_3;UNITY_2022_3_OR_NEWER', ('/out:"' + $output + '"'))
    if ($Development) { $arguments += '/define:DEVELOPMENT_BUILD' }
    if ($LocalTools) { $arguments += '/define:TAMQUOC_LOCAL_TOOLS' }
    $arguments += @($framework + $compiled | ForEach-Object { '/reference:"' + $_ + '"' })
    $arguments += @(Get-ChildItem -LiteralPath $source -Filter '*.cs' -Recurse | Sort-Object FullName | ForEach-Object { '"' + $_.FullName + '"' })
    [System.IO.File]::WriteAllLines($response, $arguments, [System.Text.UTF8Encoding]::new($false))
    & dotnet $compiler /noconfig ('@' + $response)
    if ($LASTEXITCODE -ne 0) { throw "Biên dịch $name thất bại; chưa cập nhật bản chạy." }
    $compiled += $output
}
$monoRoot = Join-Path $env:ProgramFiles 'Unity\Hub\Editor\2022.3.62f1\Editor\Data\MonoBleedingEdge\bin'
$mono = Join-Path $monoRoot 'mono.exe'
if (!(Test-Path -LiteralPath $mono)) { throw 'Cần Unity Mono 2022.3.62f1 để kiểm thử DLL trước khi cập nhật.' }
$checkExe = Join-Path $stage 'TamQuoc.EditModeTests.exe'
$checkResponse = Join-Path $stage 'MonoChecks.rsp'
$checkArguments = @('/nostdlib+', '/target:exe', '/langversion:8.0', ('/out:"' + $checkExe + '"'))
$checkArguments += @($framework + $compiled | ForEach-Object { '/reference:"' + $_ + '"' })
$checkArguments += @(Get-ChildItem -LiteralPath (Join-Path $projectRoot 'Assets\Tests\EditMode\Shared') -Filter '*.cs' |
    Sort-Object FullName | ForEach-Object { '"' + $_.FullName + '"' })
$checkArguments += @('"' + (Join-Path $projectRoot 'tests\IntegrationChecks.cs') + '"', '"' + (Join-Path $projectRoot 'tools\MonoChecks\Program.cs') + '"')
[System.IO.File]::WriteAllLines($checkResponse, $checkArguments, [System.Text.UTF8Encoding]::new($false))
& dotnet $compiler /noconfig ('@' + $checkResponse)
if ($LASTEXITCODE -ne 0) { throw 'Biên dịch kiểm thử DLL thất bại; chưa cập nhật bản chạy.' }
$testLog = Join-Path $projectRoot 'docs\PLAYER-MONO-TESTS.txt'
& $mono $checkExe | Out-File -Encoding UTF8 -LiteralPath $testLog
if ($LASTEXITCODE -ne 0) { throw "Kiểm thử DLL thất bại; chưa cập nhật bản chạy. Xem $testLog" }
Get-Content -Encoding UTF8 -LiteralPath $testLog -Tail 1
if (!$Apply) { Write-Output "Đã biên dịch bằng thư viện Unity thật: $stage"; return }
if (Get-Process -Name TamQuoc -ErrorAction SilentlyContinue) {
    throw 'Hãy đóng TamQuoc.exe trước khi cập nhật DLL. Các DLL mới đã sẵn sàng trong staging.'
}
$backupRoot = Join-Path $projectRoot 'Builds\Windows-CodeUpdate'
$existingBackup = Get-ChildItem -LiteralPath $backupRoot -Directory | Where-Object { $_.Name -like 'backup-*' } | Sort-Object Name | Select-Object -First 1
$backup = if ($existingBackup) { $existingBackup.FullName } else { Join-Path $backupRoot 'backup-current' }
New-Item -ItemType Directory -Force -Path $backup | Out-Null
foreach ($assembly in $assemblies) {
    foreach ($extension in @('.dll', '.pdb')) {
        $name = 'TamQuoc.' + $assembly + $extension
        $original = Join-Path $managed $name
        if (Test-Path -LiteralPath $original) { Copy-Item -LiteralPath $original -Destination $backup }
    }
}
try {
    foreach ($assembly in $assemblies) {
        foreach ($extension in @('.dll', '.pdb')) {
            Copy-Item -LiteralPath (Join-Path $stage ('TamQuoc.' + $assembly + $extension)) -Destination $managed -Force
        }
    }
}
catch {
    Get-ChildItem -LiteralPath $backup -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $managed -Force }
    throw
}
$manifest = [ordered]@{
    LocalTools = [bool]$LocalTools
    UpdatedAtUtc = [DateTime]::UtcNow.ToString('O')
    Method = 'Recompiled managed C# assemblies against the existing Unity Mono player libraries. No full Unity player rebuild.'
    Backup = $backup
    Assemblies = @($compiled | ForEach-Object { [ordered]@{ Name = [IO.Path]::GetFileName($_); SHA256 = (Get-FileHash -LiteralPath $_ -Algorithm SHA256).Hash } })
}
$manifest | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 -LiteralPath (Join-Path $projectRoot 'Builds\Windows\CODE-UPDATE.json')
Write-Output "Đã cập nhật Builds/Windows; bản sao DLL cũ: $backup"
