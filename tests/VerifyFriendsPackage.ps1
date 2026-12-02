[CmdletBinding()]
param([Parameter(Mandatory=$true)][string]$ZipPath)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $ZipPath))
try {
  $names = @($zip.Entries | ForEach-Object { $_.FullName.Replace([char]'\',[char]'/') })
  $files = @($names | Where-Object { -not $_.EndsWith('/') })
  if (@($files | Select-Object -Unique).Count -ne $files.Count) { throw 'Package contains duplicate file entries.' }
  $skinNames = @('arm','body','extras','face','head','hips','legs','pixel','tail' | ForEach-Object { "${_}.png"; "${_}.txt" }) + @('metadata.json')
  $expected = @('安装说明.txt','the-radiance/modinfo.json','the-radiance/newest/plugins/TheRadiance.dll','the-radiance/slugbase/radiance.json','the-radiance/illustrations/radiance_feather.png') + @($skinNames | ForEach-Object { "the-radiance/dressmyslugcat/radiance/$_" })
  $difference = @(Compare-Object @($expected | Sort-Object) @($files | Sort-Object))
  $missing = @($difference | Where-Object SideIndicator -eq '<=')
  $unexpected = @($difference | Where-Object SideIndicator -eq '=>')
  if ($missing.Count) { throw "Missing package entries: $($missing.InputObject -join ', ')" }
  if ($unexpected.Count) { throw "Unexpected package entries: $($unexpected.InputObject -join ', ')" }
  if (@($files | Where-Object { $_ -match '(^|/)TheRadiance\.dll$' }).Count -ne 1) { throw 'Package must contain exactly one TheRadiance.dll.' }
  Write-Output "GREEN files=$($files.Count) skin=$($skinNames.Count) dll=1; directory entries ignored"
} finally { $zip.Dispose() }
