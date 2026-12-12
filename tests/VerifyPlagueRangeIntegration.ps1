$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Add-Type -Path 'D:\SteamLibrary\steamapps\common\Rain World\BepInEx\core\Mono.Cecil.dll'
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root 'src\bin\Release\net48\TheRadiance.dll'))
try {
    $system = $assembly.MainModule.Types | Where-Object Name -eq 'PlagueSystem'
    $tick = $system.Methods | Where-Object Name -eq 'PlayerTick'
    $death = $system.Methods | Where-Object Name -eq 'ProcessDeath'
    $spread = $system.Methods | Where-Object Name -eq 'SpreadInfection'
    $burst = $system.Methods | Where-Object Name -eq 'EmitBurst'
    function Calls($method, $name) { @($method.Body.Instructions | Where-Object {
        $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq $name
    }) }
    $infect = Calls $tick 'Infect'
    $path = Calls $tick 'ClearPath'
    if ((Calls $tick 'InInfectionRange').Count -ne 1 -or $infect.Count -ne 1 -or
        $path.Count -ne 1 -or $infect[0].Offset -ge $path[0].Offset) {
        throw 'Meditation must filter by range, infect, then independently check terrain before physical repulsion.'
    }
    if ((Calls $death 'SpreadInfection').Count -ne 1 -or (Calls $spread 'InInfectionRange').Count -ne 1 -or (Calls $spread 'ClearPath').Count -ne 0) {
        throw 'Death spread must use the same range/layer policy without a terrain visibility requirement.'
    }
    if ((Calls $tick 'UpdateAuraRing').Count -ne 1) { throw 'Meditation must maintain the ring on every player tick, not only on infection pulses.' }
    foreach ($name in @('Detach','Shutdown')) {
        $method = $system.Methods | Where-Object Name -eq $name
        if ((Calls $method 'ClearRings').Count -ne 1) { throw "$name must clear every owned range marker." }
    }
    if ((Calls $death 'EmitBurst').Count -ne 1 -or (Calls $burst 'TrackRing').Count -ne 1) { throw 'Death markers need ownership until they expire or the plugin detaches.' }
    $scream = $system.Methods | Where-Object Name -eq 'MeditationScream'
    if ((Calls $scream 'TrackRing').Count -ne 1) { throw 'Meditation scream markers need the same teardown ownership as other rings.' }
    $update = $system.Methods | Where-Object Name -eq 'GameUpdate'
    if ((Calls $update 'PruneRings').Count -ne 1) { throw 'Expired markers must release tracked references during normal simulation.' }
    $plugin = $assembly.MainModule.Types | Where-Object Name -eq 'Plugin'
    $enable = $plugin.Methods | Where-Object Name -eq 'OnEnable'
    if ((Calls $enable 'ConfigureRingArt').Count -ne 1) { throw 'Plugin configuration must reach the plague ring style.' }
    foreach ($entry in @(@('UpdateAuraRing','PlagueRing'), @('EmitBurst','PlagueBurst'))) {
        $method = $system.Methods | Where-Object Name -eq $entry[0]
        $constructors = @($method.Body.Instructions | Where-Object {
            $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq '.ctor' -and
            $_.Operand.DeclaringType.Name -eq $entry[1] -and $_.Operand.Parameters.Count -eq 3 -and
            $_.Operand.Parameters[2].ParameterType.Name -eq 'PlagueRingArt'
        })
        if ($constructors.Count -ne 1) { throw ($entry[0] + ' must forward art to the created ring.') }
    }
    $art = $assembly.MainModule.Types | Where-Object Name -eq 'PlagueRingArt'
    $load = $art.Methods | Where-Object Name -eq 'LoadElement'
    $visible = Calls $load 'HasVisiblePixels'
    $upload = Calls $load 'LoadAtlasFromTexture'
    if ($visible.Count -ne 1 -or $upload.Count -ne 1 -or $visible[0].Offset -ge $upload[0].Offset) {
        throw 'A fully transparent PNG must be rejected before atlas registration can hide its fallback marker.'
    }
    $render = $assembly.MainModule.Types | Where-Object Name -eq 'PlagueRingRender'
    $configure = $render.Methods | Where-Object Name -eq 'Configure'
    $strings = @($configure.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldstr' } | ForEach-Object Operand)
    if ($strings.Count -ne 2 -or $strings[0] -ne '_LevelTex' -or $strings[1] -ne '_SlopedTerrainMask' -or
        (Calls $configure 'get_whiteTexture').Count -ne 1 -or (Calls $configure 'get_blackTexture').Count -ne 1 -or
        (Calls $configure 'SetTexture').Count -ne 2) {
        throw 'Ring materials must privately ignore terrain depth while retaining the native creature grab mask.'
    }
    foreach ($name in @('ImageLayer','MeshLayer')) {
        $layer = $render.NestedTypes | Where-Object Name -eq $name
        if ((Calls ($layer.Methods | Where-Object Name -eq '.ctor') 'Configure').Count -ne 1) {
            throw "$name must configure its own Futile material."
        }
    }
    if (@($render.NestedTypes.Methods.Body.Instructions | Where-Object {
        $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name.StartsWith('SetGlobal')
    }).Count -ne 0) { throw 'Ring rendering must not override global world textures.' }
    'PASS compiled ring render: image and mesh use isolated materials with native creature masking'
    'PASS compiled range contract: meditation infection precedes terrain-gated repulsion'
    'PASS compiled range contract: death spread uses shared radius/layer policy without terrain gating'
    'PASS compiled range contract: ring lifecycle runs on every player tick'
    'PASS compiled range contract: all markers have teardown ownership and expired markers are pruned'
    'PASS compiled range contract: configuration and both infection ring constructors forward custom art'
    'PASS compiled range contract: uploaded PNG requires at least one visible pixel'
} finally { $assembly.Dispose() }
