#requires -Version 5.1
# Uses the installed assembly with synthetic coordinates only. No game or real configuration.
[CmdletBinding()]param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Numerics
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$ins=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$stat=[Reflection.BindingFlags]'Static,Public,NonPublic'
$ns='Simulant.Simulation.Runtime.'
$mode=$a.GetType($ns+'AiMovementMode',$true)
$gate=$a.GetType($ns+'AiDeparture',$true)
$create=$gate.GetMethod('Create',$stat)
$ready=$gate.GetMethod('Ready',$ins)
$by=$gate.GetField('StartBy',$ins)
function New-AiGate([int]$kind,[double]$until,[double]$travel,[double]$sample,$position){
    return $create.Invoke($null,[object[]]@([Enum]::ToObject($mode,$kind),0.0,$until,$travel,$sample,$position))
}
function Test-CanDepart($gateValue,[double]$now,$pos){
    return $ready.Invoke($gateValue,[object[]]@($now,$pos))
}
$start=[Numerics.Vector2]::new(100,100)
$moved=[Numerics.Vector2]::new(101,100)
if($null -ne (New-AiGate 0 20 1 .5 $start)){throw 'Teaching must keep its original timing'}
foreach($m in 1,2) {
    if($null -ne (New-AiGate $m .9 1 .5 $start)){throw 'Unreachable deadlines must not add any wait'}
    $g=New-AiGate $m 1.2 1 .9 $start
    $expected=if($m -eq 1){.19}else{.2}
    if([Math]::Abs($by.GetValue($g)-$expected) -gt .00001){throw 'Late reaction not capped'}
}
foreach($k in 0..100){
    $sample=$k/100.0
    $g=New-AiGate 1 8 1 $sample $start
    $when=.4+.4*$sample
    if((Test-CanDepart $g ($when-.0001) $moved) -or !(Test-CanDepart $g ($when+.0001) $start)){throw 'Reaction must be independent of player input'}
}
$g=New-AiGate 2 8 2 .5 $start
if(Test-CanDepart $g 3 ([Numerics.Vector2]::new(100.3,100.2))){throw 'Sub-threshold motion counted'}
if(!(Test-CanDepart $g 3.1 $moved)){throw 'Movement did not release AI'}
if((Test-CanDepart $g 5.99 $start) -or !(Test-CanDepart $g 6 $start)){throw 'Missed latest safe start'}
if((Test-CanDepart $g 1 $null) -or (Test-CanDepart $g 1.5 $moved) -or !(Test-CanDepart $g 2 $start)){throw 'Knockback counted as input or recovery failed'}

# Exercise the actual per-seat planner without constructing native actors.
$control=$a.GetType($ns+'SimActorBehaviorController',$true)
$planType=$control.GetNestedType('MovePlan',$ins)
$stateType=$control.GetNestedType('State',$ins)
$actorType=$a.GetType($ns+'SimActor',$true)
$managerType=$a.GetType($ns+'SimEntityManager',$true)
$manager=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($managerType)
$list=$managerType.GetProperty('Party',$ins).PropertyType
$party=[Activator]::CreateInstance($list)
$managerType.GetField('<Party>k__BackingField',$ins).SetValue($manager,$party)
$managerType.GetProperty('MovementSeed',$ins).SetValue($manager,12345)
$clock=[Activator]::CreateInstance($a.GetType('Simulant.Simulation.Timeline.SimScheduler',$true),[object[]]@(,$null))
$controller=$control.GetConstructors($ins)[0].Invoke([object[]]@($clock,$null,$null,[Random]::new(1)))
$planner=$control.GetMethod('PlanDeparture',$ins)
$options=$a.GetType($ns+'SimActorBehaviorOptions',$true)
function New-FakeState($actor,[int]$kind){
    $s=[Activator]::CreateInstance($stateType,$true)
    $stateType.GetField('Actor',$ins).SetValue($s,$actor)
    $o=[Activator]::CreateInstance($options)
    $o.MovementMode=[Enum]::ToObject($mode,$kind)
    $stateType.GetField('Options',$ins).SetValue($s,$o)
    return $s
}
function New-DeparturePlan($state,[bool]$arrived,[double]$cap){
    $p=[Activator]::CreateInstance($planType,$true)
    $planType.GetField('Latest',$ins).SetValue($p,8.0)
    $planType.GetField('Arrived',$ins).SetValue($p,$arrived)
    $null=$planner.Invoke($controller,[object[]]@($state,$p,1.0,2.0,$cap))
    return $planType.GetField('Departure',$ins).GetValue($p)
}
try{
    $delays=@()
    foreach($seat in 1..8){
        $actor=[Runtime.Serialization.FormatterServices]::GetUninitializedObject($actorType)
        $actorType.GetField('<Manager>k__BackingField',$ins).SetValue($actor,$manager)
        $party.Add($actor)
        $first=New-FakeState $actor 1
        $second=New-FakeState $actor 1
        $g=New-DeparturePlan $first $false 10
        $delays+=$by.GetValue($g)
        if($null -ne (New-DeparturePlan $second $true 10)){throw 'No-op move was delayed'}
        $g1=New-DeparturePlan $first $false 10
        $g2=New-DeparturePlan $second $false 10
        if($by.GetValue($g1) -ne $by.GetValue($g2)){throw 'Peer reaction sequences diverged'}
        if($null -ne (New-DeparturePlan $first $false 0)){throw 'Fixed leg must start on cue'}
        $g=New-DeparturePlan (New-FakeState $actor 2) $false .32
        if([Math]::Abs($by.GetValue($g)-1.32) -gt .00001){throw 'Intermediate hazard cap ignored'}
    }
    if(@($delays | Sort-Object -Unique).Count -ne 8){throw 'Reactions were not staggered'}
    $managerType.GetProperty('MovementHostSlot',$ins).SetValue($manager,7)
    if($control.GetMethod('ReferencePlayer',$stat).Invoke($null,[object[]]@($manager)) -ne $party[6]){throw 'Host slot not respected'}
    $p=[Activator]::CreateInstance($planType,$true)
    $planType.GetField('Points',$ins).GetValue($p).Add([Numerics.Vector2]::new(106,100))
    $planType.GetField('Points',$ins).GetValue($p).Add([Numerics.Vector2]::new(106,106))
    $travel=$control.GetMethod('TravelTime',$stat).Invoke($null,[object[]]@($start,$p))
    if([Math]::Abs($travel-2.6) -gt .001){throw 'Waypoint travel budget incorrect'}
    $planType.GetField('Latest',$ins).SetValue($p,6.0)
    $planType.GetField('TimedDeparture',$ins).SetValue($p,$true)
    $sprint=$control.GetMethod('TrySprint',$stat)
    if($sprint.Invoke($null,[object[]]@($p,$start,3.49))){throw 'A normal poll forced sprint'}
    if(!$sprint.Invoke($null,[object[]]@($p,$start,4.0))){throw 'Missed sprint fallback'}
}finally{$controller.Dispose();$clock.Dispose()}
'PASS AI teaching, 101 realistic reaction samples, player movement, deadline, knockback, 8 independent seat streams, peer agreement, hazard caps, waypoints and sprint.'
