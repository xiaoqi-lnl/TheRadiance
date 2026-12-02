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
    } finally { $game.Dispose() }
    'PASS native contract: scavenger lethal intent and native swallow cleanup layout'

} finally { $assembly.Dispose() }
