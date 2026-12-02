param(
    [string]$SourcePath = (Join-Path $PSScriptRoot 'mod\illustrations\radiance_feather.png'),
    [string]$DestinationMod = 'D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance'
)
$ErrorActionPreference = 'Stop'
# Validate every input before creating directories or changing an installed asset.
if (!(Test-Path -LiteralPath $SourcePath -PathType Leaf)) { throw "Feather PNG not found: $SourcePath" }
if (Get-Process -Name RainWorld -ErrorAction SilentlyContinue) { throw 'Close Rain World before installing feather art, then restart it after copying.' }
$metadata = Join-Path $DestinationMod 'modinfo.json'
if (!(Test-Path -LiteralPath $metadata) -or (Get-Content -LiteralPath $metadata -Raw | ConvertFrom-Json).id -ne 'local.theradiance') {
    throw 'Destination is not an installed The Radiance mod.'
}
$bytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $SourcePath).Path)
$signature = @(137,80,78,71,13,10,26,10)
if ($bytes.Length -lt 24) { throw 'Not a valid PNG.' }
for ($i=0; $i -lt 8; $i++) { if ($bytes[$i] -ne $signature[$i]) { throw 'Not a valid PNG.' } }
Add-Type -AssemblyName System.Drawing
$image = [Drawing.Image]::FromFile((Resolve-Path -LiteralPath $SourcePath).Path)
try { $size = '{0}x{1}' -f $image.Width, $image.Height } finally { $image.Dispose() }
$target = Join-Path $DestinationMod 'illustrations\radiance_feather.png'
if ([IO.Path]::GetFullPath($SourcePath) -eq [IO.Path]::GetFullPath($target)) { throw 'Source is already the installed PNG; choose the project artwork file.' }
if (Test-Path -LiteralPath $target) {
    $backup = Join-Path $PSScriptRoot ('artifacts\feather-art-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    Copy-Item -LiteralPath $target -Destination (Join-Path $backup 'radiance_feather.png')
    Write-Output "Previous PNG: $backup"
}
New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
Copy-Item -LiteralPath $SourcePath -Destination $target -Force
Write-Output "Installed $size feather PNG: $target"
Write-Output 'Restart Rain World. This script changes only radiance_feather.png, not skins, role JSON or configuration.'
