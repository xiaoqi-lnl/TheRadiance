param([string]$Filter)
$ErrorActionPreference = 'Stop'
$previous = $env:COMPlus_JitMinOpts
$nativeDirectory = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot 'Native\bin\Release\net48'))
$testCoreModule = [IO.Path]::GetFullPath((Join-Path $nativeDirectory 'UnityEngine.CoreModule.dll'))
$allowedDirectory = $nativeDirectory.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
if (!$testCoreModule.StartsWith($allowedDirectory, [StringComparison]::OrdinalIgnoreCase) -or
    [IO.Path]::GetFileName($testCoreModule) -ne 'UnityEngine.CoreModule.dll') {
    throw "Refusing to patch assembly outside the isolated Native output: $testCoreModule"
}
$exe = Join-Path $nativeDirectory 'PlagueNativeTests.exe'
$originalBytes = [IO.File]::ReadAllBytes($testCoreModule)
$patched = $false
$inputStream = $null
$outputStream = $null
$module = $null
try {
    Add-Type -Path (Join-Path $nativeDirectory 'Mono.Cecil.dll')
    $inputStream = [IO.MemoryStream]::new($originalBytes, $false)
    $module = [Mono.Cecil.ModuleDefinition]::ReadModule($inputStream)
    $randomType = $module.Types | Where-Object FullName -eq 'UnityEngine.Random'
    if (!$randomType) { throw 'UnityEngine.Random metadata was not found.' }
    $randomGetter = @($randomType.Methods | Where-Object { $_.Name -eq 'get_value' -and $_.IsStatic })
    if ($randomGetter.Count -ne 1) { throw "UnityEngine.Random.get_value metadata was not unique: $($randomGetter.Count)." }
    $getter = $randomGetter[0]
    $getter.ImplAttributes = [Mono.Cecil.MethodImplAttributes]::IL
    $getter.Body = [Mono.Cecil.Cil.MethodBody]::new($getter)
    $il = $getter.Body.GetILProcessor()
    $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldc_R4, [single]0.5))
    $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret))
    $randomRange = @($randomType.Methods | Where-Object { $_.Name -eq 'Range' -and $_.IsStatic -and $_.ReturnType.FullName -eq 'System.Single' -and $_.Parameters.Count -eq 2 -and $_.Parameters[0].ParameterType.FullName -eq 'System.Single' -and $_.Parameters[1].ParameterType.FullName -eq 'System.Single' })
    if ($randomRange.Count -ne 1) { throw "UnityEngine.Random.Range(float, float) metadata was not unique: $($randomRange.Count)." }
    $range = $randomRange[0]
    $range.ImplAttributes = [Mono.Cecil.MethodImplAttributes]::IL
    $range.Body = [Mono.Cecil.Cil.MethodBody]::new($range)
    $rangeIl = $range.Body.GetILProcessor()
    $rangeIl.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0))
    $rangeIl.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_1))
    $rangeIl.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Add))
    $rangeIl.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldc_R4, [single]2))
    $rangeIl.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Div))
    $rangeIl.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret))
    $randomIntRange = @($randomType.Methods | Where-Object { $_.Name -eq 'Range' -and $_.IsStatic -and $_.ReturnType.FullName -eq 'System.Int32' -and $_.Parameters.Count -eq 2 -and $_.Parameters[0].ParameterType.FullName -eq 'System.Int32' -and $_.Parameters[1].ParameterType.FullName -eq 'System.Int32' })
    if ($randomIntRange.Count -ne 1) { throw "UnityEngine.Random.Range(int, int) metadata was not unique: $($randomIntRange.Count)." }
    $intRange = $randomIntRange[0]
    $intRange.ImplAttributes = [Mono.Cecil.MethodImplAttributes]::IL
    $intRange.Body = [Mono.Cecil.Cil.MethodBody]::new($intRange)
    $intRangeIl = $intRange.Body.GetILProcessor()
    $intRangeIl.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0))
    $intRangeIl.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret))
    $outputStream = [IO.MemoryStream]::new()
    $module.Write($outputStream)
    $patched = $true
    [IO.File]::WriteAllBytes($testCoreModule, $outputStream.ToArray())
    $env:COMPlus_JitMinOpts = '1'
    if ($Filter) { & $exe $Filter 2>&1 | ForEach-Object { Write-Host $_ } }
    else { & $exe 2>&1 | ForEach-Object { Write-Host $_ } }
    if ($LASTEXITCODE -ne 0) { throw 'Plague native-boundary regressions failed.' }
} finally {
    if ($module) { $module.Dispose() }
    if ($inputStream) { $inputStream.Dispose() }
    if ($outputStream) { $outputStream.Dispose() }
    if ($patched) { [IO.File]::WriteAllBytes($testCoreModule, $originalBytes) }
    $env:COMPlus_JitMinOpts = $previous
}
