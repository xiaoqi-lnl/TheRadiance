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
