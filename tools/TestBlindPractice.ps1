#requires -Version 5.1
# Exercise the assembled plugin without a game process, a relay or real player data.
[CmdletBinding()]param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Numerics
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$ins=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$ns='Simulant.Simulation.Runtime.'
$managerType=$a.GetType($ns+'SimEntityManager',$true)
$actorType=$a.GetType($ns+'SimActor',$true)
$entityType=$a.GetType('Simulant.Core.Entity.Character',$true)
$mode=$a.GetType($ns+'AiMovementMode',$true)
$opt=$a.GetType($ns+'SimActorBehaviorOptions',$true)
$configure=$managerType.GetMethod('ConfigurePartyBehavior',$ins)
$register=$managerType.GetMethod('RegisterBlindParty',$ins)
$hideIcon=$managerType.GetMethod('HidePartyCue',$ins)
$hideTether=$managerType.GetMethod('HideTether',$ins)
$hidden=$actorType.GetProperty('IsBlindAi',$ins)
$remote=$actorType.GetProperty('IsRemoteParticipant',$ins)
$enabled=$managerType.GetProperty('BlindPractice',$ins)
$ready=$managerType.GetProperty('PartyReady',$ins)
$serviceType=$a.GetType('Simulant.Core.Party.SimPartyService',$true)
$service=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($serviceType)
$serviceType.GetField('_gate',$ins).SetValue($service,[object]::new())
$owner=$serviceType.GetField('_owner',$ins)
$sample=$a.GetType('Simulant.Simulation.Mechanics.PartyMemberSnapshot',$true)
$snapshot=$a.GetType('Simulant.Simulation.Mechanics.PartySnapshot',$true)
$area=$a.GetType('Simulant.Simulation.Geometry.ActionArea',$true).GetMethod('Circle').Invoke($null,[object[]]@([single]3))
function New-SyntheticActor([uint32]$id,[bool]$isRemote) {
    $actor=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($actorType)
    $entity=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($entityType)
    $entityType.BaseType.GetField('<Id>k__BackingField',$ins).SetValue($entity,$id)
    $actorType.GetField('<Entity>k__BackingField',$ins).SetValue($actor,$entity)
    $actorType.GetField('<Manager>k__BackingField',$ins).SetValue($actor,$manager)
    $remote.SetValue($actor,$isRemote)
    return $actor
}
[uint32[]]$ids=@(217,303,401,506,620,733,819,959)
[uint32[]]$objects=$ids+@(1005,1007)
$cases=0
$edges=0
foreach($humans in 1,2,8){
    foreach($slot in 0..7){
        $manager=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($managerType)
        $members=[Activator]::CreateInstance($managerType.GetProperty('Party',$ins).PropertyType)
        $managerType.GetField('<Party>k__BackingField',$ins).SetValue($manager,$members)
        $self=$ids[$slot]
        foreach($i in 0..7) {
            $isRemote=$i -ne $slot -and ($humans -eq 8 -or ($humans -eq 2 -and $i -eq (($slot+5)%8)))
            $members.Add((New-SyntheticActor $ids[$i] $isRemote))
        }
        foreach($selected in 0,1,2,3,0){
            $options=[Activator]::CreateInstance($opt)
            $options.MovementMode=[Enum]::ToObject($mode,$selected)
            $blind=$selected -eq 3
            $configure.Invoke($manager,[object[]]@($options))
            if($enabled.GetValue($manager) -ne $blind -or $ready.GetValue($manager)){throw 'Attempt leaked previous view'}
            if([int]$options.MovementMode -ne $selected -or !$options.DelayArrival){throw 'Global AI options changed'}
            $timing=if($blind){0}else{$selected}
            if([int]$manager.PlayerBehavior.MovementMode -ne $timing -or $manager.PlayerBehavior.DelayArrival -ne ($timing -eq 0)){throw 'Unexpected timing'}
            $register.Invoke($manager,[object[]]@($ids,$self))
            if($ready.GetValue($manager) -or $members.Count -ne 8){throw 'Roster alone must not replace the native party'}
            $managerType.GetField('_partyService',$ins).SetValue($manager,$service)
            $owner.SetValue($service,$manager)
            if(!$ready.GetValue($manager)){throw 'Native party unavailable'}
            $owner.SetValue($service,$null)
            foreach($actor in $members){
                $expected=$blind -and $actor.Id -ne $self -and !$remote.GetValue($actor)
                if($hidden.GetValue($actor) -ne $expected){throw "Model mismatch at slot $slot"}
            }
            if($hidden.GetValue((New-SyntheticActor 1005 $false))){throw 'NPC hidden'}
            if($blind){
                $points=[Array]::CreateInstance($sample,8)
                for($i=0;$i -lt 8;$i++){
                    $position=[Numerics.Vector2]::new($i,0)
                    $points[$i]=$sample.GetConstructors()[0].Invoke([object[]]@($members[$i],$position,$i))
                }
                $party=$snapshot.GetConstructors()[0].Invoke([object[]]@(,$points))
                $origin=[Numerics.Vector2]::Zero
                if($party.InArea($area,$origin,0,$null).Count -ne 4 -or $party.Nearest($origin,8,$null).Count -ne 8){
                    throw 'Hidden players missing from area or proximity checks'
                }
            }
            foreach($src in $objects){
                $shouldHide=$blind -and $src -ne $self -and $src -in $ids
                if($hideIcon.Invoke($manager,[object[]]@($src)) -ne $shouldHide){throw "Icon mismatch on $src"}
                foreach($dst in $objects){
                    $expected=$blind -and $src -ne $self -and $dst -ne $self -and $src -in $ids
                    if($hideTether.Invoke($manager,[object[]]@($src,$dst)) -ne $expected){throw "Tether mismatch $src -> $dst (self $self)"}
                    $edges++
                }
            }
            $cases++
        }
    }
}
"PASS $cases views, all seats, 1/2/8 humans, model policy, party cues, NPCs, $edges directed tethers, enmity readiness, area, proximity and return to teaching."
$presetType=$a.GetType('Simulant.Simulation.SimPresetBase',$true)
$logicType=$a.GetType('Simulant.Simulation.SimLogicBase',$true)
$online=$a.GetType('Simulant.Multiplayer.DsrSettings',$true).GetMethod('Supports',[Reflection.BindingFlags]'Static,Public,NonPublic')
$editor=[Activator]::CreateInstance($a.GetType('Simulant.UI.PresetControl',$true))
$load=$editor.GetType().GetMethod('LoadPreset',$ins)
$count=0
$linked=0
try {
foreach($t in $a.GetTypes()){
    if($t.IsAbstract -or !$presetType.IsAssignableFrom($t) -or !$t.GetConstructor($ins,$null,[type[]]@(),$null)){continue}
    $preset=[Activator]::CreateInstance($t,$true)
    if(!$preset.IsImplemented){continue}
    if(!$logicType.IsAssignableFrom($preset.SimLogicType)){throw "Unexpected runtime path $t"}
    $load.Invoke($editor,[object[]]@($preset))
    if($online.Invoke($null,[object[]]@($preset))){$linked++}
    $count++
}
}finally{$editor.Dispose()}
if($linked -ne 37 -or $count -le $linked){throw 'Missing presets'}
"PASS $count implemented presets load in the UI and use the shared logic base, $linked support linked rounds."
