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
$patchedAssemblies = @()
$patched = $false
$module = $null
$inputStream = $null
$outputStream = $null
function Patch-TestAssemblyMethod([string]$path,[string]$typeName,[string]$methodName,[int]$parameterCount,[string]$probeName,[string]$probeMethodName,[bool]$probeReturnsBool,[string[]]$parameterTypes,[string]$probeReturnType) {
    $fullPath=[IO.Path]::GetFullPath($path)
    if (!$fullPath.StartsWith($allowedDirectory,[StringComparison]::OrdinalIgnoreCase)) { throw "Refusing to patch test dependency outside RangeNative output: $fullPath" }
    $bytes=[IO.File]::ReadAllBytes($fullPath)
    $input=[IO.MemoryStream]::new($bytes,$false)
    $testModule=$null; $output=[IO.MemoryStream]::new()
    try {
        $resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
        $resolver.AddSearchDirectory($rangeDirectory)
        $resolver.AddSearchDirectory((Join-Path (Split-Path $rangeDirectory -Parent) 'Managed'))
        $resolver.AddSearchDirectory('D:\SteamLibrary\steamapps\common\Rain World\BepInEx\core')
        $reader=[Mono.Cecil.ReaderParameters]::new()
        $reader.AssemblyResolver=$resolver
        $testModule=[Mono.Cecil.ModuleDefinition]::ReadModule($input,$reader)
        $declaring=$testModule.Types | Where-Object FullName -eq $typeName
        $methods=@($declaring.Methods | Where-Object {
            $_.Name -eq $methodName -and $_.Parameters.Count -eq $parameterCount -and
            (!$parameterTypes -or (($_.Parameters | ForEach-Object { $_.ParameterType.FullName }) -join '|') -eq ($parameterTypes -join '|'))
        })
        if (!$declaring -or $methods.Count -ne 1) { throw "Expected one $typeName.$methodName/$parameterCount method; found $($methods.Count)." }
        $target=$methods[0]
        $runnerPath=Join-Path $rangeDirectory 'RangeNativeTests.exe'
        $runnerName=[Reflection.AssemblyName]::GetAssemblyName($runnerPath)
        $runnerRef=[Mono.Cecil.AssemblyNameReference]::new($runnerName.Name,$runnerName.Version)
        $testModule.AssemblyReferences.Add($runnerRef)
        $probeType=[Mono.Cecil.TypeReference]::new('', $probeName, $testModule, $runnerRef, $false)
        $returnType=if($probeReturnsBool){$testModule.TypeSystem.Boolean}elseif($probeReturnType){$testModule.ImportReference([Mono.Cecil.TypeReference]$testModule.GetType($probeReturnType))}else{$testModule.TypeSystem.Void}
        $probe=[Mono.Cecil.MethodReference]::new($probeMethodName,$returnType,$probeType)
        $probe.HasThis=$false
        if (!$target.IsStatic) { $probe.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($testModule.ImportReference($target.DeclaringType))) }
        foreach($parameter in $target.Parameters) { $probe.Parameters.Add([Mono.Cecil.ParameterDefinition]::new($testModule.ImportReference($parameter.ParameterType))) }
        $target.ImplAttributes=[Mono.Cecil.MethodImplAttributes]::IL
        $target.Body=[Mono.Cecil.Cil.MethodBody]::new($target)
        $target.Body.MaxStackSize=$parameterCount+1
        $il=$target.Body.GetILProcessor()
        if(!$target.IsStatic){$il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg_0))}
        foreach($parameter in $target.Parameters){$il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ldarg,$parameter))}
        $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Call,$probe))
        $il.Append([Mono.Cecil.Cil.Instruction]::Create([Mono.Cecil.Cil.OpCodes]::Ret))
        $testModule.Write($output)
        [IO.File]::WriteAllBytes($fullPath,$output.ToArray())
        $script:patchedAssemblies += ,@{Path=$fullPath;Bytes=$bytes}
    } finally { if($testModule){$testModule.Dispose()}; if($resolver){$resolver.Dispose()}; $input.Dispose(); $output.Dispose() }
}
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
    # Instrument only isolated RangeNative copies so actual production methods exercise real call sites.
    Patch-TestAssemblyMethod (Join-Path $rangeDirectory 'TheRadiance.dll') 'TheRadiance.SkillAudio' 'Play' 3 'SkillAudioCallProbe' 'Play' $true $null
    Patch-TestAssemblyMethod (Join-Path $rangeDirectory 'Assembly-CSharp.dll') 'Room' 'PlaySound' 4 'RoomSoundCallProbe' 'Record' $false @('SoundID','UnityEngine.Vector2','System.Single','System.Single')
    Patch-TestAssemblyMethod (Join-Path $rangeDirectory 'Assembly-CSharp.dll') 'Room' 'PlaySound' 3 'RoomSoundCallProbe' 'RecordNative' $false @('SoundID','UnityEngine.Vector2','AbstractPhysicalObject')
    Patch-TestAssemblyMethod (Join-Path $rangeDirectory 'Assembly-CSharp.dll') 'Room' 'PlaySound' 2 'RoomSoundCallProbe' 'RecordChunk' $false @('SoundID','BodyChunk') 'ChunkSoundEmitter'

    $env:COMPlus_JitMinOpts = '1'
    if ($Filter) { & (Join-Path $rangeDirectory 'RangeNativeTests.exe') $Filter 2>&1 | ForEach-Object { Write-Host $_ } }
    else { & (Join-Path $rangeDirectory 'RangeNativeTests.exe') 2>&1 | ForEach-Object { Write-Host $_ } }
    if ($LASTEXITCODE -ne 0) { throw 'Plague range/render regressions failed.' }
} finally {
    if ($module) { $module.Dispose() }
    for($i=$patchedAssemblies.Count-1;$i -ge 0;$i--){$entry=$patchedAssemblies[$i];[IO.File]::WriteAllBytes($entry.Path,$entry.Bytes)}
    if ($inputStream) { $inputStream.Dispose() }
    if ($outputStream) { $outputStream.Dispose() }
    if ($patched) { [IO.File]::WriteAllBytes($testCoreModule, $originalBytes) }
    $env:COMPlus_JitMinOpts = $previous
}
