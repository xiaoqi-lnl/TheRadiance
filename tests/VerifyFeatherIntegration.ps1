$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Add-Type -Path 'D:\SteamLibrary\steamapps\common\Rain World\BepInEx\core\Mono.Cecil.dll'
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root 'src\bin\Release\net48\TheRadiance.dll'))
try {
    $type = $assembly.MainModule.Types | Where-Object Name -eq 'FeatherTailGraphics'
    if (!$type) { throw 'Missing feather renderer.' }
    $attach = ($type.Methods | Where-Object Name -eq 'Attach').Body.Instructions
    $detach = ($type.Methods | Where-Object Name -eq 'Detach').Body.Instructions
    foreach ($hook in @('On.PlayerGraphics::','On.RoomCamera/SpriteLeaser::')) {
        $adds = @($attach | Where-Object { $_.Operand -and $_.Operand.ToString().Contains($hook + 'add_') })
        foreach ($instruction in $adds) {
            $remove = $instruction.Operand.ToString().Replace('add_', 'remove_')
            if (!($detach | Where-Object { $_.Operand -and $_.Operand.ToString() -eq $remove })) { throw "Unbalanced hook: $remove" }
        }
    }
    if (@($attach | Where-Object { $_.Operand -and $_.Operand.ToString() -match '::add_' }).Count -ne 5) { throw 'Expected five rendering/lifetime hooks.' }
    'PASS feather contract: all rendering and cleanup hooks detach'
    foreach ($method in $type.Methods | Where-Object HasBody) {
        if ($method.Body.Instructions | Where-Object { $_.OpCode.Code.ToString() -eq 'Stfld' -and $_.Operand.ToString() -match 'PlayerGraphics::tail|BodyPart::(pos|lastPos)|BodyChunk::(pos|vel)' }) {
            throw 'Feather cosmetics must not rewrite native tail or player physics.'
        }
    }
    'PASS feather contract: renderer does not write native tail/player physics'
    $draw = ($type.Methods | Where-Object Name -eq 'DrawSprites').Body.Instructions
    $restore = @($draw | Where-Object { $_.Operand -and $_.Operand.ToString() -match '::RestoreTail' })
    $original = @($draw | Where-Object { $_.Operand -and $_.Operand.ToString() -match 'orig_DrawSprites::Invoke' })
    if ($restore.Count -ne 1 -or $original.Count -ne 1 -or $restore[0].Offset -ge $original[0].Offset) { throw 'Restore native visibility before original/DMS drawing.' }
    if (!($draw | Where-Object { $_.Operand -and $_.Operand.ToString() -match 'PlayerGraphics::tail' })) { throw 'Draw must use the current native tail array.' }
    'PASS feather contract: original visibility restored before native draw; current tail read per draw'
    $load = ($type.Methods | Where-Object Name -eq 'LoadAsset').Body
    if ($load.ExceptionHandlers.Count -lt 1 -or !($load.Instructions | Where-Object { $_.Operand -and $_.Operand.ToString() -match 'System.IO.File::Exists' })) { throw 'Missing/bad artwork needs a nonfatal native-tail path.' }
    'PASS feather contract: missing/bad artwork has a nonfatal load path'
    $decode = @($load.Instructions | Where-Object { $_.Operand -and $_.Operand.ToString() -match 'ImageConversion::LoadImage' })
    if ($decode.Count -ne 1 -or $decode[0].Next.OpCode.FlowControl.ToString() -ne 'Cond_Branch') { throw 'PNG decoder result must be checked; native convenience loader ignores decode failure.' }
    $place = ($type.Methods | Where-Object Name -eq 'Place').Body.Instructions
    if (!($place | Where-Object { $_.Operand -and $_.Operand.ToString() -match 'FContainer::GetChildIndex' })) { throw 'Feathers must be placed behind both body sprites, not merely behind native tail.' }
    'PASS feather contract: PNG decode result checked and body-relative layering used'
    $update = ($type.Methods | Where-Object Name -eq 'Update').Body.Instructions
    if (!($update | Where-Object { $_.Operand -and $_.Operand.ToString() -match 'FeatherDynamics::Step' })) { throw 'Feather dynamics must advance during simulation update.' }
    if ($draw | Where-Object { $_.Operand -and $_.Operand.ToString() -match 'FeatherDynamics::Step' }) { throw 'Drawing must not advance dynamics per camera.' }
    $create = ($type.Methods | Where-Object Name -eq 'CreateMesh').Body.Instructions
    if (!($create | Where-Object { $_.Operand -and $_.Operand.ToString() -match 'TriangleMesh::UVvertices' })) { throw 'Curved feathers must explicitly preserve PNG UVs.' }
    if (!($draw | Where-Object { $_.Operand -and $_.Operand.ToString() -match '::RenderFeather' })) { throw 'Draw must use curved mesh rendering.' }
    'PASS feather contract: simulation-only tip dynamics and textured curved mesh draw'
} finally { $assembly.Dispose() }
