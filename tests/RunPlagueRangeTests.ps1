param([string]$Filter)
$ErrorActionPreference = 'Stop'
$previous = $env:COMPlus_JitMinOpts
$rangeDirectory = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'RangeNative\bin\Release\net48'))
$testCoreModule = [IO.Path]::GetFullPath((Join-Path $rangeDirectory 'UnityEngine.CoreModule.dll'))
$allowedDirectory = $rangeDirectory.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if (!$testCoreModule.StartsWith($allowedDirectory, [StringComparison]::OrdinalIgnoreCase) -or
    [IO.Path]::GetFileName($testCoreModule) -ne 'UnityEngine.CoreModule.dll') {
    throw "Refusing to patch assembly outside the isolated RangeNative output: $testCoreModule"
}
$originalBytes = [IO.File]::ReadAllBytes($testCoreModule)
$patched = $false
$module = $null
$inputStream = $null
$outputStream = $null
try {
    Add-Type -Path (Join-Path $rangeDirectory 'Mono.Cecil.dll')
    $inputStream = [IO.MemoryStream]::new($originalBytes, $false)
    $module = [Mono.Cecil.ModuleDefinition]::ReadModule($inputStream)
    $randomType = $module.Types | Where-Object FullName -eq 'UnityEngine.Random'
    $randomGetter = $randomType.Methods | Where-Object { $_.Name -eq 'get_value' -and $_.IsStatic }
    if (!$randomType -or !$randomGetter -or $randomGetter.Count -gt 1) { throw 'UnityEngine.Random.get_value metadata was not unique.' }
    $randomGetter.ImplAttributes = [Mono.Cecil.MethodImplAttributes]::IL
    $randomGetter.Body = [Mono.Cecil.Cil.MethodBody]::new($randomGetter)
    $il = $randomGetter.Body.GetILProcessor()
    $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldc_R4, [single]0.5))
    $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret))
    # Deterministic boundary-only random overloads let cosmetic Spark constructors run outside Unity.
    $jellyfishImpactTest = 'Flying sword locks, tracks, sweeps and applies one native-style impulse to a JellyFish without damage or death'
    if (!$Filter -or $jellyfishImpactTest.IndexOf($Filter, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
        foreach ($range in $randomType.Methods | Where-Object { $_.Name -eq 'Range' -and $_.IsStatic -and $_.Parameters.Count -eq 2 }) {
            $range.ImplAttributes = [Mono.Cecil.MethodImplAttributes]::IL
            $range.Body = [Mono.Cecil.Cil.MethodBody]::new($range)
            $rangeIL = $range.Body.GetILProcessor()
            $rangeIL.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0))
            $rangeIL.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret))
        }
    }
    $outputStream = [IO.MemoryStream]::new()
    $module.Write($outputStream)
    $patched = $true
    [IO.File]::WriteAllBytes($testCoreModule, $outputStream.ToArray())

    $env:COMPlus_JitMinOpts = '1'
    if ($Filter) { & (Join-Path $rangeDirectory 'RangeNativeTests.exe') $Filter }
    else { & (Join-Path $rangeDirectory 'RangeNativeTests.exe') }
    if ($LASTEXITCODE -ne 0) { throw 'Plague range/render regressions failed.' }
} finally {
    if ($module) { $module.Dispose() }
    if ($inputStream) { $inputStream.Dispose() }
    if ($outputStream) { $outputStream.Dispose() }
    if ($patched) { [IO.File]::WriteAllBytes($testCoreModule, $originalBytes) }
    $env:COMPlus_JitMinOpts = $previous
}
