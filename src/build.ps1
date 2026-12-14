param(
    [switch]$Tests,
    [string]$GameDirectory = 'D:\steam\steamapps\common\Terraria',
    [string]$BuildDirectory
)
$ErrorActionPreference = 'Stop'
$sourceDirectory = $PSScriptRoot
if (!$BuildDirectory) { $BuildDirectory = Join-Path $sourceDirectory $(if($Tests){'build-tests'}else{'build'}) }
$gameDirectory = (Resolve-Path -LiteralPath $GameDirectory).Path
if (!(Test-Path -LiteralPath (Join-Path $gameDirectory 'Terraria.exe') -PathType Leaf)) {
    throw "Terraria.exe not found in $gameDirectory"
}
$buildDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($BuildDirectory)
New-Item -ItemType Directory -Force -Path $buildDirectory | Out-Null
$compiler = 'C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe'
$cecil = Join-Path $sourceDirectory 'cecil\lib\net40\Mono.Cecil.dll'
$xna = 'C:\Windows\Microsoft.NET\assembly\GAC_32\Microsoft.Xna.Framework\v4.0_4.0.0.0__842cf8be1de50553\Microsoft.Xna.Framework.dll'
$xnaGame = Get-ChildItem 'C:\Windows\Microsoft.NET\assembly' -Recurse -Filter Microsoft.Xna.Framework.Game.dll | Select-Object -First 1 -ExpandProperty FullName
$xnaGraphics = Get-ChildItem 'C:\Windows\Microsoft.NET\assembly' -Recurse -Filter Microsoft.Xna.Framework.Graphics.dll | Select-Object -First 1 -ExpandProperty FullName
$assist = Join-Path $buildDirectory 'TerrariaAssist.dll'
$versionSource=Join-Path $sourceDirectory 'AssistVersion.cs'
$assistSources=@($versionSource,(Join-Path $sourceDirectory 'AssistRuntime.cs'),(Join-Path $sourceDirectory 'CleanUi.cs'),(Join-Path $sourceDirectory 'WikiDefaults.cs'),(Join-Path $sourceDirectory 'MapTeleport.cs'))
$assistSources+=(Join-Path $sourceDirectory 'LootAssist.cs')
$assistSources+=(Join-Path $sourceDirectory 'ExtraFeatures.cs')
$assistSources+=(Join-Path $sourceDirectory 'MerchantWood.cs')
$assistSources+=(Join-Path $sourceDirectory 'AccessoryReforge.cs')
$assistSources+=(Join-Path $sourceDirectory 'MinimapTeleport.cs')
$assistSources+=(Join-Path $sourceDirectory 'WallView.cs')
$assistSources+=(Join-Path $sourceDirectory 'AreaWalls.cs')
$assistSources+=(Join-Path $sourceDirectory 'FastFishing.cs')
$assistSources+=(Join-Path $sourceDirectory 'FishingCast.cs')
$assistSources+=(Join-Path $sourceDirectory 'AnglerQuests.cs')
$assistSources+=(Join-Path $sourceDirectory 'AnglerAutomation.cs')
$assistSources+=(Join-Path $sourceDirectory 'AnglerPonds.cs')
$assistSources+=(Join-Path $sourceDirectory 'ChestRange.cs')
$assistSources+=(Join-Path $sourceDirectory 'RescueNpcMap.cs')
$assistSources+=(Join-Path $sourceDirectory 'LostGirlProtection.cs')
$assistSources+=(Join-Path $sourceDirectory 'MapReveal.cs')
$assistSources+=(Join-Path $sourceDirectory 'WorldTeleport.cs')
$assistSources+=(Join-Path $sourceDirectory 'HealingPotions.cs')
$assistSources+=(Join-Path $sourceDirectory 'MoonLordAssist.cs')
$assistSources+=(Join-Path $sourceDirectory 'MoonLordDaybreak.cs')
$assistSources+=(Join-Path $sourceDirectory 'MoonLordArena.cs')
$assistSources+=(Join-Path $sourceDirectory 'CultistAssist.cs')
$assistSources+=(Join-Path $sourceDirectory 'CultistDragon.cs')
$assistSources+=(Join-Path $sourceDirectory 'CultistAmbient.cs')
$assistSources+=(Join-Path $sourceDirectory 'CultistTerrain.cs')
$assistSources+=(Join-Path $sourceDirectory 'CultistTactics.cs')
$assistSources+=(Join-Path $sourceDirectory 'PillarAssist.cs')
$assistSources+=(Join-Path $sourceDirectory 'PlanteraAssist.cs')
$assistSources+=(Join-Path $sourceDirectory 'PillarRoomExit.cs')
$assistSources+=(Join-Path $sourceDirectory 'PillarForecast.cs')
$assistSources+=(Join-Path $sourceDirectory 'PillarTerrain.cs')
$assistSources+=(Join-Path $sourceDirectory 'PillarWorms.cs')
$assistSources+=(Join-Path $sourceDirectory 'CombatDiagnostics.cs')
$assistSources+=(Join-Path $sourceDirectory 'CombatGeometry.cs')
$assistSources+=(Join-Path $sourceDirectory 'CombatLoadout.cs')
$assistSources+=(Join-Path $sourceDirectory 'CombatMobility.cs')
$assistSources+=(Join-Path $sourceDirectory 'CombatPosition.cs')
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'AssistTests.cs');$assistSources+=(Join-Path $sourceDirectory 'DeathTests.cs');$assistSources+=(Join-Path $sourceDirectory 'MapTeleportTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'LootTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'ExtraTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'MerchantTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'ReviewTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'AccessoryTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'MinimapTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'BuildingTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'FastFishingTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'RescueNpcMapTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'LostGirlProtectionTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'MerchantBaitTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'MapRevealTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'WorldTeleportTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'MerchantMaterialTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'HealingPotionTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'AnglerQuestTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'AnglerAutomationTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'ChestRangeTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'MoonLordTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'PlanteraTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'CultistTerrainTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'CultistTacticsTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'PillarTests.cs');$assistSources+=(Join-Path $sourceDirectory 'CombatGeometryTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'PillarPhaseTests.cs');$assistSources+=(Join-Path $sourceDirectory 'PillarTerrainTests.cs')}
if($Tests){$assistSources+=(Join-Path $sourceDirectory 'PillarWaveTests.cs')}
& $compiler /nologo /target:library /platform:x86 /optimize+ "/out:$assist" /reference:System.Core.dll /reference:System.Drawing.dll "/reference:$gameDirectory\Terraria.exe" "/reference:$xna" "/reference:$xnaGame" "/reference:$xnaGraphics" $assistSources
if ($LASTEXITCODE -ne 0) { throw 'Assist compilation failed' }
$binder = Join-Path $buildDirectory 'BindAssist.exe'
& $compiler /nologo /target:exe "/out:$binder" /reference:System.Core.dll "/reference:$cecil" (Join-Path $sourceDirectory 'BindAssist.cs')
Copy-Item -LiteralPath $cecil -Destination (Join-Path $buildDirectory 'Mono.Cecil.dll') -Force
& $binder $assist
if ($LASTEXITCODE -ne 0) { throw 'Assist binding failed' }
$template = Join-Path $buildDirectory 'RecoveryTemplates.dll'
& $compiler /nologo /target:library /platform:x86 /optimize+ "/out:$template" "/reference:$gameDirectory\Terraria.exe" "/reference:$xna" "/reference:$xnaGame" (Join-Path $sourceDirectory 'RecoveryTemplates.cs')
if ($LASTEXITCODE -ne 0) { throw 'Template compilation failed' }
$launcherName = if ($Tests) { 'Terraria.AssistSelfTest.exe' } else { 'Terraria.BlockRecovery.exe' }
$launcher = Join-Path $buildDirectory $launcherName
$launcherSources=@($versionSource,(Join-Path $sourceDirectory 'Launcher.cs'));$defines=@()
if($Tests){$launcherSources+=(Join-Path $sourceDirectory 'RecoveryTests.cs');$launcherSources+=(Join-Path $sourceDirectory 'PatchAudit.cs');$defines=@('/define:ASSIST_TESTS')}
& $compiler /nologo /target:winexe /platform:x86 /optimize+ "/out:$launcher" /reference:System.Core.dll /reference:System.Windows.Forms.dll "/reference:$cecil" "/resource:$cecil,Mono.Cecil.dll" "/resource:$template,RecoveryTemplates.dll" "/resource:$assist,TerrariaAssist.dll" $defines $launcherSources
if ($LASTEXITCODE -ne 0) { throw 'Launcher compilation failed' }
# Match the original 32-bit game's 4 GiB address-space capability.
# This edits only our freshly built launcher, never Terraria.exe.
$launcherBytes = [System.IO.File]::ReadAllBytes($launcher)
$peOffset = [BitConverter]::ToInt32($launcherBytes, 0x3C)
$peFlags = [BitConverter]::ToUInt16($launcherBytes, $peOffset + 22)
[BitConverter]::GetBytes([uint16]($peFlags -bor 0x20)).CopyTo($launcherBytes, $peOffset + 22)
[System.IO.File]::WriteAllBytes($launcher, $launcherBytes)
Write-Output $launcher
