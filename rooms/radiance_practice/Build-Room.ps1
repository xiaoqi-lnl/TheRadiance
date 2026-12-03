param(
    [string]$GameRoot = 'D:\SteamLibrary\steamapps\common\Rain World',
    [string]$GptRoot = ''
)
$ErrorActionPreference = 'Stop'
if (!$GptRoot) { $GptRoot = Join-Path $GameRoot 'RainWorld_Data\StreamingAssets\mods\the-radiance\gpt' }
$tool = Join-Path $GptRoot 'tools\Rained-v2.5.1'
$data = Join-Path $GptRoot 'tools\RainedData'
$logs = Join-Path $GptRoot 'room-prototype-20261202'
$levels = Join-Path (Split-Path (Split-Path $PSScriptRoot)) 'mod\levels'
New-Item -ItemType Directory -Force $logs,$levels | Out-Null
$env:TEMP = Join-Path $GptRoot 'tools\runtime-tmp'
$env:TMP = $env:TEMP
$env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = Join-Path $GptRoot 'tools\runtime-extract'
$source = Join-Path $PSScriptRoot 'radiance_practice.txt'
& "$tool\Rained.Console.exe" --app-data $tool --data $data --no-autoloads --script "$PSScriptRoot\build-room.lua" --param "output=$source" --log-to-stdout *> "$logs\build-room.log"
if (!(Select-String -LiteralPath "$logs\build-room.log" -Pattern 'ROOM_SAVED' -Quiet)) { throw "Source generation failed; see $logs\build-room.log" }
# Rained's batch software path leaves an empty PNG. Write the official default
# white lightmap: cell dimensions *20 +300. Black corner pins prevent auto-cropping.
Add-Type -AssemblyName System.Drawing
$img = [Drawing.Bitmap]::new(1940,1220)
$gfx = [Drawing.Graphics]::FromImage($img)
try { $gfx.Clear([Drawing.Color]::White); $gfx.Dispose(); $img.SetPixel(0,0,[Drawing.Color]::Black); $img.SetPixel(1939,1219,[Drawing.Color]::Black); $img.Save("$PSScriptRoot\radiance_practice.png",[Drawing.Imaging.ImageFormat]::Png) } finally { $img.Dispose() }
& "$tool\Rained.Console.exe" --app-data $tool --data $data --no-autoloads --script "$PSScriptRoot\VerifySource.lua" --param "input=$source" --log-to-stdout *> "$logs\source-reload.log"
if (!(Select-String -LiteralPath "$logs\source-reload.log" -Pattern 'SOURCE_RELOAD_OK' -Quiet)) { throw "Source reload failed; see $logs\source-reload.log" }
& "$tool\Rained.Console.exe" --app-data $tool --data $data --no-autoloads --render --threads 1 $source --log-to-stdout *> "$logs\render.log"
if (!(Select-String -LiteralPath "$logs\render.log" -Pattern 'Render finished in' -Quiet)) { throw "Render failed; see $logs\render.log" }
foreach ($name in 'radiance_practice.txt','radiance_practice_1.png') { Copy-Item -LiteralPath (Join-Path "$data\Levels" $name) -Destination $levels -Force }
python "$PSScriptRoot\PreviewAndCheck.py" $GameRoot
if ($LASTEXITCODE -ne 0) { throw 'Export validation failed' }
Write-Output "Built arena resources: $levels"
Write-Output 'This script does not deploy files or change game saves.'
