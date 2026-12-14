param(
    [ValidateSet('SelfTest','Prepare','Play')]
    [string]$Mode = 'SelfTest',
    [string]$GameDirectory = 'D:\steam\steamapps\common\Terraria'
)

$ErrorActionPreference = 'Stop'
$sourceBuild = Join-Path $PSScriptRoot 'src\build.ps1'
$root = Join-Path $PSScriptRoot 'sandbox'
$game = (Resolve-Path -LiteralPath $GameDirectory).Path
$original = Get-Item -LiteralPath (Join-Path $game 'Terraria.exe')
if ($original.VersionInfo.FileVersion -ne '1.4.6.1') {
    throw "Expected Terraria 1.4.6.1, found $($original.VersionInfo.FileVersion)."
}

if ($Mode -eq 'SelfTest') {
    $run = Join-Path $root ('self-test\'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'-'+[guid]::NewGuid().ToString('N').Substring(0,8))
    $launcher = & $sourceBuild -Tests -GameDirectory $game -BuildDirectory (Join-Path $run 'build')
    $profile = Join-Path $run 'profile'
    $argsLine = '--self-test --game-directory "{0}" --profile-dir "{1}"' -f $game,$profile
    $process = Start-Process -FilePath $launcher -ArgumentList $argsLine -WindowStyle Hidden -Wait -PassThru
    $log = Join-Path $profile 'self-test.log'
    if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $log) -or
        !(Select-String -LiteralPath $log -Pattern 'ALL TESTS PASSED' -Quiet)) {
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 24 }
        throw "Self-test failed (exit $($process.ExitCode)). Log: $log"
    }
    Write-Output "ALL TESTS PASSED"
    Write-Output "Log: $log"
    return
}

$sandboxGame = Join-Path $root 'game'
$profile = Join-Path $root 'play-profile'
$launcher = Join-Path $sandboxGame 'Terraria.Assist.Sandbox.exe'
$clients = @(Get-Process -ErrorAction SilentlyContinue | Where-Object {
    $_.ProcessName -match '^Terraria(?:\.Assist(?:\..+)?|\.BlockRecovery)?$'
})
if ($Mode -eq 'Play' -and $clients.Count -gt 0) {
    throw 'A Terraria client is already open. Save and exit it before starting the graphical test. SelfTest can run while it is open.'
}
if ($clients | Where-Object Path -EQ $launcher) { throw 'Close the graphical test before refreshing its game files.' }
New-Item -ItemType Directory -Force -Path $sandboxGame,(Join-Path $profile 'saves') | Out-Null
& robocopy.exe (Join-Path $game 'Content') (Join-Path $sandboxGame 'Content') /E /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Host
if ($LASTEXITCODE -ge 8) { throw "Copying Terraria Content failed (robocopy exit $LASTEXITCODE)." }
foreach ($name in 'Terraria.exe','steam_api.dll','steam_appid.txt','ReLogic.Native.dll','nfd.dll',
    'GNS_Wrapper.dll','steamnetworkingsockets.dll','OpenNAT.dll','msvcp100.dll','msvcr100.dll',
    'CUESDK_2015.dll','LogitechLedEnginesWrapper.dll','ChromaAppInfo.xml',
    'Microsoft.Xna.Framework.Content.Pipeline.dll','Microsoft.Xna.Framework.Video.dll') {
    $file = Join-Path $game $name
    if (Test-Path -LiteralPath $file -PathType Leaf) { Copy-Item -LiteralPath $file -Destination $sandboxGame -Force }
}
if (!(Test-Path -LiteralPath (Join-Path $sandboxGame 'Content\PixelShader.xnb') -PathType Leaf)) {
    throw 'The staged copy is missing Content\PixelShader.xnb.'
}
$newLauncher = & $sourceBuild -GameDirectory $sandboxGame -BuildDirectory (Join-Path $PSScriptRoot 'artifacts\play')
Copy-Item -LiteralPath $newLauncher -Destination $launcher -Force
Write-Output "Staged game: $sandboxGame"
Write-Output "Isolated profile: $profile"
if ($Mode -eq 'Play') {
    $argsLine = '--profile-dir "{0}"' -f $profile
    $process = Start-Process -FilePath $launcher -WorkingDirectory $sandboxGame -ArgumentList $argsLine -PassThru
    Write-Output "Terraria test PID: $($process.Id)"
}
