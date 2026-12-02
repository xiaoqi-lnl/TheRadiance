$ErrorActionPreference = 'Stop'
$previous = $env:COMPlus_JitMinOpts
try {
    $env:COMPlus_JitMinOpts = '1'
    & (Join-Path $PSScriptRoot 'RangeNative\bin\Release\net48\RangeNativeTests.exe')
    if ($LASTEXITCODE -ne 0) { throw 'Plague range/render regressions failed.' }
} finally {
    $env:COMPlus_JitMinOpts = $previous
}
