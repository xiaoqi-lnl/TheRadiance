$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'Native\bin\Release\net48\PlagueNativeTests.exe'
$previous = $env:COMPlus_JitMinOpts
try {
    # Outside Unity, prevent the CLR from inlining Unity-only particle constructors
    # into GiveFaith's unexecuted visual branch. Production IL is not rewritten.
    $env:COMPlus_JitMinOpts = '1'
    & $exe
    if ($LASTEXITCODE -ne 0) { throw 'Plague native-boundary regressions failed.' }
} finally {
    $env:COMPlus_JitMinOpts = $previous
}
