$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Add-Type -Path 'D:\SteamLibrary\steamapps\common\Rain World\BepInEx\core\Mono.Cecil.dll'
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root 'src\bin\Release\net48\TheRadiance.dll'))
try {
    $system = $assembly.MainModule.Types | Where-Object Name -eq 'PlagueSystem'
    $tick = $system.Methods | Where-Object Name -eq 'PlayerTick'
    $death = $system.Methods | Where-Object Name -eq 'ProcessDeath'
    function Calls($method, $name) { @($method.Body.Instructions | Where-Object {
        $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq $name
    }) }
    $infect = Calls $tick 'Infect'
    $path = Calls $tick 'ClearPath'
    if ((Calls $tick 'InInfectionRange').Count -ne 1 -or $infect.Count -ne 1 -or
        $path.Count -ne 1 -or $infect[0].Offset -ge $path[0].Offset) {
        throw 'Meditation must filter by range, infect, then independently check terrain before physical repulsion.'
    }
    if ((Calls $death 'InInfectionRange').Count -ne 1 -or (Calls $death 'ClearPath').Count -ne 0) {
        throw 'Death spread must use the same range/layer policy without a terrain visibility requirement.'
    }
    if ((Calls $tick 'UpdateAuraRing').Count -ne 1) { throw 'Meditation must maintain the ring on every player tick, not only on infection pulses.' }
    'PASS compiled range contract: meditation infection precedes terrain-gated repulsion'
    'PASS compiled range contract: death spread uses shared radius/layer policy without terrain gating'
    'PASS compiled range contract: ring lifecycle runs on every player tick'
} finally { $assembly.Dispose() }
