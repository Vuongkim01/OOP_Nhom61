$ErrorActionPreference = 'Stop'
$projectRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$menu = Join-Path $projectRoot 'Builds\DebugMenu\TamQuoc.DebugMenu.exe'
$game = Join-Path $projectRoot 'Builds\Windows\TamQuoc.exe'
$report = Join-Path $projectRoot 'docs\DEBUG-PORT-TESTS.txt'
$lines = [Collections.Generic.List[string]]::new()
$player = $null
$window = $null
$discovery = $null
try {
    $probe = Start-Process -FilePath $menu -ArgumentList @('--probe-builds', (Join-Path $projectRoot 'Builds\Windows-CodeUpdate\staging'), (Join-Path $projectRoot 'Builds\Windows\TamQuoc_Data\Managed'), (Join-Path $projectRoot 'docs\DEBUG-BUILD-GUARDS.txt')) -WindowStyle Hidden -Wait -PassThru
    if ($probe.ExitCode -ne 0) { throw 'Optional tool compile guards failed.' }
    $player = Start-Process -FilePath $game -ArgumentList @('-batchmode', '-nographics', '-logFile', (Join-Path $projectRoot 'docs\NORMAL-GAME-MENU-TEST.log')) -WindowStyle Hidden -PassThru
    $discovery = Join-Path $env:TEMP ('TamQuocDebug\Sessions\' + $player.Id + '.session')
    for ($i = 0; $i -lt 32 -and !(Test-Path -LiteralPath $discovery); $i++) { Start-Sleep -Milliseconds 250 }
    if (!(Test-Path -LiteralPath $discovery) -or $player.HasExited) { throw 'Normal game failed to publish its session.' }
    $port = [int]([IO.File]::ReadAllLines($discovery)[3])
    $listening = @(netstat -ano -p tcp | Where-Object { $_ -match ('LISTENING\s+' + $player.Id + '\s*$') })
    if ($listening.Count -ne 1 -or $listening[0] -notmatch ('127\.0\.0\.1:' + $port + '\s')) { throw 'Normal game listener is not restricted to 127.0.0.1.' }
    $lines.Add('PASS Existing Builds/Windows/TamQuoc.exe supports the menu and listens only on 127.0.0.1.')
    $smoke = Start-Process -FilePath $menu -ArgumentList @('--smoke-auto', (Join-Path $projectRoot 'docs\DEBUG-SMOKE-TESTS.txt')) -WindowStyle Hidden -Wait -PassThru
    if ($smoke.ExitCode -ne 0) { throw 'Menu/normal game smoke tests failed.' }
    $lines.Add('PASS Menu automatically connects to the normal game and completes all command tests.')
    $window = Start-Process -FilePath $menu -WindowStyle Hidden -PassThru
    $connections = @()
    for ($i = 0; $i -lt 12 -and $connections.Count -eq 0; $i++) {
        Start-Sleep -Milliseconds 500
        $connections = @(netstat -ano -p tcp | Where-Object { $_ -match ('127\.0\.0\.1:' + $port + '\s+ESTABLISHED\s+' + $window.Id + '\s*$') })
    }
    if ($connections.Count -eq 0 -or $window.HasExited) { throw 'Real menu window did not automatically connect.' }
    $lines.Add('PASS Actual menu window starts with no arguments or input and connects to the normal game.')
    $lines.Add('RESULT 3 normal-game/menu integration checks passed.')
}
catch { $lines.Add('FAIL ' + $_.Exception.Message); throw }
finally {
    foreach ($process in @($window, $player)) { if ($process -and !$process.HasExited) { $process.Kill(); $process.WaitForExit(5000) | Out-Null } }
    if ($discovery -and (Test-Path -LiteralPath $discovery)) { Remove-Item -LiteralPath $discovery }
    $lines | Set-Content -LiteralPath $report -Encoding UTF8
    $lines | Write-Output
}
