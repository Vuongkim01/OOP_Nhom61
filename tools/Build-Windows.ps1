param([string]$UnityEditor = $env:UNITY_EDITOR_PATH)
$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if ([string]::IsNullOrWhiteSpace($UnityEditor)) {
    $hubEditors = 'C:\Program Files\Unity\Hub\Editor'
    if (Test-Path -LiteralPath $hubEditors) {
        $UnityEditor = Get-ChildItem -LiteralPath $hubEditors -Directory |
            Where-Object { $_.Name -like '2022.3.*' } |
            Sort-Object { [version]($_.Name -replace 'f.*$', '') } -Descending |
            ForEach-Object { Join-Path $_.FullName 'Editor\Unity.exe' } |
            Where-Object { Test-Path -LiteralPath $_ } |
            Select-Object -First 1
    }
}
if ([string]::IsNullOrWhiteSpace($UnityEditor) -or !(Test-Path -LiteralPath $UnityEditor)) {
    throw 'Chưa tìm thấy Unity Editor 2022.3 LTS. Cài Editor và Windows Build Support trong Unity Hub, rồi chạy lại với -UnityEditor "đường dẫn\Unity.exe".'
}
$logDirectory = Join-Path $projectRoot 'Logs'
New-Item -ItemType Directory -Force -Path $logDirectory | Out-Null
$logPath = Join-Path $logDirectory 'build-windows.log'
$editorPath = (Resolve-Path -LiteralPath $UnityEditor).Path
$arguments = @('-quit', '-batchmode', '-projectPath', ('"' + $projectRoot + '"'), '-buildTarget', 'Win64', '-executeMethod', 'TamQuoc.Editor.BuildProject.Windows', '-logFile', ('"' + $logPath + '"'))
$buildProcess = Start-Process -FilePath $editorPath -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
if ($buildProcess.ExitCode -ne 0) { throw "Unity build thất bại. Xem $logPath" }
$builtExe = Join-Path $projectRoot 'Builds\Windows\TamQuoc.exe'
if (!(Test-Path -LiteralPath $builtExe)) { throw "Chưa có tệp thực thi. Xem $logPath" }
Compress-Archive -Path (Join-Path $projectRoot 'Builds\Windows\*') -DestinationPath (Join-Path $projectRoot 'Builds\TamQuoc-Windows-x64.zip') -Force
Write-Output "Đã build: $builtExe"

