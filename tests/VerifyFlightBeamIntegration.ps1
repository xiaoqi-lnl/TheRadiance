$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Add-Type -Path 'D:\SteamLibrary\steamapps\common\Rain World\BepInEx\core\Mono.Cecil.dll'
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root 'src\bin\Release\net48\TheRadiance.dll'))
try {
    $plugin = $assembly.MainModule.Types | Where-Object Name -eq 'Plugin'
    function Calls($method, $name) { @($method.Body.Instructions | Where-Object {
        $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq $name
    }) }
    $update = $plugin.Methods | Where-Object Name -eq 'PlayerUpdate'
    $support = Calls $update 'HasFlightSupport'
    $native = @((Calls $update 'Invoke') | Where-Object { $_.Operand.DeclaringType.Name -eq 'orig_Update' -and $_.Offset -gt $support[0].Offset })
    $state = Calls $update 'StateFor'
    $flightCancels = @((Calls $update 'Cancel') | Where-Object { $_.Operand.DeclaringType.Name -eq 'FlightState' })
    if ($support.Count -ne 2 -or $native.Count -ne 1 -or $state.Count -ne 1 -or
        $support[0].Offset -ge $native[0].Offset -or $support[1].Offset -le $native[0].Offset -or
        $support[1].Offset -ge $state[0].Offset -or $flightCancels.Count -ne 2) {
        throw 'Flight support must cancel before physics and after native beam grabs in the same update.'
    }
    $input = $plugin.Methods | Where-Object Name -eq 'PlayerCheckInput'
    $policy = $plugin.Methods | Where-Object Name -eq 'UpdateFlightToggle'
    if ((Calls $input 'UpdateFlightToggle').Count -ne 1 -or (Calls $input 'GetButton').Count -ne 1 -or
        (Calls $policy 'HasFlightSupport').Count -ne 1 -or (Calls $policy 'UpdateToggle').Count -ne 1) {
        throw 'The real input hook must reach the beam-aware flight policy and retain physical jump-release detection.'
    }
    'PASS flight integration: attached states cancel before physics and same-frame native grabs cancel afterwards'
    'PASS flight integration: native input reaches beam-aware policy with physical Jump release preserved'
} finally { $assembly.Dispose() }
