param([switch]$Deploy, [switch]$PluginOnly)
$ErrorActionPreference = 'Stop'
if ($PluginOnly -and !$Deploy) { throw '-PluginOnly requires -Deploy.' }
$root = $PSScriptRoot
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:NUGET_PACKAGES = Join-Path $root 'p'
foreach ($project in @('tests\FaithTests.csproj', 'tests\DarknessPure\DarknessPure.csproj', 'src\Radiance.csproj', 'tests\Native\PlagueNativeTests.csproj', 'tests\RangeNative\RangeNativeTests.csproj', 'tests\SkillAudioNative\SkillAudioNative.csproj')) {
    & dotnet restore (Join-Path $root $project) --configfile (Join-Path $root 'NuGet.Config') --packages $env:NUGET_PACKAGES
    if ($LASTEXITCODE -ne 0) { throw "Restore failed: $project" }
}
& dotnet run --project (Join-Path $root 'tests\DarknessPure\DarknessPure.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Darkness pure tests failed' }
& dotnet run --project (Join-Path $root 'tests\FaithTests.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Faith tests failed' }
& dotnet build (Join-Path $root 'src\Radiance.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Plugin build failed' }
& dotnet build (Join-Path $root 'tests\Native\PlagueNativeTests.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Native regression build failed' }
& (Join-Path $root 'tests\RunPlagueNativeTests.ps1')
& dotnet build (Join-Path $root 'tests\RangeNative\RangeNativeTests.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'Range regression build failed' }
& (Join-Path $root 'tests\RunPlagueRangeTests.ps1')
& dotnet build (Join-Path $root 'tests\SkillAudioNative\SkillAudioNative.csproj') -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw 'SkillAudio native regression build failed' }
& (Join-Path $root 'tests\SkillAudioNative\bin\Release\net48\SkillAudioNative.exe')
if ($LASTEXITCODE -ne 0) { throw 'SkillAudio native regression tests failed' }
& (Join-Path $root 'tests\VerifyPlagueIntegration.ps1')
& (Join-Path $root 'tests\VerifyPlagueRangeIntegration.ps1')
& (Join-Path $root 'tests\VerifyFeatherIntegration.ps1')
& (Join-Path $root 'tests\VerifyTeleportIntegration.ps1')
& (Join-Path $root 'tests\VerifyFlightBeamIntegration.ps1')
$mod = Join-Path $root 'mod'
$dlls = @(Get-ChildItem -LiteralPath $mod -Recurse -File -Filter '*.dll')
if ($dlls.Count -ne 1 -or $dlls[0].Name -ne 'TheRadiance.dll') { throw 'Unexpected DLLs in distribution' }
$artifactDir = Join-Path $root 'artifacts'
New-Item -ItemType Directory -Path $artifactDir -Force | Out-Null
$zip = Join-Path $artifactDir 'TheRadiance-0.6.5.zip'
$packageRoot = Join-Path $artifactDir ('five-skills\code-only-package-' + [guid]::NewGuid().ToString('N'))
$packageFiles = @(
    @{ Source = 'newest\plugins\TheRadiance.dll'; Relative = 'newest\plugins\TheRadiance.dll' },
    @{ Source = 'modinfo.json'; Relative = 'modinfo.json' },
    @{ Source = 'slugbase\radiance.json'; Relative = 'slugbase\radiance.json' },
    @{ Source = 'modify\soundeffects\sounds.txt'; Relative = 'modify\soundeffects\sounds.txt' },
    @{ Source = 'soundeffects\README.txt'; Relative = 'soundeffects\README.txt' },
    @{ Source = 'illustrations\README.txt'; Relative = 'illustrations\README.txt' }
)
foreach ($file in $packageFiles) {
    $destination = Join-Path $packageRoot $file.Relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $mod $file.Source) -Destination $destination
}
$audioDoc = Join-Path $root 'docs\feedback-E-custom-sounds.zh-CN.md'
$docsDir = Join-Path $packageRoot 'docs'
New-Item -ItemType Directory -Path $docsDir -Force | Out-Null
Copy-Item -LiteralPath $audioDoc -Destination $docsDir
Copy-Item -LiteralPath (Join-Path $root 'docs\darkness-weakness-prototype.zh-CN.md') -Destination $docsDir
Compress-Archive -Path (Join-Path $packageRoot '*') -DestinationPath $zip -Force
Write-Output "Package: $zip"
if ($Deploy) {
    if (Get-Process -Name RainWorld -ErrorAction SilentlyContinue) { throw 'Close Rain World before deploying.' }
    $destination = 'D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\StreamingAssets\mods\the-radiance'
    if (Test-Path -LiteralPath $destination) {
        $metadata = Join-Path $destination 'modinfo.json'
        if (!(Test-Path -LiteralPath $metadata) -or (Get-Content -LiteralPath $metadata -Raw | ConvertFrom-Json).id -ne 'local.theradiance') {
            throw 'Destination is not this project; refusing overwrite.'
        }
    }
    if ($PluginOnly) {
        if (!(Test-Path -LiteralPath (Join-Path $destination 'modinfo.json'))) {
            throw 'Plugin-only update needs an existing installation. Use -Deploy for initial installation.'
        }
        Copy-Item -LiteralPath (Join-Path $mod 'newest\plugins\TheRadiance.dll') -Destination (Join-Path $destination 'newest\plugins\TheRadiance.dll') -Force
        Copy-Item -LiteralPath (Join-Path $mod 'modinfo.json') -Destination (Join-Path $destination 'modinfo.json') -Force
    } else {
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        Copy-Item -Path "$mod\*" -Destination $destination -Recurse -Force
    }
    Write-Output "Deployed: $destination"
    Write-Output 'Enable The Radiance - Faith Prototype and SlugBase in Remix, then restart. No save or enabled-mod list was edited.'
}
