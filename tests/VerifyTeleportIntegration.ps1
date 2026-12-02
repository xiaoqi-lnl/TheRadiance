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
    if (!($ops -match 'ControlSetup::GetActive') -or !($ops -match 'ControlSetup::GetButton') -or !($ops -match 'TeleportSystem::Tick')) { throw 'Teleport must use player-specific active physical controls and the production session.' }
    $button=@($tick.Body.Instructions | Where-Object { $_.Operand -is [Mono.Cecil.MethodReference] -and $_.Operand.Name -eq 'GetButton' })
    if ($button.Count -ne 1 -or $button[0].Previous.OpCode.Name -ne 'ldc.i4.3') { throw 'Teleport physical input must read remapped Grab action 3.' }
    'PASS teleport input: native PlayerUpdate calls active player-specific physical Grab action 3'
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
    'PASS teleport contract: native eligibility, game cleanup and chunk relocation are wired'

} finally { $assembly.Dispose() }
