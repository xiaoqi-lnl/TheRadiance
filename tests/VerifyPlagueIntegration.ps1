$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Add-Type -Path 'D:\SteamLibrary\steamapps\common\Rain World\BepInEx\core\Mono.Cecil.dll'
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root 'src\bin\Release\net48\TheRadiance.dll'))
try {
    $sword = $assembly.MainModule.Types | Where-Object Name -eq 'FlyingSword'
    $hit = $sword.Methods | Where-Object Name -eq 'Hit'
    $before = @($hit.Body.Instructions | Where-Object { $null -ne $_.Operand -and $_.Operand.ToString() -match 'FlyingSword::BeforeHit' })
    $damage = @($hit.Body.Instructions | Where-Object { $null -ne $_.Operand -and $_.Operand.ToString() -match 'Creature::Violence' })
    if ($before.Count -ne 1 -or $damage.Count -ne 1 -or $before[0].Offset -ge $damage[0].Offset) {
        throw 'Skill infection must be invoked in FlyingSword.Hit before any virtual native Violence override can kill the target.'
    }
    'PASS native contract: skill marks infection before virtual damage'
    $native = $assembly.MainModule.Types | Where-Object Name -eq 'PlagueNativePolicy'
    if (!$native) { throw 'Missing per-host native policy: shared static relationships and quantified identity are not isolated.' }
    $clone = $native.Methods | Where-Object Name -eq 'CloneTemplate'
    $cloneOps = @($clone.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
    if (!($cloneOps -match 'CreatureTemplate::.ctor') -or !($cloneOps -match 'CreatureTemplate::quantified') -or !($cloneOps -match 'CreatureTemplate::relationships')) {
        throw 'Infected template must be a private copy with its own relationship table and preserved individual identity.'
    }
    'PASS native contract: per-host template isolation and quantified identity'
    $system = $assembly.MainModule.Types | Where-Object Name -eq 'PlagueSystem'
    $attach = $system.Methods | Where-Object Name -eq 'Attach'
    $ops = @($attach.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
    foreach ($hook in @('On.Creature::add_Die','On.Creature::add_Grab','On.RainWorldGame::add_Update','On.RelationshipTracker/DynamicRelationship::add_Update','On.ArtificialIntelligence::add_StaticRelationship','On.Leech::add_Update','On.Leech::add_ConsiderOtherCreature','On.BigEel::add_InBiteArea','On.DaddyLongLegs::add_Collide','On.DaddyLongLegs::add_Eat')) {
        if (!($ops -match [regex]::Escape($hook))) { throw ('Missing lifecycle hook: ' + $hook) }
    }
    'PASS native contract: death, grasp, simulation and native relationship lifecycle attached'
    $detach = $system.Methods | Where-Object Name -eq 'Detach'
    foreach ($entry in @(
        @('ctor_Room_PhysicalObject_Vector2_int_float_float_PhysicalObject_Color', 'ShockCreated'),
        @('Update', 'ShockUpdate')
    )) {
        foreach ($lifecycle in @(@($attach, 'add_'), @($detach, 'remove_'))) {
            $instructions = $lifecycle[0].Body.Instructions
            $eventCall = @($instructions | Where-Object {
                $null -ne $_.Operand -and $_.Operand.ToString().Contains('On.UnderwaterShock::' + $lifecycle[1] + $entry[0] + '(')
            })
            if ($eventCall.Count -ne 1) { throw ('Missing symmetric shock hook: ' + $lifecycle[1] + $entry[0]) }
            $index = $instructions.IndexOf($eventCall[0])
            if (!(@($instructions[($index-4)..($index-1)] | Where-Object {
                $_.OpCode.Name -eq 'ldftn' -and $_.Operand.Name -eq $entry[1]
            }))) { throw ('Shock hook wired to wrong handler: ' + $entry[0]) }
        }
    }
    'PASS native contract: shock attribution and update handlers attach/detach symmetrically'
    $apply = $system.Methods | Where-Object Name -eq 'ApplyRelationship'
    if (!($apply.Body.Instructions | Where-Object { $null -ne $_.Operand -and $_.Operand.ToString() -match 'taggedViolenceType' })) {
        throw 'Infected scavengers need native lethal intent, not just an Attacks label.'
    }
    $game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\Managed\Assembly-CSharp.dll')
    try {
        $daddy = $game.MainModule.Types | Where-Object Name -eq 'DaddyLongLegs'
        $food = $daddy.Fields | Where-Object Name -eq 'eatObjects'
        $entry = $daddy.NestedTypes | Where-Object Name -eq 'EatObject'
        if (!$food -or !($entry.Fields | Where-Object Name -eq 'chunk')) { throw 'Native Daddy capture contract changed; review before deployment.' }
        $shock = $game.MainModule.Types | Where-Object Name -eq 'UnderwaterShock'
        $creatureCtor = $shock.Methods | Where-Object { $_.Name -eq '.ctor' -and $_.Parameters[6].ParameterType.Name -eq 'Creature' }
        if (!($creatureCtor.Body.Instructions | Where-Object {
            $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.DeclaringType.Name -eq 'UnderwaterShock' -and
            $_.Operand.Name -eq '.ctor' -and $_.Operand.Parameters[6].ParameterType.Name -eq 'PhysicalObject'
        })) { throw 'Native Creature shock constructor no longer delegates to the hooked PhysicalObject overload.' }
        $update = $shock.Methods | Where-Object Name -eq 'Update'
        $nativeOps = @($update.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
        if (!($nativeOps -match 'UnderwaterShock::poTagHolder') -or !($nativeOps -match 'Creature::Violence') -or
            !($nativeOps -match 'Creature/DamageType::Electric')) { throw 'Native shock damage/attribution contract changed.' }
    } finally { $game.Dispose() }
    'PASS native contract: scavenger lethal intent and native swallow cleanup layout'
    'PASS native contract: shock constructor delegation and attributed electric damage'

} finally { $assembly.Dispose() }
