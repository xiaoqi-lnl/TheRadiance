[CmdletBinding()]
param([switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$mod = Join-Path $root 'mod'
$audioInstructions = Join-Path $root 'docs\feedback-E-custom-sounds.zh-CN.md'
$instructions = Join-Path $root 'docs\FRIENDS_INSTALL.zh-CN.txt'
$artifactDir = Join-Path $root 'artifacts'
$zipPath = Join-Path $artifactDir 'TheRadiance-0.6.5-Friends.zip'
if (!(Test-Path -LiteralPath $instructions -PathType Leaf)) { throw "Missing friend instructions: $instructions" }
if (!(Test-Path -LiteralPath $audioInstructions -PathType Leaf)) { throw "Missing audio instructions: $audioInstructions" }
if (!$SkipBuild) {
    & (Join-Path $root 'build.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Existing build.ps1 failed.' }
}
$metadataPath = Join-Path $mod 'modinfo.json'
$dllPath = Join-Path $mod 'newest\plugins\TheRadiance.dll'
$paths = @($metadataPath,$dllPath,(Join-Path $mod 'slugbase\radiance.json'),(Join-Path $mod 'modify\soundeffects\sounds.txt'),(Join-Path $mod 'soundeffects\README.txt'),(Join-Path $mod 'illustrations\radiance_feather.png'),(Join-Path $mod 'illustrations\README.txt'))
foreach ($path in $paths) { if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required package input missing: $path" } }
$metadata = Get-Content -LiteralPath $metadataPath -Raw | ConvertFrom-Json
if ($metadata.version -ne '0.6.5') { throw "modinfo version must be 0.6.5; found '$($metadata.version)'" }
$assemblyVersion = [Reflection.AssemblyName]::GetAssemblyName($dllPath).Version.ToString()
$expectedAssemblyVersion = [Version]::Parse("$($metadata.version).0")
if ([Version]$assemblyVersion -ne $expectedAssemblyVersion) { throw "DLL assembly version '$assemblyVersion' does not match modinfo $($metadata.version)" }
$skinDir = Join-Path $mod 'dressmyslugcat\radiance'
$skinManifest = @('arm.png','arm.txt','body.png','body.txt','extras.png','extras.txt','face.png','face.txt','head.png','head.txt','hips.png','hips.txt','legs.png','legs.txt','pixel.png','pixel.txt','tail.png','tail.txt','metadata.json')
$skinFiles = @(Get-ChildItem -LiteralPath $skinDir -File)
$actualSkinNames = @($skinFiles | ForEach-Object Name | Sort-Object)
$expectedSkinNames = @($skinManifest | Sort-Object)
if (Compare-Object $expectedSkinNames $actualSkinNames) { throw 'DMS skin source files do not exactly match the fixed 19-file manifest.' }
$skinMeta = Get-Content -LiteralPath (Join-Path $skinDir 'metadata.json') -Raw | ConvertFrom-Json
if ($skinMeta.id -ne 'local.theradiance.skin' -or $skinMeta.name -ne 'The Radiance' -or $skinMeta.author -ne 'ssln') { throw 'DMS skin metadata does not match the specified skin.' }
New-Item -ItemType Directory -Path $artifactDir -Force | Out-Null
$stage = Join-Path $artifactDir ('friends-stage-' + [guid]::NewGuid().ToString('N'))
$packageRoot = Join-Path $stage 'the-radiance'
New-Item -ItemType Directory -Path (Join-Path $packageRoot 'newest\plugins'),(Join-Path $packageRoot 'slugbase'),(Join-Path $packageRoot 'illustrations'),(Join-Path $packageRoot 'dressmyslugcat\radiance'),(Join-Path $packageRoot 'modify\soundeffects'),(Join-Path $packageRoot 'soundeffects') -Force | Out-Null
Copy-Item -LiteralPath $instructions -Destination (Join-Path $stage '安装说明.txt')
Copy-Item -LiteralPath $audioInstructions -Destination (Join-Path $stage '自定义技能音效说明.md')
Copy-Item -LiteralPath $metadataPath -Destination $packageRoot
Copy-Item -LiteralPath $dllPath -Destination (Join-Path $packageRoot 'newest\plugins')
Copy-Item -LiteralPath (Join-Path $mod 'slugbase\radiance.json') -Destination (Join-Path $packageRoot 'slugbase')
Copy-Item -LiteralPath (Join-Path $mod 'modify\soundeffects\sounds.txt') -Destination (Join-Path $packageRoot 'modify\soundeffects')
Copy-Item -LiteralPath (Join-Path $mod 'soundeffects\README.txt') -Destination (Join-Path $packageRoot 'soundeffects')
Copy-Item -LiteralPath (Join-Path $mod 'illustrations\radiance_feather.png') -Destination (Join-Path $packageRoot 'illustrations')
Copy-Item -LiteralPath (Join-Path $mod 'illustrations\README.txt') -Destination (Join-Path $packageRoot 'illustrations')
foreach ($skinName in $skinManifest) { Copy-Item -LiteralPath (Join-Path $skinDir $skinName) -Destination (Join-Path $packageRoot 'dressmyslugcat\radiance') }
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zipPath -CompressionLevel Optimal
Write-Output "Friends package: $zipPath"
Write-Output "Assembly version: $assemblyVersion; DMS skin files: $($skinManifest.Count)"
