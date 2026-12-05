$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Add-Type -Path 'D:\SteamLibrary\steamapps\common\Rain World\BepInEx\core\Mono.Cecil.dll'
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root 'src\bin\Release\net48\TheRadiance.dll'))
try {
    $sword = $assembly.MainModule.Types | Where-Object Name -eq 'FlyingSword'
    $hit = $sword.Methods | Where-Object Name -eq 'Hit'
    $callback = @($hit.Body.Instructions | Where-Object {
        $_.OpCode.Name -eq 'ldftn' -and $_.Operand.Name -like '*ApplyHit*'
    })
    $scopeUse = @($hit.Body.Instructions | Where-Object { $null -ne $_.Operand -and $_.Operand.ToString() -match 'FlyingSword::HitScope' })
    if ($callback.Count -ne 1 -or $scopeUse.Count -eq 0) { throw 'FlyingSword.Hit must execute the skill callback through its bounded hit scope.' }
    $applyHit = $callback[0].Operand.Resolve()
    $before = @($applyHit.Body.Instructions | Where-Object { $null -ne $_.Operand -and $_.Operand.ToString() -match 'FlyingSword::BeforeHit' })
    $damage = @($applyHit.Body.Instructions | Where-Object { $null -ne $_.Operand -and $_.Operand.ToString() -match 'Creature::Violence' })
    if ($before.Count -ne 1 -or $damage.Count -ne 1 -or $before[0].Offset -ge $damage[0].Offset) {
        throw 'Skill infection must precede virtual native Violence, including overrides that kill the target.'
    }
    'PASS native contract: scoped skill callback precedes virtual damage'
    $native = $assembly.MainModule.Types | Where-Object Name -eq 'PlagueNativePolicy'
    if (!$native) { throw 'Missing per-host native policy: shared static relationships and quantified identity are not isolated.' }
    $clone = $native.Methods | Where-Object Name -eq 'CloneTemplate'
    $cloneOps = @($clone.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
    if (!($cloneOps -match 'PlagueNativePolicy::CloneMethod') -or !($cloneOps -match 'CreatureTemplate::quantified') -or !($cloneOps -match 'CreatureTemplate::relationships')) {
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
    foreach ($pair in @(@('On.Lizard','ActAnimation','LizardActAnimation'), @('On.BigSpider','MoveTowards','SpiderMoveTowards'), @('On.Spider','ConsiderPrey','SpiderConsiderPrey'), @('On.Spider/Centipede','Update','SpiderCentipedeUpdate'))) {
        foreach ($lifecycle in @(@($attach, 'add_'), @($detach, 'remove_'))) {
            $instructions = $lifecycle[0].Body.Instructions
            $calls = @($instructions | Where-Object { $null -ne $_.Operand -and $_.Operand.ToString().Contains($pair[0] + '::' + $lifecycle[1] + $pair[1] + '(') })
            if ($calls.Count -ne 1) { throw ('Missing movement hook lifecycle: ' + $pair[0] + '.' + $pair[1]) }
            $index = $instructions.IndexOf($calls[0])
            if (!(@($instructions[($index-4)..($index-1)] | Where-Object { $_.OpCode.Name -eq 'ldftn' -and $_.Operand.Name -eq $pair[2] }))) {
                throw ('Wrong movement handler: ' + $pair[0] + '.' + $pair[1])
            }
        }
    }
    'PASS native contract: movement and small-spider hooks attach and detach symmetrically'
    $apply = $system.Methods | Where-Object Name -eq 'ApplyRelationship'
    if (!($apply.Body.Instructions | Where-Object { $null -ne $_.Operand -and $_.Operand.ToString() -match 'taggedViolenceType' })) {
        throw 'Heavy scavengers must clear native violent intent toward Radiance.'
    }
    $game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly('D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\Managed\Assembly-CSharp.dll')
    try {
        $lizard = $game.MainModule.Types | Where-Object Name -eq 'Lizard'
        $act = $lizard.Methods | Where-Object Name -eq 'Act'
        $actOps = @($act.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
        if (!($actOps -match 'Lizard::ActAnimation') -or !($actOps -match 'Lizard::FollowConnection')) {
            throw 'Native Lizard Act no longer calls the animation speed and connection movement paths.'
        }
        $spider = $game.MainModule.Types | Where-Object Name -eq 'BigSpider'
        $move = $spider.Methods | Where-Object Name -eq 'MoveTowards'
        $moveOps = @($move.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
        $moveCallers = @($spider.Methods | Where-Object { $_.HasBody -and ($_.Body.Instructions | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'MoveTowards' }) })
        if (!($moveOps -match 'BigSpider::runSpeed') -or $moveCallers.Count -eq 0) {
            throw 'Native BigSpider movement no longer consumes per-instance runSpeed.'
        }
        $smallSpider = $game.MainModule.Types | Where-Object Name -eq 'Spider'
        $selector = $smallSpider.Methods | Where-Object Name -eq 'ConsiderPrey'
        $selectorOps = @($selector.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
        if (!($selectorOps -match 'CreatureTemplate::CreatureRelationship')) { throw 'Native small-spider prey selector changed.' }
        $groupType = $smallSpider.NestedTypes | Where-Object Name -eq 'Centipede'
        $groupUpdate = $groupType.Methods | Where-Object Name -eq 'Update'
        $groupOps = @($groupUpdate.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
        if (!($groupOps -match 'Centipede::Tighten') -or !($groupOps -match 'Centipede::ConsiderCreature')) {
            throw 'Native small-spider group update contract changed.'
        }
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
    'PASS native contract: scavenger Radiance suppression and native swallow cleanup layout'
    'PASS native contract: shock constructor delegation and attributed electric damage'
    'PASS native contract: game lizard and big spider movement consumers match adapters'
    'PASS native contract: small-spider prey selection and group lifecycle match adapters'

} finally { $assembly.Dispose() }
