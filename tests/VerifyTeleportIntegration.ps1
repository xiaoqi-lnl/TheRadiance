$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
Add-Type -Path 'D:\SteamLibrary\steamapps\common\Rain World\BepInEx\core\Mono.Cecil.dll'
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $root 'src\bin\Release\net48\TheRadiance.dll'))
try {
    $plugin=$assembly.MainModule.Types | Where-Object Name -eq 'Plugin'
    $player=$plugin.Methods | Where-Object Name -eq 'PlayerUpdate'
    $tick=$plugin.Methods | Where-Object Name -eq 'UpdateTeleport'
    if (!$tick -or !($player.Body.Instructions | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'UpdateTeleport' })) { throw 'PlayerUpdate does not call the production teleport input path.' }
    $ops=@($tick.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
    if (!($ops -match 'PhysicalGrabDown') -or !($ops -match 'TeleportSystem::Tick')) { throw 'Teleport must use the player-specific physical Grab helper and production session.' }
    $physical=$plugin.Methods | Where-Object Name -eq 'PhysicalGrabDown'
    $physicalOps=@($physical.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
    if (!($physicalOps -match 'ControlSetup::GetActive') -or !($physicalOps -match 'ControlSetup::GetButton')) { throw 'Physical Grab must use active remapped controls.' }
    $button=@($physical.Body.Instructions | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'GetButton' })
    if ($button.Count -ne 1 -or $button[0].Previous.OpCode.Name -ne 'ldc.i4.3') { throw 'Teleport physical input must read remapped Grab action 3.' }
    'PASS teleport input: native PlayerUpdate uses active player-specific physical Grab action 3'
    foreach ($name in @('get_Consious','get_Sleeping','get_inShortcut','Creature::enteringShortCut','PhysicalObject::grabbedBy')) {
        if (!($ops -match [regex]::Escape($name))) { throw ('Teleport eligibility missing native state: ' + $name) }
    }
    $enable=$plugin.Methods | Where-Object Name -eq 'OnEnable'
    $disable=$plugin.Methods | Where-Object Name -eq 'OnDisable'
    foreach ($item in @(@($enable,'add_'),@($disable,'remove_'))) {
        $all=@($item[0].Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
        foreach ($event in @('Update','ShutDownProcess')) {
            if (!($all -match ('On.RainWorldGame::'+$item[1]+$event))) { throw ('Teleport missing game lifecycle hook '+$item[1]+$event) }
        }
    }
    $cast=($assembly.MainModule.Types | Where-Object Name -eq 'TeleportSystem').Methods | Where-Object Name -eq 'TryCast'
    $castOps=@($cast.Body.Instructions | Where-Object { $null -ne $_.Operand } | ForEach-Object { $_.Operand.ToString() })
    if (!($castOps -match 'HardSetPosition') -or !($castOps -match 'FaithState::TrySpend') -or !($castOps -match 'ValidDestination')) { throw 'Teleport must revalidate, spend and synchronize actual native chunks.' }
    if (!($castOps -match 'TeleportRestraints::ReleasePlayerRestraints') -or !($castOps -match 'TeleportGoldParticles::.ctor') -or !($castOps -match 'Room::AddObject')) { throw 'A committed teleport must release matching native restraints and add its room-owned gold effect.' }
    'PASS teleport contract: native eligibility, game cleanup and chunk relocation are wired'
    if (!($castOps -match 'PlayerInAntlers::playerDisconnected') -or !($castOps -match 'Player::playerInAntlers')) {
        throw 'Successful teleport must disconnect both sides of the native deer attachment.'
    }
    $game=[Mono.Cecil.AssemblyDefinition]::ReadAssembly('D:\SteamLibrary\steamapps\common\Rain World\RainWorld_Data\Managed\Assembly-CSharp.dll')
    try {
        $deer=$game.MainModule.Types | Where-Object Name -eq 'Deer'
        $update=$deer.Methods | Where-Object Name -eq 'Update'
        $reads=@($update.Body.Instructions | Where-Object { $_.OpCode.Name -eq 'ldfld' -and $_.Operand.ToString().Contains('PlayerInAntlers::playerDisconnected') })
        if ($reads.Count -ne 1 -or !$reads[0].Next.OpCode.Name.StartsWith('brfalse')) { throw 'Native deer disconnected-entry branch changed.' }
        $branch=$reads[0].Next
        $tail=@($update.Body.Instructions | Where-Object { $_.Offset -gt $branch.Offset -and $_.Operand -is [Mono.Cecil.MethodReference] })
        $remove=@($tail | Where-Object { $_.Operand.Name -eq 'RemoveAt' -and $_.Offset -lt $branch.Operand.Offset })
        $nextUpdate=@($tail | Where-Object { $_.Operand.DeclaringType.Name -eq 'PlayerInAntlers' -and $_.Operand.Name -eq 'Update' -and $_.Offset -ge $branch.Operand.Offset })
        if ($remove.Count -ne 1 -or $nextUpdate.Count -ne 1) { throw 'Disconnected deer entries no longer skip attachment Update and get removed.' }
    } finally { $game.Dispose() }
    'PASS teleport deer contract: native Deer.Update removes disconnected entries instead of updating them'


} finally { $assembly.Dispose() }
