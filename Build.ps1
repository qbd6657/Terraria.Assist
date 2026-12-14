param([string]$GameDirectory = 'D:\steam\steamapps\common\Terraria')

$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'src'
$output = Join-Path $PSScriptRoot 'artifacts\release'
$launcher = & (Join-Path $source 'build.ps1') -GameDirectory $GameDirectory -BuildDirectory $output
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319'
$inspector = Join-Path $output 'InspectRelease.exe'
$cecil = Join-Path $output 'Mono.Cecil.dll'
& (Join-Path $framework 'csc.exe') /nologo /out:$inspector /reference:$cecil (Join-Path $source 'InspectRelease.cs')
if ($LASTEXITCODE -ne 0) { throw 'Release inspector compilation failed.' }
& $inspector $launcher | Tee-Object -FilePath (Join-Path $output 'release-inspection.txt')
if ($LASTEXITCODE -ne 0) { throw 'Release inspection failed.' }
Write-Output $launcher
